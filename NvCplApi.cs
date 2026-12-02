using System.Runtime.InteropServices;

namespace RtxVideoTray;

internal sealed class NvCplException(string message) : Exception(message);

/// <param name="Value">0 = Off, 1-4 = quality level, 5 = Auto.</param>
/// <param name="Status">Setting 0x316. The UI's enum maps 1-4 to the quality levels, so nonzero is
/// assumed to be the level VSR is processing video at right now (inferred).</param>
/// <param name="Indicator">"Show status indicator of video": bit 0x100 of setting 0x330.</param>
internal sealed record VsrState(bool Supported, int Value, int Status, bool Indicator)
{
    public bool Enabled => Value != 0;
}

/// <summary>RTX HDR slider values in the units the NVIDIA app shows.</summary>
/// <param name="PeakBrightness">Nits, between <see cref="HdrState.PeakMin"/> and <see cref="HdrState.PeakMax"/>.</param>
/// <param name="MiddleGray">Nits, 10-100.</param>
/// <param name="Contrast">Percent, -100 to 100 (stored +100).</param>
/// <param name="Saturation">Percent, -100 to 100 (stored +100).</param>
internal sealed record HdrLevels(int PeakBrightness, int MiddleGray, int Contrast, int Saturation);

/// <param name="ErrorCode">Dword 2 of 0x318, read as the UI's HdrErrorCodeInfo (inferred).</param>
/// <param name="Status">Setting 0x319; nonzero is assumed to mean RTX HDR is processing video right now.</param>
/// <param name="Indicator">"Show status indicator of video": bit 0x001 of setting 0x330.</param>
internal sealed record HdrState(bool Supported, bool Enabled, int ErrorCode, int Status,
    HdrLevels Levels, int PeakMin, int PeakMax, bool Indicator);

/// <summary>
/// Thin wrapper over the NVIDIA app's NvCpl.dll, using the calls the app's own
/// NvCplDisplayPlugin makes (observed with Frida on NVIDIA app 11.0.9.585).
/// Undocumented and unsupported by NVIDIA: IDs and layouts may change with app updates.
/// Not thread-safe; callers serialize access.
/// </summary>
internal sealed class NvCplApi : IDisposable
{
    private const uint SystemScope = 1;          // first argument the plugin always passes
    private const uint VsrInfo = 0x315;          // 20 bytes: [0]=supported, [1]=value
    private const uint VsrStatus = 0x316;        // 4 bytes
    private const uint VsrValue = 0x317;         // 4 bytes: 0 off, 1-4 quality, 5 auto
    private const uint HdrInfo = 0x318;          // 48 bytes, see SetHdr
    private const uint HdrStatus = 0x319;        // 4 bytes
    private const uint VideoFlags = 0x330;       // 4 bytes, bit flags shared by VSR and HDR
    private const int VsrIndicatorBit = 0x100;   // observed by ticking the checkboxes in the NVIDIA app
    private const int HdrIndicatorBit = 0x001;
    private const int BufferSize = 64;

    public const int VsrAuto = 5;

    // Slider limits and offset, from the NVIDIA app's web UI (www\main.*.js, module 75831).
    public const int MiddleGrayMin = 10;
    public const int MiddleGrayMax = 100;
    public const int PercentMin = -100;
    public const int PercentMax = 100;
    private const int PercentOffset = 100;

    private delegate int InitFn(IntPtr a, IntPtr b, IntPtr buffer, IntPtr d);
    private delegate int CloseFn(IntPtr a);
    private delegate int SettingFn(uint scope, IntPtr target, uint settingId, IntPtr value, uint size);
    private delegate int ExecuteFn(uint a, uint b, uint c, uint d);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetDllDirectory(string? path);

