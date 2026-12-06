using Microsoft.Win32;

namespace RtxVideoTray;

internal enum CompatLevel
{
    /// <summary>NvCpl.dll is a tested build, the self-test passed and nothing changed since the last run.</summary>
    Tested,
    /// <summary>NvCpl.dll is a tested build and the self-test passed, but the driver or app changed or is untested.</summary>
    Changed,
    /// <summary>NvCpl.dll is not a build RtxVideoTray was tested against. The setting IDs may mean something else.</summary>
    Untested,
    /// <summary>The read-only self-test found values that don't match the known layouts.</summary>
    Failed,
}

internal sealed record CompatReport(NvidiaVersions Current, NvidiaVersions? Previous, CompatLevel Level,
    IReadOnlyList<string> Problems, IReadOnlyList<string> Notes);

/// <summary>
/// Startup defence: before RtxVideoTray changes any setting, check that the NVIDIA software is a version
/// the setting IDs were worked out on, and that the settings read back in the shapes NVCPL-API.md describes.
/// Reads only. Writes stay blocked while the result is <see cref="CompatLevel.Untested"/> (until the user
/// accepts) or <see cref="CompatLevel.Failed"/>.
/// </summary>
internal static class CompatibilityCheck
{
    private const string StateKeyPath = @"Software\RtxVideoTray";

    /// <summary>Runs every check. Throws if NvCpl.dll can't be loaded or initialized, like any other call.</summary>
    public static CompatReport Run(NvCplApi api, string dllPath)
    {
        NvidiaVersions current = NvidiaVersions.Collect(dllPath);
        NvidiaVersions? previous = LoadPrevious();
        IReadOnlyList<string> problems = api.SelfTest();
        if (DebugSwitches.FakeSelfTestFail)
            problems = [.. problems, "Faked by the debug switch --fake-selftest-fail."];

        var notes = new List<string>();
        if (previous != null && previous.Driver != current.Driver)
            notes.Add($"The NVIDIA driver changed from {previous.Driver ?? "unknown"} to {current.Driver ?? "unknown"}.");
        if (previous != null && previous.App != current.App)
            notes.Add($"The NVIDIA app changed from {previous.App ?? "unknown"} to {current.App ?? "unknown"}.");
        else if (previous != null && previous.NvCplHash != current.NvCplHash)
            notes.Add("NvCpl.dll changed since the last run.");

        bool dllTested = TestedBuilds.IsTestedNvCpl(current.NvCplHash) && !DebugSwitches.FakeUntested;
        bool driverTested = TestedBuilds.IsTestedDriver(current.Driver);
        if (!dllTested)
            notes.Add($"NVIDIA app {current.App ?? "(unknown version)"} has not been tested with RtxVideoTray " +
                $"(tested: {TestedBuilds.AppVersions}).");
        if (!driverTested && (previous == null || previous.Driver != current.Driver))
            notes.Add($"Driver {current.Driver ?? "(unknown version)"} has not been tested with RtxVideoTray.");

        CompatLevel level =
            problems.Count > 0 ? CompatLevel.Failed :
            !dllTested ? CompatLevel.Untested :
            notes.Count > 0 ? CompatLevel.Changed :
            CompatLevel.Tested;

        SavePrevious(current);
        return new CompatReport(current, previous, level, problems, notes);
    }

    /// <summary>Whether the user has already agreed to allow changes on this exact NvCpl.dll and driver.</summary>
    public static bool IsAccepted(NvidiaVersions versions)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StateKeyPath);
        return key?.GetValue("AcceptedFingerprint") as string == versions.Fingerprint;
    }

    /// <summary>Records that the user allowed changes on these versions, or withdraws it (null).</summary>
    public static void SetAccepted(NvidiaVersions? versions)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(StateKeyPath);
        key.SetValue("AcceptedFingerprint", versions?.Fingerprint ?? "");
    }

    private static NvidiaVersions? LoadPrevious()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StateKeyPath);
        if (key?.GetValue("LastNvCplHash") is not string)
            return null;
        string? Get(string name) => key.GetValue(name) is string { Length: > 0 } s ? s : null;
        return new NvidiaVersions(Get("LastDriver"), Get("LastGpu"), Get("LastApp"), Get("LastNvCplHash"));
    }

    private static void SavePrevious(NvidiaVersions v)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(StateKeyPath);
        key.SetValue("LastDriver", v.Driver ?? "");
        key.SetValue("LastGpu", v.Gpu ?? "");
        key.SetValue("LastApp", v.App ?? "");
        key.SetValue("LastNvCplHash", v.NvCplHash ?? "");
    }

    /// <summary>Text for the warning dialog.</summary>
    public static string Describe(CompatReport r)
    {
        var lines = new List<string>();
        lines.AddRange(r.Notes);
        if (r.Problems.Count > 0)
        {
            lines.Add("");
            lines.Add("The read-only self-test found settings that don't look the way RtxVideoTray expects:");
            lines.AddRange(r.Problems.Select(p => "  • " + p));
        }
        lines.Add("");
        lines.Add($"Driver: {r.Current.Driver ?? "unknown"} ({r.Current.Gpu ?? "unknown GPU"})");
        lines.Add($"NVIDIA app: {r.Current.App ?? "unknown"}");
        lines.Add($"NvCpl.dll SHA-256: {r.Current.NvCplHash ?? "unknown"}");
        return string.Join("\n", lines);
    }
}
