using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace OptimizerGL.Compat;

public static class GameFingerprint
{
    public const string Scheme = "optimizergl-assets-v1";

    private static readonly ConcurrentDictionary<string, CachedFileHash> FileHashes = new(StringComparer.Ordinal);

    public static string Compute(string version, string assemblyPath, string coreZipPath, IEnumerable<KeyValuePair<string, string>> dlcZipPaths, string resourcesAssetsPath, string resourcesResSPath = null)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendText(hash, Scheme + "\n");
        AppendText(hash, "version=" + (version ?? "").Trim().Trim('\uFEFF') + "\n");
        AppendFileHash(hash, "assembly", assemblyPath);
        AppendFileHash(hash, "coreZip", coreZipPath);
        if (dlcZipPaths is not null)
        {
            foreach (KeyValuePair<string, string> pair in dlcZipPaths)
            {
                AppendFileHash(hash, "dlc:" + pair.Key, pair.Value);
            }
        }
        if (!string.IsNullOrEmpty(resourcesAssetsPath))
        {
            if (!File.Exists(resourcesAssetsPath))
            {
                throw new FileNotFoundException("falta resources.assets para calcular la huella", resourcesAssetsPath);
            }

            AppendFileHash(hash, "resources", resourcesAssetsPath);
        }

        if (!string.IsNullOrEmpty(resourcesResSPath))
        {
            if (!File.Exists(resourcesResSPath))
            {
                throw new FileNotFoundException("falta resources.assets.resS para calcular la huella", resourcesResSPath);
            }

            AppendFileHash(hash, "resourcesResS", resourcesResSPath);
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    public static string Compute(GameLayout layout)
    {
        if (layout is null)
        {
            throw new ArgumentNullException(nameof(layout));
        }
        IEnumerable<KeyValuePair<string, string>> dlcZips = layout.DlcArchives.Select(archive => new KeyValuePair<string, string>(archive.Name, archive.ZipPath));
        return Compute(layout.Version, layout.AssemblyPath, layout.CoreZipPath, dlcZips, layout.ResourcesAssetsPath, layout.ResourcesResSPath);
    }

    public static void ClearFileHashCache()
    {
        FileHashes.Clear();
    }

    private static void AppendText(IncrementalHash hash, string text)
    {
        hash.AppendData(Encoding.UTF8.GetBytes(text));
    }

    private static void AppendFileHash(IncrementalHash hash, string label, string path)
    {
        AppendText(hash, label + "=" + GetFileHash(path) + "\n");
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
        byte[] digest = SHA256.HashData(stream);
        string hex = Convert.ToHexString(digest).ToLowerInvariant();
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
