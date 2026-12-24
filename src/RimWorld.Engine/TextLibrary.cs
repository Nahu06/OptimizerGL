namespace RimWorld.Engine;

public static class TextLibrary
{
    private static readonly object Gate = new();
    private static Dictionary<string, string> fullIndex;
    private static Dictionary<string, string> baseIndex;
    private static string indexedRoot;

    public static string Root { get; set; }

    public static bool TryLoad(string relativePath, out byte[] bytes)
    {
        bytes = null;
        if (string.IsNullOrEmpty(relativePath))
        {
            return false;
        }

        string normalized = relativePath.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Text/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Text/".Length..];
        }

        if (normalized.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[..^4];
        }
        else if (normalized.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[..^4];
        }

        string fullKey = normalized.ToLowerInvariant();
        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        lock (Gate)
        {
            EnsureIndex();
            string path = null;
            if (fullIndex.TryGetValue(fullKey, out string fullPath))
            {
                path = fullPath;
            }
            else if (baseIndex.TryGetValue(baseKey, out string basePath))
            {
                path = basePath;
            }

            if (path is null || !File.Exists(path))
            {
                return false;
            }

            bytes = File.ReadAllBytes(path);
            return true;
        }
    }


    public static List<string> FindFiles(string folder)
    {
        var results = new List<string>();
        if (string.IsNullOrEmpty(folder))
        {
            return results;
        }

        string normalized = folder.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Text/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Text/".Length..];
        }

        string prefix = normalized.ToLowerInvariant() + "/";
        lock (Gate)
        {
            EnsureIndex();
            foreach (string key in fullIndex.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    results.Add(key);
                }
            }
        }

        results.Sort(StringComparer.Ordinal);
        return results;
    }

    private static void EnsureIndex()
    {
        if (fullIndex is not null && string.Equals(indexedRoot, Root, StringComparison.Ordinal))
        {
            return;
        }

        if (string.IsNullOrEmpty(Root) || !Directory.Exists(Root))
        {
            fullIndex ??= new Dictionary<string, string>(StringComparer.Ordinal);
            baseIndex ??= new Dictionary<string, string>(StringComparer.Ordinal);
            return;
        }

        fullIndex = new Dictionary<string, string>(StringComparer.Ordinal);
        baseIndex = new Dictionary<string, string>(StringComparer.Ordinal);
        indexedRoot = Root;

        var topFiles = new List<string>(Directory.EnumerateFiles(Root, "*", SearchOption.TopDirectoryOnly));
        topFiles.Sort(StringComparer.Ordinal);
        foreach (string path in topFiles)
        {
            AddToIndex(path, Path.GetFileNameWithoutExtension(path).ToLowerInvariant());
        }

        var allFiles = new List<string>(Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories));
        allFiles.Sort(StringComparer.Ordinal);
        foreach (string path in allFiles)
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            string extension = Path.GetExtension(relative);
            if (!string.IsNullOrEmpty(extension))
            {
                relative = relative[..^extension.Length];
            }

            AddToIndex(path, relative.ToLowerInvariant());
        }
    }

    private static void AddToIndex(string path, string fullKey)
    {
        if (!fullIndex.ContainsKey(fullKey))
        {
            fullIndex[fullKey] = path;
        }

        string baseKey = fullKey;
        int slash = fullKey.LastIndexOf('/');
        if (slash >= 0)
        {
            baseKey = fullKey[(slash + 1)..];
        }

        if (!baseIndex.ContainsKey(baseKey))
        {
            baseIndex[baseKey] = path;
        }
    }
}
