using System.Text.Json;
using System.Text.Json.Serialization;

namespace OptimizerGL.AssetExtractor;

public sealed class AssetStats
{
    public long Count { get; set; }
    public long Bytes { get; set; }
}

public sealed class ExtractionManifest
{
    public int Schema { get; set; } = 1;
    public string EngineVersion { get; set; }
    public string ExtractorVersion { get; set; }
    public string GameVersion { get; set; }
    public string GameFingerprint { get; set; }
    public string SourceGameDir { get; set; }
    public string ExtractedAt { get; set; }
    public List<string> Dlc { get; set; } = new();
    public List<string> MissingDlc { get; set; } = new();
    public Dictionary<string, AssetStats> Assets { get; set; } = new(StringComparer.Ordinal);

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
            return JsonSerializer.Deserialize<ExtractionManifest>(json, SerializerOptions);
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

    public bool MatchesCounts(Dictionary<string, AssetStats> actual)
    {
        if (Assets is null || actual is null)
        {
            return false;
        }
        foreach (var pair in actual)
        {
            if (!Assets.TryGetValue(pair.Key, out AssetStats recorded))
            {
                return false;
            }
            if (recorded.Count != pair.Value.Count || recorded.Bytes != pair.Value.Bytes)
            {
                return false;
            }
        }
        return true;
    }
}
