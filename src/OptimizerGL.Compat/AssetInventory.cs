using System.Text.Json;
using System.Text.Json.Serialization;

namespace OptimizerGL.Compat;

public sealed class AssetInventoryStats
{
    public long Count { get; set; }
    public long Bytes { get; set; }
}

public sealed class CompatibilityManifest
{
    public int Schema { get; set; }
    public string EngineVersion { get; set; } = "";
    public string ExtractorVersion { get; set; } = "";
    public string GameVersion { get; set; } = "";
    public string GameFingerprint { get; set; } = "";
    public string SourceGameDir { get; set; } = "";
    public string ExtractedAt { get; set; } = "";
    public List<string> Dlc { get; set; } = new();
    public List<string> MissingDlc { get; set; } = new();
    public Dictionary<string, AssetInventoryStats> Assets { get; set; } = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static CompatibilityManifest Load(string path, out string error)
    {
        error = null;
        if (!File.Exists(path))
        {
            error = "no existe el manifiesto";
            return null;
        }
        try
        {
            string json = File.ReadAllText(path);
            CompatibilityManifest manifest = JsonSerializer.Deserialize<CompatibilityManifest>(json, SerializerOptions);
            if (manifest is null)
            {
                error = "el manifiesto está vacío";
                return null;
            }
            manifest.Dlc ??= new List<string>();
            manifest.MissingDlc ??= new List<string>();
            manifest.Assets ??= new Dictionary<string, AssetInventoryStats>(StringComparer.Ordinal);
            return manifest;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return null;
        }
    }
}

public static class AssetInventory
{
    public static readonly string[] Categories = { "textures", "ddsOriginals", "sounds", "soundsDlc", "texts", "fonts" };

    public static Dictionary<string, AssetInventoryStats> Compute(string assetsDir)
    {
        var result = new Dictionary<string, AssetInventoryStats>(StringComparer.Ordinal)
        {
            ["textures"] = StatDirectory(Path.Combine(assetsDir, "textures")),
            ["ddsOriginals"] = StatDirectory(Path.Combine(assetsDir, "dds-originals")),
            ["sounds"] = StatDirectory(Path.Combine(assetsDir, "sounds")),
            ["soundsDlc"] = StatDirectory(Path.Combine(assetsDir, "sounds-dlc")),
            ["texts"] = StatDirectory(Path.Combine(assetsDir, "texts")),
            ["fonts"] = StatDirectory(Path.Combine(assetsDir, "fonts"))
        };
        return result;
    }

    public static string DescribeMismatch(IReadOnlyDictionary<string, AssetInventoryStats> expected, IReadOnlyDictionary<string, AssetInventoryStats> actual)
    {
        foreach (string category in Categories)
        {
            AssetInventoryStats expectedStats = expected != null && expected.TryGetValue(category, out AssetInventoryStats e) ? e : null;
            AssetInventoryStats actualStats = actual != null && actual.TryGetValue(category, out AssetInventoryStats a) ? a : null;
            long expectedCount = expectedStats?.Count ?? 0;
            long expectedBytes = expectedStats?.Bytes ?? 0;
            long actualCount = actualStats?.Count ?? 0;
            long actualBytes = actualStats?.Bytes ?? 0;
            if (expectedCount != actualCount || expectedBytes != actualBytes)
            {
                return $"{category}: manifiesto={expectedCount} archivos/{expectedBytes} bytes, real={actualCount} archivos/{actualBytes} bytes";
            }
        }
        if (expected != null)
        {
            foreach (string key in expected.Keys)
            {
                if (!Categories.Contains(key, StringComparer.Ordinal) && expected[key].Count > 0)
                {
                    return $"categoría desconocida en manifiesto: {key}";
                }
            }
        }
        return "";
    }

    private static AssetInventoryStats StatDirectory(string path)
    {
        var stats = new AssetInventoryStats();
        if (!Directory.Exists(path))
        {
            return stats;
        }
        try
        {
            foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                stats.Count++;
                try
                {
                    stats.Bytes += new FileInfo(file).Length;
                }
                catch
                {
                }
            }
        }
        catch
        {
        }
        return stats;
    }
}
