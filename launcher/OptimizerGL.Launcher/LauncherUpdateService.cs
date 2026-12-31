using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OptimizerGL.Launcher;

public sealed class LauncherReleaseAsset
{
    public string Name { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public long Size { get; set; }
    public string Digest { get; set; } = "";
}

public sealed class LauncherReleaseInfo
{
    public string Version { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Name { get; set; } = "";
    public string Notes { get; set; } = "";
    public string PageUrl { get; set; } = "";
    public List<LauncherReleaseAsset> Assets { get; set; } = new();
}

public sealed class LauncherUpdateCheckResult
{
    public bool Available { get; set; }
    public LauncherReleaseInfo Release { get; set; }
    public string Message { get; set; } = "";
}

public sealed class LauncherStageResult
{
    public bool Ok { get; set; }
    public bool IsAppImage { get; set; }
    public string Error { get; set; } = "";
    public string StagingDirectory { get; set; } = "";
    public string PayloadDirectory { get; set; } = "";
    public string ArchivePath { get; set; } = "";
    public string AppImagePath { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public LauncherReleaseInfo Release { get; set; }
}

public static class LauncherUpdateService
{
    private const string DllName = "OptimizerGLLauncher.dll";
    private const string DefaultFeedUrl = "https://api.github.com/repos/Nahu06/OptimizerGL/releases/latest";
    private const long MaxExtractBytes = 1024L * 1024L * 1024L;
    private const int MaxExtractEntries = 20000;
    private static readonly HttpClient Client = CreateClient();
    private static readonly Regex Sha256Pattern = new(@"[a-fA-F0-9]{64}", RegexOptions.Compiled);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("OptimizerGL-Launcher/" + CurrentVersion);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static string CurrentVersion
    {
        get
        {
            string info = typeof(LauncherUpdateService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (string.IsNullOrWhiteSpace(info))
            {
                info = typeof(LauncherUpdateService).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
            }
            int plus = info.IndexOf('+');
            if (plus >= 0)
            {
                info = info[..plus];
            }
            return string.IsNullOrWhiteSpace(info) ? "0.1.0" : info.Trim();
        }
    }

    public static string FeedUrl
    {
        get
        {
            string configured = Environment.GetEnvironmentVariable("OPTIMIZERGL_UPDATE_FEED_URL");
            return string.IsNullOrWhiteSpace(configured) ? DefaultFeedUrl : configured.Trim();
        }
    }

    public static bool IsAppImage => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("APPIMAGE"));

    public static string AppImageFile
    {
        get
        {
            string path = (Environment.GetEnvironmentVariable("APPIMAGE") ?? "").Trim();
            return string.IsNullOrWhiteSpace(path) ? "" : Path.GetFullPath(path);
        }
    }

    public static string NormalizeVersion(string tag)
    {
        string value = (tag ?? "").Trim();
        if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            value = value[1..];
        }
        return value.Trim();
    }

    public static int CompareVersions(string left, string right)
    {
        ParsedVersion a = ParseVersion(left);
        ParsedVersion b = ParseVersion(right);
        int count = Math.Max(a.Numbers.Length, b.Numbers.Length);
        for (int i = 0; i < count; i++)
        {
            int av = i < a.Numbers.Length ? a.Numbers[i] : 0;
            int bv = i < b.Numbers.Length ? b.Numbers[i] : 0;
            if (av != bv)
            {
                return av < bv ? -1 : 1;
            }
        }
        bool aPre = !string.IsNullOrEmpty(a.Prerelease);
        bool bPre = !string.IsNullOrEmpty(b.Prerelease);
        if (!aPre && !bPre)
        {
            return 0;
        }
        if (!aPre)
        {
            return 1;
        }
        if (!bPre)
        {
            return -1;
        }
        return Math.Sign(string.Compare(a.Prerelease, b.Prerelease, StringComparison.OrdinalIgnoreCase));
    }

