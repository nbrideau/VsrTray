using System.Text.Json;
using Microsoft.Win32;

namespace RtxVideoTray;

/// <summary>
/// The settings as they were before RtxVideoTray first changed anything, kept in HKCU\Software\RtxVideoTray
/// so "Restore settings" can put them back. Saved once, just before the first write, and never overwritten,
/// so it always holds the user's own settings rather than ones RtxVideoTray set.
/// </summary>
internal static class SettingsBackup
{
    private const string KeyPath = @"Software\RtxVideoTray";
    private const string ValueName = "OriginalSettings";
    private const string SavedAtName = "OriginalSettingsSavedAt";

    public static bool Exists => Load() != null;

    public static (SettingsSnapshot Snapshot, string SavedAt)? Load()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath);
            if (key?.GetValue(ValueName) is not string { Length: > 0 } json)
                return null;
            SettingsSnapshot? snapshot = JsonSerializer.Deserialize<SettingsSnapshot>(json);
            return snapshot == null ? null : (snapshot, key.GetValue(SavedAtName) as string ?? "unknown");
        }
        catch (JsonException ex)
        {
            Log.Warn($"Ignoring an unreadable settings backup: {ex.Message}");
            return null;
        }
    }

    /// <summary>Saves the snapshot unless one is already saved.</summary>
    public static void SaveIfMissing(SettingsSnapshot snapshot)
    {
        if (Exists)
            return;
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath);
        key.SetValue(ValueName, JsonSerializer.Serialize(snapshot));
        key.SetValue(SavedAtName, DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        Log.Info($"Saved the original settings: {snapshot}");
    }

    public static string Describe(SettingsSnapshot s)
    {
        string vsr = !s.VsrSupported ? "not supported"
            : s.VsrValue == 0 ? "Off"
            : s.VsrValue == NvCplApi.VsrAuto ? "On (Auto)"
            : $"On (quality {s.VsrValue})";
        string hdr = !s.HdrSupported ? "not supported"
            : $"{(s.HdrEnabled ? "On" : "Off")}, peak brightness {s.HdrLevels.PeakBrightness}, middle grey " +
              $"{s.HdrLevels.MiddleGray}, contrast {s.HdrLevels.Contrast}, saturation {s.HdrLevels.Saturation}";
        return $"Super Resolution: {vsr}; status indicator {(s.VsrIndicator ? "on" : "off")}\n" +
               $"RTX HDR: {hdr}; status indicator {(s.HdrIndicator ? "on" : "off")}";
    }
}
