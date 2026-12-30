using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;

namespace OptimizerGL.Launcher;

public sealed partial class MainWindow
{
    private readonly List<ModUpdateInfo> pendingModUpdates = new();
    private Button checkModUpdatesButton;
    private Button updateAllModsButton;
    private Button resetIgnoredModUpdatesButton;
    private StackPanel modUpdatesPanel;
    private TextBlock modUpdatesStatusText;
    private CheckBox autoCheckModsBox;
    private CheckBox autoCheckLauncherBox;
    private Button checkLauncherUpdateButton;
    private TextBlock launcherUpdateStatusText;
    private bool modUpdateCheckBusy;
    private bool launcherUpdateBusy;
    private bool startupChecksStarted;

    private Control BuildModUpdatesCard()
    {
        var card = new StackPanel { Spacing = 8 };
        card.Children.Add(Ui.Text("Actualizaciones de mods", 16, Ui.TextHex, true));
        modUpdatesStatusText = Ui.Muted("Comprobá si hay versiones nuevas de tus mods de Steam Workshop.");
        card.Children.Add(modUpdatesStatusText);
        checkModUpdatesButton = Ui.Button("Buscar actualizaciones");
        checkModUpdatesButton.Click += CheckModUpdatesClick;
        updateAllModsButton = Ui.Button("Actualizar todas", true);
        updateAllModsButton.IsVisible = false;
        updateAllModsButton.Click += UpdateAllModsClick;
        resetIgnoredModUpdatesButton = Ui.Button("Restablecer ignoradas");
        resetIgnoredModUpdatesButton.Click += ResetIgnoredModUpdatesClick;
        card.Children.Add(Ui.Row(8, checkModUpdatesButton, updateAllModsButton, resetIgnoredModUpdatesButton));
        modUpdatesPanel = new StackPanel { Spacing = 8 };
        card.Children.Add(modUpdatesPanel);
        card.Children.Add(Ui.Muted("Al iniciar se consultan solo las carpetas numéricas de Steam Workshop, sin descargar nada. Si hay actualizaciones, el launcher pregunta si querés actualizar o ignorar; las ignoradas no vuelven a avisar hasta que el mod cambie en Workshop. Las actualizaciones conservan un respaldo del mod anterior en data/mod-backups.", 12));
        return Ui.Card(card);
    }