    public static async Task<LauncherUpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        string feed = FeedUrl;
        using HttpResponseMessage response = await Client.GetAsync(feed, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new LauncherUpdateCheckResult { Available = false, Message = "Todavía no hay releases públicas de OptimizerGL en GitHub." };
        }
        if (response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new InvalidOperationException("GitHub limitó temporalmente las consultas de actualización. Probá más tarde.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"GitHub respondió {(int)response.StatusCode} al consultar actualizaciones.");
        }
        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        LauncherReleaseInfo release = ParseRelease(json);
        if (string.IsNullOrWhiteSpace(release.Version))
        {
            return new LauncherUpdateCheckResult { Available = false, Message = "La última release no tiene una versión válida." };
        }
        int comparison = CompareVersions(release.Version, CurrentVersion);
        if (comparison <= 0)
        {
            return new LauncherUpdateCheckResult { Available = false, Message = $"Ya tenés la última versión del launcher ({CurrentVersion})." };
        }
        return new LauncherUpdateCheckResult
        {
            Available = true,
            Release = release,
            Message = $"Versión {release.Version} disponible (actual {CurrentVersion})."
        };
    }

    public static LauncherReleaseInfo ParseRelease(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        var release = new LauncherReleaseInfo
        {
            Tag = GetString(root, "tag_name"),
            Name = GetString(root, "name"),
            Notes = GetString(root, "body"),
            PageUrl = GetString(root, "html_url")
        };
        release.Version = NormalizeVersion(release.Tag);
        if (root.TryGetProperty("assets", out JsonElement assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement element in assets.EnumerateArray())
            {
                var asset = new LauncherReleaseAsset
                {
                    Name = GetString(element, "name"),
                    DownloadUrl = GetString(element, "browser_download_url"),
                    Size = GetLong(element, "size"),
                    Digest = GetString(element, "digest")
                };
                if (!string.IsNullOrWhiteSpace(asset.Name) && !string.IsNullOrWhiteSpace(asset.DownloadUrl))
                {
                    release.Assets.Add(asset);
                }
            }
        }
        return release;
    }

