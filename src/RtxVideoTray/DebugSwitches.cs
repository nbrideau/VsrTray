namespace RtxVideoTray;

/// <summary>
/// Command-line switches that fake failures, for the failure-path tests in docs/TEST-PLAN.md part 8.
/// Debug builds only: in a Release build every switch is off and the command line is ignored.
/// <list type="bullet">
/// <item><c>--fake-untested</c>: treat NvCpl.dll as untested (8.2). The real hash is still what gets saved
/// and accepted, so no fake value reaches the registry.</item>
/// <item><c>--fake-selftest-fail</c>: add a self-test problem, so the compatibility check fails (8.3).</item>
/// <item><c>--nvcpl-dir &lt;folder&gt;</c>: load NvCpl.dll from this folder instead; an empty folder gives a read error (8.4).</item>
/// <item><c>--throw-in-poll</c>: throw on the UI thread after every poll, for the unexpected-error dialog (8.5).</item>
/// </list>
/// </summary>
internal static class DebugSwitches
{
#if DEBUG
    private static readonly string[] Args = Environment.GetCommandLineArgs().Skip(1).ToArray();

    public static bool FakeUntested { get; } = Has("--fake-untested");
    public static bool FakeSelfTestFail { get; } = Has("--fake-selftest-fail");
    public static string? NvCplDir { get; } = ValueOf("--nvcpl-dir");
    public static bool ThrowInPoll { get; } = Has("--throw-in-poll");

    private static bool Has(string name) => Args.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static string? ValueOf(string name)
    {
        int i = Array.FindIndex(Args, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null;
    }
#else
    public static bool FakeUntested => false;
    public static bool FakeSelfTestFail => false;
    public static string? NvCplDir => null;
    public static bool ThrowInPoll => false;
#endif

    /// <summary>The switches in effect, for the startup log line; null when none is.</summary>
    public static string? Describe()
    {
        var on = new List<string>();
        if (FakeUntested) on.Add("--fake-untested");
        if (FakeSelfTestFail) on.Add("--fake-selftest-fail");
        if (NvCplDir != null) on.Add($"--nvcpl-dir \"{NvCplDir}\"");
        if (ThrowInPoll) on.Add("--throw-in-poll");
        return on.Count > 0 ? string.Join(" ", on) : null;
    }
}
