using System.IO.Compression;
using System.Text.Json;
using OptimizerGL.Compat;

namespace OptimizerGL.Launcher;

public static class SelfTest
{
    public static int Run()
    {
        LauncherPaths.Initialize();
        Console.WriteLine($"root={LauncherPaths.Root}");
        Console.WriteLine($"engine={(LauncherPaths.FindEngineDll() ?? "(no compilado)")}");
        Console.WriteLine($"extractor={(LauncherPaths.FindExtractorDll() ?? "(no compilado)")}");
        int failures = 0;
        void Check(string name, bool condition)
        {
            Console.WriteLine($"{(condition ? "OK" : "FAIL")} {name}");
            if (!condition)
            {
                failures++;
            }
        }
        Check("version verificada", VersionCatalog.Classify("1.7.5028 rev893").Status == VersionStatus.Verified);
        Check("version nueva 1.7", VersionCatalog.Classify("1.7.5029 rev999").Status == VersionStatus.Untested);
        Check("version 1.6 incompatible", VersionCatalog.Classify("1.6.4871 rev586").Status == VersionStatus.Incompatible);
        Check("version 1.8 en desarrollo", VersionCatalog.Classify("1.8.0").Status == VersionStatus.InDevelopment);
        Check("version beta en desarrollo", VersionCatalog.Classify("1.8.0 beta").Status == VersionStatus.InDevelopment);
        Check("workshop url", SteamWorkshopClient.ExtractWorkshopId("https://steamcommunity.com/sharedfiles/filedetails/?id=818773962") == "818773962");
        Check("workshop id", SteamWorkshopClient.ExtractWorkshopId("818773962") == "818773962");
        Check("launcher version compare", LauncherUpdateService.CompareVersions("v0.2.0", "0.1.0") > 0 && LauncherUpdateService.CompareVersions("0.1.0", "v0.1.0") == 0 && LauncherUpdateService.CompareVersions("0.1.0-beta", "0.1.0") < 0);
        Check("workshop folder name", ModUpdateService.IsWorkshopFolderName("818773962") && !ModUpdateService.IsWorkshopFolderName("MiMod") && !ModUpdateService.IsWorkshopFolderName(".."));
        var analyzeConfig = new LauncherConfig();
        analyzeConfig.ModUpdateSeen["100"] = 100;
        analyzeConfig.ModUpdateSeen["200"] = 100;
        analyzeConfig.ModUpdateSeen["300"] = 300;
        analyzeConfig.ModUpdateIgnored["200"] = 200;
        var workshopDetails = new List<WorkshopItem>
        {
            new() { Id = "100", Title = "Mod Actualizable", TimeUpdated = 200 },
            new() { Id = "200", Title = "Mod Ignorado", TimeUpdated = 200 },
            new() { Id = "300", Title = "Mod Al día", TimeUpdated = 300 }
        };
        ModUpdateAnalysis analysis = ModUpdateService.Analyze(new[] { "100", "200", "300" }, workshopDetails, analyzeConfig);
        Check("mod updates pending/ignored", analysis.Pending.Count == 1 && analysis.Pending[0].Id == "100" && analysis.IgnoredCount == 1);
        ModUpdateAnalysis baselineAnalysis = ModUpdateService.Analyze(new[] { "999" }, new List<WorkshopItem> { new() { Id = "999", Title = "Nuevo", TimeUpdated = 500 } }, analyzeConfig);
        Check("mod updates baseline", baselineAnalysis.Pending.Count == 0 && baselineAnalysis.BaselineCount == 1 && analyzeConfig.ModUpdateSeen["999"] == 500);
        ModUpdateService.MarkIgnored(analyzeConfig, "100", 200);
        Check("mod updates ignore", ModUpdateService.Analyze(new[] { "100" }, workshopDetails, analyzeConfig).Pending.Count == 0);
        ModUpdateService.MarkUpdated(analyzeConfig, "100", 200);
        ModUpdateService.MarkUpdated(analyzeConfig, "300", 400);
        Check("mod updates mark updated", analyzeConfig.ModUpdateSeen["300"] == 400 && !analyzeConfig.ModUpdateIgnored.ContainsKey("100"));
        var release = new LauncherReleaseInfo
        {
            Version = "0.2.0",
            Assets = new List<LauncherReleaseAsset>
            {
                new() { Name = "OptimizerGL-launcher-0.2.0.zip.sha256", DownloadUrl = "https://example.invalid/sha" },
                new() { Name = "OptimizerGL-launcher-0.2.0.zip", DownloadUrl = "https://example.invalid/zip" },
                new() { Name = "OptimizerGL-0.2.0-x86_64.AppImage.sha256", DownloadUrl = "https://example.invalid/appsha" },
                new() { Name = "OptimizerGL-0.2.0-x86_64.AppImage", DownloadUrl = "https://example.invalid/appimage" }
            }
        };
        string expectedAsset = LauncherUpdateService.IsAppImage ? "OptimizerGL-0.2.0-x86_64.AppImage" : "OptimizerGL-launcher-0.2.0.zip";
        Check("update asset selection", LauncherUpdateService.SelectAsset(release).Name == expectedAsset);
        string temp = Path.Combine(Path.GetTempPath(), $"optimizergl-launcher-selftest-{Environment.ProcessId}");
        try
        {
            string modDir = Path.Combine(temp, "Mods", "12345", "About");
            Directory.CreateDirectory(modDir);
            File.WriteAllText(Path.Combine(modDir, "About.xml"), "<ModMetaData><name>Mod de Prueba</name><packageId>prueba.mod</packageId><modVersion>1.2.3</modVersion><authors><li>Nahu06</li></authors></ModMetaData>");
            List<InstalledModInfo> installed = ModsManager.ScanInstalled(Path.Combine(temp, "Mods"));
            Check("scan mods", installed.Count == 1 && installed[0].Name == "Mod de Prueba" && installed[0].PackageId == "prueba.mod");
            string deleteError;
            Check("delete mod", ModsManager.DeleteMod(Path.Combine(temp, "Mods"), "12345", out deleteError) && !Directory.Exists(Path.Combine(temp, "Mods", "12345")));
            string outside = Path.Combine(temp, "outside");
            Directory.CreateDirectory(outside);
            Check("path safety", !LauncherPaths.IsInside(Path.Combine(temp, "Mods"), outside));
            string sourceOld = Path.Combine(temp, "source-old");
            string sourceNew = Path.Combine(temp, "source-new");
            string sourceBad = Path.Combine(temp, "source-bad");
            Directory.CreateDirectory(Path.Combine(sourceOld, "About"));
            Directory.CreateDirectory(Path.Combine(sourceNew, "About"));
            Directory.CreateDirectory(sourceBad);
            File.WriteAllText(Path.Combine(sourceOld, "About", "About.xml"), "<ModMetaData><name>Viejo</name></ModMetaData>");
            File.WriteAllText(Path.Combine(sourceNew, "About", "About.xml"), "<ModMetaData><name>Nuevo</name></ModMetaData>");
            File.WriteAllText(Path.Combine(sourceNew, "data.txt"), "nuevo");
            string atomicMods = Path.Combine(temp, "AtomicMods");
            string backupRoot = Path.Combine(temp, "backups");
            string installError;
            bool firstInstall = ModsManager.InstallFromDirectory(sourceOld, atomicMods, "777", backupRoot, _ => { }, out installError);
            bool secondInstall = ModsManager.InstallFromDirectory(sourceNew, atomicMods, "777", backupRoot, _ => { }, out installError);
            bool badInstall = ModsManager.InstallFromDirectory(sourceBad, atomicMods, "777", backupRoot, _ => { }, out installError);
            string finalAbout = File.ReadAllText(Path.Combine(atomicMods, "777", "About", "About.xml"));
            Check("atomic mod install and backup", firstInstall && secondInstall && !badInstall && finalAbout.Contains("Nuevo") && Directory.Exists(Path.Combine(backupRoot, "777")));
            string zipPath = Path.Combine(temp, "launcher-update.zip");
            string zipSource = Path.Combine(temp, "zip-source");
            Directory.CreateDirectory(zipSource);
            File.WriteAllText(Path.Combine(zipSource, "OptimizerGLLauncher.dll"), "fake-dll");
            File.WriteAllText(Path.Combine(zipSource, "extra.txt"), "extra");
            ZipFile.CreateFromDirectory(zipSource, zipPath);
            string extractDir = Path.Combine(temp, "extract");
            LauncherUpdateService.ExtractArchive(zipPath, extractDir);
            Check("launcher package extract", LauncherUpdateService.FindPayloadRoot(extractDir) == Path.GetFullPath(extractDir) && File.Exists(Path.Combine(extractDir, "OptimizerGLLauncher.dll")));
            string unsafeZip = Path.Combine(temp, "unsafe.zip");
            using (ZipArchive archive = ZipFile.Open(unsafeZip, ZipArchiveMode.Create))
            {
                ZipArchiveEntry entry = archive.CreateEntry("../evil.txt");
                using StreamWriter writer = new(entry.Open());
                writer.Write("bad");
            }
            bool unsafeRejected = false;
            try
            {
                LauncherUpdateService.ExtractArchive(unsafeZip, Path.Combine(temp, "unsafe-extract"));
            }
            catch (InvalidOperationException)
            {
                unsafeRejected = true;
            }
            Check("launcher package path safety", unsafeRejected && !File.Exists(Path.Combine(temp, "evil.txt")));
            Check("compat catalog fingerprint", CompatibilityCatalog.FindFingerprint(CompatibilityCatalog.SupportedGameVersion, CompatibilityCatalog.FullDlcFingerprint) is not null);
            string compatGame = Path.Combine(temp, "CompatGame");
            Directory.CreateDirectory(Path.Combine(compatGame, "Data", "Core"));
            File.WriteAllText(Path.Combine(compatGame, "Version.txt"), CompatibilityCatalog.SupportedGameVersion);
            File.WriteAllText(Path.Combine(compatGame, "Assembly-CSharp.dll"), "assembly");
            File.WriteAllText(Path.Combine(compatGame, "Assets.zip"), "corezip");
            GameLayout syntheticLayout = null;
            string layoutCode = null;
            string layoutError = null;
            bool layoutOk = GameLayout.TryInspect(compatGame, true, out syntheticLayout, out layoutCode, out layoutError);
            string compatAssets = Path.Combine(temp, "CompatAssets");
            Directory.CreateDirectory(Path.Combine(compatAssets, "textures"));
            File.WriteAllBytes(Path.Combine(compatAssets, "textures", "a.png"), new byte[] { 1, 2, 3 });
            string syntheticFingerprint = layoutOk ? "sha256:" + syntheticLayout.ComputeFingerprint() : "";
            var manifest = new CompatibilityManifest
            {
                Schema = CompatibilityCatalog.ManifestSchema,
                EngineVersion = CompatibilityCatalog.EngineVersion,
                ExtractorVersion = CompatibilityCatalog.ExtractorVersion,
                GameVersion = CompatibilityCatalog.SupportedGameVersion,
                GameFingerprint = syntheticFingerprint,
                Dlc = layoutOk ? syntheticLayout.Dlcs.ToList() : new List<string>(),
                MissingDlc = layoutOk ? syntheticLayout.MissingDlcs.ToList() : new List<string>(),
                Assets = AssetInventory.Compute(compatAssets)
            };
            var manifestOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
            File.WriteAllText(Path.Combine(compatAssets, "manifest.json"), JsonSerializer.Serialize(manifest, manifestOptions));
            var compatOptions = new CompatibilityValidationOptions { RequireCatalogFingerprint = false, FingerprintCheckEnabledOverride = true };
            CompatibilityCheckResult compatOk = CompatibilityValidator.Validate(compatGame, compatAssets, compatOptions);
            Check("compat validator ok", layoutOk && compatOk.Ok && compatOk.Code == "compat.ok" && !string.IsNullOrWhiteSpace(compatOk.CacheNamespace));
            CompatibilityCheckResult catalogRejected = CompatibilityValidator.Validate(compatGame, compatAssets, new CompatibilityValidationOptions { FingerprintCheckEnabledOverride = true });
            Check("compat unverified fingerprint rejected", !catalogRejected.Ok && catalogRejected.Code == "compat.fingerprint_unverified");
            string cacheA = CompatibilityValidator.BuildCacheNamespace(CompatibilityCatalog.SupportedGameVersion, syntheticFingerprint, "1", "0.1.0", 1);
            string cacheB = CompatibilityValidator.BuildCacheNamespace(CompatibilityCatalog.SupportedGameVersion, "sha256:" + new string('a', 64), "1", "0.1.0", 1);
            Check("cache namespace isolation", cacheA != cacheB);
            manifest.GameFingerprint = "sha256:" + new string('0', 64);
            File.WriteAllText(Path.Combine(compatAssets, "manifest.json"), JsonSerializer.Serialize(manifest, manifestOptions));
            CompatibilityCheckResult mismatch = CompatibilityValidator.Validate(compatGame, compatAssets, compatOptions);
            Check("compat fingerprint mismatch", !mismatch.Ok && mismatch.Code == "compat.fingerprint_mismatch");
            manifest.GameFingerprint = syntheticFingerprint;
            manifest.Schema = 99;
            File.WriteAllText(Path.Combine(compatAssets, "manifest.json"), JsonSerializer.Serialize(manifest, manifestOptions));
            CompatibilityCheckResult schemaBad = CompatibilityValidator.Validate(compatGame, compatAssets, compatOptions);
            Check("compat manifest schema", !schemaBad.Ok && schemaBad.Code == "compat.manifest_schema");
            File.Delete(Path.Combine(compatAssets, "manifest.json"));
            CompatibilityCheckResult manifestMissing = CompatibilityValidator.Validate(compatGame, compatAssets, compatOptions);
            Check("compat manifest missing", !manifestMissing.Ok && manifestMissing.Code == "compat.manifest_missing");
            File.WriteAllText(Path.Combine(compatGame, "Version.txt"), "1.6.4871 rev586");
            CompatibilityCheckResult unsupported = CompatibilityValidator.Validate(compatGame, compatAssets, compatOptions);
            Check("compat unsupported version", !unsupported.Ok && unsupported.Code == "compat.unsupported_version");
            if (LauncherPaths.FindEngineDll() is not null)
            {
                LaunchCommand command = EngineLauncher.BuildCommand(LauncherPaths.Root, "/tmp/RimWorld", LauncherPaths.AssetsDir, LauncherPaths.DataDir);
                int framesIndex = command.Arguments.IndexOf("--frames");
                bool unlimitedFrames = framesIndex >= 0 && framesIndex + 1 < command.Arguments.Count && command.Arguments[framesIndex + 1] == "2147483647";
                Check("launch command", command.Arguments.Contains("--portable") && command.Arguments.Contains("--game-dir") && command.Arguments.Contains("/tmp/RimWorld") && unlimitedFrames);
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine("FAIL exception " + exception);
            failures++;
        }
        finally
        {
            try
            {
                if (Directory.Exists(temp))
                {
                    Directory.Delete(temp, true);
                }
            }
            catch
            {
            }
        }
        Console.WriteLine(failures == 0 ? "selftest ok" : $"selftest con {failures} fallo(s)");
        return failures == 0 ? 0 : 1;
    }
}