    public static LauncherReleaseAsset SelectAsset(LauncherReleaseInfo release)
    {
        if (release is null || release.Assets is null)
        {
            throw new InvalidOperationException("La release no incluye archivos para descargar.");
        }
        if (IsAppImage)
        {
            List<LauncherReleaseAsset> appImages = release.Assets
                .Where(asset => IsAppImageAsset(asset.Name))
                .OrderBy(asset => asset.Name.StartsWith("OptimizerGL-", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(asset => asset.Name.Length)
                .ToList();
            if (appImages.Count == 0)
            {
                throw new InvalidOperationException("La release no incluye un AppImage OptimizerGL-<versión>-x86_64.AppImage.");
            }
            return appImages[0];
        }
        if (OperatingSystem.IsWindows())
        {
            LauncherReleaseAsset windowsPackage = release.Assets
                .Where(asset => IsSupportedArchive(asset.Name) && asset.Name.Contains("win-x64", StringComparison.OrdinalIgnoreCase))
                .OrderBy(asset => asset.Name.Length)
                .FirstOrDefault();
            if (windowsPackage is not null)
            {
                return windowsPackage;
            }
        }
        List<LauncherReleaseAsset> candidates = release.Assets
            .Where(asset => IsSupportedArchive(asset.Name) && asset.Name.Contains("launcher", StringComparison.OrdinalIgnoreCase))
            .OrderBy(asset => asset.Name.StartsWith("OptimizerGL-launcher", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(asset => ExtensionRank(asset.Name))
            .ThenBy(asset => asset.Name.Length)
            .ToList();
        if (candidates.Count == 0)
        {
            throw new InvalidOperationException("La release no incluye un paquete OptimizerGL-launcher-<versión>.zip o .tar.gz.");
        }
        return candidates[0];
    }

    public static async Task<LauncherStageResult> DownloadAndStageAsync(LauncherReleaseInfo release, Action<string> log, CancellationToken cancellationToken = default)
    {
        var result = new LauncherStageResult { Release = release };
        try
        {
            LauncherReleaseAsset asset = SelectAsset(release);
            string sha256 = await ResolveSha256Async(release, asset, cancellationToken);
            string safeVersion = SanitizePathPart(release.Version);
            string updateRoot = Path.Combine(LauncherPaths.UpdatesDir, $"{safeVersion}-{DateTime.Now:yyyyMMdd-HHmmss}");
            string downloadDir = Path.Combine(updateRoot, "download");
            string stagingDir = Path.Combine(updateRoot, "stage");
            Directory.CreateDirectory(downloadDir);
            string fileName = Path.GetFileName(asset.Name);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = "launcher-update.zip";
            }
            string archivePath = Path.Combine(downloadDir, fileName);
            log?.Invoke($"[update] descargando {asset.Name}");
            using (HttpResponseMessage response = await Client.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
            {
                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException($"La descarga de la actualización respondió {(int)response.StatusCode}.");
                }
                await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using FileStream output = File.Create(archivePath);
                await input.CopyToAsync(output, cancellationToken);
            }
            string actualHash;
            await using (FileStream hashInput = File.OpenRead(archivePath))
            {
                actualHash = Convert.ToHexString(await SHA256.HashDataAsync(hashInput, cancellationToken)).ToLowerInvariant();
            }
            if (!string.Equals(actualHash, sha256, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Delete(archivePath);
                }
                catch
                {
                }
                throw new InvalidOperationException("El SHA-256 del paquete descargado no coincide con el publicado en la release.");
            }
            log?.Invoke($"[update] SHA-256 verificado: {actualHash}");
            if (IsAppImage)
            {
                ValidateAppImageFile(archivePath);
                MakeExecutable(archivePath);
                result.Ok = true;
                result.IsAppImage = true;
                result.ArchivePath = archivePath;
                result.AppImagePath = archivePath;
                result.Sha256 = actualHash;
                log?.Invoke($"[update] AppImage verificado en {archivePath}");
                return result;
            }
            Directory.CreateDirectory(stagingDir);
            log?.Invoke("[update] extrayendo paquete");
            ExtractArchive(archivePath, stagingDir);
            string payload = FindPayloadRoot(stagingDir);
            result.Ok = true;
            result.ArchivePath = archivePath;
            result.StagingDirectory = stagingDir;
            result.PayloadDirectory = payload;
            result.Sha256 = actualHash;
            log?.Invoke($"[update] paquete listo en {payload}");
            return result;
        }
        catch (Exception exception)
        {
            result.Ok = false;
            result.Error = exception.Message;
            return result;
        }
    }

    public static void ExtractArchive(string archivePath, string destinationDir)
    {
        string destinationFull = Path.GetFullPath(destinationDir);
        Directory.CreateDirectory(destinationFull);
        long totalBytes = 0;
        int entryCount = 0;
        string lower = archivePath.ToLowerInvariant();
        if (lower.EndsWith(".zip", StringComparison.Ordinal))
        {
            using ZipArchive archive = ZipFile.OpenRead(archivePath);
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (++entryCount > MaxExtractEntries)
                {
                    throw new InvalidOperationException("El paquete contiene demasiados archivos.");
                }
                string full = ResolveSafeArchivePath(destinationFull, entry.FullName);
                if (full is null)
                {
                    continue;
                }
                if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(full);
                    continue;
                }
                if (entry.Length > MaxExtractBytes - totalBytes)
                {
                    throw new InvalidOperationException("El paquete descomprimido supera el tamaño máximo permitido.");
                }
                EnsureParentDirectory(full);
                using Stream input = entry.Open();
                using FileStream output = File.Create(full);
                CopyWithLimit(input, output, ref totalBytes);
            }
            return;
        }
        if (lower.EndsWith(".tar.gz", StringComparison.Ordinal) || lower.EndsWith(".tgz", StringComparison.Ordinal))
        {
            using FileStream file = File.OpenRead(archivePath);
            using GZipStream gzip = new(file, CompressionMode.Decompress);
            using TarReader reader = new(gzip);
            TarEntry entry;
            while ((entry = reader.GetNextEntry()) is not null)
            {
                if (++entryCount > MaxExtractEntries)
                {
                    throw new InvalidOperationException("El paquete contiene demasiados archivos.");
                }
                string full = ResolveSafeArchivePath(destinationFull, entry.Name);
                if (full is null)
                {
                    continue;
                }
                if (entry.EntryType == TarEntryType.Directory)
                {
                    Directory.CreateDirectory(full);
                    continue;
                }
                if (entry.EntryType != TarEntryType.RegularFile && entry.EntryType != TarEntryType.V7RegularFile)
                {
                    continue;
                }
                EnsureParentDirectory(full);
                using Stream input = entry.DataStream ?? Stream.Null;
                using FileStream output = File.Create(full);
                CopyWithLimit(input, output, ref totalBytes);
                if (!OperatingSystem.IsWindows())
                {
                    bool executable = (entry.Mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
                    if (executable)
                    {
                        try
                        {
                            UnixFileMode mode = File.GetUnixFileMode(full);
                            mode |= UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
                            File.SetUnixFileMode(full, mode);
                        }
                        catch
                        {
                        }
                    }
                }
            }
            return;
        }
        throw new InvalidOperationException("Formato de paquete de actualización no soportado (se espera .zip o .tar.gz).");
    }

    public static string FindPayloadRoot(string stagingDirectory)
    {
        string stageFull = Path.GetFullPath(stagingDirectory);
        if (File.Exists(Path.Combine(stageFull, DllName)))
        {
            return stageFull;
        }
        foreach (string dir in Directory.EnumerateDirectories(stageFull))
        {
            if (File.Exists(Path.Combine(dir, DllName)))
            {
                return dir;
            }
        }
        foreach (string dir in Directory.EnumerateDirectories(stageFull, "*", SearchOption.AllDirectories))
        {
            if (File.Exists(Path.Combine(dir, DllName)))
            {
                return dir;
            }
        }
        throw new InvalidOperationException($"El paquete de actualización no contiene {DllName}.");
    }

    public static string StartApplyOnExit(LauncherStageResult staged, int processId)
    {
        if (staged is null || !staged.Ok)
        {
            return "No hay una actualización preparada para aplicar.";
        }
        if (OperatingSystem.IsWindows())
        {
            return StartWindowsApply(staged, processId);
        }
        if (!OperatingSystem.IsLinux())
        {
            return "La aplicación automática de actualizaciones está implementada para Linux y Windows; el paquete quedó preparado en data/updates.";
        }
        string bash = File.Exists("/bin/bash") ? "/bin/bash" : "/bin/sh";
        string version = SanitizePathPart(staged.Release?.Version ?? "update");
        string script = Path.Combine(LauncherPaths.UpdatesDir, "apply-update.sh");
        if (staged.IsAppImage)
        {
            string appImage = AppImageFile;
            if (string.IsNullOrWhiteSpace(appImage))
            {
                return "No se encontró la ruta del AppImage en ejecución (APPIMAGE).";
            }
            if (!File.Exists(appImage))
            {
                return $"No se encontró el AppImage en ejecución: {appImage}";
            }
            if (string.IsNullOrWhiteSpace(staged.AppImagePath) || !File.Exists(staged.AppImagePath))
            {
                return "No hay un AppImage descargado listo para aplicar.";
            }
            string appBackup = Path.Combine(LauncherPaths.UpdatesDir, "backups", $"{version}-{DateTime.Now:yyyyMMdd-HHmmss}.AppImage");
            try
            {
                PrepareUpdateDirectory(script, AppImageApplyScriptContent);
                StartScriptProcess(bash, script, new[]
                {
                    processId.ToString(),
                    appImage,
                    staged.AppImagePath,
                    appBackup,
                    LauncherPaths.UpdateLogFile,
                    LauncherPaths.Root
                });
                return null;
            }
            catch (Exception exception)
            {
                return exception.Message;
            }
        }
        if (string.IsNullOrWhiteSpace(staged.PayloadDirectory) || !Directory.Exists(staged.PayloadDirectory))
        {
            return "No hay una actualización preparada para aplicar.";
        }
        string target = LauncherPaths.LauncherInstallDir;
        if (!File.Exists(Path.Combine(target, DllName)))
        {
            return $"No se encontró {DllName} en el directorio de instalación del launcher ({target}).";
        }
        string backup = Path.Combine(LauncherPaths.UpdatesDir, "backups", $"{version}-{DateTime.Now:yyyyMMdd-HHmmss}");
        try
        {
            PrepareUpdateDirectory(script, ApplyScriptContent);
            StartScriptProcess(bash, script, new[]
            {
                processId.ToString(),
                target,
                staged.PayloadDirectory,
                backup,
                LauncherPaths.UpdateLogFile,
                LauncherPaths.FindDotnet(),
                DllName,
                LauncherPaths.Root
            });
            return null;
        }
        catch (Exception exception)
        {
            return exception.Message;
        }
    }

    private static string StartWindowsApply(LauncherStageResult staged, int processId)
    {
        if (staged.IsAppImage)
        {
            return "Este paquete no se actualiza como AppImage en Windows; el paquete quedó preparado en data/updates.";
        }
        if (string.IsNullOrWhiteSpace(staged.PayloadDirectory) || !Directory.Exists(staged.PayloadDirectory))
        {
            return "No hay una actualización preparada para aplicar.";
        }
        string target = LauncherPaths.LauncherInstallDir;
        if (!File.Exists(Path.Combine(target, "OptimizerGLLauncher.exe")) && !File.Exists(Path.Combine(target, DllName)))
        {
            return $"No se encontró el launcher en el directorio de instalación ({target}).";
        }
        string version = SanitizePathPart(staged.Release?.Version ?? "update");
        string backup = Path.Combine(LauncherPaths.UpdatesDir, "backups", $"{version}-{DateTime.Now:yyyyMMdd-HHmmss}");
        string script = Path.Combine(LauncherPaths.UpdatesDir, "apply-update.cmd");
        try
        {
            PrepareUpdateDirectory(script, WindowsApplyScriptContent);
            var info = new ProcessStartInfo
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = LauncherPaths.Root,
                FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe")
            };
            info.ArgumentList.Add("/c");
            info.ArgumentList.Add(script);
            info.ArgumentList.Add(processId.ToString());
            info.ArgumentList.Add(target);
            info.ArgumentList.Add(staged.PayloadDirectory);
            info.ArgumentList.Add(backup);
            info.ArgumentList.Add(LauncherPaths.UpdateLogFile);
            info.ArgumentList.Add(LauncherPaths.Root);
            Process process = Process.Start(info);
            if (process is null)
            {
                throw new InvalidOperationException("No se pudo iniciar el proceso que aplica la actualización.");
            }
            return null;
        }
        catch (Exception exception)
        {
            return exception.Message;
        }
    }

    private static void PrepareUpdateDirectory(string scriptPath, string scriptContent)
    {
        Directory.CreateDirectory(LauncherPaths.UpdatesDir);
        string logParent = Path.GetDirectoryName(LauncherPaths.UpdateLogFile);
        if (!string.IsNullOrEmpty(logParent))
        {
            Directory.CreateDirectory(logParent);
        }
        File.WriteAllText(scriptPath, scriptContent);
    }

    private static void StartScriptProcess(string bash, string script, string[] arguments)
    {
        var info = new ProcessStartInfo
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = LauncherPaths.Root
        };
        string setsid = File.Exists("/usr/bin/setsid") ? "/usr/bin/setsid" : (File.Exists("/bin/setsid") ? "/bin/setsid" : null);
        if (setsid is not null)
        {
            info.FileName = setsid;
            info.ArgumentList.Add("-f");
        }
        else
        {
            info.FileName = bash;
        }
        info.ArgumentList.Add(bash);
        info.ArgumentList.Add(script);
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }
        Process process = Process.Start(info);
        if (process is null)
        {
            throw new InvalidOperationException("No se pudo iniciar el proceso que aplica la actualización.");
        }
    }

