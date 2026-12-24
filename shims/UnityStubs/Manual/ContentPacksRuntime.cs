using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnityStubs
{
    public static class ContentPacks
    {
        private static readonly HashSet<string> mountedFolders = new(StringComparer.OrdinalIgnoreCase);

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
            if (!string.IsNullOrEmpty(folder))
            {
                mountedFolders.Add(Path.GetFullPath(folder));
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
