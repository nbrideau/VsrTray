using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace RtxVideo;

/// <summary>The installed NVIDIA software that NvCpl.dll calls depend on.</summary>
/// <param name="Driver">Display driver version(s) from the registry, for example 32.0.16.2147; joined with ", "
/// if there are several NVIDIA GPUs.</param>
/// <param name="Gpu">GPU name(s) from the registry, joined the same way.</param>
/// <param name="App">NVIDIA app version, taken from NvCpl.dll's product version.</param>
/// <param name="NvCplHash">SHA-256 of NvCpl.dll, lower case hex.</param>
public sealed record NvidiaVersions(string? Driver, string? Gpu, string? App, string? NvCplHash)
{
    private const string DisplayClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    /// <summary>Identifies this exact NvCpl.dll and driver, for example to remember a user's decision about them.</summary>
    public string Fingerprint => $"{NvCplHash}|{Driver}";

    /// <summary>Whether this NvCpl.dll and driver are builds the setting IDs were checked on (<see cref="TestedBuilds"/>).</summary>
    public bool IsTested => TestedBuilds.IsTestedNvCpl(NvCplHash) && TestedBuilds.IsTestedDriver(Driver);

    /// <summary>Reads the versions from the registry and from <paramref name="dllPath"/>. Reads only; never throws
    /// for missing data, which is left null.</summary>
    /// <param name="dllPath">The NvCpl.dll to identify, usually <see cref="NvCplApi.ResolvePath"/>.</param>
    public static NvidiaVersions Collect(string dllPath)
    {
        (string? driver, string? gpu) = ReadDriver();
        string? app = null, hash = null;
        try
        {
            app = FileVersionInfo.GetVersionInfo(dllPath).ProductVersion?.Trim();
            using FileStream stream = File.OpenRead(dllPath);
            hash = Convert.ToHexStringLower(SHA256.HashData(stream));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return new NvidiaVersions(driver, gpu, app, hash);
    }

    /// <summary>Version(s) and name(s) of the installed NVIDIA display adapters, each joined with ", " if there are
    /// several. Cheap enough to poll, for example to notice a driver update.</summary>
    public static (string? Driver, string? Gpu) ReadDriver()
    {
        var drivers = new SortedSet<string>(StringComparer.Ordinal);
        var gpus = new SortedSet<string>(StringComparer.Ordinal);
        try
        {
            using RegistryKey? cls = Registry.LocalMachine.OpenSubKey(DisplayClassKey);
            foreach (string name in cls?.GetSubKeyNames() ?? [])
            {
                try
                {
                    using RegistryKey? adapter = cls!.OpenSubKey(name);
                    if (adapter?.GetValue("ProviderName") is not string provider ||
                        !provider.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (adapter.GetValue("DriverVersion") is string version)
                        drivers.Add(version);
                    if (adapter.GetValue("DriverDesc") is string desc)
                        gpus.Add(desc);
                }
                catch (System.Security.SecurityException) { }   // e.g. the "Properties" subkey
            }
        }
        catch (System.Security.SecurityException) { }
        return (drivers.Count > 0 ? string.Join(", ", drivers) : null, gpus.Count > 0 ? string.Join(", ", gpus) : null);
    }
}