    private static bool IsAppImageAsset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }
        string lower = name.ToLowerInvariant();
        if (!lower.EndsWith(".appimage", StringComparison.Ordinal))
        {
            return false;
        }
        return lower.Contains("optimizergl", StringComparison.Ordinal);
    }

    private static void ValidateAppImageFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        Span<byte> magic = stackalloc byte[4];
        if (stream.Read(magic) < 4 || magic[0] != 0x7f || magic[1] != (byte)'E' || magic[2] != (byte)'L' || magic[3] != (byte)'F')
        {
            throw new InvalidOperationException("El archivo descargado no parece un AppImage válido.");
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

    private static async Task<string> ResolveSha256Async(LauncherReleaseInfo release, LauncherReleaseAsset asset, CancellationToken cancellationToken)
    {
        string digest = (asset.Digest ?? "").Trim();
        if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            string hex = digest[7..].Trim().ToLowerInvariant();
            if (IsSha256Hex(hex))
            {
                return hex;
            }
        }
        LauncherReleaseAsset sumAsset = release.Assets.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, asset.Name + ".sha256", StringComparison.OrdinalIgnoreCase)
            || string.Equals(candidate.Name, asset.Name + ".sha256.txt", StringComparison.OrdinalIgnoreCase));
        if (sumAsset is not null)
        {
            using HttpResponseMessage response = await Client.GetAsync(sumAsset.DownloadUrl, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"No se pudo descargar el SHA-256 de la release ({(int)response.StatusCode}).");
            }
            string text = await response.Content.ReadAsStringAsync(cancellationToken);
            Match match = Sha256Pattern.Match(text);
            if (match.Success)
            {
                return match.Value.ToLowerInvariant();
            }
        }
        throw new InvalidOperationException("La release no publica un SHA-256 verificable para el paquete del launcher; por seguridad no se aplica automáticamente.");
    }

    private static bool IsSupportedArchive(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }
        string lower = name.ToLowerInvariant();
        if (lower.EndsWith(".sha256", StringComparison.Ordinal) || lower.EndsWith(".sha256.txt", StringComparison.Ordinal))
        {
            return false;
        }
        return lower.EndsWith(".zip", StringComparison.Ordinal)
            || lower.EndsWith(".tar.gz", StringComparison.Ordinal)
            || lower.EndsWith(".tgz", StringComparison.Ordinal);
    }

    private static int ExtensionRank(string name)
    {
        string lower = name.ToLowerInvariant();
        if (lower.EndsWith(".zip", StringComparison.Ordinal))
        {
            return 0;
        }
        if (lower.EndsWith(".tar.gz", StringComparison.Ordinal))
        {
            return 1;
        }
        return 2;
    }

    private static bool IsSha256Hex(string value)
    {
        return value.Length == 64 && value.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));
    }

    private static string SanitizePathPart(string value)
    {
        string input = string.IsNullOrWhiteSpace(value) ? "update" : value.Trim();
        var chars = input.Select(c => char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '_').ToArray();
        string result = new(chars);
        return string.IsNullOrWhiteSpace(result) || result == "." || result == ".." ? "update" : result;
    }

    private static string ResolveSafeArchivePath(string destinationFull, string rawName)
    {
        string name = (rawName ?? "").Replace('\\', '/');
        while (name.StartsWith("./", StringComparison.Ordinal))
        {
            name = name[2..];
        }
        if (string.IsNullOrWhiteSpace(name) || name == ".")
        {
            return null;
        }
        if (name.StartsWith("/", StringComparison.Ordinal) || name.Contains(':'))
        {
            throw new InvalidOperationException($"Ruta insegura en el paquete de actualización: {rawName}");
        }
        string[] segments = name.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment == ".."))
        {
            throw new InvalidOperationException($"Ruta insegura en el paquete de actualización: {rawName}");
        }
        string full = Path.GetFullPath(Path.Combine(destinationFull, name));
        if (!LauncherPaths.IsInside(destinationFull, full))
        {
            throw new InvalidOperationException($"Ruta insegura en el paquete de actualización: {rawName}");
        }
        return full;
    }

    private static void EnsureParentDirectory(string path)
    {
        string parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }
    }

    private static void CopyWithLimit(Stream input, Stream output, ref long totalBytes)
    {
        byte[] buffer = new byte[81920];
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            totalBytes += read;
            if (totalBytes > MaxExtractBytes)
            {
                throw new InvalidOperationException("El paquete descomprimido supera el tamaño máximo permitido.");
            }
            output.Write(buffer, 0, read);
        }
    }

    private static ParsedVersion ParseVersion(string raw)
    {
        string value = NormalizeVersion(raw);
        int plus = value.IndexOf('+');
        if (plus >= 0)
        {
            value = value[..plus];
        }
        string prerelease = "";
        int dash = value.IndexOf('-');
        if (dash >= 0)
        {
            prerelease = value[(dash + 1)..];
            value = value[..dash];
        }
        var numbers = new List<int>();
        foreach (string part in value.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            string digits = new(part.TakeWhile(c => c >= '0' && c <= '9').ToArray());
            numbers.Add(int.TryParse(digits, out int parsed) ? parsed : 0);
        }
        if (numbers.Count == 0)
        {
            numbers.Add(0);
        }
        return new ParsedVersion { Numbers = numbers.ToArray(), Prerelease = prerelease };
    }

    private static string GetString(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out JsonElement value))
        {
            if (value.ValueKind == JsonValueKind.String)
            {
                return value.GetString() ?? "";
            }
            if (value.ValueKind == JsonValueKind.Number)
            {
                return value.GetRawText();
            }
        }
        return "";
    }

    private static long GetLong(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number))
        {
            return number;
        }
        return 0;
    }

    private sealed class ParsedVersion
    {
        public int[] Numbers { get; set; } = Array.Empty<int>();
        public string Prerelease { get; set; } = "";
    }

    private const string ApplyScriptContent = """
        #!/bin/bash
        set -u
        PID="$1"
        TARGET="$2"
        STAGE="$3"
        BACKUP="$4"
        LOG="$5"
        DOTNET="$6"
        DLL="$7"
        ROOT="$8"
        trap '' HUP
        while kill -0 "$PID" 2>/dev/null; do sleep 0.2; done
        exec >>"$LOG" 2>&1
        echo "[update] launcher cerrado; aplicando actualización"
        mkdir -p "$(dirname "$BACKUP")"
        rm -rf "$BACKUP"
        if [ -d "$TARGET" ]; then
          if ! cp -a "$TARGET" "$BACKUP"; then
            echo "[update][error] no se pudo crear el respaldo"
            exit 1
          fi
        fi
        NEW="$TARGET.optimizergl-new"
        OLD="$TARGET.optimizergl-old"
        rm -rf "$NEW" "$OLD"
        mkdir -p "$NEW"
        if ! cp -a "$STAGE"/. "$NEW"/; then
          echo "[update][error] no se pudieron copiar los archivos nuevos"
          rm -rf "$NEW"
          exit 1
        fi
        if [ -d "$TARGET" ]; then
          if ! mv "$TARGET" "$OLD"; then
            echo "[update][error] no se pudo mover el directorio actual"
            rm -rf "$NEW"
            exit 1
          fi
        fi
        if ! mv "$NEW" "$TARGET"; then
          echo "[update][error] no se pudo activar la nueva versión; restaurando"
          if [ -d "$OLD" ]; then
            mv "$OLD" "$TARGET"
          fi
          rm -rf "$NEW"
          exit 1
        fi
        rm -rf "$OLD"
        rm -rf "$STAGE"
        echo "[update] actualización aplicada en $TARGET"
        if [ -n "$DOTNET" ] && [ -f "$TARGET/$DLL" ]; then
          export OPTIMIZERGL_PORTABLE_ROOT="$ROOT"
          if command -v setsid >/dev/null 2>&1; then
            setsid "$DOTNET" "$TARGET/$DLL" </dev/null >>"$LOG" 2>&1 &
          else
            nohup "$DOTNET" "$TARGET/$DLL" </dev/null >>"$LOG" 2>&1 &
          fi
          echo "[update] launcher reiniciado"
        fi
        exit 0
        """;

    private const string WindowsApplyScriptContent = """
        @echo off
        set "PID=%~1"
        set "TARGET=%~2"
        set "PAYLOAD=%~3"
        set "BACKUP=%~4"
        set "LOG=%~5"
        set "ROOT=%~6"
        :waitloop
        tasklist /FI "PID eq %PID%" 2>nul | findstr /C:"%PID%" >nul
        if %ERRORLEVEL%==0 (
          timeout /t 1 /nobreak >nul
          goto waitloop
        )
        >>"%LOG%" echo [update] launcher cerrado; aplicando actualizacion
        if not exist "%BACKUP%" mkdir "%BACKUP%"
        robocopy "%TARGET%" "%BACKUP%" /E /XD data config assets Saves >>"%LOG%" 2>&1
        if %ERRORLEVEL% GEQ 8 echo [update][error] no se pudo crear el respaldo >>"%LOG%" & exit /b 1
        robocopy "%PAYLOAD%" "%TARGET%" /E >>"%LOG%" 2>&1
        if %ERRORLEVEL% GEQ 8 echo [update][error] no se pudieron copiar los archivos nuevos >>"%LOG%" & exit /b 1
        rmdir /s /q "%PAYLOAD%" >>"%LOG%" 2>&1
        echo [update] actualizacion aplicada en %TARGET% >>"%LOG%"
        set "OPTIMIZERGL_PORTABLE_ROOT=%ROOT%"
        start "" "%TARGET%\OptimizerGLLauncher.exe"
        exit /b 0
        """;

    private const string AppImageApplyScriptContent = """
        #!/bin/bash
        set -u
        PID="$1"
        TARGET="$2"
        NEWFILE="$3"
        BACKUP="$4"
        LOG="$5"
        ROOT="$6"
        trap '' HUP
        while kill -0 "$PID" 2>/dev/null; do sleep 0.2; done
        exec >>"$LOG" 2>&1
        echo "[update] launcher cerrado; aplicando actualización de AppImage"
        mkdir -p "$(dirname "$BACKUP")"
        if ! cp -p "$TARGET" "$BACKUP"; then
          echo "[update][error] no se pudo crear el respaldo del AppImage"
          exit 1
        fi
        TMP="$TARGET.optimizergl-new"
        rm -f "$TMP"
        if ! cp -f "$NEWFILE" "$TMP"; then
          echo "[update][error] no se pudo copiar el AppImage nuevo"
          rm -f "$TMP"
          exit 1
        fi
        chmod +x "$TMP" 2>/dev/null || true
        if ! mv -f "$TMP" "$TARGET"; then
          echo "[update][error] no se pudo reemplazar el AppImage; el original queda intacto"
          rm -f "$TMP"
          exit 1
        fi
        rm -f "$NEWFILE"
        echo "[update] AppImage actualizado en $TARGET (respaldo en $BACKUP)"
        export OPTIMIZERGL_PORTABLE_ROOT="$ROOT"
        if command -v setsid >/dev/null 2>&1; then
          setsid "$TARGET" </dev/null >>"$LOG" 2>&1 &
        else
          nohup "$TARGET" </dev/null >>"$LOG" 2>&1 &
        fi
        echo "[update] launcher reiniciado"
        exit 0
        """;
}
