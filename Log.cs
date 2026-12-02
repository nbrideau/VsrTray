using System.Text;

namespace RtxVideoTray;

/// <summary>
/// Plain-text log in %LOCALAPPDATA%\RtxVideoTray. Every line is flushed to disk before the call returns, so
/// the last line still shows what RtxVideoTray was doing if a native call inside NvCpl.dll kills the process.
/// When the log passes <see cref="MaxBytes"/> it is renamed to RtxVideoTray.old.log and a new one is started.
/// Logging never throws: a log that can't be written must not stop the app.
/// </summary>
internal static class Log
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();

    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RtxVideoTray");

    public static string FilePath { get; } = Path.Combine(Folder, "RtxVideoTray.log");

    private static string OldFilePath => Path.Combine(Folder, "RtxVideoTray.old.log");

    public static void Info(string message) => Write("INFO ", message);

    public static void Warn(string message) => Write("WARN ", message);

    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex == null ? message : $"{message}{Environment.NewLine}{ex}");

    private static void Write(string level, string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} [{Environment.CurrentManagedThreadId}] {message}";
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var file = new FileInfo(FilePath);
                if (file.Exists && file.Length > MaxBytes)
                    File.Move(FilePath, OldFilePath, overwrite: true);
                using var stream = new FileStream(FilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite,
                    4096, FileOptions.WriteThrough);
                byte[] bytes = Encoding.UTF8.GetBytes(line + Environment.NewLine);
                stream.Write(bytes);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>The last <paramref name="count"/> lines of the current log, for the diagnostics text.</summary>
    public static IReadOnlyList<string> Tail(int count)
    {
        lock (Gate)
        {
            try
            {
                if (!File.Exists(FilePath))
                    return [];
                using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var lines = new Queue<string>(count);
                while (reader.ReadLine() is { } line)
                {
                    if (lines.Count == count)
                        lines.Dequeue();
                    lines.Enqueue(line);
                }
                return [.. lines];
            }
            catch (IOException) { return []; }
            catch (UnauthorizedAccessException) { return []; }
        }
    }
}
