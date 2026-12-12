namespace RtxVideo;

/// <summary>
/// The NVIDIA builds the setting IDs and layouts in <see cref="NvCplApi"/> were checked on with real hardware.
/// On any other NvCpl.dll the IDs may mean something else: callers should not write without the user's consent.
/// </summary>
public static class TestedBuilds
{
    // When a new NVIDIA app build is re-derived and checked on hardware (docs/REVERSE-ENGINEERING.md),
    // add its NvCpl.dll hash here. Never add one that has only been read.
    private static readonly Dictionary<string, string> Hashes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["a7703de492d47d4e75d6f77e7350a860b927f35be719b5e78a94e4d50d236da1"] = "11.0.9.585",
        ["dbc1c18ac844913d3be185356c235c912c14d050ef2e15eb5744d61d0563c74d"] = "11.0.9.603",
    };

    // Drivers on which probe.py read every setting correctly.
    private static readonly HashSet<string> Drivers = ["32.0.16.2140", "32.0.16.2147"];

    /// <summary>SHA-256 of each tested NvCpl.dll, mapped to its NVIDIA app version.</summary>
    public static IReadOnlyDictionary<string, string> NvCplHashes => Hashes;

    /// <summary>Tested display driver versions, as in <see cref="NvidiaVersions.Driver"/>.</summary>
    public static IReadOnlySet<string> DriverVersions => Drivers;

    /// <summary>The tested NVIDIA app versions, for messages.</summary>
    public static string AppVersions => string.Join(", ", Hashes.Values.Distinct());

    /// <summary>Whether <paramref name="sha256"/> is a tested NvCpl.dll.</summary>
    public static bool IsTestedNvCpl(string? sha256) => sha256 != null && Hashes.ContainsKey(sha256);

    /// <summary>Whether every version in <paramref name="driver"/> (", "-joined, as in
    /// <see cref="NvidiaVersions.Driver"/>) is tested.</summary>
    public static bool IsTestedDriver(string? driver) => driver != null && driver.Split(", ").All(Drivers.Contains);
}
