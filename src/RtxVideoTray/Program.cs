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

    private static void ReportCrash(string where, Exception? ex, bool fatal)
    {
        Log.Error($"Unhandled exception on the {where}{(fatal ? " (the app will close)" : "")}", ex);
        // One dialog at a time: a fault that repeats on every poll must not stack up message boxes.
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
