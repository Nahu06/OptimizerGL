using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;

namespace OptimizerGL.Launcher;

public sealed partial class MainWindow
{
    private readonly List<WorkshopItem> listedWorkshopItems = new();

    private Control BuildModsTab()
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 14
        };
        panel.Children.Add(Ui.Heading("Mods"));
        panel.Children.Add(Ui.Muted("Descargá mods desde Steam Workshop a la carpeta Mods indicada y eliminá los instalados. Solo se escribe en esa carpeta; el resto de la copia de RimWorld no se toca."));

        var folderCard = new StackPanel { Spacing = 8 };
        folderCard.Children.Add(Ui.Text("Carpeta de mods", 16, Ui.TextHex, true));
        var folderRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
        modsDirBox = new TextBox { Watermark = "<RimWorld>/Mods" };
        modsDirBox.LostFocus += (_, _) =>
        {
            UpdateModsDirHint();
            SaveConfigFromUi();
            ClearModUpdatesView("Carpeta de mods cambiada; buscá actualizaciones.");
            _ = RefreshInstalledModsAsync();
        };
        chooseModsButton = Ui.Button("Elegir...");
        chooseModsButton.Click += ChooseModsClick;
        openModsButton = Ui.Button("Abrir");
        openModsButton.Click += (_, _) => OpenPath(EffectiveModsDir());
        useDefaultModsButton = Ui.Button("Usar Mods de RimWorld");
        useDefaultModsButton.Click += UseDefaultModsClick;
        Grid.SetColumn(modsDirBox, 0);
        Grid.SetColumn(chooseModsButton, 1);
        Grid.SetColumn(openModsButton, 2);
        Grid.SetColumn(useDefaultModsButton, 3);
        folderRow.Children.Add(modsDirBox);
        folderRow.Children.Add(chooseModsButton);
        folderRow.Children.Add(openModsButton);
        folderRow.Children.Add(useDefaultModsButton);
        folderCard.Children.Add(folderRow);
        modsDirHintText = Ui.Muted("", 12);
        folderCard.Children.Add(modsDirHintText);
        panel.Children.Add(Ui.Card(folderCard));

        var steamCard = new StackPanel { Spacing = 8 };
        steamCard.Children.Add(Ui.Text("SteamCMD", 16, Ui.TextHex, true));
        steamCmdStatusText = Ui.Muted("");
        steamCard.Children.Add(steamCmdStatusText);
        installSteamCmdButton = Ui.Button("Instalar SteamCMD");
        installSteamCmdButton.Click += InstallSteamCmdClick;
        steamCard.Children.Add(installSteamCmdButton);
        steamCard.Children.Add(Ui.Muted("SteamCMD es la herramienta oficial de Valve para descargar contenido de Steam Workshop. Se instala en data/tools/steamcmd o se detecta en PATH/Ajustes. La descarga usa login anónimo de SteamCMD para RimWorld (app 294100).", 12));
        panel.Children.Add(Ui.Card(steamCard));
        panel.Children.Add(BuildModUpdatesCard());

        var searchCard = new StackPanel { Spacing = 10 };
        searchCard.Children.Add(Ui.Text("Explorar y descargar desde Steam Workshop", 16, Ui.TextHex, true));
        var searchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        searchBox = new TextBox { Watermark = "Buscar mods (requiere Steam Web API key en Ajustes)" };
        searchModsButton = Ui.Button("Buscar");
        searchModsButton.Click += SearchModsClick;
        openWorkshopButton = Ui.Button("Abrir Workshop en navegador");
        openWorkshopButton.Click += (_, _) => OpenUrl(SteamWorkshopClient.WorkshopBrowseUrl(searchBox.Text));
        Grid.SetColumn(searchBox, 0);
        Grid.SetColumn(searchModsButton, 1);
        Grid.SetColumn(openWorkshopButton, 2);
        searchRow.Children.Add(searchBox);
        searchRow.Children.Add(searchModsButton);
        searchRow.Children.Add(openWorkshopButton);
        searchCard.Children.Add(searchRow);
        var idRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        workshopIdBox = new TextBox { Watermark = "ID o URL de Steam Workshop (ej. 818773962)" };
        addIdButton = Ui.Button("Ver / agregar");
        addIdButton.Click += AddIdClick;
        Grid.SetColumn(workshopIdBox, 0);
        Grid.SetColumn(addIdButton, 1);
        idRow.Children.Add(workshopIdBox);
        idRow.Children.Add(addIdButton);
        searchCard.Children.Add(idRow);
        searchCard.Children.Add(Ui.Muted("La búsqueda usa la API oficial de Steam y necesita una Steam Web API key gratuita (Ajustes). Agregar por ID o URL funciona sin key. Para descargar se usa SteamCMD.", 12));
        searchStatusText = Ui.Muted("");
        searchCard.Children.Add(searchStatusText);
        searchResultsPanel = new StackPanel { Spacing = 8 };
        searchCard.Children.Add(searchResultsPanel);
        panel.Children.Add(Ui.Card(searchCard));

        var installedCard = new StackPanel { Spacing = 8 };
        var installedHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        installedHeader.Children.Add(Ui.Text("Mods instalados", 16, Ui.TextHex, true));
        refreshModsButton = Ui.Button("Actualizar lista");
        refreshModsButton.Click += (_, _) => _ = RefreshInstalledModsAsync();
        Grid.SetColumn(refreshModsButton, 1);
        installedHeader.Children.Add(refreshModsButton);
        installedCard.Children.Add(installedHeader);
        installedSummaryText = Ui.Muted("");
        installedCard.Children.Add(installedSummaryText);
        installedModsPanel = new StackPanel { Spacing = 8 };
        installedCard.Children.Add(installedModsPanel);
        panel.Children.Add(Ui.Card(installedCard));

        modsStatusText = Ui.Text("", 13, Ui.MutedHex);
        panel.Children.Add(modsStatusText);
        return new ScrollViewer { Content = panel };
    }

    private void UpdateModsDirHint()
    {
        if (modsDirHintText is null)
        {
            return;
        }
        string modsDir = EffectiveModsDir();
        string gameDir = GetGameDir();
        if (string.IsNullOrWhiteSpace(modsDir))
        {
            modsDirHintText.Text = "Elegí primero la carpeta de RimWorld o una carpeta de mods.";
            return;
        }
        bool insideGame = !string.IsNullOrWhiteSpace(gameDir) && LauncherPaths.IsInside(gameDir, modsDir);
        modsDirHintText.Text = insideGame
            ? $"Carpeta actual: {modsDir} (dentro de la copia de RimWorld; solo se modificará esta subcarpeta Mods)."
            : $"Carpeta actual: {modsDir}";
    }

    private void RefreshSteamCmdStatus()
    {
        if (steamCmdStatusText is null)
        {
            return;
        }
        string path = SteamCmdManager.FindSteamCmd(config);
        if (path is null)
        {
            steamCmdStatusText.Text = "SteamCMD no encontrado. Podés instalarlo con el botón o configurar su ruta en Ajustes.";
            installSteamCmdButton.IsEnabled = !modsBusy;
        }
        else
        {
            steamCmdStatusText.Text = $"SteamCMD encontrado: {path}";
            installSteamCmdButton.IsEnabled = false;
        }
    }

    private async Task RefreshInstalledModsAsync()
    {
        if (installedModsPanel is null)
        {
            return;
        }
        string modsDir = EffectiveModsDir();
        if (string.IsNullOrWhiteSpace(modsDir))
        {
            installedSummaryText.Text = "Sin carpeta de mods configurada.";
            installedModsPanel.Children.Clear();
            return;
        }
        installedSummaryText.Text = "Leyendo carpeta de mods...";
        List<InstalledModInfo> installed = await Task.Run(() => ModsManager.ScanInstalled(modsDir));
        installedSummaryText.Text = $"{installed.Count} mod(s) en {modsDir}";
        installedModsPanel.Children.Clear();
        if (installed.Count == 0)
        {
            installedModsPanel.Children.Add(Ui.Muted("No hay mods instalados en esta carpeta (o las subcarpetas no contienen About/About.xml)."));
            return;
        }
        foreach (InstalledModInfo mod in installed)
        {
            InstalledModInfo captured = mod;
            var content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var textPanel = new StackPanel { Spacing = 3 };
            textPanel.Children.Add(Ui.Text(mod.Name, 14, Ui.TextHex, true));
            string details = string.IsNullOrWhiteSpace(mod.PackageId) ? "" : $"{mod.PackageId} · ";
            details += $"carpeta {mod.FolderName} · {mod.Files} archivo(s) · {ModsManager.FormatSize(mod.Bytes)}";
            if (!mod.HasAbout)
            {
                details += " · sin About/About.xml";
            }
            textPanel.Children.Add(Ui.Muted(details, 12));
            content.Children.Add(textPanel);
            Button deleteButton = Ui.Button("Eliminar");
            deleteButton.Click += async (_, _) => await DeleteModAsync(captured);
            Grid.SetColumn(deleteButton, 1);
            content.Children.Add(deleteButton);
            installedModsPanel.Children.Add(Ui.Card(content, Ui.CardAltHex));
        }
    }

    private void RebuildWorkshopResults()
    {
        searchResultsPanel.Children.Clear();
        if (listedWorkshopItems.Count == 0)
        {
            searchResultsPanel.Children.Add(Ui.Muted("No hay resultados para mostrar."));
            return;
        }
        foreach (WorkshopItem item in listedWorkshopItems)
        {
            WorkshopItem captured = item;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            var texts = new StackPanel { Spacing = 4 };
            texts.Children.Add(Ui.Text(item.Title, 14, Ui.TextHex, true));
            string details = $"ID {item.Id} · {item.SizeText}";
            if (item.Banned)
            {
                details += " · baneado en Steam";
            }
            string description = (item.Description ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (description.Length > 220)
            {
                description = description[..220] + "...";
            }
            if (description.Length > 0)
            {
                details += " · " + description;
            }
            texts.Children.Add(Ui.Muted(details, 12));
            row.Children.Add(texts);
            Button openButton = Ui.Button("Ver en Steam");
            openButton.Click += (_, _) => OpenUrl(SteamWorkshopClient.WorkshopPageUrl(captured.Id));
            Button downloadButton = Ui.Button("Descargar", true);
            downloadButton.Click += async (_, _) => await DownloadModAsync(captured);
            Grid.SetColumn(openButton, 1);
            Grid.SetColumn(downloadButton, 2);
            row.Children.Add(openButton);
            row.Children.Add(downloadButton);
            searchResultsPanel.Children.Add(Ui.Card(row, Ui.CardAltHex));
        }
    }

    private async void ChooseModsClick(object sender, RoutedEventArgs e)
    {
        string path = await PickFolderAsync("Seleccioná la carpeta de mods");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }
        modsDirBox.Text = path;
        SaveConfigFromUi();
        UpdateModsDirHint();
        ClearModUpdatesView("Carpeta de mods cambiada; buscá actualizaciones.");
        AppendLog($"[launcher] carpeta de mods: {path}");
        await RefreshInstalledModsAsync();
    }

    private void UseDefaultModsClick(object sender, RoutedEventArgs e)
    {
        string gameDir = GetGameDir();
        if (string.IsNullOrWhiteSpace(gameDir))
        {
            modsStatusText.Text = "Elegí primero la carpeta de RimWorld.";
            return;
        }
        modsDirBox.Text = LauncherPaths.DefaultModsDir(gameDir);
        SaveConfigFromUi();
        UpdateModsDirHint();
        ClearModUpdatesView("Carpeta de mods restablecida; buscá actualizaciones.");
        _ = RefreshInstalledModsAsync();
    }

    private async void InstallSteamCmdClick(object sender, RoutedEventArgs e)
    {
        if (modsBusy)
        {
            return;
        }
        modsBusy = true;
        RefreshSteamCmdStatus();
        modsStatusText.Text = "Instalando SteamCMD...";
        try
        {
            string path = await SteamCmdManager.EnsureInstalledAsync(config, AppendLog);
            config.SteamCmdPath = path;
            config.Save();
            settingsSteamCmdBox.Text = path;
            modsStatusText.Text = $"SteamCMD instalado en {path}";
        }
        catch (Exception exception)
        {
            AppendLog($"[steamcmd][error] {exception.Message}");
            modsStatusText.Text = $"No se pudo instalar SteamCMD: {exception.Message}";
        }
        finally
        {
            modsBusy = false;
            RefreshSteamCmdStatus();
            UpdateHomeStatus();
        }
    }

    private async void SearchModsClick(object sender, RoutedEventArgs e)
    {
        if (modsBusy)
        {
            return;
        }
        modsBusy = true;
        searchStatusText.Text = "Buscando en Steam Workshop...";
        AppendLog($"[mods] búsqueda: '{searchBox.Text}'");
        try
        {
            List<WorkshopItem> results = await SteamWorkshopClient.SearchAsync(config.SteamApiKey, searchBox.Text, 1);
            listedWorkshopItems.Clear();
            listedWorkshopItems.AddRange(results);
            RebuildWorkshopResults();
            searchStatusText.Text = $"{results.Count} resultado(s).";
            AppendLog($"[mods] {results.Count} resultado(s)");
        }
        catch (Exception exception)
        {
            searchStatusText.Text = exception.Message;
            AppendLog($"[mods][error] {exception.Message}");
        }
        finally
        {
            modsBusy = false;
            UpdateHomeStatus();
        }
    }

    private async void AddIdClick(object sender, RoutedEventArgs e)
    {
        if (modsBusy)
        {
            return;
        }
        string id = SteamWorkshopClient.ExtractWorkshopId(workshopIdBox.Text);
        if (id is null)
        {
            searchStatusText.Text = "Ingresá un ID numérico o una URL de Steam Workshop válida.";
            return;
        }
        modsBusy = true;
        searchStatusText.Text = $"Consultando mod {id}...";
        try
        {
            List<WorkshopItem> items = await SteamWorkshopClient.GetDetailsAsync(new[] { id });
            if (items.Count == 0)
            {
                searchStatusText.Text = $"No se encontró el mod {id} en Steam Workshop.";
                return;
            }
            WorkshopItem item = items[0];
            listedWorkshopItems.RemoveAll(existing => existing.Id == item.Id);
            listedWorkshopItems.Insert(0, item);
            RebuildWorkshopResults();
            searchStatusText.Text = $"Agregado: {item.Title}";
            AppendLog($"[mods] agregado {item.Id} ({item.Title})");
        }
        catch (Exception exception)
        {
            searchStatusText.Text = exception.Message;
            AppendLog($"[mods][error] {exception.Message}");
        }
        finally
        {
            modsBusy = false;
            UpdateHomeStatus();
        }
    }

    private async Task DownloadModAsync(WorkshopItem item)
    {
        if (modsBusy)
        {
            return;
        }
        string modsDir = EffectiveModsDir();
        if (string.IsNullOrWhiteSpace(modsDir))
        {
            modsStatusText.Text = "Elegí primero la carpeta de mods (o la copia de RimWorld).";
            return;
        }
        string steamCmd = SteamCmdManager.FindSteamCmd(config);
        if (steamCmd is null)
        {
            bool install = await Dialogs.ConfirmAsync(this, "Instalar SteamCMD", $"No se encontró SteamCMD. Se descargará la versión oficial de Valve para {SteamCmdManager.InstallerDescription} en data/tools/steamcmd. ¿Continuar?", "Instalar y descargar", "Cancelar");
            if (!install)
            {
                return;
            }
        }
        string targetDir = Path.Combine(modsDir, item.Id);
        if (Directory.Exists(targetDir))
        {
            bool replace = await Dialogs.ConfirmAsync(this, "Reemplazar mod", $"Ya existe la carpeta del mod {item.Id} en {modsDir}. ¿Reemplazarla con la descarga nueva?", "Reemplazar", "Cancelar");
            if (!replace)
            {
                return;
            }
        }
        modsBusy = true;
        UpdateHomeStatus();
        modsStatusText.Text = $"Descargando {item.Title}...";
        try
        {
            steamCmd ??= await SteamCmdManager.EnsureInstalledAsync(config, AppendLog);
            config.SteamCmdPath = steamCmd;
            config.Save();
            settingsSteamCmdBox.Text = steamCmd;
            AppendLog($"[mods] iniciando descarga de {item.Id} ({item.Title})");
            SteamCmdDownloadResult result = await SteamCmdManager.DownloadModAsync(LauncherPaths.Root, steamCmd, item.Id, line => Dispatcher.UIThread.Post(() => AppendLog(line)));
            if (!result.Ok)
            {
                modsStatusText.Text = $"Error al descargar {item.Id}: {result.Error}";
                AppendLog($"[mods][error] {result.Error}");
                return;
            }
            string error;
            bool installed = ModsManager.InstallFromDirectory(result.SourceDirectory, modsDir, item.Id, LauncherPaths.ModBackupsDir, AppendLog, out error);
            if (!installed)
            {
                modsStatusText.Text = $"Error al instalar: {error}";
                AppendLog($"[mods][error] {error}");
                return;
            }
            SteamCmdManager.CleanupCachedItem(result.SourceDirectory);
            config.ModsDir = modsDir;
            ModUpdateService.MarkUpdated(config, item.Id, item.TimeUpdated);
            config.Save();
            pendingModUpdates.RemoveAll(update => update.Id == item.Id);
            RebuildModUpdates();
            modsStatusText.Text = $"Mod {item.Id} instalado en {Path.Combine(modsDir, item.Id)}";
            AppendLog($"[mods] {item.Title} instalado en {Path.Combine(modsDir, item.Id)}");
            await RefreshInstalledModsAsync();
        }
        catch (Exception exception)
        {
            modsStatusText.Text = $"Error: {exception.Message}";
            AppendLog($"[mods][error] {exception.Message}");
        }
        finally
        {
            modsBusy = false;
            RefreshSteamCmdStatus();
            UpdateHomeStatus();
        }
    }

    private async Task DeleteModAsync(InstalledModInfo mod)
    {
        if (modsBusy)
        {
            return;
        }
        bool confirm = await Dialogs.ConfirmAsync(this, "Eliminar mod", $"¿Eliminar la carpeta del mod «{mod.Name}» ({mod.FolderName}) de {EffectiveModsDir()}? Esta acción borra los archivos del mod instalado.", "Eliminar", "Cancelar");
        if (!confirm)
        {
            return;
        }
        modsBusy = true;
        UpdateHomeStatus();
        try
        {
            string error;
            bool ok = ModsManager.DeleteMod(EffectiveModsDir(), mod.FolderName, out error);
            if (!ok)
            {
                modsStatusText.Text = $"No se pudo eliminar: {error}";
                AppendLog($"[mods][error] {error}");
                return;
            }
            ModUpdateService.RemoveMod(config, mod.FolderName);
            config.Save();
            pendingModUpdates.RemoveAll(update => update.Id == mod.FolderName);
            RebuildModUpdates();
            AppendLog($"[mods] eliminado {mod.FolderName} ({mod.Name})");
            modsStatusText.Text = $"Mod eliminado: {mod.Name}";
            await RefreshInstalledModsAsync();
        }
        finally
        {
            modsBusy = false;
            UpdateHomeStatus();
        }
    }
}
