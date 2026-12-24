namespace Waylith.Rendering
{
    public unsafe static class ShaderSourceLoader
    {
        private static readonly global::System.Object SearchDirectoriesSync = new();
        private static global::System.String[] overrideDirectories = global::System.Array.Empty<global::System.String>();

        public static void SetOverrideShaderDirectories(global::System.Collections.Generic.IEnumerable<global::System.String> directories)
        {
            var unique = new global::System.Collections.Generic.HashSet<global::System.String>(global::System.StringComparer.OrdinalIgnoreCase);
            var normalized = new global::System.Collections.Generic.List<global::System.String>();
            if (directories != null)
            {
                foreach (global::System.String directory in directories)
                {
                    if (!global::System.String.IsNullOrWhiteSpace(directory))
                    {
                        global::System.String fullPath = global::System.IO.Path.GetFullPath(directory);
                        if (unique.Add(fullPath))
                        {
                            normalized.Add(fullPath);
                        }
                    }
                }
            }

            lock (SearchDirectoriesSync)
            {
                overrideDirectories = normalized.ToArray();
            }
        }

        internal static global::System.String[] GetOverrideShaderDirectories()
        {
            lock (SearchDirectoriesSync)
            {
                return (global::System.String[])overrideDirectories.Clone();
            }
        }
    }
}
