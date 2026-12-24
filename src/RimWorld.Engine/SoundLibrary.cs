namespace RimWorld.Engine;

public static class SoundLibrary
{
    private static readonly object Gate = new();
    private static readonly string[] Extensions = { ".ogg", ".wav", ".mp3" };
    private static Dictionary<string, string> filesByKey;
    private static Dictionary<string, List<string>> dirsByKey;
    private static string indexedRoot;

    public static string Root { get; set; }

    public static string DlcRoot { get; set; }

    public static bool TryFindFile(string path, out string fullPath)
    {
        fullPath = null;
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        string key = NormalizeKey(path);
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        lock (Gate)
        {
            EnsureIndex();
            return filesByKey.TryGetValue(key, out fullPath);
        }
    }

    public static List<string> FindAllInFolderOrFile(string folderPath)
    {
        var results = new List<string>();
        if (string.IsNullOrEmpty(folderPath))
        {
            return results;
        }

        string key = NormalizeKey(folderPath);
        if (string.IsNullOrEmpty(key))
        {
            return results;
        }

        lock (Gate)
        {
            EnsureIndex();
            if (dirsByKey.TryGetValue(key, out var list))
            {
                results.AddRange(list);
                return results;
            }

            if (filesByKey.TryGetValue(key, out string singleFile))
            {
                results.Add(singleFile);
            }
        }

        return results;
    }

    private static string NormalizeKey(string path)
    {
        string normalized = path.Replace('\\', '/').Trim('/');
        if (normalized.StartsWith("Sounds/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized["Sounds/".Length..];
        }

        foreach (string ext in Extensions)
        {
            if (normalized.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized[..^ext.Length];
                break;
            }
        }

        return normalized.Trim('/');
    }

    private static void EnsureIndex()
    {
        string indexKey = (Root ?? "") + "|" + (DlcRoot ?? "");
        if (filesByKey is not null && string.Equals(indexedRoot, indexKey, StringComparison.Ordinal))
        {
            return;
        }

        bool hasCore = !string.IsNullOrEmpty(Root) && Directory.Exists(Root);
        bool hasDlc = !string.IsNullOrEmpty(DlcRoot) && Directory.Exists(DlcRoot);
        if (!hasCore && !hasDlc)
        {
            filesByKey ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            dirsByKey ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            return;
        }

        filesByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        dirsByKey = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        indexedRoot = indexKey;

        if (hasCore)
        {
            AddSoundsFrom(Root, overwrite: false);
        }

        if (hasDlc)
        {
            string[] dlcDirs = Directory.GetDirectories(DlcRoot);
            Array.Sort(dlcDirs, StringComparer.Ordinal);
            foreach (string dlcDir in dlcDirs)
            {
                AddSoundsFrom(dlcDir, overwrite: true);
            }
        }
    }

    private static void AddSoundsFrom(string rootDir, bool overwrite)
    {
        string[] allFiles = Directory.GetFiles(rootDir, "*", SearchOption.AllDirectories);
        Array.Sort(allFiles, StringComparer.Ordinal);
        foreach (string file in allFiles)
        {
            string ext = Path.GetExtension(file);
            bool valid = false;
            for (int i = 0; i < Extensions.Length; i++)
            {
                if (string.Equals(ext, Extensions[i], StringComparison.OrdinalIgnoreCase))
                {
                    valid = true;
                    break;
                }
            }

            if (!valid)
            {
                continue;
            }

            string rel = Path.GetRelativePath(rootDir, file).Replace('\\', '/');
            string noExt = rel[..^ext.Length];
            if (overwrite || !filesByKey.ContainsKey(noExt))
            {
                filesByKey[noExt] = file;
            }

            int slash = noExt.IndexOf('/');
            while (slash >= 0)
            {
                string dirKey = noExt[..slash];
                if (!dirsByKey.TryGetValue(dirKey, out var dirList))
                {
                    dirList = new List<string>();
                    dirsByKey[dirKey] = dirList;
                }

                dirList.Add(file);
                slash = noExt.IndexOf('/', slash + 1);
            }
        }
    }
}
