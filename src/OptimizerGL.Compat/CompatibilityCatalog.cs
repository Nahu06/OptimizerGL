namespace OptimizerGL.Compat;

public sealed class SupportedGameFingerprint
{
    public string GameVersion { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string[] Dlcs { get; set; } = Array.Empty<string>();
    public string[] MissingDlcs { get; set; } = Array.Empty<string>();
    public string Label { get; set; } = "";
}

public static class CompatibilityCatalog
{
    public const string SupportedGameVersion = "1.7.5041 rev1065";
    public static readonly string[] SupportedGameVersions = { SupportedGameVersion };
    public static string SupportedVersionsLabel => string.Join(", ", SupportedGameVersions);

    public const int ManifestSchema = 2;
    public const string ExtractorVersion = "3";
    public const string EngineVersion = "0.5.0";
    public const string FullDlcFingerprint = "sha256:57af756efd13916a0c9fb9a90e7af39e3613f43717ea5af73ba20e65880588ba";
    public const string FullDlcLabel = "RimWorld 1.7.5041 rev1065 con los 5 DLC oficiales";

    public static readonly string[] KnownDlc = { "Royalty", "Ideology", "Biotech", "Anomaly", "Odyssey" };

    public static readonly SupportedGameFingerprint[] KnownFingerprints =
    {
        new()
        {
            GameVersion = SupportedGameVersion,
            Fingerprint = FullDlcFingerprint,
            Dlcs = new[] { "Royalty", "Ideology", "Biotech", "Anomaly", "Odyssey" },
            MissingDlcs = Array.Empty<string>(),
            Label = FullDlcLabel
        }
    };

    public static bool IsSupportedVersion(string version)
    {
        string normalized = (version ?? "").Trim().Trim('\uFEFF');
        return SupportedGameVersions.Any(candidate => string.Equals(candidate, normalized, StringComparison.Ordinal));
    }

    public static string NormalizeFingerprint(string fingerprint)
    {
        string value = (fingerprint ?? "").Trim();
        if (value.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            return "sha256:" + value[7..].Trim().ToLowerInvariant();
        }
        if (value.Length == 64 && value.All(IsHex))
        {
            return "sha256:" + value.ToLowerInvariant();
        }
        return value;
    }

    public static bool IsValidFingerprint(string fingerprint)
    {
        string normalized = NormalizeFingerprint(fingerprint);
        if (!normalized.StartsWith("sha256:", StringComparison.Ordinal) || normalized.Length != 71)
        {
            return false;
        }
        return normalized[7..].All(IsHex);
    }

    public static SupportedGameFingerprint FindFingerprint(string version, string fingerprint)
    {
        string normalizedVersion = (version ?? "").Trim().Trim('\uFEFF');
        string normalizedFingerprint = NormalizeFingerprint(fingerprint);
        foreach (SupportedGameFingerprint entry in KnownFingerprints)
        {
            if (string.Equals(entry.GameVersion, normalizedVersion, StringComparison.Ordinal)
                && string.Equals(NormalizeFingerprint(entry.Fingerprint), normalizedFingerprint, StringComparison.Ordinal))
            {
                return entry;
            }
        }
        return null;
    }

    private static bool IsHex(char value)
    {
        return (value >= '0' && value <= '9') || (value >= 'a' && value <= 'f');
    }
}
