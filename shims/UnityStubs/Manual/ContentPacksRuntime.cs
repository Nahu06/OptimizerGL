using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace UnityStubs
{
    public static class ContentPacks
    {
        private static readonly List<string> mountedFolders = new();
        private static readonly Dictionary<string, List<string>> versionDirsByFolder = new(StringComparer.OrdinalIgnoreCase);
        private static readonly bool ModCatalogDiag = string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_MODCATALOG"), "1", StringComparison.Ordinal);
        private static int modCatalogDiagCount;

        private static string BuildRoot
        {
            get
            {
                string assets = RimWorld.Engine.Engine.AssetsPath;
                if (string.IsNullOrWhiteSpace(assets) || assets == ".")
                {
                    return Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "build"));
                }

                return Path.GetFullPath(assets);
            }
        }

        private static string DlcSoundsRoot => Path.Combine(BuildRoot, "sounds-dlc");

        public static void MountLoadFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            string full = Path.GetFullPath(folder);
            if (!mountedFolders.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                mountedFolders.Add(full);
            }
        }

        internal static bool TryFindMountedFile(string relativePath, string[] extensions, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrEmpty(relativePath) || mountedFolders.Count == 0)
            {
                return false;
            }

            string normalized = relativePath.Replace('\\', '/').Trim('/');
            for (int m = mountedFolders.Count - 1; m >= 0; m--)
            {
                foreach (string candidateRoot in CandidateRoots(mountedFolders[m]))
                {
                    foreach (string ext in extensions)
                    {
                        string candidate = Path.GetFullPath(Path.Combine(candidateRoot, normalized.Replace('/', Path.DirectorySeparatorChar) + ext));
                        if (File.Exists(candidate))
                        {
                            fullPath = candidate;
                            LogModCatalog($"hit {normalized}{ext} -> {candidate}");
                            return true;
                        }
                    }
                }
            }

            LogModCatalog($"miss {normalized}");
            return false;
        }

        internal static List<(string RelativePath, string FullPath)> EnumerateMountedFiles(string relativeDir)
        {
            var results = new List<(string, string)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string normalizedDir = (relativeDir ?? "").Replace('\\', '/').Trim('/');
            for (int m = mountedFolders.Count - 1; m >= 0; m--)
            {
                foreach (string candidateRoot in CandidateRoots(mountedFolders[m]))
                {
                    string dirPath = normalizedDir.Length == 0
                        ? candidateRoot
                        : Path.GetFullPath(Path.Combine(candidateRoot, normalizedDir.Replace('/', Path.DirectorySeparatorChar)));
                    if (!Directory.Exists(dirPath))
                    {
                        continue;
                    }

                    foreach (string file in Directory.GetFiles(dirPath, "*", SearchOption.AllDirectories))
                    {
                        string rel = Path.GetRelativePath(candidateRoot, file).Replace('\\', '/');
                        string key = normalizedDir.Length == 0
                            ? rel
                            : normalizedDir + "/" + Path.GetRelativePath(dirPath, file).Replace('\\', '/');
                        if (seen.Add(key))
                        {
                            results.Add((key, file));
                        }
                    }
                }
            }

            return results;
        }

        private static IEnumerable<string> CandidateRoots(string folder)
        {
            foreach (string versionDir in GetVersionDirs(folder))
            {
                yield return Path.Combine(folder, versionDir);
            }

            yield return folder;
        }

        private static List<string> GetVersionDirs(string folder)
        {
            if (versionDirsByFolder.TryGetValue(folder, out List<string> cached))
            {
                return cached;
            }

            var dirs = new List<string>();
            try
            {
                foreach (string dir in Directory.GetDirectories(folder))
                {
                    string name = Path.GetFileName(dir);
                    if (Version.TryParse(name, out _))
                    {
                        dirs.Add(name);
                    }
                }
            }
            catch
            {
            }

            dirs.Sort((a, b) => Version.Parse(b).CompareTo(Version.Parse(a)));
            versionDirsByFolder[folder] = dirs;
            return dirs;
        }

        private static void LogModCatalog(string message)
        {
            if (ModCatalogDiag && Interlocked.Increment(ref modCatalogDiagCount) <= 50)
            {
                RimWorld.Engine.Engine.Log.Message("[modcatalog] " + message);
            }
        }

        internal static string MapVirtual(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return path;
            }

            if (File.Exists(path) || Directory.Exists(path))
            {
                return path;
            }

            string normalized = path.Replace('\\', '/');
            string lower = normalized.ToLowerInvariant();
            int index = lower.LastIndexOf("/sounds/", StringComparison.Ordinal);
            if (index >= 0)
            {
                string before = normalized[..index];
                string modName = GetLastSegment(before);
                string rest = normalized[(index + "/sounds/".Length)..];
                if (!string.IsNullOrEmpty(modName) && !string.Equals(modName, "Core", StringComparison.OrdinalIgnoreCase))
                {
                    string dlcDir = FindDlcSoundsDir(modName);
                    if (dlcDir is not null)
                    {
                        string mapped = Path.Combine(dlcDir, rest.Replace('/', Path.DirectorySeparatorChar));
                        if (File.Exists(mapped) || Directory.Exists(mapped))
                        {
                            return mapped;
                        }
                    }
                }

                string coreMapped = Path.Combine(BuildRoot, "sounds", rest.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(coreMapped) || Directory.Exists(coreMapped))
                {
                    return coreMapped;
                }
            }

            return path;
        }

        private static string GetLastSegment(string normalizedPath)
        {
            if (string.IsNullOrEmpty(normalizedPath))
            {
                return null;
            }

            string trimmed = normalizedPath.TrimEnd('/');
            int slash = trimmed.LastIndexOf('/');
            return slash >= 0 ? trimmed[(slash + 1)..] : trimmed;
        }

        private static string FindDlcSoundsDir(string modName)
        {
            if (string.IsNullOrEmpty(modName) || !Directory.Exists(DlcSoundsRoot))
            {
                return null;
            }

            string exact = Path.Combine(DlcSoundsRoot, modName);
            if (Directory.Exists(exact))
            {
                return exact;
            }

            foreach (string dir in Directory.GetDirectories(DlcSoundsRoot))
            {
                if (string.Equals(Path.GetFileName(dir), modName, StringComparison.OrdinalIgnoreCase))
                {
                    return dir;
                }
            }

            return null;
        }

        private static bool IsVirtualMapped(string path, out string mappedRoot, out string realRoot)
        {
            mappedRoot = null;
            realRoot = null;
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            string normalized = path.Replace('\\', '/').TrimEnd('/');
            string lower = normalized.ToLowerInvariant();
            if (lower.EndsWith("/sounds", StringComparison.Ordinal))
            {
                string before = normalized[..^"/sounds".Length];
                string modName = GetLastSegment(before);
                if (string.IsNullOrEmpty(modName) || string.Equals(modName, "Core", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                string dlcDir = FindDlcSoundsDir(modName);
                if (dlcDir is not null)
                {
                    mappedRoot = normalized;
                    realRoot = dlcDir;
                    return true;
                }
            }

            return false;
        }

        public static bool DirectoryExists(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            if (Directory.Exists(path))
            {
                return true;
            }

            if (IsVirtualMapped(path, out _, out string realRoot))
            {
                return Directory.Exists(realRoot);
            }

            return false;
        }

        public static bool FileExists(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            if (File.Exists(path))
            {
                return true;
            }

            string mapped = MapVirtual(path);
            return File.Exists(mapped);
        }

        public static IEnumerable<string> EnumerateFiles(string path, bool recursive)
        {
            if (string.IsNullOrEmpty(path))
            {
                return Enumerable.Empty<string>();
            }

            if (Directory.Exists(path))
            {
                return Directory.GetFiles(path, "*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
            }

            if (IsVirtualMapped(path, out string virtualRoot, out string realRoot) && Directory.Exists(realRoot))
            {
                string[] files = Directory.GetFiles(realRoot, "*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
                var result = new List<string>(files.Length);
                foreach (string file in files)
                {
                    string rel = Path.GetRelativePath(realRoot, file).Replace('\\', '/');
                    result.Add(virtualRoot + "/" + rel);
                }

                return result;
            }

            return Enumerable.Empty<string>();
        }

        public static bool IsPackedSource(string path)
        {
            return false;
        }

        public static bool IsPackSidecar(string path)
        {
            return false;
        }
    }
}
