namespace RtxVideoTray;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\RtxVideoTray.SingleInstance", out bool isFirstInstance);
        if (!isFirstInstance)
            return;

        // Exceptions on the UI thread (including async event handlers) come here instead of ending the app.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportCrash("UI thread", e.Exception, fatal: false);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ReportCrash("background thread", e.ExceptionObject as Exception, fatal: e.IsTerminating);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("Unobserved task exception", e.Exception);
            e.SetObserved();
        };

        Log.Info($"RtxVideoTray {Diagnostics.AppVersion} starting (Windows {Environment.OSVersion.Version}, .NET {Environment.Version})");
        if (DebugSwitches.Describe() is { } switches)
            Log.Warn($"Debug switches on: {switches}");
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
        Log.Info("RtxVideoTray exited");
    }

    private static int _reporting;
    // Errors already reported this run (type and message), with how often each has happened.
    private static readonly Dictionary<string, int> _seen = [];

    private static void ReportCrash(string where, Exception? ex, bool fatal)
    {
        // A fault that repeats on every poll is logged in full and shown once; repeats get one log line each
        // and no dialog. Fatal errors are always shown: the app is closing.
        string key = $"{ex?.GetType().FullName}: {ex?.Message}";
        int count;
        lock (_seen)
            _seen[key] = count = _seen.GetValueOrDefault(key) + 1;
        if (count > 1 && !fatal)
        {
            Log.Error($"Unhandled exception on the {where} (repeat #{count}, dialog not shown again): {key}");
            return;
        }
        Log.Error($"Unhandled exception on the {where}{(fatal ? " (the app will close)" : "")}", ex);
        // One dialog at a time, even for different errors.
        if (Interlocked.Exchange(ref _reporting, 1) == 1)
            return;
        try
        {
            MessageBox.Show(
                $"RtxVideoTray hit an unexpected error{(fatal ? " and has to close" : "")}:\n\n{ex?.Message}\n\n" +
                $"Details are in the log:\n%LOCALAPPDATA%\\RtxVideoTray\\RtxVideoTray.log\n\n" +
                "If you report this, use \"Copy diagnostics\" in the tray menu and paste the result into the issue.",
                "RtxVideoTray: unexpected error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (Exception) { }   // no UI available while the process is going down
        finally
        {
            Interlocked.Exchange(ref _reporting, 0);
        }
    }
}
