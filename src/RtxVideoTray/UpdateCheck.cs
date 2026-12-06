using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Microsoft.Win32;

namespace RtxVideoTray;

/// <summary>A published release newer than the running exe.</summary>
internal sealed record UpdateInfo(Version Version, string Tag, string Url);

/// <summary>
/// Asks GitHub for the latest published release and compares it with the running version. Notifies only:
/// nothing is downloaded or installed. GitHub sees the IP address and a User-Agent of "RtxVideoTray/&lt;version&gt;";
/// nothing else is sent. Drafts and prereleases are skipped (the <c>/releases/latest</c> endpoint ignores them).
/// </summary>
internal static class UpdateCheck
{
    private const string LatestUrl = "https://api.github.com/repos/nbrideau/RtxVideoTray/releases/latest";
    private const string StateKeyPath = @"Software\RtxVideoTray";
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    /// <summary>The running version, as major.minor.build (the assembly version without the revision).</summary>
    public static Version Current { get; } = Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0));

    // Static initializers run in declaration order, and CreateClient reads Current: keep this below Current.
    private static readonly HttpClient Http = CreateClient();

    /// <summary>Whether the automatic (daily) check is on. Default on; the tray menu turns it off.</summary>
    public static bool AutoCheckEnabled
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StateKeyPath);
            return key?.GetValue("AutoUpdateCheck") is not int v || v != 0;
        }
        set
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(StateKeyPath);
            key.SetValue("AutoUpdateCheck", value ? 1 : 0, RegistryValueKind.DWord);
        }
    }

    /// <summary>When the last check that reached GitHub finished, or null if never.</summary>
    public static DateTime? LastChecked
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StateKeyPath);
            return key?.GetValue("LastUpdateCheck") is string s && DateTime.TryParse(s, null,
                System.Globalization.DateTimeStyles.RoundtripKind, out DateTime t) ? t : null;
        }
    }

    public static bool IsDue => LastChecked is not { } last || DateTime.UtcNow - last >= Interval;

    /// <summary>The newer release found by the last successful check, if any. Survives restarts.</summary>
    public static UpdateInfo? LoadKnown()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StateKeyPath);
        if (key?.GetValue("LatestReleaseTag") is not string tag || key.GetValue("LatestReleaseUrl") is not string url)
            return null;
        return ParseVersion(tag) is { } v && v > Current && IsReleaseUrl(url) ? new UpdateInfo(v, tag, url) : null;
    }

    /// <summary>Whether the user has already been shown a notification for this release.</summary>
    public static bool WasNotified(UpdateInfo update)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(StateKeyPath);
        return key?.GetValue("NotifiedReleaseTag") as string == update.Tag;
    }

    public static void SetNotified(UpdateInfo update)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(StateKeyPath);
        key.SetValue("NotifiedReleaseTag", update.Tag);
    }

    /// <summary>
    /// Asks GitHub for the latest release. Returns the newer release, or null when the running version is the latest.
    /// Throws <see cref="HttpRequestException"/> or <see cref="TaskCanceledException"/> (timeout) when GitHub can't
    /// be reached, and <see cref="InvalidDataException"/> when the answer can't be understood.
    /// </summary>
    public static async Task<UpdateInfo?> CheckAsync()
    {
        using HttpResponseMessage response = await Http.GetAsync(LatestUrl);
        UpdateInfo? update = null;
        string? tag = null, url = null;
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            // No published release yet: nothing to compare with.
        }
        else
        {
            response.EnsureSuccessStatusCode();
            await using Stream body = await response.Content.ReadAsStreamAsync();
            using JsonDocument json = await JsonDocument.ParseAsync(body);
            JsonElement root = json.RootElement;
            tag = root.TryGetProperty("tag_name", out JsonElement t) ? t.GetString() : null;
            url = root.TryGetProperty("html_url", out JsonElement u) ? u.GetString() : null;
            if (tag == null || ParseVersion(tag) is not { } version || url == null || !IsReleaseUrl(url))
                throw new InvalidDataException($"GitHub returned a release that can't be read (tag \"{tag}\").");
            if (version > Current)
                update = new UpdateInfo(version, tag, url);
        }

        using RegistryKey key = Registry.CurrentUser.CreateSubKey(StateKeyPath);
        key.SetValue("LastUpdateCheck", DateTime.UtcNow.ToString("O"));
        key.SetValue("LatestReleaseTag", tag ?? "");
        key.SetValue("LatestReleaseUrl", url ?? "");
        return update;
    }

    /// <summary>"v1.2.3" or "1.2.3", with an optional "-suffix", to 1.2.3. Null if it isn't a version.</summary>
    internal static Version? ParseVersion(string tag)
    {
        string s = tag.Trim().TrimStart('v', 'V');
        int dash = s.IndexOfAny(['-', '+']);
        if (dash >= 0)
            s = s[..dash];
        return Version.TryParse(s, out Version? v) ? Normalize(v) : null;
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    // The URL is opened with the shell, so accept only this repository's pages on github.com.
    private static bool IsReleaseUrl(string url) =>
        url.StartsWith("https://github.com/nbrideau/RtxVideoTray/", StringComparison.OrdinalIgnoreCase);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RtxVideoTray", Current.ToString()));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return client;
    }
}