    private Control BuildLauncherUpdatesSettings()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(Ui.Text("Actualizaciones", 16, Ui.TextHex, true));
        panel.Children.Add(Ui.Muted($"Versión actual del launcher: {LauncherUpdateService.CurrentVersion}"));
        autoCheckModsBox = new CheckBox
        {
            Content = "Buscar actualizaciones de mods al iniciar",
            IsChecked = config.CheckModUpdatesOnStartup,
            Foreground = Ui.Brush(Ui.TextHex)
        };
        autoCheckLauncherBox = new CheckBox
        {
            Content = "Buscar actualizaciones de OptimizerGL al iniciar",
            IsChecked = config.CheckLauncherUpdatesOnStartup,
            Foreground = Ui.Brush(Ui.TextHex)
        };
        panel.Children.Add(autoCheckModsBox);
        panel.Children.Add(autoCheckLauncherBox);
        checkLauncherUpdateButton = Ui.Button("Buscar actualizaciones de OptimizerGL");
        checkLauncherUpdateButton.Click += CheckLauncherUpdateClick;
        panel.Children.Add(checkLauncherUpdateButton);
        launcherUpdateStatusText = Ui.Muted("");
        panel.Children.Add(launcherUpdateStatusText);
        panel.Children.Add(Ui.Muted("Las actualizaciones del launcher se descargan desde las releases públicas de GitHub, se verifican con SHA-256 y se aplican al cerrar el launcher con confirmación. Los ajustes, assets, partidas y mods no se borran.", 12));
        return panel;
    }

    private async void MainWindowOpened(object sender, EventArgs e)
    {
        if (startupChecksStarted)
        {
            return;
        }
        startupChecksStarted = true;
        await RunStartupUpdateChecksAsync();
    }

    private async Task RunStartupUpdateChecksAsync()
    {
        try
        {
            await Task.Delay(250);
        }
        catch
        {
        }
        if (config.CheckModUpdatesOnStartup)
        {
            try
            {
                AppendLog("[mods] comprobación automática de actualizaciones al iniciar");
                await CheckModUpdatesAsync(true, true);
            }
            catch (Exception exception)
            {
                AppendLog($"[mods][update][error] {exception.Message}");
            }
        }
        if (config.CheckLauncherUpdatesOnStartup)
        {
            try
            {
                await CheckLauncherUpdatesAsync(true, false);
            }
            catch (Exception exception)
            {
                AppendLog($"[update][error] {exception.Message}");
            }
        }
    }

    private void ClearModUpdatesView(string status)
    {
        pendingModUpdates.Clear();
        if (modUpdatesPanel is not null)
        {
            RebuildModUpdates();
        }
        if (modUpdatesStatusText is not null)
        {
            modUpdatesStatusText.Text = status ?? "";
        }
    }

    private void UpdateModUpdateButtons()
    {
        bool enabled = !modUpdateCheckBusy && !modsBusy;
        if (checkModUpdatesButton is not null)
        {
            checkModUpdatesButton.IsEnabled = enabled;
        }
        if (resetIgnoredModUpdatesButton is not null)
        {
            resetIgnoredModUpdatesButton.IsEnabled = enabled;
        }
        if (updateAllModsButton is not null)
        {
            updateAllModsButton.IsVisible = pendingModUpdates.Count > 1;
            updateAllModsButton.IsEnabled = enabled;
        }
    }

    private void RebuildModUpdates()
    {
        if (modUpdatesPanel is null)
        {
            return;
        }
        modUpdatesPanel.Children.Clear();
        if (pendingModUpdates.Count == 0)
        {
            modUpdatesPanel.Children.Add(Ui.Muted("Sin actualizaciones pendientes."));
            UpdateModUpdateButtons();
            return;
        }
        foreach (ModUpdateInfo update in pendingModUpdates.ToList())
        {
            ModUpdateInfo captured = update;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            var texts = new StackPanel { Spacing = 3 };
            texts.Children.Add(Ui.Text(captured.Title, 14, Ui.TextHex, true));
            texts.Children.Add(Ui.Muted($"ID {captured.Id} · actualización publicada {captured.UpdatedLocalText}", 12));
            row.Children.Add(texts);
            Button updateButton = Ui.Button("Actualizar", true);
            updateButton.Click += async (_, _) => await UpdateSingleModAsync(captured);
            Button ignoreButton = Ui.Button("Ignorar");
            ignoreButton.Click += (_, _) => IgnoreModUpdate(captured);
            Grid.SetColumn(updateButton, 1);
            Grid.SetColumn(ignoreButton, 2);
            row.Children.Add(updateButton);
            row.Children.Add(ignoreButton);
            modUpdatesPanel.Children.Add(Ui.Card(row, Ui.CardAltHex));
        }
        UpdateModUpdateButtons();
    }

    private async void CheckModUpdatesClick(object sender, RoutedEventArgs e)
    {
        await CheckModUpdatesAsync(true, false);
    }

    private async Task CheckModUpdatesAsync(bool promptIfAvailable, bool silentErrors)
    {
        if (modUpdateCheckBusy || modsBusy)
        {
            return;
        }
        string modsDir = EffectiveModsDir();
        if (string.IsNullOrWhiteSpace(modsDir))
        {
            if (modUpdatesStatusText is not null)
            {
                modUpdatesStatusText.Text = "Elegí primero la carpeta de mods.";
            }
            return;
        }
        modUpdateCheckBusy = true;
        UpdateModUpdateButtons();
        if (modUpdatesStatusText is not null)
        {
            modUpdatesStatusText.Text = "Buscando actualizaciones de mods...";
        }
        AppendLog("[mods] comprobando actualizaciones de mods de Workshop");
        try
        {
            List<InstalledModInfo> installed = await Task.Run(() => ModsManager.ScanInstalled(modsDir));
            List<string> ids = installed.Select(m => m.FolderName).Where(ModUpdateService.IsWorkshopFolderName).Distinct().ToList();
            if (ids.Count == 0)
            {
                pendingModUpdates.Clear();
                RebuildModUpdates();
                modUpdatesStatusText.Text = "No hay mods de Steam Workshop instalados en esta carpeta.";
                AppendLog("[mods] sin mods de Workshop para comprobar");
                return;
            }
            List<WorkshopItem> details = await SteamWorkshopClient.GetDetailsAsync(ids);
            ModUpdateAnalysis analysis = ModUpdateService.Analyze(ids, details, config);
            if (analysis.ConfigChanged)
            {
                config.Save();
            }
            pendingModUpdates.Clear();
            pendingModUpdates.AddRange(analysis.Pending);
            RebuildModUpdates();
            string ignoredText = analysis.IgnoredCount > 0 ? $" ({analysis.IgnoredCount} ignorada(s))" : "";
            string baselineText = analysis.BaselineCount > 0 ? $" {analysis.BaselineCount} mod(s) sin registro usaron su versión remota actual como base." : "";
            if (pendingModUpdates.Count > 0)
            {
                modUpdatesStatusText.Text = $"{pendingModUpdates.Count} actualización(es) disponible(s){ignoredText}.";
            }
            else
            {
                modUpdatesStatusText.Text = $"Todos los mods están al día{ignoredText}.{baselineText}";
            }
            AppendLog($"[mods] comprobación: {pendingModUpdates.Count} actualización(es), {analysis.IgnoredCount} ignorada(s)");
            if (promptIfAvailable && pendingModUpdates.Count > 0)
            {
                modUpdateCheckBusy = false;
                UpdateModUpdateButtons();
                await PromptModUpdatesAsync();
            }
        }
        catch (Exception exception)
        {
            if (modUpdatesStatusText is not null)
            {
                modUpdatesStatusText.Text = $"No se pudieron comprobar actualizaciones: {exception.Message}";
            }
            AppendLog($"[mods][update][error] {exception.Message}");
            if (!silentErrors)
            {
                AppendLog("[mods][update] revisá la conexión o probá de nuevo más tarde");
            }
        }
        finally
        {
            modUpdateCheckBusy = false;
            UpdateModUpdateButtons();
            UpdateHomeStatus();
        }
    }

    private async Task PromptModUpdatesAsync()
    {
        if (pendingModUpdates.Count == 0 || modsBusy)
        {
            return;
        }
        var lines = pendingModUpdates.Take(12).Select(update => $"- {update.Title} (ID {update.Id}) — {update.UpdatedLocalText}").ToList();
        if (pendingModUpdates.Count > 12)
        {
            lines.Add($"- y {pendingModUpdates.Count - 12} mod(s) más");
        }
        UpdateDecision decision = await Dialogs.AskUpdateAsync(
            this,
            "Actualizaciones de mods",
            $"Hay {pendingModUpdates.Count} mod(s) con actualizaciones disponibles en Steam Workshop. ¿Querés actualizarlos ahora o ignorar estas versiones?",
            string.Join(Environment.NewLine, lines),
            "Actualizar",
            "Ignorar",
            "Más tarde");
        if (decision == UpdateDecision.Update)
        {
            await UpdateModsAsync(pendingModUpdates.ToList(), false);
        }
        else if (decision == UpdateDecision.Ignore)
        {
            IgnoreAllPendingMods();
        }
    }

    private void IgnoreModUpdate(ModUpdateInfo update)
    {
        if (update is null)
        {
            return;
        }
        ModUpdateService.MarkIgnored(config, update.Id, update.RemoteTimeUpdated);
        config.Save();
        pendingModUpdates.RemoveAll(candidate => candidate.Id == update.Id && candidate.RemoteTimeUpdated <= update.RemoteTimeUpdated);
        RebuildModUpdates();
        if (modUpdatesStatusText is not null)
        {
            modUpdatesStatusText.Text = $"Actualización de «{update.Title}» ignorada hasta que cambie en Workshop.";
        }
        AppendLog($"[mods] actualización ignorada: {update.Id} ({update.Title})");
    }

    private void IgnoreAllPendingMods()
    {
        if (pendingModUpdates.Count == 0)
        {
            return;
        }
        int count = pendingModUpdates.Count;
        foreach (ModUpdateInfo update in pendingModUpdates)
        {
            ModUpdateService.MarkIgnored(config, update.Id, update.RemoteTimeUpdated);
        }
        config.Save();
        pendingModUpdates.Clear();
        RebuildModUpdates();
        if (modUpdatesStatusText is not null)
        {
            modUpdatesStatusText.Text = $"Se ignoraron {count} actualización(es) hasta que esos mods cambien en Workshop.";
        }
        AppendLog($"[mods] ignoradas {count} actualización(es)");
    }

    private async void ResetIgnoredModUpdatesClick(object sender, RoutedEventArgs e)
    {
        if (modUpdateCheckBusy || modsBusy)
        {
            return;
        }
        ModUpdateService.ResetIgnored(config);
        config.Save();
        AppendLog("[mods] actualizaciones ignoradas restablecidas");
        await CheckModUpdatesAsync(false, false);
    }

    private async void UpdateAllModsClick(object sender, RoutedEventArgs e)
    {
        await UpdateModsAsync(pendingModUpdates.ToList(), true);
    }

    private async Task UpdateSingleModAsync(ModUpdateInfo update)
    {
        await UpdateModsAsync(new List<ModUpdateInfo> { update }, true);
    }

    private async Task UpdateModsAsync(List<ModUpdateInfo> updates, bool askConfirm)
    {
        if (updates is null || updates.Count == 0 || modsBusy || modUpdateCheckBusy)
        {
            return;
        }
        string modsDir = EffectiveModsDir();
        if (string.IsNullOrWhiteSpace(modsDir))
        {
            modsStatusText.Text = "Elegí primero la carpeta de mods (o la copia de RimWorld).";
            return;
        }
        if (askConfirm)
        {
            var lines = updates.Take(15).Select(update => $"- {update.Title} (ID {update.Id})").ToList();
            if (updates.Count > 15)
            {
                lines.Add($"- y {updates.Count - 15} mod(s) más");
            }
            bool confirmed = await Dialogs.ConfirmAsync(
                this,
                "Actualizar mods",
                $"Se descargarán y reemplazarán {updates.Count} mod(s) en {modsDir}. Se conservará un respaldo del mod anterior en data/mod-backups. ¿Continuar?\n\n{string.Join(Environment.NewLine, lines)}",
                "Actualizar",
                "Cancelar");
            if (!confirmed)
            {
                return;
            }
        }
        string steamCmd = SteamCmdManager.FindSteamCmd(config);
        if (steamCmd is null)
        {
            bool install = await Dialogs.ConfirmAsync(
                this,
                "Instalar SteamCMD",
                $"No se encontró SteamCMD. Se descargará la versión oficial de Valve para {SteamCmdManager.InstallerDescription} en data/tools/steamcmd. ¿Continuar?",
                "Instalar y actualizar",
                "Cancelar");
            if (!install)
            {
                return;
            }
        }
        modsBusy = true;
        UpdateHomeStatus();
        UpdateModUpdateButtons();
        modUpdatesStatusText.Text = "Actualizando mods...";
        try
        {
            if (steamCmd is null)
            {
                steamCmd = await SteamCmdManager.EnsureInstalledAsync(config, AppendLog);
                config.SteamCmdPath = steamCmd;
                config.Save();
                if (settingsSteamCmdBox is not null)
                {
                    settingsSteamCmdBox.Text = steamCmd;
                }
            }
            int updated = 0;
            var errors = new List<string>();
            int index = 0;
            foreach (ModUpdateInfo update in updates)
            {
                index++;
                modUpdatesStatusText.Text = $"Actualizando {update.Title} ({index}/{updates.Count})...";
                string error = await DownloadAndInstallModUpdateAsync(update, steamCmd, modsDir);
                if (error is null)
                {
                    updated++;
                    pendingModUpdates.RemoveAll(candidate => candidate.Id == update.Id);
                    AppendLog($"[mods] actualizado {update.Id} ({update.Title})");
                }
                else
                {
                    errors.Add($"{update.Title}: {error}");
                    AppendLog($"[mods][error] no se pudo actualizar {update.Id}: {error}");
                }
                RebuildModUpdates();
            }
            if (errors.Count == 0)
            {
                modUpdatesStatusText.Text = $"Se actualizaron {updated} mod(s).";
            }
            else
            {
                modUpdatesStatusText.Text = $"Actualizados {updated}; {errors.Count} con error: {errors[0]}";
            }
            await RefreshInstalledModsAsync();
        }
        catch (Exception exception)
        {
            modUpdatesStatusText.Text = $"Error al actualizar mods: {exception.Message}";
            AppendLog($"[mods][error] {exception.Message}");
        }
        finally
        {
            modsBusy = false;
            RefreshSteamCmdStatus();
            UpdateHomeStatus();
            UpdateModUpdateButtons();
        }
    }

    private async Task<string> DownloadAndInstallModUpdateAsync(ModUpdateInfo update, string steamCmd, string modsDir)
    {
        SteamCmdDownloadResult result = await SteamCmdManager.DownloadModAsync(
            LauncherPaths.Root,
            steamCmd,
            update.Id,
            line => Dispatcher.UIThread.Post(() => AppendLog(line)));
        if (!result.Ok)
        {
            return result.Error;
        }
        string error;
        bool installed = ModsManager.InstallFromDirectory(
            result.SourceDirectory,
            modsDir,
            update.Id,
            LauncherPaths.ModBackupsDir,
            AppendLog,
            out error);
        if (!installed)
        {
            return error;
        }
        SteamCmdManager.CleanupCachedItem(result.SourceDirectory);
        ModUpdateService.MarkUpdated(config, update.Id, update.RemoteTimeUpdated);
        config.Save();
        return null;
    }

    private async void CheckLauncherUpdateClick(object sender, RoutedEventArgs e)
    {
        await CheckLauncherUpdatesAsync(true, true);
    }

    private async Task CheckLauncherUpdatesAsync(bool promptIfAvailable, bool manual)
    {
        if (launcherUpdateBusy)
        {
            return;
        }
        launcherUpdateBusy = true;
        if (checkLauncherUpdateButton is not null)
        {
            checkLauncherUpdateButton.IsEnabled = false;
        }
        if (launcherUpdateStatusText is not null)
        {
            launcherUpdateStatusText.Text = "Buscando actualizaciones de OptimizerGL...";
        }
        AppendLog("[update] consultando releases públicas de OptimizerGL");
        bool closing = false;
        try
        {
            LauncherUpdateCheckResult check = await LauncherUpdateService.CheckAsync();
            if (!check.Available)
            {
                if (launcherUpdateStatusText is not null)
                {
                    launcherUpdateStatusText.Text = check.Message;
                }
                AppendLog($"[update] {check.Message}");
                return;
            }
            LauncherReleaseInfo release = check.Release;
            if (launcherUpdateStatusText is not null)
            {
                launcherUpdateStatusText.Text = $"Versión {release.Version} disponible (actual {LauncherUpdateService.CurrentVersion}).";
            }
            AppendLog($"[update] versión {release.Version} disponible (actual {LauncherUpdateService.CurrentVersion})");
            if (!manual && string.Equals(config.IgnoredLauncherVersion, release.Version, StringComparison.OrdinalIgnoreCase))
            {
                if (launcherUpdateStatusText is not null)
                {
                    launcherUpdateStatusText.Text = $"Versión {release.Version} disponible (ignorada).";
                }
                AppendLog($"[update] versión {release.Version} ignorada previamente");
                return;
            }
            if (!promptIfAvailable && !manual)
            {
                return;
            }
            string notes = release.Notes ?? "";
            if (notes.Length > 1800)
            {
                notes = notes[..1800] + "...";
            }
            string details = $"Versión actual: {LauncherUpdateService.CurrentVersion}\nNueva versión: {release.Version}\n{release.PageUrl}\n\n{notes}".Trim();
            UpdateDecision decision = await Dialogs.AskUpdateAsync(
                this,
                "Actualización de OptimizerGL",
                "Hay una nueva versión de OptimizerGL disponible. ¿Querés actualizarla ahora o ignorar esta versión?",
                details,
                "Actualizar",
                "Ignorar",
                "Más tarde");
            if (decision == UpdateDecision.Ignore)
            {
                config.IgnoredLauncherVersion = release.Version;
                config.Save();
                launcherUpdateStatusText.Text = $"Versión {release.Version} ignorada.";
                AppendLog($"[update] versión {release.Version} ignorada");
                return;
            }
            if (decision == UpdateDecision.Later)
            {
                launcherUpdateStatusText.Text = $"Actualización {release.Version} pospuesta.";
                AppendLog("[update] actualización pospuesta");
                return;
            }
            launcherUpdateStatusText.Text = "Descargando y verificando actualización...";
            LauncherStageResult stage = await LauncherUpdateService.DownloadAndStageAsync(
                release,
                line => Dispatcher.UIThread.Post(() => AppendLog(line)));
            if (!stage.Ok)
            {
                launcherUpdateStatusText.Text = $"No se pudo preparar la actualización: {stage.Error}";
                AppendLog($"[update][error] {stage.Error}");
                return;
            }
            config.IgnoredLauncherVersion = "";
            config.Save();
            string applyError = LauncherUpdateService.StartApplyOnExit(stage, Environment.ProcessId);
            if (applyError is not null)
            {
                launcherUpdateStatusText.Text = $"Actualización preparada, pero no se pudo aplicar: {applyError}";
                AppendLog($"[update][error] {applyError}");
                return;
            }
            launcherUpdateStatusText.Text = "Actualización preparada; reiniciando el launcher...";
            AppendLog("[update] actualización preparada; el launcher se cerrará y se reiniciará con la nueva versión");
            closing = true;
            Close();
        }
        catch (Exception exception)
        {
            if (launcherUpdateStatusText is not null)
            {
                launcherUpdateStatusText.Text = $"No se pudo comprobar/actualizar: {exception.Message}";
            }
            AppendLog($"[update][error] {exception.Message}");
        }
        finally
        {
            launcherUpdateBusy = false;
            if (!closing)
            {
                if (checkLauncherUpdateButton is not null)
                {
                    checkLauncherUpdateButton.IsEnabled = !modsBusy;
                }
                UpdateModUpdateButtons();
            }
        }
    }

    private async void ClearCachesClick(object sender, RoutedEventArgs e)
    {
        string cacheDir = LauncherPaths.CacheDir;
        if (!Directory.Exists(cacheDir))
        {
            settingsStatusText.Text = "No hay cachés para borrar.";
            AppendLog("[launcher] no hay carpeta de caché para borrar");
            return;
        }
        if (!LauncherPaths.IsInside(LauncherPaths.DataDir, cacheDir))
        {
            settingsStatusText.Text = "Ruta de caché inválida; no se borró nada.";
            return;
        }
        bool confirm = await Dialogs.ConfirmAsync(
            this,
            "Borrar cachés",
            $"¿Borrar el contenido de {cacheDir}? Se reconstruye automáticamente al iniciar el juego. No afecta partidas, Prefs, assets ni mods.",
            "Borrar cachés",
            "Cancelar");
        if (!confirm)
        {
            return;
        }
        try
        {
            long removed = await Task.Run(() => DeleteCacheDirectory(cacheDir));
            settingsStatusText.Text = $"Cachés borradas ({ModsManager.FormatSize(removed)} liberados).";
            AppendLog($"[launcher] cachés borradas ({removed} bytes)");
        }
        catch (Exception exception)
        {
            settingsStatusText.Text = $"No se pudieron borrar las cachés: {exception.Message}";
            AppendLog($"[launcher][error] {exception.Message}");
        }
    }

    private static long DeleteCacheDirectory(string directory)
    {
        long bytes = 0;
        if (!Directory.Exists(directory))
        {
            return 0;
        }
        foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            try
            {
                bytes += new FileInfo(file).Length;
            }
            catch
            {
            }
        }
        DirectoryInfo info = new(directory);
        Directory.Delete(directory, info.LinkTarget is null);
        return bytes;
    }
}
