using System.Text.Json;
using System.Text.Json.Serialization;
using OptimizerGL.Compat;

namespace OptimizerGL.AssetExtractor;

public sealed class ExtractionManifest
{
    public int Schema { get; set; } = CompatibilityCatalog.ManifestSchema;
    public string EngineVersion { get; set; }
    public string ExtractorVersion { get; set; }
    public string GameVersion { get; set; }
    public string GameFingerprint { get; set; }
    public string SourceGameDir { get; set; }
    public string ExtractedAt { get; set; }
    public List<string> Dlc { get; set; } = new();
    public List<string> MissingDlc { get; set; } = new();
    public Dictionary<string, AssetInventoryStats> Assets { get; set; } = new(StringComparer.Ordinal);
    public List<AssetCollision> Collisions { get; set; } = new();

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static ExtractionManifest Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            string json = File.ReadAllText(path);
            ExtractionManifest manifest = JsonSerializer.Deserialize<ExtractionManifest>(json, SerializerOptions);
            if (manifest is null)
            {
                return null;
            }
            manifest.Dlc ??= new List<string>();
            manifest.MissingDlc ??= new List<string>();
            manifest.Assets ??= new Dictionary<string, AssetInventoryStats>(StringComparer.Ordinal);
            manifest.Collisions ??= new List<AssetCollision>();
            foreach (AssetInventoryStats stats in manifest.Assets.Values)
            {
                if (stats is not null)
                {
                    stats.Files ??= new Dictionary<string, string>(StringComparer.Ordinal);
                }
            }
            return manifest;
        }
        catch
        {
            return null;
        }
    }

    public void Save(string path)
    {
        string json = JsonSerializer.Serialize(this, SerializerOptions);
        string temp = path + ".tmp";
        File.WriteAllText(temp, json + Environment.NewLine);
        File.Move(temp, path, true);
    }

    public bool Matches(Dictionary<string, AssetInventoryStats> actual)
    {
        return string.IsNullOrEmpty(AssetInventory.DescribeMismatch(Assets, actual));
    }
}
