using System.Diagnostics;
using Avalonia;
using Path = System.IO.Path;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace OptimizerGL.Launcher;

public sealed partial class MainWindow : Window
{
    private readonly LauncherConfig config;
    private GameCopyStatus currentStatus;
    private bool extractorBusy;
    private int extractionRunId;
    private bool extractionCompleted;
    private bool modsBusy;
    private readonly List<string> logLines = new();

    private TextBox gameDirBox;
    private Button chooseGameButton;
    private Button refreshHomeButton;
    private Button extractButton;
    private Button playButton;
    private Ellipse homeVersionDot;
    private TextBlock homeVersionText;
    private TextBlock homeVersionNotes;
    private TextBlock homeAssetsText;
    private TextBlock homeStatusText;
    private ProgressBar extractionProgressBar;
    private TextBlock extractionProgressText;
    private TextBlock extractionErrorText;

    private Ellipse versionsSummaryDot;
    private TextBlock versionsSummaryText;
    private TextBlock versionsSummaryNotes;
    private StackPanel versionsListPanel;

    private TextBox modsDirBox;
    private Button chooseModsButton;
    private Button openModsButton;
    private Button useDefaultModsButton;
    private TextBlock steamCmdStatusText;
    private Button installSteamCmdButton;
    private TextBox searchBox;
    private Button searchModsButton;
    private Button openWorkshopButton;
    private TextBox workshopIdBox;
    private Button addIdButton;
    private TextBlock searchStatusText;
    private StackPanel searchResultsPanel;
    private TextBlock installedSummaryText;
    private StackPanel installedModsPanel;
    private Button refreshModsButton;
    private TextBlock modsStatusText;
    private TextBlock modsDirHintText;

    private TextBox settingsGameDirBox;
    private TextBox settingsModsDirBox;
    private TextBox settingsSteamCmdBox;
    private TextBox settingsSteamKeyBox;
    private Button saveSettingsButton;
    private TextBlock settingsStatusText;
    private CheckBox optAtlasCompressionBox;
    private CheckBox optBc7EncodeBox;
    private CheckBox optGpuAtlasBox;
    private CheckBox optAsyncJobsBox;
    private ComboBox optJobWorkersBox;
    private CheckBox optPlantBatchingBox;
    private CheckBox optCutoutBatchingBox;
    private CheckBox optTerrainBatchingBox;
    private CheckBox optPlantAlpha0Box;
    private CheckBox optStarsDiscardBox;
    private CheckBox optStarsMipBox;
    private CheckBox optTerrainEarlyBox;
    private CheckBox optAdditiveAlphaBox;
    private CheckBox optShaderFamilyBox;
    private ComboBox optMeshBufferModeBox;
    private CheckBox optRenderThreadBox;
    private CheckBox optTerrainBakeBox;
    private CheckBox optLightOverlayBakeBox;
    private CheckBox optBakeTilesBox;
    private CheckBox optWorldBatchBox;
    private CheckBox optTerrainCullingBox;
    private CheckBox optPlantQuadOnlyBox;
    private CheckBox optShadowOrderBox;
    private CheckBox optSkipCloudsBox;
    private CheckBox optSkipStarsBox;
    private CheckBox optDeferSkyboxBox;
    private CheckBox optWorldCullBox;
    private CheckBox optWorldShaderFastBox;
    private CheckBox optWorldShaderSpecializedBox;
    private CheckBox optMapShaderSpecBox;
    private CheckBox optFogBakeBox;
    private CheckBox optBakeTileLegacyBlendBox;
    private ComboBox optBakeTileSizeBox;
    private ComboBox optBakeTileWorldBox;
    private ComboBox optBakeTileMipsBox;
    private ComboBox optWorldCullFrontBox;
    private CheckBox optShaderCacheBox;
    private CheckBox optDdsTexturesBox;
    private CheckBox optTextLayoutCacheBox;
    private CheckBox optGenericTextureCompressionBox;
    private CheckBox optMultisampleBox;
    private CheckBox optAnisotropyBox;
    private Button bakeCacheButton;
    private bool bakeCacheBusy;

    private TextBox logBox;
    private Button clearLogButton;

    public MainWindow()
    {
        LauncherPaths.Initialize();
        config = LauncherConfig.Load();
        Title = "OptimizerGL";
        Width = 1120;
        Height = 790;
        MinWidth = 940;
        MinHeight = 640;
        Background = Ui.Brush(Ui.BackgroundHex);
        BuildLayout();
        LoadConfigIntoUi();
        AppendLog("[launcher] OptimizerGL Launcher iniciado");
        AppendLog($"[launcher] raíz portable: {LauncherPaths.Root}");
        RefreshAllStatus();
        RefreshSteamCmdStatus();
        _ = RefreshInstalledModsAsync();
        Opened += MainWindowOpened;
    }