    private readonly IntPtr _library;
    private readonly InitFn _init;
    private readonly CloseFn _close;
    private readonly SettingFn _getSetting;
    private readonly SettingFn _setSetting;
    private readonly ExecuteFn _execute;
    private readonly IntPtr _target = Marshal.AllocHGlobal(BufferSize);   // all zero = global target
    private readonly IntPtr _buffer = Marshal.AllocHGlobal(BufferSize);
    private readonly IntPtr _initBuffer = Marshal.AllocHGlobal(BufferSize);
    private bool _initialized;
    private bool _disposed;

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        "NVIDIA Corporation", "NVIDIA app", "NvCpl", "NvCpl.dll");

    public NvCplApi(string dllPath)
    {
        if (!File.Exists(dllPath))
            throw new NvCplException($"NvCpl.dll not found at {dllPath}. Is the NVIDIA app installed?");

        // NvCpl.dll loads companions from its own folder.
        SetDllDirectory(Path.GetDirectoryName(dllPath));
        try { _library = NativeLibrary.Load(dllPath); }
        finally { SetDllDirectory(null); }

        _init = Export<InitFn>("NvCplApiInit");
        _close = Export<CloseFn>("NvCplApiClose");
        _getSetting = Export<SettingFn>("NvCplApiGetSetting");
        _setSetting = Export<SettingFn>("NvCplApiSetSetting");
        _execute = Export<ExecuteFn>("NvCplApiExecute");
    }

    public VsrState GetVsr()
    {
        int[] info = Read(VsrInfo, 20);
        int value = Read(VsrValue, 4)[0];
        int status = Read(VsrStatus, 4)[0];
        int flags = Read(VideoFlags, 4)[0];
        return new VsrState(info[0] != 0, value, status, (flags & VsrIndicatorBit) != 0);
    }

    public void SetVsr(int value)
    {
        if (value is < 0 or > VsrAuto)
            throw new ArgumentOutOfRangeException(nameof(value));
        Write(VsrValue, [value]);
        Commit();
    }

    public HdrState GetHdr()
    {
        int[] info = Read(HdrInfo, 48);
        int status = Read(HdrStatus, 4)[0];
        var levels = new HdrLevels(info[4], info[5], info[6] - PercentOffset, info[7] - PercentOffset);
        int flags = Read(VideoFlags, 4)[0];
        return new HdrState(info[0] != 0, info[1] != 0, info[2], status, levels, PeakMin: info[9], PeakMax: info[8],
            Indicator: (flags & HdrIndicatorBit) != 0);
    }

    /// <summary>
    /// Read-only check that every setting RtxVideoTray writes still reads back in the layout recorded in
    /// docs/NVCPL-API.md. Only observed facts are checked, not inferred meanings. Returns the problems found;
    /// an empty list means the layouts look right. Throws if the API can't be initialized at all.
    /// </summary>
    public IReadOnlyList<string> SelfTest()
    {
        EnsureInitialized();
        var problems = new List<string>();
        int[]? TryRead(uint id, int size)
        {
            try { return Read(id, size); }
            catch (NvCplException ex) { problems.Add(ex.Message); return null; }
        }

        int[]? vsrInfo = TryRead(VsrInfo, 20);
        int[]? vsrValue = TryRead(VsrValue, 4);
        TryRead(VsrStatus, 4);
        int[]? hdr = TryRead(HdrInfo, 48);
        TryRead(HdrStatus, 4);
        TryRead(VideoFlags, 4);

        if (vsrInfo != null)
        {
            if (vsrInfo[0] is not (0 or 1))
                problems.Add($"0x{VsrInfo:x} 'supported' is {vsrInfo[0]}, expected 0 or 1.");
            if (vsrInfo[1] is < 0 or > VsrAuto)
                problems.Add($"0x{VsrInfo:x} value is {vsrInfo[1]}, expected 0-{VsrAuto}.");
        }
        if (vsrValue != null)
        {
            if (vsrValue[0] is < 0 or > VsrAuto)
                problems.Add($"0x{VsrValue:x} is {vsrValue[0]}, expected 0-{VsrAuto}.");
            else if (vsrInfo is [1, var infoValue, ..] && infoValue != vsrValue[0])
                problems.Add($"0x{VsrInfo:x} and 0x{VsrValue:x} disagree on the VSR value ({infoValue} vs {vsrValue[0]}).");
        }
        if (hdr != null)
        {
            if (hdr[0] is not (0 or 1))
                problems.Add($"0x{HdrInfo:x} 'supported' is {hdr[0]}, expected 0 or 1.");
            if (hdr[1] is not (0 or 1))
                problems.Add($"0x{HdrInfo:x} 'enabled' is {hdr[1]}, expected 0 or 1.");
            if (hdr[0] == 1)
            {
                if (hdr[5] is < MiddleGrayMin or > MiddleGrayMax)
                    problems.Add($"0x{HdrInfo:x} middle grey is {hdr[5]}, expected {MiddleGrayMin}-{MiddleGrayMax}.");
                if (hdr[6] is < 0 or > 2 * PercentOffset || hdr[7] is < 0 or > 2 * PercentOffset)
                    problems.Add($"0x{HdrInfo:x} contrast/saturation are {hdr[6]}/{hdr[7]}, expected 0-{2 * PercentOffset}.");
                if (hdr[9] > hdr[8])
                    problems.Add($"0x{HdrInfo:x} peak brightness min {hdr[9]} is above its max {hdr[8]}.");
            }
        }
        return problems;
    }

    /// <summary>"Show status indicator of video" for VSR. Changes only that bit of 0x330.</summary>
    public void SetVsrIndicator(bool on) => SetFlag(VsrIndicatorBit, on);

    /// <summary>"Show status indicator of video" for RTX HDR. Changes only that bit of 0x330.</summary>
    public void SetHdrIndicator(bool on) => SetFlag(HdrIndicatorBit, on);

    private void SetFlag(int bit, bool on)
    {
        int flags = Read(VideoFlags, 4)[0];
        int next = on ? flags | bit : flags & ~bit;
        if (next == flags)
            return;
        Write(VideoFlags, [next]);
        Commit();
    }

    /// <summary>Turns RTX HDR on or off, keeping the current slider values.</summary>
    public void SetHdr(bool enabled) => WriteHdr(current => (enabled, current[4..8]));

    /// <summary>Changes the RTX HDR sliders, keeping the on/off state.</summary>
    public void SetHdrLevels(HdrLevels levels) => WriteHdr(current =>
    {
        int peakMin = current[9], peakMax = current[8];
        int peak = peakMax > peakMin ? Math.Clamp(levels.PeakBrightness, peakMin, peakMax) : current[4];
        return (current[1] != 0, new[]
        {
            peak,
            Math.Clamp(levels.MiddleGray, MiddleGrayMin, MiddleGrayMax),
            Math.Clamp(levels.Contrast, PercentMin, PercentMax) + PercentOffset,
            Math.Clamp(levels.Saturation, PercentMin, PercentMax) + PercentOffset,
        });
    });

    private void WriteHdr(Func<int[], (bool Enabled, int[] Levels)> change)
    {
        // Layout (12 dwords): [0] supported (read only), [1] enabled, [2] error code, [3] zero,
        // [4] peak brightness, [5] middle gray, [6] contrast, [7] saturation,
        // [8] peak max, [9] peak min (read only). The app sends [0], [2], [3], [8..11] as zero.
        int[] current = Read(HdrInfo, 48);
        (bool enabled, int[] levels) = change(current);
        var next = new int[12];
        next[1] = enabled ? 1 : 0;
        Array.Copy(levels, 0, next, 4, 4);
        Write(HdrInfo, next);
        Commit();
    }

    private int[] Read(uint settingId, int size)
    {
        EnsureInitialized();
        Zero(_target);
        Zero(_buffer);
        Check(_getSetting(SystemScope, _target, settingId, _buffer, (uint)size), "reading", settingId);
        var result = new int[size / 4];
        Marshal.Copy(_buffer, result, 0, result.Length);
        return result;
    }

    private void Write(uint settingId, int[] dwords)
    {
        EnsureInitialized();
        Zero(_target);
        Zero(_buffer);
        Marshal.Copy(dwords, 0, _buffer, dwords.Length);
        Check(_setSetting(SystemScope, _target, settingId, _buffer, (uint)(dwords.Length * 4)), "writing", settingId);
    }

    // Same call the NVIDIA app makes when you click Apply.
    private void Commit() => Check(_execute(0x10000, 0, 0xFFFFFFFF, 0x181), "applying", 0);

    private void EnsureInitialized()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized)
            return;
        Zero(_initBuffer);
        int rc = _init(IntPtr.Zero, IntPtr.Zero, _initBuffer, IntPtr.Zero);
        if (rc != 0)
            throw new NvCplException($"NvCplApiInit failed (error {rc}). Is the NVIDIA display service running?");
        _initialized = true;
    }

    private void Check(int rc, string action, uint settingId)
    {
        if (rc == 0)
            return;
        // Re-initialize on the next call, in case the driver or service restarted.
        Reset();
        string what = settingId == 0 ? "changes" : $"setting 0x{settingId:x}";
        throw new NvCplException($"NvCpl error {rc} while {action} {what}.");
    }

    private void Reset()
    {
        if (!_initialized)
            return;
        _close(IntPtr.Zero);
        _initialized = false;
    }

    private T Export<T>(string name) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(_library, name));

    private static void Zero(IntPtr p) => Marshal.Copy(new byte[BufferSize], 0, p, BufferSize);

    public void Dispose()
    {
        if (_disposed)
            return;
        Reset();
        _disposed = true;
        Marshal.FreeHGlobal(_target);
        Marshal.FreeHGlobal(_buffer);
        Marshal.FreeHGlobal(_initBuffer);
        // NvCpl.dll stays loaded: it may own threads that outlive Close.
    }
}
