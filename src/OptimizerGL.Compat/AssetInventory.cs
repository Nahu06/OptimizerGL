using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OptimizerGL.Compat;

public sealed class AssetInventoryStats
{
    public long Count { get; set; }
    public long Bytes { get; set; }
    public Dictionary<string, string> Files { get; set; } = new(StringComparer.Ordinal);
}

public sealed class AssetCollision
{
    public string Path { get; set; } = "";
    public string KeptArchive { get; set; } = "";
    public string DisplacedArchive { get; set; } = "";
    public string DisplacedPath { get; set; } = "";
    public string KeptHash { get; set; } = "";
    public string DisplacedHash { get; set; } = "";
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
    public List<AssetCollision> Collisions { get; set; } = new();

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
    private static readonly ConcurrentDictionary<string, CachedFileHash> FileHashes = new(StringComparer.Ordinal);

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

            Dictionary<string, string> expectedFiles = expectedStats?.Files;
            Dictionary<string, string> actualFiles = actualStats?.Files;
            if (expectedFiles is null || expectedFiles.Count == 0)
            {
                if (expectedCount > 0)
                {
                    return $"{category}: manifiesto sin hashes por archivo";
                }

                continue;
            }

            if (actualFiles is null)
            {
                return $"{category}: no se pudieron leer los hashes reales";
            }

            foreach (var pair in expectedFiles)
            {
                if (!actualFiles.TryGetValue(pair.Key, out string actualHash))
                {
                    return $"{category}: falta archivo {pair.Key}";
                }

                if (!string.Equals(pair.Value, actualHash, StringComparison.OrdinalIgnoreCase))
                {
                    return $"{category}: hash distinto en {pair.Key}";
                }
            }

            foreach (string actualFile in actualFiles.Keys)
            {
                if (!expectedFiles.ContainsKey(actualFile))
                {
                    return $"{category}: archivo extra {actualFile}";
                }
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
            var files = new List<string>(Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories));
            files.Sort(StringComparer.Ordinal);
            var hashes = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
            Parallel.ForEach(files, file =>
            {
                try
                {
                    string relative = Path.GetRelativePath(path, file).Replace('\\', '/');
                    hashes[relative] = GetFileHash(file);
                }
                catch
                {
                }
            });
            foreach (string file in files)
            {
                string relative = Path.GetRelativePath(path, file).Replace('\\', '/');
                stats.Count++;
                try
                {
                    stats.Bytes += new FileInfo(file).Length;
                }
                catch
                {
                }

                if (hashes.TryGetValue(relative, out string hash))
                {
                    stats.Files[relative] = hash;
                }
            }
        }
        catch
        {
        }
        return stats;
    }

    private static string GetFileHash(string path)
    {
        string full = Path.GetFullPath(path);
        FileInfo info = new(full);
        long length = info.Length;
        long ticks = info.LastWriteTimeUtc.Ticks;
        if (FileHashes.TryGetValue(full, out CachedFileHash cached) && cached.Length == length && cached.LastWriteTicks == ticks)
        {
            return cached.Sha256;
        }

        using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024);
        string hex = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        FileHashes[full] = new CachedFileHash { Length = length, LastWriteTicks = ticks, Sha256 = hex };
        return hex;
    }

    private sealed class CachedFileHash
    {
        public long Length { get; set; }
        public long LastWriteTicks { get; set; }
        public string Sha256 { get; set; } = "";
    }
}
