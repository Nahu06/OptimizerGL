using System.Xml.Linq;

namespace OptimizerGL.Launcher;

public sealed class InstalledModInfo
{
    public string FolderName { get; set; } = "";
    public string FullPath { get; set; } = "";
    public string Name { get; set; } = "";
    public string PackageId { get; set; } = "";
    public string Version { get; set; } = "";
    public string Authors { get; set; } = "";
    public long Bytes { get; set; }
    public long Files { get; set; }
    public bool HasAbout { get; set; }
}

public static class ModsManager
{
    public static List<InstalledModInfo> ScanInstalled(string modsDir)
    {
        var result = new List<InstalledModInfo>();
        if (string.IsNullOrWhiteSpace(modsDir) || !Directory.Exists(modsDir))
        {
            return result;
        }
        foreach (string directory in Directory.EnumerateDirectories(modsDir))
        {
            if (Path.GetFileName(directory).StartsWith(".", StringComparison.Ordinal))
            {
                continue;
            }
            var info = new InstalledModInfo
            {
                FolderName = Path.GetFileName(directory),
                FullPath = directory,
                Name = Path.GetFileName(directory)
            };
            string aboutPath = Path.Combine(directory, "About", "About.xml");
            if (File.Exists(aboutPath))
            {
                info.HasAbout = true;
                try
                {
                    XDocument document = XDocument.Load(aboutPath);
                    XElement root = document.Root;
                    if (root is not null)
                    {
                        info.Name = ChildValue(root, "name") ?? info.Name;
                        info.PackageId = ChildValue(root, "packageId") ?? "";
                        info.Version = ChildValue(root, "modVersion") ?? "";
                        XElement authors = root.Element("authors");
                        if (authors is not null)
                        {
                            info.Authors = string.Join(", ", authors.Elements("li").Select(e => (e.Value ?? "").Trim()).Where(v => v.Length > 0));
                        }
                    }
                }
                catch
                {
                    info.Name = Path.GetFileName(directory) + " (About.xml inválido)";
                }
            }
            try
            {
                foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
                {
                    info.Files++;
                    try
                    {
                        info.Bytes += new FileInfo(file).Length;
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            result.Add(info);
        }
        return result.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string FormatSize(long bytes)
    {
        if (bytes >= 1024L * 1024L * 1024L)
        {
            return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
        }
        if (bytes >= 1024L * 1024L)
        {
            return $"{bytes / (1024.0 * 1024.0):F1} MB";
        }
        if (bytes >= 1024L)
        {
            return $"{bytes / 1024.0:F0} KB";
        }
        return $"{bytes} B";
    }

    public static bool DeleteMod(string modsDir, string folderName, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(folderName) || folderName.IndexOfAny(new[] { '/', '\\' }) >= 0 || folderName == "." || folderName == "..")
        {
            error = "Nombre de carpeta inválido.";
            return false;
        }
        string modsFull = Path.GetFullPath(modsDir);
        string target = Path.GetFullPath(Path.Combine(modsFull, folderName));
        if (!LauncherPaths.IsInside(modsFull, target))
        {
            error = "La carpeta del mod está fuera de la carpeta Mods.";
            return false;
        }
        if (!Directory.Exists(target))
        {
            error = "La carpeta del mod ya no existe.";
            return false;
        }
        try
        {
            DirectoryInfo info = new(target);
            bool isLink = info.LinkTarget is not null;
            Directory.Delete(target, !isLink);
            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    public static bool InstallFromDirectory(string sourceDirectory, string modsDir, string workshopId, string backupRoot, Action<string> log, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(workshopId) || workshopId.IndexOfAny(new[] { '/', '\\' }) >= 0 || workshopId == "." || workshopId == "..")
        {
            error = "Identificador de mod inválido.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
        {
            error = "No existe la carpeta descargada del mod.";
            return false;
        }
        if (!File.Exists(Path.Combine(sourceDirectory, "About", "About.xml")))
        {
            error = "La descarga no contiene About/About.xml; se conserva el mod anterior.";
            return false;
        }
        Directory.CreateDirectory(modsDir);
        string modsFull = Path.GetFullPath(modsDir);
        string target = Path.GetFullPath(Path.Combine(modsFull, workshopId));
        if (!LauncherPaths.IsInside(modsFull, target))
        {
            error = "Destino de mod inválido.";
            return false;
        }
        string staging = Path.Combine(modsFull, $".optimizergl-stage-{Guid.NewGuid():N}");
        string oldSibling = null;
        try
        {
            int copied = CopyDirectory(sourceDirectory, staging);
            if (copied <= 0)
            {
                error = "La descarga del mod está vacía.";
                return false;
            }
            if (Directory.Exists(target))
            {
                oldSibling = Path.Combine(modsFull, $".optimizergl-old-{Guid.NewGuid():N}");
                Directory.Move(target, oldSibling);
            }
            try
            {
                Directory.Move(staging, target);
            }
            catch
            {
                if (oldSibling is not null && Directory.Exists(oldSibling) && !Directory.Exists(target))
                {
                    try
                    {
                        Directory.Move(oldSibling, target);
                        oldSibling = null;
                    }
                    catch
                    {
                    }
                }
                throw;
            }
            if (oldSibling is not null)
            {
                PreserveBackup(oldSibling, backupRoot, workshopId, log);
                oldSibling = null;
            }
            log($"[mods] instalados {copied} archivos en {target}");
            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
        finally
        {
            TryDeleteDirectory(staging);
            if (oldSibling is not null && Directory.Exists(oldSibling))
            {
                TryDeleteDirectory(oldSibling);
            }
        }
    }

    public static bool IsWorkshopFolderName(string folderName)
    {
        return !string.IsNullOrWhiteSpace(folderName) && folderName.All(c => c >= '0' && c <= '9');
    }

    private static void PreserveBackup(string oldDirectory, string backupRoot, string workshopId, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(backupRoot))
        {
            TryDeleteDirectory(oldDirectory);
            return;
        }
        string backupPath = Path.Combine(Path.GetFullPath(backupRoot), workshopId, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        try
        {
            string parent = Path.GetDirectoryName(backupPath);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }
            TryDeleteDirectory(backupPath);
            try
            {
                Directory.Move(oldDirectory, backupPath);
            }
            catch
            {
                TryDeleteDirectory(backupPath);
                CopyDirectory(oldDirectory, backupPath);
                TryDeleteDirectory(oldDirectory);
            }
            log($"[mods] respaldo del mod anterior en {backupPath}");
        }
        catch (Exception exception)
        {
            log($"[mods] aviso: no se pudo conservar el respaldo del mod anterior: {exception.Message}");
            TryDeleteDirectory(oldDirectory);
        }
    }

    private static int CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, directory);
            Directory.CreateDirectory(Path.Combine(destination, relative));
        }
        int copied = 0;
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            string targetFile = Path.Combine(destination, relative);
            string parent = Path.GetDirectoryName(targetFile);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }
            File.Copy(file, targetFile, true);
            copied++;
        }
        return copied;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                DirectoryInfo info = new(path);
                Directory.Delete(path, info.LinkTarget is null);
            }
        }
        catch
        {
        }
    }

    private static string ChildValue(XElement parent, string name)
    {
        XElement child = parent.Element(name);
        return child is null ? null : child.Value.Trim();
    }
}
