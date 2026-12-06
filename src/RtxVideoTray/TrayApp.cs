using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace RtxVideoTray;

internal sealed class TrayApp : ApplicationContext
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "RtxVideoTray";
    private const string StateKeyPath = @"Software\RtxVideoTray";
    private const string VsrQualityValueName = "VsrQuality";
    private const string ReleasesUrl = "https://github.com/nbrideau/RtxVideoTray/releases";
    private const string UpdateBalloonTitle = "RtxVideoTray update available";
    private static readonly Color OnColor = Color.FromArgb(0x76, 0xB9, 0x00);
    private static readonly Color OffColor = Color.FromArgb(0x55, 0x55, 0x55);
    private static readonly Color ErrorColor = Color.FromArgb(0xB0, 0x30, 0x30);

    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _vsrItem = new("Super Resolution");
    private readonly ToolStripMenuItem _hdrItem = new("RTX HDR");
    private readonly ToolStripMenuItem _errorItem = new() { Enabled = false, Visible = false };
    private readonly ToolStripMenuItem _compatItem = new() { Visible = false };
    private readonly ToolStripMenuItem _updateItem = new() { Visible = false };
    private readonly ToolStripMenuItem _autoUpdateItem = new("Check for updates automatically");
    private readonly ToolStripMenuItem _startupItem = new("Start with Windows");
    private readonly ToolStripMenuItem _restoreItem = new("Restore original settings…");
    private readonly System.Windows.Forms.Timer _pollTimer = new() { Interval = 3000 };
    // First tick 30 s after start (the network may not be up yet at login), then hourly; checks once a day.
    private readonly System.Windows.Forms.Timer _updateTimer = new() { Interval = 30_000 };
    private readonly SemaphoreSlim _apiGate = new(1, 1);
    private readonly string _dllPath = DebugSwitches.NvCplDir is { } dir ? Path.Combine(dir, "NvCpl.dll") : NvCplApi.ResolvePath();

    private NvCplApi? _api;
    private VsrState? _vsr;
    private HdrState? _hdr;
    private string? _error;
    private CompatReport? _compat;
    private UpdateInfo? _update;       // a newer release, if the last check found one
    private Task<bool>? _updateCheck;  // the check in progress
    private string? _updateError;      // the last check's error, so an offline machine logs it once
    private bool _writesAllowed;       // false until the compatibility check passes or the user accepts
    private bool _compatDialogOpen;
    private int _vsrOnValue = LoadVsrQuality();   // quality restored when VSR is toggled back on; kept across restarts
    private SettingsForm? _settings;
    private long _settingsHiddenAt;
    private string? _iconKey;
    private IntPtr _iconHandle;

    public TrayApp()
    {
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

        var header = new ToolStripMenuItem("RTX Video Enhancements") { Enabled = false };
        header.Font = new Font(header.Font, FontStyle.Bold);
        _vsrItem.Click += async (_, _) => await ToggleVsrAsync();
        _hdrItem.Click += async (_, _) => await ToggleHdrAsync();
        _startupItem.Click += (_, _) => SetStartWithWindows(!_startupItem.Checked);
        _compatItem.Click += (_, _) => ShowCompatDialog();
        _restoreItem.Click += async (_, _) => await RestoreAsync();
        _updateItem.Click += (_, _) => { if (_update != null) OpenUrl(_update.Url); };
        _autoUpdateItem.Click += (_, _) => SetAutoUpdateCheck(!_autoUpdateItem.Checked);

        var settingsItem = new ToolStripMenuItem("Settings…", null, (_, _) => ShowSettings());
        settingsItem.Font = new Font(settingsItem.Font, FontStyle.Bold);

        _menu.Items.AddRange(new ToolStripItem[]
        {
            header, _vsrItem, _hdrItem, _errorItem, _compatItem, _updateItem,
            new ToolStripSeparator(),
            settingsItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Refresh", null, async (_, _) => await RefreshAsync()),
            _startupItem,
            new ToolStripSeparator(),
            _restoreItem,
            new ToolStripMenuItem("Copy diagnostics", null, async (_, _) => await CopyDiagnosticsAsync()),
            new ToolStripMenuItem("Check for updates", null, async (_, _) => await CheckForUpdatesNowAsync()),
            _autoUpdateItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Exit", null, (_, _) => ExitThread()),
        });
        _menu.Opening += async (_, _) =>
        {
            _startupItem.Checked = IsStartWithWindows();
            _autoUpdateItem.Checked = UpdateCheck.AutoCheckEnabled;
            _restoreItem.Enabled = _writesAllowed && SettingsBackup.Exists;
            await RefreshAsync();
        };

        _tray = new NotifyIcon { ContextMenuStrip = _menu, Text = "RTX Video: starting…", Visible = true };
        _tray.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) ToggleSettings(); };
        _tray.BalloonTipClicked += (_, _) =>
        {
            if (_tray.BalloonTipTitle == UpdateBalloonTitle && _update != null)
                OpenUrl(_update.Url);
        };

        _update = UpdateCheck.LoadKnown();
        UpdateUi();
        _pollTimer.Tick += async (_, _) => await RefreshAsync();
        _pollTimer.Start();
        _updateTimer.Tick += async (_, _) =>
        {
            _updateTimer.Interval = 60 * 60 * 1000;
            await AutoCheckForUpdatesAsync(force: false);
        };
        _updateTimer.Start();
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (!await _apiGate.WaitAsync(0))
            return;   // a refresh or change is already running
        CompatReport? report;
        string? previousError = _error;
        try
        {
            (_vsr, _hdr, _error, report) = await Task.Run(Query);
        }
        finally
        {
            _apiGate.Release();
        }
        if (_error != previousError)
        {
            if (_error != null)
                Log.Warn($"Reading the settings failed: {_error}");
            else if (previousError != null)
                Log.Info("Reading the settings works again");
        }
        if (report != null)
            OnCompatChecked(report);
        UpdateUi();
        if (DebugSwitches.ThrowInPoll)
            throw new InvalidOperationException("Faked by the debug switch --throw-in-poll.");
    }

    private (VsrState?, HdrState?, string?, CompatReport?) Query()
    {
        CompatReport? report = null;
        try
        {
            NvCplApi api = _api ??= new NvCplApi(_dllPath, Log.Info);
            // At startup, and again if the driver is updated while the app runs.
            if (_compat == null || NvidiaVersions.ReadDriver().Driver != _compat.Current.Driver)
                report = CompatibilityCheck.Run(api, _dllPath);
            return (api.GetVsr(), api.GetHdr(), null, report);
        }
        catch (Exception ex)
        {
            return (null, null, ex.Message, report);
        }
    }

    private void OnCompatChecked(CompatReport report)
    {
        _compat = report;
        Log.Info($"Compatibility: {report.Level}; driver {report.Current.Driver}, GPU {report.Current.Gpu}, " +
            $"NVIDIA app {report.Current.App}, NvCpl.dll {report.Current.NvCplHash}" +
            string.Concat(report.Notes.Select(n => " | " + n)) + string.Concat(report.Problems.Select(p => " | self-test: " + p)));
        bool accepted = report.Level == CompatLevel.Untested && CompatibilityCheck.IsAccepted(report.Current);
        _writesAllowed = report.Level is CompatLevel.Tested or CompatLevel.Changed || accepted;
        UpdateUi();

        if (report.Level == CompatLevel.Changed)
            _tray.ShowBalloonTip(10000, "RTX Video: NVIDIA software changed",
                Truncate(string.Join(" ", report.Notes) + " Read-only checks passed; changes are allowed.", 250),
                ToolTipIcon.Warning);
        else if (report.Level is CompatLevel.Untested or CompatLevel.Failed)
            _ = AfterCompatProblemAsync(showDialog: report.Level == CompatLevel.Failed || !accepted);
    }

    // A newer RtxVideoTray may support this NVIDIA version, so look now instead of waiting for the daily
    // check, and mention it in the dialog. Respects "Check for updates automatically".
    private async Task AfterCompatProblemAsync(bool showDialog)
    {
        await AutoCheckForUpdatesAsync(force: true);
        if (showDialog)
            BeginInvokeDialog();
    }

    // Shown after the current refresh finishes, so the poll keeps running while the dialog is open.
    private void BeginInvokeDialog() =>
        SynchronizationContext.Current?.Post(_ => ShowCompatDialog(), null);

    private void ShowCompatDialog()
    {
        if (_compat is not { } report || _compatDialogOpen)
            return;
        _compatDialogOpen = true;
        try
        {
            using var owner = new Form { TopMost = true, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterScreen };
            string updateNote = _update is { } update
                ? $"\n\nRtxVideoTray {update.Tag} is available and may support this NVIDIA version. " +
                  "Choose \"Update available\" in the tray menu to download it."
                : "";
            if (report.Level == CompatLevel.Failed)
            {
                MessageBox.Show(owner,
                    "RtxVideoTray checked the NVIDIA settings it uses and some of them no longer look the way it expects. " +
                    "This usually means an NVIDIA driver or app update changed the undocumented API RtxVideoTray relies on.\n\n" +
                    CompatibilityCheck.Describe(report) + "\n\n" +
                    "To protect your system, RtxVideoTray will not change any setting. It can still show the current state. " +
                    "Use the NVIDIA app to change settings, and check for an RtxVideoTray update." + updateNote,
                    "RtxVideoTray: compatibility check failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (report.Level != CompatLevel.Untested)
            {
                MessageBox.Show(owner, CompatibilityCheck.Describe(report), "RtxVideoTray: NVIDIA software",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult answer = MessageBox.Show(owner,
                "This version of the NVIDIA software has not been tested with RtxVideoTray.\n\n" +
                "RtxVideoTray changes settings through undocumented NVIDIA functions. An update can change what those " +
                "settings mean, and RtxVideoTray could then write wrong values to your display driver. The read-only " +
                "checks passed, but they can't prove that changing settings is safe.\n\n" +
                CompatibilityCheck.Describe(report) + updateNote + "\n\n" +
                "Allow RtxVideoTray to change settings on this version anyway? You use it at your own risk.\n\n" +
                "Yes: allow changes (you won't be asked again until the NVIDIA software changes).\n" +
                "No: read-only. RtxVideoTray shows the state but changes nothing.",
                "RtxVideoTray: untested NVIDIA version", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            _writesAllowed = answer == DialogResult.Yes;
            Log.Info($"User {(_writesAllowed ? "allowed" : "did not allow")} changes on the untested NVIDIA version");
            CompatibilityCheck.SetAccepted(_writesAllowed ? report.Current : null);
            UpdateUi();
        }
        finally
        {
            _compatDialogOpen = false;
        }
    }

    private string? ReadOnlyNotice => _writesAllowed ? null : _compat?.Level switch
    {
        null => _error == null ? "Checking the NVIDIA software before allowing changes…" : null,
        CompatLevel.Failed => "Changes are disabled: the NVIDIA settings don't look the way RtxVideoTray expects after an " +
            "NVIDIA update. Right-click the tray icon for details.",
        _ => "Changes are disabled: this NVIDIA version is untested. Right-click the tray icon to review and allow changes.",
    };

    private async Task ChangeAsync(Action<NvCplApi> change)
    {
        if (!_writesAllowed)
        {
            if (ReadOnlyNotice is { } notice)
                _tray.ShowBalloonTip(5000, "RTX Video", notice, ToolTipIcon.Warning);
            UpdateUi();
            return;
        }
        await _apiGate.WaitAsync();
        string? error;
        try
        {
            error = await Task.Run(() =>
            {
                try
                {
                    NvCplApi api = _api ??= new NvCplApi(_dllPath, Log.Info);
                    // Before the first change RtxVideoTray ever makes, keep the user's own settings for
                    // "Restore original settings". If that fails, nothing is written.
                    if (!SettingsBackup.Exists)
                        SettingsBackup.SaveIfMissing(api.Snapshot());
                    change(api);
                    return null;
                }
                catch (Exception ex)
                {
                    Log.Error("A change failed", ex);
                    return ex.Message;
                }
            });
        }
        finally
        {
            _apiGate.Release();
        }
        if (error != null)
            _tray.ShowBalloonTip(5000, "RTX Video", error, ToolTipIcon.Error);
        await RefreshAsync();
    }

    private async Task RestoreAsync()
    {
        if (SettingsBackup.Load() is not var (snapshot, savedAt))
            return;
        using var owner = new Form { TopMost = true, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterScreen };
        DialogResult answer = MessageBox.Show(owner,
            $"Put these settings back, as they were before RtxVideoTray first changed anything ({savedAt})?\n\n" +
            SettingsBackup.Describe(snapshot) + "\n\n" +
            "Peak brightness is limited to what the display supports now.",
            "RtxVideoTray: restore original settings", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
            return;
        Log.Info("User asked to restore the original settings");
        await ChangeAsync(api => api.Restore(snapshot));
    }

    private async Task CopyDiagnosticsAsync()
    {
        await _apiGate.WaitAsync();
        string text;
        try
        {
            text = await Task.Run(() => Diagnostics.Build(_api, _dllPath, _compat, _writesAllowed));
        }
        finally
        {
            _apiGate.Release();
        }
        try
        {
            Clipboard.SetText(text);
            _tray.ShowBalloonTip(5000, "RTX Video", "Diagnostics copied. Paste them into your bug report.", ToolTipIcon.Info);
        }
        catch (ExternalException ex)   // another app has the clipboard open
        {
            Log.Warn($"Copying the diagnostics failed: {ex.Message}");
            _tray.ShowBalloonTip(5000, "RTX Video", "The clipboard is busy. Try Copy diagnostics again.", ToolTipIcon.Warning);
        }
    }

    private static void OpenUrl(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();

    // One check at a time; a second caller waits for the one in progress. True if GitHub answered.
    private Task<bool> RunUpdateCheckAsync() => _updateCheck ??= RunUpdateCheckCoreAsync();

    private async Task<bool> RunUpdateCheckCoreAsync()
    {
        await Task.Yield();   // so _updateCheck is set before the finally below can clear it
        try
        {
            UpdateInfo? update = await UpdateCheck.CheckAsync();
            if (update?.Tag != _update?.Tag || _updateError != null)
                Log.Info(update != null ? $"Update available: {update.Tag} (running {UpdateCheck.Current})"
                    : $"Update check: {UpdateCheck.Current} is the latest release");
            _update = update;
            _updateError = null;
            UpdateUi();
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidDataException or JsonException)
        {
            if (ex.Message != _updateError)
                Log.Warn($"Update check failed: {ex.Message}");
            _updateError = ex.Message;
            return false;
        }
        finally
        {
            _updateCheck = null;
        }
    }

    private async Task AutoCheckForUpdatesAsync(bool force)
    {
        if (!UpdateCheck.AutoCheckEnabled || !force && !UpdateCheck.IsDue)
            return;
        await RunUpdateCheckAsync();
        if (_update is { } update && !UpdateCheck.WasNotified(update))
        {
            UpdateCheck.SetNotified(update);
            _tray.ShowBalloonTip(10000, UpdateBalloonTitle,
                $"RtxVideoTray {update.Tag} is available (you have {UpdateCheck.Current}). Click here to open the download page.",
                ToolTipIcon.Info);
        }
    }

    private async Task CheckForUpdatesNowAsync()
    {
        if (!await RunUpdateCheckAsync())
        {
            _tray.ShowBalloonTip(5000, "RTX Video", "Couldn't reach GitHub to check for updates. Opening the Releases page instead.",
                ToolTipIcon.Warning);
            OpenUrl(ReleasesUrl);
        }
        else if (_update is { } update)
        {
            UpdateCheck.SetNotified(update);
            OpenUrl(update.Url);
        }
        else
        {
            _tray.ShowBalloonTip(5000, "RTX Video", $"You have the latest version ({UpdateCheck.Current}).", ToolTipIcon.Info);
        }
    }

    private void SetAutoUpdateCheck(bool enable)
    {
        Log.Info($"Check for updates automatically: {(enable ? "on" : "off")}");
        UpdateCheck.AutoCheckEnabled = enable;
        if (enable)
            _ = AutoCheckForUpdatesAsync(force: false);
    }

    private Task ToggleVsrAsync() => SetVsrEnabledAsync(_vsr?.Enabled != true);

    private Task ToggleHdrAsync() => SetHdrEnabledAsync(_hdr?.Enabled != true);

    private Task SetVsrEnabledAsync(bool enable)
    {
        if (_vsr is not { Supported: true })
            return Task.CompletedTask;
        int value = enable ? _vsrOnValue : 0;
        return ChangeAsync(api => api.SetVsr(value));
    }

    private Task SetVsrQualityAsync(int value)
    {
        RememberVsrQuality(value);
        if (_vsr is not { Supported: true, Enabled: true })
            return Task.CompletedTask;   // remembered for the next time VSR is turned on
        return ChangeAsync(api => api.SetVsr(value));
    }

    private Task SetHdrEnabledAsync(bool enable)
    {
        if (_hdr is not { Supported: true })
            return Task.CompletedTask;
        return ChangeAsync(api => api.SetHdr(enable));
    }

    private Task SetHdrLevelsAsync(HdrLevels levels)
    {
        if (_hdr is not { Supported: true })
            return Task.CompletedTask;
        return ChangeAsync(api => api.SetHdrLevels(levels));
    }

    private Task SetVsrIndicatorAsync(bool on) =>
        _vsr is { Supported: true } ? ChangeAsync(api => api.SetVsrIndicator(on)) : Task.CompletedTask;

    private Task SetHdrIndicatorAsync(bool on) =>
        _hdr is { Supported: true } ? ChangeAsync(api => api.SetHdrIndicator(on)) : Task.CompletedTask;

    private void ToggleSettings()
    {
        // Clicking the icon while the flyout is open first deactivates (hides) it; don't reopen it then.
        if (Environment.TickCount64 - _settingsHiddenAt < 300)
            return;
        ShowSettings();
    }

    private void ShowSettings()
    {
        if (_settings == null)
        {
            _settings = new SettingsForm(SetVsrEnabledAsync, SetVsrQualityAsync, SetHdrEnabledAsync, SetHdrLevelsAsync,
                SetVsrIndicatorAsync, SetHdrIndicatorAsync);
            _settings.VisibleChanged += (_, _) =>
            {
                if (!_settings.Visible)
                    _settingsHiddenAt = Environment.TickCount64;
            };
        }
        _settings.ShowState(_vsr, _hdr, _error, _vsrOnValue, !_writesAllowed, ReadOnlyNotice);
        _settings.ShowNearTray();
        _ = RefreshAsync();
    }

    private void UpdateUi()
    {
        if (_vsr is { Enabled: true } current)
            RememberVsrQuality(current.Value);   // also picks up a quality chosen in the NVIDIA app
        if (_settings is { Visible: true })
            _settings.ShowState(_vsr, _hdr, _error, _vsrOnValue, !_writesAllowed, ReadOnlyNotice);

        string vsrText = _vsr switch
        {
            null => "unavailable",
            { Supported: false } => "not supported",
            { Enabled: false } => "Off",
            var v => $"On ({(v.Value == NvCplApi.VsrAuto ? "Auto" : $"Quality {v.Value}")})" + (v.Status != 0 ? " – active" : ""),
        };
        string hdrText = _hdr switch
        {
            null => "unavailable",
            { Supported: false } => "not supported",
            { Enabled: false } => "Off",
            var h => "On" + (h.Status != 0 ? " – active" : ""),
        };

        _vsrItem.Text = $"Super Resolution: {vsrText}";
        _vsrItem.Checked = _vsr?.Enabled == true;
        _vsrItem.Enabled = _vsr?.Supported == true && _writesAllowed;
        _hdrItem.Text = $"RTX HDR: {hdrText}";
        _hdrItem.Checked = _hdr?.Enabled == true;
        _hdrItem.Enabled = _hdr?.Supported == true && _writesAllowed;
        _errorItem.Visible = _error != null;
        _errorItem.Text = Truncate(_error ?? "", 80);
        _compatItem.Visible = _compat is { Level: CompatLevel.Untested or CompatLevel.Failed };
        _updateItem.Visible = _update != null;
        _updateItem.Text = $"⬆ Update available: RtxVideoTray {_update?.Tag}…";
        _compatItem.Text = _compat?.Level == CompatLevel.Failed ? "⚠ Changes disabled: compatibility check failed…"
            : _writesAllowed ? "⚠ Untested NVIDIA version: changes allowed…"
            : "⚠ Changes disabled: untested NVIDIA version…";

        string title = _writesAllowed || _compat == null ? "RTX Video" : "RTX Video (read-only)";
        _tray.Text = Truncate($"{title}\nSuper Resolution: {vsrText}\nRTX HDR: {hdrText}", 127);
        SetIcon(_vsr?.Enabled == true, _hdr?.Enabled == true, _error != null);
    }

    private void SetIcon(bool vsrOn, bool hdrOn, bool error)
    {
        string key = $"{vsrOn}{hdrOn}{error}";
        if (key == _iconKey)
            return;
        _iconKey = key;

        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            DrawHalf(g, new Rectangle(0, 0, 16, 32), "V", error ? ErrorColor : vsrOn ? OnColor : OffColor);
            DrawHalf(g, new Rectangle(16, 0, 16, 32), "H", error ? ErrorColor : hdrOn ? OnColor : OffColor);
        }

        IntPtr handle = bitmap.GetHicon();
        Icon? old = _tray.Icon;
        _tray.Icon = Icon.FromHandle(handle);
        old?.Dispose();
        if (_iconHandle != IntPtr.Zero)
            DestroyIcon(_iconHandle);
        _iconHandle = handle;
    }

    private static void DrawHalf(Graphics g, Rectangle area, string letter, Color color)
    {
        using var brush = new SolidBrush(color);
        g.FillRectangle(brush, Rectangle.Inflate(area, -1, -1));
        using var font = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(letter, font, Brushes.White, area, format);
    }

    private static int LoadVsrQuality()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StateKeyPath);
        return key?.GetValue(VsrQualityValueName) is int v && v is >= 1 and <= NvCplApi.VsrAuto ? v : NvCplApi.VsrAuto;
    }

    private void RememberVsrQuality(int value)
    {
        if (value is < 1 or > NvCplApi.VsrAuto || value == _vsrOnValue)
            return;
        _vsrOnValue = value;
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(StateKeyPath);
            key.SetValue(VsrQualityValueName, value, RegistryValueKind.DWord);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Log.Warn($"Couldn't save the VSR quality: {ex.Message}");   // still remembered until exit
        }
    }

    private static bool IsStartWithWindows()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(RunValueName) is string;
    }

    private static void SetStartWithWindows(bool enable)
    {
        Log.Info($"Start with Windows: {(enable ? "on" : "off")}");
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enable)
            key.SetValue(RunValueName, $"\"{Environment.ProcessPath}\"");
        else
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    protected override void ExitThreadCore()
    {
        _pollTimer.Stop();
        _updateTimer.Stop();
        _tray.Visible = false;
        _tray.Dispose();
        _settings?.Dispose();
        if (_apiGate.Wait(TimeSpan.FromSeconds(3)))
            _api?.Dispose();
        if (_iconHandle != IntPtr.Zero)
            DestroyIcon(_iconHandle);
        base.ExitThreadCore();
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