    private void BuildLayout()
    {
        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "Inicio", Content = BuildHomeTab() });
        tabs.Items.Add(new TabItem { Header = "Versiones", Content = BuildVersionsTab() });
        tabs.Items.Add(new TabItem { Header = "Mods", Content = BuildModsTab() });
        tabs.Items.Add(new TabItem { Header = "Ajustes", Content = BuildSettingsTab() });
        tabs.Items.Add(new TabItem { Header = "Registro", Content = BuildLogTab() });

        var banner = new Border
        {
            Background = Ui.Brush(Ui.CardAltHex),
            BorderBrush = Ui.Brush(Ui.BorderHex),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 9),
            Child = Ui.Text(
                "OptimizerGL es un proyecto independiente y no oficial. \u201cPortions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.\u201d",
                11,
                Ui.MutedHex)
        };
        var root = new DockPanel();
        DockPanel.SetDock(banner, Dock.Top);
        root.Children.Add(banner);
        root.Children.Add(tabs);
        Content = root;
    }

    private void LoadConfigIntoUi()
    {
        gameDirBox.Text = config.GameDir ?? "";
        string modsDir = !string.IsNullOrWhiteSpace(config.ModsDir) ? config.ModsDir : LauncherPaths.DefaultModsDir(config.GameDir);
        modsDirBox.Text = modsDir ?? "";
        settingsGameDirBox.Text = gameDirBox.Text;
        settingsModsDirBox.Text = modsDirBox.Text;
        settingsSteamCmdBox.Text = config.SteamCmdPath ?? "";
        settingsSteamKeyBox.Text = config.SteamApiKey ?? "";
        config.NormalizeOptimizations();
        if (optAtlasCompressionBox is not null)
        {
            optAtlasCompressionBox.IsChecked = config.AtlasCompression;
            optBc7EncodeBox.IsChecked = config.Bc7AtlasEncode;
            optGpuAtlasBox.IsChecked = config.GpuAtlasBlits;
            optAsyncJobsBox.IsChecked = config.AsyncJobs;
            optJobWorkersBox.SelectedItem = config.JobWorkers.ToString();
            optPlantBatchingBox.IsChecked = config.PlantBatching;
            optCutoutBatchingBox.IsChecked = config.CutoutBatching;
            optTerrainBatchingBox.IsChecked = config.TerrainBatching;
            optPlantAlpha0Box.IsChecked = config.PlantAlpha0;
            optStarsDiscardBox.IsChecked = config.StarsAlphaDiscard;
            optStarsMipBox.IsChecked = config.StarsMip;
            optTerrainEarlyBox.IsChecked = config.TerrainLandEarly;
            optAdditiveAlphaBox.IsChecked = config.AdditiveAlpha;
            optShaderFamilyBox.IsChecked = config.ShaderFamilyMap;
            optMeshBufferModeBox.SelectedItem = config.MeshBufferMode;
            optRenderThreadBox.IsChecked = config.RenderThread;
            optTerrainBakeBox.IsChecked = config.TerrainBake;
            optLightOverlayBakeBox.IsChecked = config.LightOverlayBake;
            optBakeTilesBox.IsChecked = config.BakeTiles;
            optWorldBatchBox.IsChecked = config.WorldBatch;
            optTerrainCullingBox.IsChecked = config.TerrainCellCulling;
            optPlantQuadOnlyBox.IsChecked = config.PlantQuadOnly;
            optShadowOrderBox.IsChecked = config.ShadowOrder;
            optSkipCloudsBox.IsChecked = config.SkipClouds;
            optSkipStarsBox.IsChecked = config.SkipStars;
            optDeferSkyboxBox.IsChecked = config.DeferSkybox;
            optWorldCullBox.IsChecked = config.WorldCull;
            optWorldShaderFastBox.IsChecked = config.WorldShaderFast;
            optWorldShaderSpecializedBox.IsChecked = config.WorldShaderSpecialized;
            optMapShaderSpecBox.IsChecked = config.MapShaderSpecialization;
            optFogBakeBox.IsChecked = config.FogBake;
            optBakeTileLegacyBlendBox.IsChecked = config.BakeTileLegacyBlend;
            optBakeTileSizeBox.SelectedItem = config.BakeTileSize.ToString();
            if (optBakeTileSizeBox.SelectedItem is null)
            {
                optBakeTileSizeBox.Items.Add(config.BakeTileSize.ToString());
                optBakeTileSizeBox.SelectedItem = config.BakeTileSize.ToString();
            }

            optBakeTileWorldBox.SelectedItem = config.BakeTileWorld.ToString();
            if (optBakeTileWorldBox.SelectedItem is null)
            {
                optBakeTileWorldBox.Items.Add(config.BakeTileWorld.ToString());
                optBakeTileWorldBox.SelectedItem = config.BakeTileWorld.ToString();
            }

            optBakeTileMipsBox.SelectedItem = config.BakeTileMips;
            optWorldCullFrontBox.SelectedItem = config.WorldCullFront;
            optShaderCacheBox.IsChecked = config.ShaderCache;
            optDdsTexturesBox.IsChecked = config.DdsTextures;
            optTextLayoutCacheBox.IsChecked = config.TextLayoutCache;
            optGenericTextureCompressionBox.IsChecked = config.GenericTextureCompression;
            optMultisampleBox.IsChecked = config.MultisampleRasterization;
            optAnisotropyBox.IsChecked = config.Anisotropy;
            RefreshOptimizationDependencies();
        }
        UpdateModsDirHint();
    }

    private void RefreshOptimizationDependencies()
    {
        if (optAtlasCompressionBox is null)
        {
            return;
        }

        bool compression = optAtlasCompressionBox.IsChecked == true;
        if (!compression && optBc7EncodeBox.IsChecked == true)
        {
            optBc7EncodeBox.IsChecked = false;
        }

        optBc7EncodeBox.IsEnabled = compression;
        optJobWorkersBox.IsEnabled = optAsyncJobsBox.IsChecked == true;
        if (optBakeTilesBox is not null)
        {
            optBakeTilesBox.IsEnabled = optTerrainBakeBox.IsChecked == true || optLightOverlayBakeBox.IsChecked == true;
            bool bakeTiles = optBakeTilesBox.IsEnabled && optBakeTilesBox.IsChecked == true;
            optBakeTileSizeBox.IsEnabled = bakeTiles;
            optBakeTileWorldBox.IsEnabled = bakeTiles;
            optBakeTileMipsBox.IsEnabled = bakeTiles;
            optBakeTileLegacyBlendBox.IsEnabled = bakeTiles;
        }

        if (optWorldCullFrontBox is not null)
        {
            optWorldCullFrontBox.IsEnabled = optWorldCullBox.IsChecked == true;
        }
    }

    private string GetGameDir()
    {
        return (gameDirBox.Text ?? "").Trim();
    }

    private string EffectiveModsDir()
    {
        string box = (modsDirBox.Text ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(box))
        {
            try
            {
                return Path.GetFullPath(box);
            }
            catch
            {
                return box;
            }
        }
        string gameDir = GetGameDir();
        if (!string.IsNullOrWhiteSpace(gameDir))
        {
            return LauncherPaths.DefaultModsDir(gameDir);
        }
        return "";
    }

    private void SaveConfigFromUi()
    {
        config.GameDir = GetGameDir();
        config.ModsDir = EffectiveModsDir();
        config.SteamCmdPath = (settingsSteamCmdBox.Text ?? "").Trim();
        config.SteamApiKey = (settingsSteamKeyBox.Text ?? "").Trim();
        config.Save();
    }

    private void SyncSettingsBoxes()
    {
        if (settingsGameDirBox is not null)
        {
            settingsGameDirBox.Text = GetGameDir();
        }
        if (settingsModsDirBox is not null)
        {
            settingsModsDirBox.Text = EffectiveModsDir();
        }
    }

    private void RefreshAllStatus()
    {
        string gameDir = GetGameDir();
        if (string.IsNullOrWhiteSpace(gameDir) && !string.IsNullOrWhiteSpace(config.GameDir))
        {
            gameDir = config.GameDir;
            gameDirBox.Text = gameDir;
        }
        if (string.IsNullOrWhiteSpace(modsDirBox.Text) && !string.IsNullOrWhiteSpace(gameDir))
        {
            modsDirBox.Text = LauncherPaths.DefaultModsDir(gameDir);
        }
        currentStatus = GameCopyValidator.Inspect(gameDir, LauncherPaths.AssetsDir);
        UpdateHomeStatus();
        RefreshVersions();
        UpdateModsDirHint();
        SyncSettingsBoxes();
        _ = RefreshInstalledModsAsync();
    }

    private void AppendLog(string line)
    {
        if (line is null)
        {
            return;
        }
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => AppendLog(line));
            return;
        }
        logLines.Add(line);
        if (logLines.Count > 1200)
        {
            logLines.RemoveRange(0, 200);
        }
        if (logBox is not null)
        {
            logBox.Text = string.Join(Environment.NewLine, logLines);
            logBox.CaretIndex = logBox.Text?.Length ?? 0;
        }
    }

    private async Task<string> PickFolderAsync(string title)
    {
        try
        {
            IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false
            });
            if (folders is null || folders.Count == 0)
            {
                return null;
            }
            return folders[0].TryGetLocalPath();
        }
        catch (Exception exception)
        {
            AppendLog($"[launcher] error al abrir selector de carpeta: {exception.Message}");
            return null;
        }
    }

    private void OpenPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception exception)
        {
            AppendLog($"[launcher] no se pudo abrir {path}: {exception.Message}");
        }
    }

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception exception)
        {
            AppendLog($"[launcher] no se pudo abrir el navegador: {exception.Message}");
        }
    }
}
