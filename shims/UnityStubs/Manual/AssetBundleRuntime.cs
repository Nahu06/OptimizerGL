using System.IO.Compression;

namespace UnityEngine
{
    public class AssetBundle : Object
    {
        private static readonly Dictionary<string, (AssetBundle Bundle, int Refs)> LoadedByPath = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> UnsupportedLogged = new(StringComparer.OrdinalIgnoreCase);

        private string sourcePath;
        private bool isZip;
        private bool unloaded;
        private List<string> names = new();
        private readonly Dictionary<string, string> fileByName = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> zipEntryByName = new(StringComparer.OrdinalIgnoreCase);

        public AssetBundle()
        {
        }

        public static AssetBundle LoadFromFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch
            {
                fullPath = path;
            }

            if (LoadedByPath.TryGetValue(fullPath, out var loaded))
            {
                LoadedByPath[fullPath] = (loaded.Bundle, loaded.Refs + 1);
                return loaded.Bundle;
            }

            var bundle = new AssetBundle();
            if (Directory.Exists(path))
            {
                bundle.sourcePath = fullPath;
                foreach (string file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(path, file).Replace('\\', '/');
                    bundle.names.Add(rel);
                    bundle.fileByName[rel] = file;
                }
            }
            else if (File.Exists(path) && string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase))
            {
                bundle.sourcePath = fullPath;
                bundle.isZip = true;
                using var archive = ZipFile.OpenRead(path);
                foreach (var entry in archive.Entries)
                {
                    if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                    {
                        continue;
                    }

                    string rel = entry.FullName.Replace('\\', '/');
                    bundle.names.Add(rel);
                    bundle.zipEntryByName[rel] = entry.FullName;
                }
            }
            else if (File.Exists(path))
            {
                bundle.sourcePath = fullPath;
                if (UnsupportedLogged.Add(fullPath))
                {
                    RimWorld.Engine.Engine.Log.Warning($"[assets] bundle UnityFS no soportado todavía: {path} (se resuelve por recursos extraídos)");
                }
            }
            else
            {
                return null;
            }

            LoadedByPath[fullPath] = (bundle, 1);
            return bundle;
        }

        public Object LoadAsset(string assetName, Type type)
        {
            if (unloaded || string.IsNullOrEmpty(assetName))
            {
                return null;
            }

            if (type == typeof(Shader))
            {
                return Shader.Find(assetName);
            }

            string normalized = assetName.Replace('\\', '/').TrimStart('/');
            string key = ResolveKey(normalized);
            if (key is not null)
            {
                Object decoded = DecodeAsset(key, type);
                if (decoded is not null)
                {
                    return decoded;
                }
            }

            return Resources.Load(assetName, type);
        }

        public string[] GetAllAssetNames()
        {
            return unloaded ? Array.Empty<string>() : names.ToArray();
        }

        public void Unload(bool unloadAllLoadedObjects)
        {
            if (unloaded)
            {
                return;
            }

            if (!string.IsNullOrEmpty(sourcePath) && LoadedByPath.TryGetValue(sourcePath, out var loaded))
            {
                if (loaded.Refs > 1)
                {
                    LoadedByPath[sourcePath] = (loaded.Bundle, loaded.Refs - 1);
                    return;
                }

                LoadedByPath.Remove(sourcePath);
            }

            unloaded = true;
            names = new List<string>();
            fileByName.Clear();
            zipEntryByName.Clear();
        }

        private string ResolveKey(string normalized)
        {
            if (fileByName.ContainsKey(normalized) || zipEntryByName.ContainsKey(normalized))
            {
                return normalized;
            }

            string match = null;
            foreach (string candidate in names)
            {
                if (candidate.EndsWith("/" + normalized, StringComparison.OrdinalIgnoreCase))
                {
                    match = candidate;
                    break;
                }
            }

            return match;
        }

        private Object DecodeAsset(string key, Type type)
        {
            string filePath = null;
            byte[] bytes = null;
            if (isZip)
            {
                bytes = ReadZipEntryBytes(zipEntryByName[key]);
                if (bytes is null)
                {
                    return null;
                }

                filePath = key;
            }
            else
            {
                filePath = fileByName[key];
            }

            if (type == typeof(Texture2D) || type == typeof(Texture))
            {
                bytes ??= File.ReadAllBytes(filePath);
                if (!RimWorld.Engine.ImageDecode.TryDecodeBytes(bytes, out int w, out int h, out byte[] rgba))
                {
                    return null;
                }

                var texture = new Texture2D(w, h);
                texture.name = Path.GetFileNameWithoutExtension(key);
                texture.SetRgbaData(rgba, w, h, TextureFormat.RGBA32);
                texture.Apply();
                return texture;
            }

            if (type == typeof(AudioClip))
            {
                if (!isZip)
                {
                    return AudioClip.LoadFromFile(filePath);
                }

                string tempPath = Path.Combine(Path.GetTempPath(), "ogb-" + Guid.NewGuid().ToString("N") + Path.GetExtension(key));
                bytes ??= ReadZipEntryBytes(zipEntryByName[key]);
                File.WriteAllBytes(tempPath, bytes);
                return AudioClip.LoadFromFile(tempPath);
            }

            if (type == typeof(TextAsset))
            {
                bytes ??= File.ReadAllBytes(filePath);
                var text = new TextAsset { bytes = bytes };
                text.name = Path.GetFileNameWithoutExtension(key);
                return text;
            }

            return null;
        }

        private byte[] ReadZipEntryBytes(string entryName)
        {
            using var archive = ZipFile.OpenRead(sourcePath);
            var entry = archive.GetEntry(entryName);
            if (entry is null)
            {
                return null;
            }

            using var stream = entry.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
    }
}
