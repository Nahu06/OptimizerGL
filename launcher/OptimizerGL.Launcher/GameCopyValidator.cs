using System.Text.Json;
using OptimizerGL.Compat;

namespace OptimizerGL.Launcher;

public sealed class GameCopyStatus
{
    public string GameDir { get; set; } = "";
    public string Version { get; set; } = "";
    public string Status { get; set; } = VersionStatus.InDevelopment;
    public string StatusLabel { get; set; } = "";
    public string StatusNotes { get; set; } = "";
    public string StatusColor { get; set; } = "#8B949E";
    public bool Exists { get; set; }
    public bool VersionFileExists { get; set; }
    public bool AssemblyExists { get; set; }
    public bool CoreDataExists { get; set; }
    public bool AssetsZipExists { get; set; }
    public bool AssetsReady { get; set; }
    public string AssetsMessage { get; set; } = "";
    public bool IsSupported { get; set; }
    public bool CompatibilityOk { get; set; }
    public string CompatibilityCode { get; set; } = "";
    public bool FingerprintCheckDisabled { get; set; }
    public string DevFile { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string ManifestFingerprint { get; set; } = "";
    public bool FingerprintCataloged { get; set; }
    public string MatchedConfiguration { get; set; } = "";
    public List<string> Dlcs { get; set; } = new();
    public List<string> MissingDlcs { get; set; } = new();
    public List<string> Problems { get; set; } = new();
}

public static class GameCopyValidator
{
    private static readonly string[] KnownDlc = { "Royalty", "Ideology", "Biotech", "Anomaly", "Odyssey" };

    public static GameCopyStatus Inspect(string gameDir, string assetsDir)
    {
        var result = new GameCopyStatus();
        if (string.IsNullOrWhiteSpace(gameDir))
        {
            VersionDisplay empty = VersionCatalog.Classify("");
            ApplyVersion(result, empty);
            return result;
        }
        string full;
        try
        {
            full = Path.GetFullPath(gameDir);
        }
        catch
        {
            full = gameDir;
        }
        result.GameDir = full;
        result.Exists = Directory.Exists(full);
        if (!result.Exists)
        {
            result.Problems.Add($"No existe la carpeta: {full}");
            VersionDisplay missing = VersionCatalog.Classify("");
            ApplyVersion(result, missing);
            return result;
        }
        string versionPath = Path.Combine(full, "Version.txt");
        result.VersionFileExists = File.Exists(versionPath);
        if (result.VersionFileExists)
        {
            try
            {
                result.Version = VersionCatalog.NormalizeVersion(File.ReadAllText(versionPath));
            }
            catch
            {
                result.Version = "";
            }
        }
        else
        {
            result.Problems.Add("Falta Version.txt");
        }
        VersionDisplay display = VersionCatalog.Classify(result.Version);
        ApplyVersion(result, display);
        result.IsSupported = result.Version == VersionCatalog.SupportedVersion;
        result.AssemblyExists = File.Exists(Path.Combine(full, "Assembly-CSharp.dll"))
            || File.Exists(Path.Combine(full, "RimWorldWin_Data", "Managed", "Assembly-CSharp.dll"))
            || File.Exists(Path.Combine(full, "RimWorldLinux_Data", "Managed", "Assembly-CSharp.dll"))
            || File.Exists(Path.Combine(full, "RimWorldMac_Data", "Managed", "Assembly-CSharp.dll"));
        result.CoreDataExists = Directory.Exists(Path.Combine(full, "Data", "Core"));
        result.AssetsZipExists = File.Exists(Path.Combine(full, "Assets.zip"));
        if (!result.AssemblyExists) result.Problems.Add("Falta Assembly-CSharp.dll");
        if (!result.CoreDataExists) result.Problems.Add("Falta Data/Core");
        if (!result.AssetsZipExists) result.Problems.Add("Falta Assets.zip");
        foreach (string dlc in KnownDlc)
        {
            if (File.Exists(Path.Combine(full, "Data", dlc, "Assets.zip")))
            {
                result.Dlcs.Add(dlc);
            }
            else
            {
                result.MissingDlcs.Add(dlc);
            }
        }
        InspectAssets(result, full, assetsDir);
        return result;
    }

    private static void InspectAssets(GameCopyStatus result, string fullGameDir, string assetsDir)
    {
        CompatibilityCheckResult check = CompatibilityValidator.Validate(fullGameDir, assetsDir, new CompatibilityValidationOptions { DevRoot = LauncherPaths.Root });
        result.CompatibilityOk = check.Ok;
        result.CompatibilityCode = check.Code;
        result.Fingerprint = check.Fingerprint;
        result.ManifestFingerprint = check.ManifestFingerprint;
        result.FingerprintCataloged = check.FingerprintCataloged;
        result.FingerprintCheckDisabled = check.FingerprintCheckDisabled;
        result.DevFile = check.DevFile;
        result.MatchedConfiguration = check.MatchedConfiguration;
        result.AssetsReady = check.Ok;
        if (check.Ok)
        {
            if (check.FingerprintCheckDisabled)
            {
                result.AssetsMessage = $"Assets listos ({check.GameVersion}).";
            }
            else
            {
                result.AssetsMessage = $"Assets listos ({check.GameVersion}) · huella verificada ({check.MatchedConfiguration}).";
            }
            return;
        }
        result.AssetsMessage = check.Message;
        if (!string.Equals(check.Code, "compat.manifest_missing", StringComparison.Ordinal) && !result.Problems.Contains(check.Message))
        {
            result.Problems.Add(check.Message);
        }
    }

    private static void ApplyVersion(GameCopyStatus target, VersionDisplay display)
    {
        target.Status = display.Status;
        target.StatusLabel = display.Label;
        target.StatusNotes = display.Notes;
        target.StatusColor = display.ColorHex;
    }
}
