using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace RtxVideoTray;

/// <summary>Text for "Copy diagnostics": everything a bug report needs, with no personal data beyond hardware.</summary>
internal static class Diagnostics
{
    public static string Build(NvCplApi? api, string dllPath, CompatReport? compat, bool writesAllowed)
    {
        var sb = new StringBuilder();
        sb.AppendLine("RtxVideoTray diagnostics");
        sb.AppendLine($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss zzz}");
        sb.AppendLine($"RtxVideoTray: {AppVersion}");
        sb.AppendLine($"Windows: {Environment.OSVersion.Version} ({RuntimeInformation.OSArchitecture}), .NET {Environment.Version}");

        NvidiaVersions v = NvidiaVersions.Collect(dllPath);
        sb.AppendLine($"GPU: {v.Gpu ?? "unknown"}");
        sb.AppendLine($"Driver: {v.Driver ?? "unknown"}");
        sb.AppendLine($"NVIDIA app: {v.App ?? "unknown"}");
        sb.AppendLine($"NvCpl.dll: {(File.Exists(dllPath) ? "found" : "NOT FOUND")} ({(string.Equals(dllPath, NvCplApi.DefaultPath, StringComparison.OrdinalIgnoreCase) ? "default path" : "path from the registry")})");
        sb.AppendLine($"NvCpl.dll SHA-256: {v.NvCplHash ?? "unknown"}");
        sb.AppendLine($"Compatibility: {compat?.Level.ToString() ?? "not checked yet"}; changes {(writesAllowed ? "allowed" : "blocked")}");
        foreach (string problem in compat?.Problems ?? [])
            sb.AppendLine($"  self-test: {problem}");
        sb.AppendLine($"Original settings saved: {(SettingsBackup.Exists ? "yes" : "no")}");
        UpdateInfo? update = UpdateCheck.LoadKnown();
        sb.AppendLine($"Update check: {(UpdateCheck.LastChecked is { } checkedAt ? $"last {checkedAt.ToLocalTime():yyyy-MM-dd HH:mm}" : "never")}, " +
            $"{(update != null ? $"newer release {update.Tag} available" : "no newer release known")}, " +
            $"automatic {(UpdateCheck.AutoCheckEnabled ? "on" : "off")}");

        sb.AppendLine();
        sb.AppendLine("Settings (raw dwords):");
        try
        {
            if (api == null)
                sb.AppendLine("  NvCpl.dll not loaded");
            else
                foreach (RawSetting s in api.ReadAllRaw())
                    sb.AppendLine($"  0x{s.Id:x3} size={s.Size} rc={s.ReturnCode} [{string.Join(", ", s.Dwords)}]");
        }
        catch (Exception ex)
        {
            sb.AppendLine($"  could not read: {ex.Message}");
        }

        sb.AppendLine();
        // The folder name, not the full path, which would contain the Windows user name.
        sb.AppendLine(@"Last log lines (%LOCALAPPDATA%\RtxVideoTray\RtxVideoTray.log):");
        foreach (string line in Log.Tail(40))
            sb.AppendLine("  " + line);
        return sb.ToString();
    }

    public static string AppVersion =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";
}
