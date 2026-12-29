using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace OptimizerGL.Launcher;

public sealed partial class MainWindow
{
    private Control BuildSettingsTab()
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 14
        };
        panel.Children.Add(Ui.Heading("Ajustes"));
        panel.Children.Add(Ui.Muted("Los ajustes se guardan en config/launcher.json dentro de la raíz portable."));
        var form = new StackPanel { Spacing = 10 };
        form.Children.Add(Ui.Text("Carpeta de RimWorld", 13, Ui.MutedHex, true));
        settingsGameDirBox = new TextBox { Watermark = "/ruta/a/RimWorld" };
        form.Children.Add(settingsGameDirBox);
        form.Children.Add(Ui.Text("Carpeta Mods (por defecto la de RimWorld)", 13, Ui.MutedHex, true));
        settingsModsDirBox = new TextBox { Watermark = "Se usa <RimWorld>/Mods si queda vacío" };
        form.Children.Add(settingsModsDirBox);
        form.Children.Add(Ui.Text("Ruta de SteamCMD (opcional)", 13, Ui.MutedHex, true));
        settingsSteamCmdBox = new TextBox { Watermark = "Vacío = detectar en PATH o instalar en data/tools/steamcmd" };
        form.Children.Add(settingsSteamCmdBox);
        form.Children.Add(Ui.Text("Steam Web API key (opcional, para buscar en Workshop)", 13, Ui.MutedHex, true));
        settingsSteamKeyBox = new TextBox { Watermark = "Se guarda localmente en config/launcher.json", PasswordChar = '•' };
        form.Children.Add(settingsSteamKeyBox);
        panel.Children.Add(Ui.Card(form));
        panel.Children.Add(Ui.Card(BuildOptimizationsCard()));

        saveSettingsButton = Ui.Button("Guardar ajustes", true);
        saveSettingsButton.Click += SaveSettingsClick;
        panel.Children.Add(saveSettingsButton);
        settingsStatusText = Ui.Text("", 13, Ui.MutedHex);
        panel.Children.Add(settingsStatusText);

        var pathsCard = new StackPanel { Spacing = 8 };
        pathsCard.Children.Add(Ui.Text("Rutas y diagnóstico", 16, Ui.TextHex, true));
        pathsCard.Children.Add(Ui.Muted($"Raíz portable: {LauncherPaths.Root}"));
        pathsCard.Children.Add(Ui.Muted($"Datos: {LauncherPaths.DataDir}"));
        pathsCard.Children.Add(Ui.Muted($"Logs: {LauncherPaths.LogsDir}"));
        pathsCard.Children.Add(Ui.Muted($"Configuración: {LauncherPaths.ConfigFile}"));
        Button clearCachesButton = Ui.Button("Borrar cachés");
        clearCachesButton.Click += ClearCachesClick;
        var buttons = Ui.Row(10,
            MakeOpenButton("Abrir configuración", () => OpenPath(LauncherPaths.ConfigDir)),
            MakeOpenButton("Abrir logs", () => OpenPath(LauncherPaths.LogsDir)),
            MakeOpenButton("Abrir carpeta de datos", () => OpenPath(LauncherPaths.DataDir)),
            clearCachesButton);
        pathsCard.Children.Add(buttons);
        panel.Children.Add(Ui.Card(pathsCard));
        panel.Children.Add(Ui.Card(BuildLauncherUpdatesSettings()));

        var legal = new StackPanel { Spacing = 6 };
        legal.Children.Add(Ui.Text("Aviso legal", 16, Ui.TextHex, true));
        legal.Children.Add(Ui.Muted("OptimizerGL es un proyecto no oficial, no afiliado ni respaldado por Ludeon Studios Inc. Requiere una copia legítima de RimWorld. No incluye assets, DLLs ni contenido del juego. Las descargas de mods se hacen desde Steam Workshop a pedido del usuario; OptimizerGL no redistribuye mods.", 12));
        panel.Children.Add(Ui.Card(legal));
        return new ScrollViewer { Content = panel };
    }

    private Control BuildOptimizationsCard()
    {
        var card = new StackPanel { Spacing = 8 };
        card.Children.Add(Ui.Text("Optimizaciones", 16, Ui.TextHex, true));
        card.Children.Add(Ui.Muted("Se aplican al iniciar el juego (variables de entorno del motor). Las que dependen de otra se activan/desactivan solas.", 12));

        optAtlasCompressionBox = MakeCheck("Compresión y caché de atlas", "Adopta/escribe la caché keyed de páginas de atlas de Verse. Apagarla agrega -noCompressAtlases.");
        optBc7EncodeBox = MakeCheck("Compresión rápida de atlas (BC3)", "Codifica las hojas a BC3/DXT5 al hornearlas: mismo tamaño que BC7 pero ~100x más rápido. El BC7 exacto va por env RIMWORLD_OPENGL_BC7_ATLAS_ENCODE=bc7. Requiere compresión de atlas activada.");
        optGpuAtlasBox = MakeCheck("Blits GPU del bake de atlas", "Apagar usa el fallback CPU píxel a píxel al hornear atlas.");
        optAsyncJobsBox = MakeCheck("Jobs asíncronos (opt-in)", "Corre pathfinding/jobs de grilla en workers. Por defecto el motor va inline.");
        optJobWorkersBox = MakeCombo(new[] { "1", "2", "4", "8" });
        optPlantBatchingBox = MakeCheck("Batching de plantas", "Agrupa plantas CutoutPlant en pocos draws.");
        optCutoutBatchingBox = MakeCheck("Batching de cutouts opacos", "Agrupa Cutout, CutoutComplex y CutoutSkin opacos en pocos draws, con orden de dibujo preservado.");
        optTerrainBatchingBox = MakeCheck("Batching de terreno crudo", "Agrupa secciones de terreno por material en pocos draws sin hornear: mantiene la resolución original. Solo aplica con el bake de terreno apagado.");
        optPlantAlpha0Box = MakeCheck("Plantas alpha0 sin profundidad (experimental)", "Modo alpha0 sin depth-write; puede verse distinto. Por defecto alpha-test con profundidad.");
        optStarsDiscardBox = MakeCheck("Estrellas: descartar alpha ~0 (experimental)", "Descarta píxeles de cielo transparentes en el shader de estrellas.");
        optStarsMipBox = MakeCheck("Estrellas: muestreo con mips (experimental)", "Usa texture() con mips en estrellas en vez de textureLod 0.");
        optTerrainEarlyBox = MakeCheck("Terreno: salida temprana (experimental)", "Early-out en el shader de terreno/mundo cuando la máscara es opaca.");
        optAdditiveAlphaBox = MakeCheck("Blend aditivo con alpha (experimental)", "Aditivo SrcAlpha en vez de One en el bake de niebla/overlay.");
        optShaderFamilyBox = MakeCheck("Mapa de familias de shaders (experimental)", "Mapea familias nuevas (Mote*, additive, transparent) por registro de ShaderDefs.");
        optMeshBufferModeBox = MakeCombo(new[] { "subdata", "orphan", "bufferdata" });
        optRenderThreadBox = MakeCheck("Hilo de render separado", "Apagar dibuja inline en el hilo principal (diagnóstico).");
        optTerrainBakeBox = MakeCheck("Bake de terreno", "Hornea el terreno en tiles; apagarlo usa la textura original 1024 sin pérdida de nitidez. Por defecto apagado: el tile se ve borroso.");
        optLightOverlayBakeBox = MakeCheck("Bake de light overlay", "Hornea la iluminación por secciones en un render target.");
        optBakeTilesBox = MakeCheck("Bake por tiles", "Usa tiles de 512 px en vez del bake legacy por grupo.");
        optWorldBatchBox = MakeCheck("Batching de mundo", "Agrupa draws del mapa del mundo/planeta.");
        optTerrainCullingBox = MakeCheck("Culling de celdas de terreno", "Descarta triángulos de terreno tapados por construcciones.");
        optPlantQuadOnlyBox = MakeCheck("Plant quad-only", "Reduce mallas de plantas planas a un solo quad.");
        optShadowOrderBox = MakeCheck("Shadow order", "Ordena sombras y máscaras antes de dibujar.");
        optSkipCloudsBox = MakeCheck("Omitir nubes vacías", "No dibuja capas de nubes con opacidad cero.");
        optSkipStarsBox = MakeCheck("Omitir estrellas", "No dibuja el cielo estrellado en el mapa del mundo.");
        optDeferSkyboxBox = MakeCheck("Diferir skybox", "Dibuja el skybox al final del pase del mundo.");
        optWorldCullBox = MakeCheck("Culling del mundo", "Aplica culling de caras en el mapa del mundo/planeta.");
        optWorldShaderFastBox = MakeCheck("Fast path del shader del mundo", "Usa la variante rápida del shader de terreno/océano del mundo.");
        optWorldShaderSpecializedBox = MakeCheck("Especialización del shader del mundo", "Compila variantes especializadas por modo para el planeta.");
        optMapShaderSpecBox = MakeCheck("Especialización de shaders del mapa", "Compila variantes especializadas de terreno, plantas y cutouts.");
        optFogBakeBox = MakeCheck("Bake de niebla (experimental)", "Hornea la niebla de guerra por tiles para reducir draws. Por defecto apagado.");
        optBakeTileLegacyBlendBox = MakeCheck("Blend legacy de tiles (experimental)", "Usa la mezcla legacy al componer tiles de bake.");
        optBakeTileSizeBox = MakeCombo(new[] { "256", "512", "1024", "2048" });
        optBakeTileWorldBox = MakeCombo(new[] { "16", "32", "51", "102", "256" });
        optBakeTileMipsBox = MakeCombo(new[] { "before", "off", "after" });
        optWorldCullFrontBox = MakeCombo(new[] { "cw", "ccw" });
        optShaderCacheBox = MakeCheck("Caché de shaders en disco", "Reutiliza programas compilados entre sesiones. Apagar recompila siempre.");
        optDdsTexturesBox = MakeCheck("Texturas DDS de mods", "Prefiere los .dds/.dds.split montados sobre PNG sueltos al cargar texturas.");
        optTextLayoutCacheBox = MakeCheck("Caché de layout de texto", "Reutiliza medidas de texto ya calculadas en vez de re-medir en cada frame.");
        optGenericTextureCompressionBox = MakeCheck("Compresión genérica de texturas (experimental)", "Comprime texturas genéricas a S3TC cuando el hardware lo soporta.");
        optMultisampleBox = MakeCheck("Rasterización multisample (MSAA)", "Activa MSAA 2x por hardware en la ventana. Por defecto desactivado.");
        optAnisotropyBox = MakeCheck("Filtrado anisotrópico", "Filtrado anisotrópico hasta 4x en texturas del mapa. Apagar usa filtrado básico.");

        optAtlasCompressionBox.Checked += (_, _) => RefreshOptimizationDependencies();
        optAtlasCompressionBox.Unchecked += (_, _) => RefreshOptimizationDependencies();
        optAsyncJobsBox.Checked += (_, _) => RefreshOptimizationDependencies();
        optAsyncJobsBox.Unchecked += (_, _) => RefreshOptimizationDependencies();
        optTerrainBakeBox.Checked += (_, _) => RefreshOptimizationDependencies();
        optTerrainBakeBox.Unchecked += (_, _) => RefreshOptimizationDependencies();
        optLightOverlayBakeBox.Checked += (_, _) => RefreshOptimizationDependencies();
        optLightOverlayBakeBox.Unchecked += (_, _) => RefreshOptimizationDependencies();
        optBakeTilesBox.Checked += (_, _) => RefreshOptimizationDependencies();
        optBakeTilesBox.Unchecked += (_, _) => RefreshOptimizationDependencies();
        optWorldCullBox.Checked += (_, _) => RefreshOptimizationDependencies();
        optWorldCullBox.Unchecked += (_, _) => RefreshOptimizationDependencies();

        card.Children.Add(OptRow("Compresión de atlas (caché keyed)", "Adopta las hojas horneadas desde disco en vez de re-hornearlas cada arranque (y las guarda la primera vez).", optAtlasCompressionBox));
        card.Children.Add(OptRow("Compresión rápida de atlas (BC3)", "Comprime las hojas a BC3/DXT5 al hornearlas: 75% menos VRAM que RGBA y ~100x más rápido de codificar que BC7.", optBc7EncodeBox));
        card.Children.Add(OptRow("Blits GPU del bake", "Hornea las hojas copiando texturas en GPU. Apagar usa copia CPU píxel a píxel (más lento, mismo resultado).", optGpuAtlasBox));
        card.Children.Add(OptRow("Jobs asíncronos", "Corre pathfinding y jobs de grilla en hilos secundarios. Por defecto el motor va inline.", optAsyncJobsBox));
        card.Children.Add(OptRow("Workers", "Cantidad de hilos para los jobs asíncronos. Solo aplica con jobs asíncronos activados.", optJobWorkersBox));
        card.Children.Add(OptRow("Batching de plantas", "Dibuja plantas CutoutPlant agrupadas en pocos draws, con orden de profundidad preservado.", optPlantBatchingBox));
        card.Children.Add(OptRow("Batching de cutouts opacos", "Agrupa estructuras y objetos Cutout/CutoutComplex/CutoutSkin con alpha-test y profundidad en pocos draws, sin cruzar otros items.", optCutoutBatchingBox));
        card.Children.Add(OptRow("Batching de terreno crudo", "Junta las secciones de terreno del mismo material en pocos draws, sin bake: mantiene la nitidez original. Solo con el bake de terreno apagado.", optTerrainBatchingBox));
        card.Children.Add(OptRow("Plantas alpha0 (experimental)", "Recorta por alfa sin escribir profundidad. Puede verse distinto; por defecto alpha-test clásico.", optPlantAlpha0Box));
        card.Children.Add(OptRow("Estrellas: descarte alpha (experimental)", "No dibuja píxeles transparentes del cielo estrellado (menos overdraw).", optStarsDiscardBox));
        card.Children.Add(OptRow("Estrellas: mips (experimental)", "Muestrea el cielo con mips en vez de nivel fijo.", optStarsMipBox));
        card.Children.Add(OptRow("Terreno temprano (experimental)", "Corta el cálculo del shader de terreno/mundo cuando la máscara ya es opaca.", optTerrainEarlyBox));
        card.Children.Add(OptRow("Blend aditivo con alpha (experimental)", "Suma con peso alpha en vez de suma pura en brillos y overlays.", optAdditiveAlphaBox));
        card.Children.Add(OptRow("Familias de shaders (experimental)", "Clasifica shaders nuevos (motes, aditivos, transparentes) usando el registro de ShaderDefs.", optShaderFamilyBox));
        card.Children.Add(OptRow("Modo de upload de buffers de malla", "Estrategia al re-subir buffers que cambian de tamaño: subdata (actual), orphan o bufferdata (a medir).", optMeshBufferModeBox));
        card.Children.Add(OptRow("Hilo de render", "Dibuja en un hilo separado del de lógica (como Unity). Apagarlo es modo diagnóstico inline.", optRenderThreadBox));
        card.Children.Add(OptRow("Bake de terreno", "Hornea el terreno en tiles para reducir draws. Apagarlo mantiene la textura original 1024 y la nitidez del suelo. Por defecto apagado por borroso.", optTerrainBakeBox));
        card.Children.Add(OptRow("Bake de light overlay", "Hornea la iluminación por secciones en un render target para reducir draws.", optLightOverlayBakeBox));
        card.Children.Add(OptRow("Bake por tiles", "Divide el bake de terreno/light overlay en tiles de 512 px. Requiere algún bake activo.", optBakeTilesBox));
        card.Children.Add(OptRow("Tamaño de tile de bake (px)", "Resolución de cada tile de bake. Subir mejora la nitidez; cuesta VRAM y tiempo de horneado.", optBakeTileSizeBox));
        card.Children.Add(OptRow("Mundo por tile de bake", "Unidades de mundo que cubre cada tile (51 por defecto). Bajarlo acerca la resolución a la nativa a costa de más tiles y VRAM.", optBakeTileWorldBox));
        card.Children.Add(OptRow("Mips de tiles de bake", "Genera los mips del bake antes de dibujar (before), después (after) o nunca (off).", optBakeTileMipsBox));
        card.Children.Add(OptRow("Blend legacy de tiles (experimental)", "Mezcla legacy al componer los tiles de bake. Por defecto la mezcla nueva.", optBakeTileLegacyBlendBox));
        card.Children.Add(OptRow("Bake de niebla (experimental)", "Hornea la niebla de guerra por tiles para reducir draws. Por defecto apagado.", optFogBakeBox));
        card.Children.Add(OptRow("Batching de mundo", "Agrupa draws del mapa del mundo/planeta.", optWorldBatchBox));
        card.Children.Add(OptRow("Culling de celdas de terreno", "Descarta triángulos de terreno cubiertos por construcciones que tapan el piso.", optTerrainCullingBox));
        card.Children.Add(OptRow("Plant quad-only", "Reduce mallas de plantas planas a un quad para bajar vértices.", optPlantQuadOnlyBox));
        card.Children.Add(OptRow("Shadow order", "Reordena sombras y máscaras para reducir cambios de estado.", optShadowOrderBox));
        card.Children.Add(OptRow("Omitir nubes vacías", "No encola capas de nubes con opacidad cero.", optSkipCloudsBox));
        card.Children.Add(OptRow("Omitir estrellas", "No dibuja el cielo estrellado en el mundo.", optSkipStarsBox));
        card.Children.Add(OptRow("Diferir skybox", "Dibuja el skybox al final del pase del mundo.", optDeferSkyboxBox));
        card.Children.Add(OptRow("Culling del mundo", "Aplica culling de caras en el mundo/planeta.", optWorldCullBox));
        card.Children.Add(OptRow("Frente del culling del mundo", "Sentido de las caras frontales en el pase del mundo (cw por defecto, ccw opcional). Solo con culling activo.", optWorldCullFrontBox));
        card.Children.Add(OptRow("Fast path del shader del mundo", "Usa la variante rápida del shader de terreno/océano del mundo.", optWorldShaderFastBox));
        card.Children.Add(OptRow("Especialización del shader del mundo", "Compila variantes especializadas por modo para el mundo/planeta.", optWorldShaderSpecializedBox));
        card.Children.Add(OptRow("Especialización de shaders del mapa", "Compila variantes especializadas de terreno, plantas y cutouts.", optMapShaderSpecBox));
        card.Children.Add(OptRow("Caché de shaders en disco", "Reutiliza programas de shader compilados entre sesiones en vez de recompilarlos en cada arranque.", optShaderCacheBox));
        card.Children.Add(OptRow("Texturas DDS de mods", "Prefiere los .dds montados sobre los PNG sueltos al cargar texturas de mods y del juego.", optDdsTexturesBox));
        card.Children.Add(OptRow("Caché de layout de texto", "Reutiliza medidas de texto/armado de líneas ya calculadas en vez de re-medir.", optTextLayoutCacheBox));
        card.Children.Add(OptRow("Compresión genérica de texturas (experimental)", "Comprime texturas genéricas a S3TC si el hardware lo soporta. Por defecto apagado.", optGenericTextureCompressionBox));
        card.Children.Add(OptRow("Rasterización multisample (MSAA)", "MSAA 2x por hardware en la ventana: suaviza bordes a costa de rendimiento. Por defecto desactivado.", optMultisampleBox));
        card.Children.Add(OptRow("Filtrado anisotrópico", "Filtrado anisotrópico hasta 4x según el hardware. Apagar usa filtrado básico (diagnóstico).", optAnisotropyBox));
        return card;
    }

    private static CheckBox MakeCheck(string label, string description)
    {
        var box = new CheckBox { Margin = new Thickness(0, 0, 10, 0) };
        ToolTip.SetTip(box, description);
        return box;
    }

    private static ComboBox MakeCombo(string[] items)
    {
        var combo = new ComboBox { MinWidth = 110 };
        foreach (string item in items)
        {
            combo.Items.Add(item);
        }
        if (items.Length > 0)
        {
            combo.SelectedIndex = 0;
        }
        return combo;
    }

    private static StackPanel OptRow(string label, string description, Control control)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var caption = new StackPanel { Spacing = 2, Width = 440 };
        caption.Children.Add(Ui.Text(label, 13, Ui.TextHex));
        var desc = Ui.Muted(description, 12);
        caption.Children.Add(desc);
        row.Children.Add(caption);
        row.Children.Add(control);
        return row;
    }

    private Button MakeOpenButton(string text, Action action)
    {
        Button button = Ui.Button(text);
        button.Click += (_, _) => action();
        return button;
    }

    private void SaveSettingsClick(object sender, RoutedEventArgs e)
    {
        string game = (settingsGameDirBox.Text ?? "").Trim();
        string mods = (settingsModsDirBox.Text ?? "").Trim();
        string steamCmd = (settingsSteamCmdBox.Text ?? "").Trim();
        string key = (settingsSteamKeyBox.Text ?? "").Trim();
        config.GameDir = game;
        config.ModsDir = mods;
        config.SteamCmdPath = steamCmd;
        config.SteamApiKey = key;
        config.CheckModUpdatesOnStartup = autoCheckModsBox?.IsChecked == true;
        config.CheckLauncherUpdatesOnStartup = autoCheckLauncherBox?.IsChecked == true;
        if (optAtlasCompressionBox is not null)
        {
            config.AtlasCompression = optAtlasCompressionBox.IsChecked == true;
            config.Bc7AtlasEncode = optBc7EncodeBox.IsChecked == true;
            config.GpuAtlasBlits = optGpuAtlasBox.IsChecked == true;
            config.AsyncJobs = optAsyncJobsBox.IsChecked == true;
            if (int.TryParse(optJobWorkersBox.SelectedItem?.ToString(), out int workers))
            {
                config.JobWorkers = workers;
            }
            config.PlantBatching = optPlantBatchingBox.IsChecked == true;
            config.CutoutBatching = optCutoutBatchingBox.IsChecked == true;
            config.TerrainBatching = optTerrainBatchingBox.IsChecked == true;
            config.PlantAlpha0 = optPlantAlpha0Box.IsChecked == true;
            config.StarsAlphaDiscard = optStarsDiscardBox.IsChecked == true;
            config.StarsMip = optStarsMipBox.IsChecked == true;
            config.TerrainLandEarly = optTerrainEarlyBox.IsChecked == true;
            config.AdditiveAlpha = optAdditiveAlphaBox.IsChecked == true;
            config.ShaderFamilyMap = optShaderFamilyBox.IsChecked == true;
            config.MeshBufferMode = optMeshBufferModeBox.SelectedItem?.ToString() ?? "subdata";
            config.RenderThread = optRenderThreadBox.IsChecked == true;
            config.TerrainBake = optTerrainBakeBox.IsChecked == true;
            config.LightOverlayBake = optLightOverlayBakeBox.IsChecked == true;
            config.BakeTiles = optBakeTilesBox.IsChecked == true;
            config.WorldBatch = optWorldBatchBox.IsChecked == true;
            config.TerrainCellCulling = optTerrainCullingBox.IsChecked == true;
            config.PlantQuadOnly = optPlantQuadOnlyBox.IsChecked == true;
            config.ShadowOrder = optShadowOrderBox.IsChecked == true;
            config.SkipClouds = optSkipCloudsBox.IsChecked == true;
            config.SkipStars = optSkipStarsBox.IsChecked == true;
            config.DeferSkybox = optDeferSkyboxBox.IsChecked == true;
            config.WorldCull = optWorldCullBox.IsChecked == true;
            config.WorldShaderFast = optWorldShaderFastBox.IsChecked == true;
            config.WorldShaderSpecialized = optWorldShaderSpecializedBox.IsChecked == true;
            config.MapShaderSpecialization = optMapShaderSpecBox.IsChecked == true;
            config.FogBake = optFogBakeBox.IsChecked == true;
            config.BakeTileLegacyBlend = optBakeTileLegacyBlendBox.IsChecked == true;
            if (int.TryParse(optBakeTileSizeBox.SelectedItem?.ToString(), out int bakeTileSize))
            {
                config.BakeTileSize = bakeTileSize;
            }

            if (int.TryParse(optBakeTileWorldBox.SelectedItem?.ToString(), out int bakeTileWorld))
            {
                config.BakeTileWorld = bakeTileWorld;
            }

            config.BakeTileMips = optBakeTileMipsBox.SelectedItem?.ToString() ?? "before";
            config.WorldCullFront = optWorldCullFrontBox.SelectedItem?.ToString() ?? "cw";
            config.ShaderCache = optShaderCacheBox.IsChecked == true;
            config.DdsTextures = optDdsTexturesBox.IsChecked == true;
            config.TextLayoutCache = optTextLayoutCacheBox.IsChecked == true;
            config.GenericTextureCompression = optGenericTextureCompressionBox.IsChecked == true;
            config.MultisampleRasterization = optMultisampleBox.IsChecked == true;
            config.Anisotropy = optAnisotropyBox.IsChecked == true;
            config.NormalizeOptimizations();
            optBc7EncodeBox.IsChecked = config.Bc7AtlasEncode;
            optAtlasCompressionBox.IsChecked = config.AtlasCompression;
            RefreshOptimizationDependencies();
        }
        config.Save();
        gameDirBox.Text = game;
        modsDirBox.Text = string.IsNullOrWhiteSpace(mods) ? LauncherPaths.DefaultModsDir(game) : mods;
        settingsStatusText.Text = "Ajustes guardados.";
        AppendLog("[launcher] ajustes guardados");
        RefreshAllStatus();
        RefreshSteamCmdStatus();
    }
}
