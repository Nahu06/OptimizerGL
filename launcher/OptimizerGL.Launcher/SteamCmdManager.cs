using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http;

namespace OptimizerGL.Launcher;

public sealed class SteamCmdDownloadResult
{
    public bool Ok { get; set; }
    public string SourceDirectory { get; set; } = "";
    public string Error { get; set; } = "";
    public string Log { get; set; } = "";
}

public static class SteamCmdManager
{
    private const string SteamCmdLinuxDownloadUrl = "https://steamcdn-a.akamaihd.net/client/installer/steamcmd_linux.tar.gz";
    private const string SteamCmdWindowsDownloadUrl = "https://steamcdn-a.akamaihd.net/client/installer/steamcmd_win64.zip";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(10) };

    public static string InstallerFileName => OperatingSystem.IsWindows() ? "steamcmd_win64.zip" : "steamcmd_linux.tar.gz";

    public static string InstallerDescription => OperatingSystem.IsWindows()
        ? "Windows (steamcmd_win64.zip)"
        : "Linux (steamcmd_linux.tar.gz)";

    public static string FindSteamCmd(LauncherConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.SteamCmdPath) && File.Exists(config.SteamCmdPath))
        {
            return Path.GetFullPath(config.SteamCmdPath);
        }
        string env = Environment.GetEnvironmentVariable("OPTIMIZERGL_STEAMCMD");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
        {
            return Path.GetFullPath(env);
        }
        string local = Path.Combine(LauncherPaths.SteamCmdDir, OperatingSystem.IsWindows() ? "steamcmd.exe" : "steamcmd.sh");
        if (File.Exists(local))
        {
            return local;
        }
        string pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
        string[] pathNames = OperatingSystem.IsWindows() ? new[] { "steamcmd.exe", "steamcmd" } : new[] { "steamcmd", "steamcmd.sh" };
        foreach (string dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (string name in pathNames)
            {
                string candidate = Path.Combine(dir, name);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
        return null;
    }

    public static async Task<string> EnsureInstalledAsync(LauncherConfig config, Action<string> log, CancellationToken cancellationToken = default)
    {
        string existing = FindSteamCmd(config);
        if (existing is not null)
        {
            return existing;
        }
        bool windows = OperatingSystem.IsWindows();
        Directory.CreateDirectory(LauncherPaths.SteamCmdDir);
        string archive = Path.Combine(LauncherPaths.SteamCmdDir, InstallerFileName);
        string downloadUrl = windows ? SteamCmdWindowsDownloadUrl : SteamCmdLinuxDownloadUrl;
        log($"[steamcmd] descargando {downloadUrl}");
        using (HttpResponseMessage response = await Client.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using FileStream output = File.Create(archive);
            await input.CopyToAsync(output, cancellationToken);
        }
        log($"[steamcmd] extrayendo en {LauncherPaths.SteamCmdDir}");
        if (windows)
        {
            ExtractZip(archive, LauncherPaths.SteamCmdDir);
        }
        else
        {
            ExtractTarGz(archive, LauncherPaths.SteamCmdDir);
        }
        try
        {
            File.Delete(archive);
        }
        catch
        {
        }
        string executableName = windows ? "steamcmd.exe" : "steamcmd.sh";
        string script = Path.Combine(LauncherPaths.SteamCmdDir, executableName);
        if (!File.Exists(script))
        {
            script = Directory.EnumerateFiles(LauncherPaths.SteamCmdDir, executableName, SearchOption.AllDirectories).FirstOrDefault();
        }
        if (script is null)
        {
            throw new FileNotFoundException($"SteamCMD se descargó pero no se encontró {executableName}.");
        }
        if (!windows)
        {
            MakeExecutable(script);
        }
        log($"[steamcmd] instalado en {script}");
        return script;
    }

    public static async Task<SteamCmdDownloadResult> DownloadModAsync(string root, string steamCmdPath, string workshopId, Action<string> log, CancellationToken cancellationToken = default)
    {
        var result = new SteamCmdDownloadResult();
        var logBuilder = new System.Text.StringBuilder();
        void AddLog(string line)
        {
            logBuilder.AppendLine(line);
            log(line);
        }
        string prefix = LauncherPaths.SteamCmdPrefix;
        string home = LauncherPaths.SteamCmdHome;
        Directory.CreateDirectory(prefix);
        Directory.CreateDirectory(home);
        var info = new ProcessStartInfo
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(steamCmdPath) ?? LauncherPaths.Root
        };
        if (!OperatingSystem.IsWindows() && steamCmdPath.EndsWith(".sh", StringComparison.OrdinalIgnoreCase))
        {
            info.FileName = File.Exists("/bin/bash") ? "/bin/bash" : "/bin/sh";
            info.ArgumentList.Add(steamCmdPath);
        }
        else
        {
            info.FileName = steamCmdPath;
        }
        info.ArgumentList.Add("+force_install_dir");
        info.ArgumentList.Add(prefix);
        info.ArgumentList.Add("+login");
        info.ArgumentList.Add("anonymous");
        info.ArgumentList.Add("+workshop_download_item");
        info.ArgumentList.Add("294100");
        info.ArgumentList.Add(workshopId);
        info.ArgumentList.Add("+quit");
        if (!OperatingSystem.IsWindows())
        {
            info.Environment["HOME"] = home;
        }
        AddLog($"[steamcmd] descargando workshop 294100/{workshopId}");
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                if (e.Data.Contains("Success. Downloaded item", StringComparison.OrdinalIgnoreCase) || e.Data.Contains("ERROR!", StringComparison.OrdinalIgnoreCase) || e.Data.Contains("Downloading item", StringComparison.OrdinalIgnoreCase) || e.Data.Contains("Update state", StringComparison.OrdinalIgnoreCase))
                {
                    AddLog("[steamcmd] " + e.Data.Trim());
                }
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                AddLog("[steamcmd][err] " + e.Data.Trim());
            }
        };
        if (!process.Start())
        {
            result.Error = "No se pudo iniciar SteamCMD.";
            result.Log = logBuilder.ToString();
            return result;
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                }
            }
            catch
            {
            }
        });
        try
        {
            await process.WaitForExitAsync(cancellationToken);
            process.WaitForExit();
        }
        catch (OperationCanceledException)
        {
            result.Error = "Descarga cancelada.";
            result.Log = logBuilder.ToString();
            return result;
        }
        AddLog($"[steamcmd] código de salida: {process.ExitCode}");
        if (process.ExitCode != 0)
        {
            result.Error = $"SteamCMD terminó con código {process.ExitCode}.";
            result.Log = logBuilder.ToString();
            return result;
        }
        string directory = FindDownloadedDirectory(root, prefix, home, steamCmdPath, workshopId);
        if (directory is null)
        {
            result.Error = "SteamCMD terminó pero no se encontró la carpeta descargada del mod.";
            result.Log = logBuilder.ToString();
            return result;
        }
        result.Ok = true;
        result.SourceDirectory = directory;
        result.Log = logBuilder.ToString();
        AddLog($"[steamcmd] contenido en {directory}");
        return result;
    }

    public static void CleanupCachedItem(string sourceDirectory)
    {
        if (string.IsNullOrWhiteSpace(sourceDirectory))
        {
            return;
        }
        try
        {
            string full = Path.GetFullPath(sourceDirectory);
            string prefix = Path.GetFullPath(LauncherPaths.SteamCmdPrefix);
            if (!LauncherPaths.IsInside(prefix, full))
            {
                return;
            }
            if (Directory.Exists(full))
            {
                DirectoryInfo info = new(full);
                Directory.Delete(full, info.LinkTarget is null);
            }
        }
        catch
        {
        }
    }

    private static string FindDownloadedDirectory(string root, string prefix, string home, string steamCmdPath, string workshopId)
    {
        var candidates = new List<string>
        {
            Path.Combine(prefix, "steamapps", "workshop", "content", "294100", workshopId),
            Path.Combine(prefix, "steam", "steamapps", "workshop", "content", "294100", workshopId),
            Path.Combine(home, "Steam", "steamapps", "workshop", "content", "294100", workshopId),
            Path.Combine(home, ".local", "share", "Steam", "steamapps", "workshop", "content", "294100", workshopId),
            Path.Combine(LauncherPaths.SteamCmdDir, "steamapps", "workshop", "content", "294100", workshopId)
        };
        string steamCmdDir = Path.GetDirectoryName(Path.GetFullPath(steamCmdPath)) ?? "";
        if (!string.IsNullOrEmpty(steamCmdDir))
        {
            candidates.Add(Path.Combine(steamCmdDir, "steamapps", "workshop", "content", "294100", workshopId));
            candidates.Add(Path.Combine(steamCmdDir, "steam", "steamapps", "workshop", "content", "294100", workshopId));
        }
        foreach (string candidate in candidates)
        {
            if (Directory.Exists(candidate) && Directory.EnumerateFileSystemEntries(candidate).Any())
            {
                return candidate;
            }
        }
        foreach (string searchRoot in new[] { prefix, steamCmdDir, LauncherPaths.SteamCmdDir })
        {
            if (string.IsNullOrEmpty(searchRoot) || !Directory.Exists(searchRoot))
            {
                continue;
            }
            try
            {
                foreach (string dir in Directory.EnumerateDirectories(searchRoot, workshopId, SearchOption.AllDirectories))
                {
                    if (Directory.EnumerateFileSystemEntries(dir).Any())
                    {
                        return dir;
                    }
                }
            }
            catch
            {
            }
        }
        return null;
    }

    private static void ExtractZip(string archivePath, string destinationDir)
    {
        string destinationFull = Path.GetFullPath(destinationDir);
        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string name = entry.FullName.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("/", StringComparison.Ordinal) || name.Split('/').Any(segment => segment == ".."))
            {
                continue;
            }
            string destination = Path.GetFullPath(Path.Combine(destinationFull, name));
            if (!LauncherPaths.IsInside(destinationFull, destination) && !string.Equals(destination, destinationFull, StringComparison.Ordinal))
            {
                continue;
            }
            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destination);
                continue;
            }
            string parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }
            using Stream input = entry.Open();
            using FileStream output = File.Create(destination);
            input.CopyTo(output);
        }
    }

    private static void ExtractTarGz(string archivePath, string destinationDir)
    {
        string destinationFull = Path.GetFullPath(destinationDir);
        using FileStream file = File.OpenRead(archivePath);
        using GZipStream gzip = new(file, CompressionMode.Decompress);
        using TarReader reader = new(gzip);
        TarEntry entry;
        while ((entry = reader.GetNextEntry()) is not null)
        {
            string name = entry.Name.Replace('\\', '/');
            while (name.StartsWith("./", StringComparison.Ordinal))
            {
                name = name[2..];
            }
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("/", StringComparison.Ordinal) || name.Split('/').Any(segment => segment == ".."))
            {
                continue;
            }
            string destination = Path.GetFullPath(Path.Combine(destinationFull, name));
            if (!LauncherPaths.IsInside(destinationFull, destination) && !string.Equals(destination, destinationFull, StringComparison.Ordinal))
            {
                continue;
            }
            if (entry.EntryType == TarEntryType.Directory)
            {
                Directory.CreateDirectory(destination);
                continue;
            }
            if (entry.EntryType != TarEntryType.RegularFile && entry.EntryType != TarEntryType.V7RegularFile)
            {
                continue;
            }
            string parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }
            using (FileStream output = File.Create(destination))
            {
                entry.DataStream?.CopyTo(output);
            }
            if (!OperatingSystem.IsWindows())
            {
                bool executable = (entry.Mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0
                    || name.EndsWith(".sh", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("steamcmd", StringComparison.OrdinalIgnoreCase) && (name.Contains("linux32/", StringComparison.Ordinal) || name.Contains("linux64/", StringComparison.Ordinal) || name.Contains("bin/", StringComparison.Ordinal));
                if (executable)
                {
                    MakeExecutable(destination);
                }
            }
        }
    }

    private static void MakeExecutable(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        try
        {
            UnixFileMode mode = File.GetUnixFileMode(path);
            mode |= UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
            File.SetUnixFileMode(path, mode);
        }
        catch
        {
        }
    }
}
