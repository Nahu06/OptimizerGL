using System.Reflection;
using System.Runtime.Loader;
using HarmonyLib;
using OptimizerGL.Compat;
using RimWorld.Engine;
using EngineHost = RimWorld.Engine.Engine;
using MissingLog = RimWorld.Engine.Missing;

namespace RimWorld.Host;

public static class Program
{
    public static int Main(string[] args)
    {
        StartupProfiler.Init();
        if (args.Length == 0)
        {
            Console.Error.WriteLine(HostPaths.Usage());
            return 2;
        }

        if (!HostPaths.TryParse(args, out HostPaths paths, out string pathError))
        {
            Console.Error.WriteLine(pathError);
            Console.Error.WriteLine(HostPaths.Usage());
            return 2;
        }

        if (paths.Help)
        {
            Console.WriteLine(HostPaths.Usage());
            return 0;
        }

        if (args.Contains("--difftest"))
        {
            return DiffTest(paths.GameDir, paths.ManagedDir);
        }

        if (args.Contains("--dump"))
        {
            return Dump(paths, args);
        }

        if (args.Contains("--gltest"))
        {
            return GlTest();
        }

        if (paths.CompatCheck || args.Contains("--compat-check"))
        {
            CompatibilityCheckResult check = CompatibilityValidator.Validate(paths.GameDir, paths.AssetsDir, CompatibilityOptionsFor(paths));
            PrintCompatibilityResult(check);
            return check.Ok ? 0 : 2;
        }

        if (!paths.PrepareDirectories(out string directoryError))
        {
            Console.Error.WriteLine(directoryError);
            return 2;
        }

        CompatibilityCheckResult compatibility = CompatibilityValidator.Validate(paths.GameDir, paths.AssetsDir, CompatibilityOptionsFor(paths));
        if (!compatibility.Ok)
        {
            WriteCompatibilityFailure(paths, compatibility);
            return 2;
        }
        Console.WriteLine($"[compat] {compatibility.Message}");
        Console.WriteLine($"[compat] huella={compatibility.Fingerprint} configuracion={compatibility.MatchedConfiguration}");
        foreach (string warning in compatibility.Warnings)
        {
            Console.WriteLine($"[compat][warn] {warning}");
        }
        if (args.Contains("--modtest"))
        {
            return ModTest(paths, args);
        }
        return Run(paths, args, compatibility);
    }

    private static CompatibilityValidationOptions CompatibilityOptionsFor(HostPaths paths)
    {
        return new CompatibilityValidationOptions
        {
            DevRoot = paths.Portable ? paths.PortableRoot : Directory.GetCurrentDirectory()
        };
    }

    private static void PrintCompatibilityResult(CompatibilityCheckResult check)
    {
        if (check.Ok)
        {
            Console.WriteLine($"[compat] ok=true code={check.Code} version={check.GameVersion} fingerprint={check.Fingerprint} manifest_fingerprint={check.ManifestFingerprint} configuration={check.MatchedConfiguration} cache_namespace={check.CacheNamespace}");
            Console.WriteLine($"[compat] {check.Message}");
        }
        else
        {
            Console.WriteLine($"[compat] ok=false code={check.Code} version={check.GameVersion} fingerprint={check.Fingerprint} manifest_fingerprint={check.ManifestFingerprint}");
            Console.WriteLine($"[compat][error] {check.Code}: {check.Message}");
        }
        foreach (string warning in check.Warnings)
        {
            Console.WriteLine($"[compat][warn] {warning}");
        }
    }

    private static void WriteCompatibilityFailure(HostPaths paths, CompatibilityCheckResult check)
    {
        string line = $"[compat][error] {check.Code}: {check.Message}";
        Console.Error.WriteLine(line);
        foreach (string warning in check.Warnings)
        {
            Console.Error.WriteLine($"[compat][warn] {warning}");
        }
        AppendCompatibilityLog(paths, check.Code, check.Message);
    }

    private static void AppendCompatibilityLog(HostPaths paths, string code, string message)
    {
        try
        {
            Directory.CreateDirectory(paths.LogsDir);
            string logPath = Path.Combine(paths.LogsDir, "compatibility.log");
            string line = $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ} code={code} message={message.Replace('\n', ' ').Replace('\r', ' ')}{Environment.NewLine}";
            File.AppendAllText(logPath, line);
        }
        catch
        {
        }
    }

    private static int mainThreadId;

    private static void InitializeUnityCompatRuntime()
    {
        var core = Waylith.Runtime.WaylithRuntime.Current;
        string logDirectory = Path.GetDirectoryName(EngineHost.ConsoleLogPath) ?? EngineHost.PersistentDataPath;
        core.ConfigurePaths(
            EngineHost.DataPath,
            EngineHost.PersistentDataPath,
            EngineHost.TemporaryCachePath,
            logDirectory,
            EngineHost.CachePath);
        mainThreadId = Environment.CurrentManagedThreadId;
        core.App.MainThreadId = mainThreadId;
        _ = new Waylith.UnityCompat.UnityRuntime(core);
    }

    private static bool MainThreadPrefix(ref bool __result)
    {
        __result = Environment.CurrentManagedThreadId == mainThreadId;
        return false;
    }

    private static bool FalsePrefix(ref bool __result)
    {
        __result = false;
        return false;
    }

    private static bool SkipPrefix()
    {
        return false;
    }

    private static bool LogGameMessage(string __0)
    {
        EngineHost.Log.Message("[msg] " + __0);
        return true;
    }

    private static bool steamLibChecked;
    private static bool steamLibMissing;

    private static bool SkipSteamInitIfLibMissing()
    {
        if (!steamLibChecked)
        {
            steamLibChecked = true;
            steamLibMissing = !SteamApi64Present();
            if (steamLibMissing)
            {
                Console.WriteLine("[steam] steam_api64 no encontrado en la copia; Steam queda inactivo");
            }
        }

        return !steamLibMissing;
    }

    private static bool SteamApi64Present()
    {
        var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddDir(string dir)
        {
            if (!string.IsNullOrEmpty(dir))
            {
                dirs.Add(dir);
            }
        }

        AddDir(AppContext.BaseDirectory);
        AddDir(Directory.GetCurrentDirectory());
        string location = gameAssemblyRef?.Location;
        if (!string.IsNullOrEmpty(location))
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(location));
            for (int i = 0; i < 4 && !string.IsNullOrEmpty(dir); i++)
            {
                AddDir(dir);
                dir = Path.GetDirectoryName(dir);
            }
        }

        foreach (string dir in dirs)
        {
            if (File.Exists(Path.Combine(dir, "steam_api64.so")) || File.Exists(Path.Combine(dir, "libsteam_api64.so")))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SkipScreenshotTakerWhenNoKeyPrefs()
    {
        try
        {
            var keyPrefsType = gameAssemblyRef?.GetType("Verse.KeyPrefs");
            object data = keyPrefsType?.GetProperty("KeyPrefsData", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            return data is not null;
        }
        catch
        {
            return true;
        }
    }

    private static bool GuardKeyBinding(ref bool __result)
    {
        try
        {
            var keyPrefsType = gameAssemblyRef?.GetType("Verse.KeyPrefs");
            object data = keyPrefsType?.GetProperty("KeyPrefsData", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            if (data is null)
            {
                __result = false;
                return false;
            }
        }
        catch
        {
        }

        return true;
    }

    private static bool modTestHadErrors;

    private static bool LogGameError(string __0)
    {
        modTestHadErrors = true;
        EngineHost.Log.Message("[gamelog-error] " + __0);
        return true;
    }

    private static bool LogGameInfo(string __0)
    {
        if (__0 is not null && __0.StartsWith("--- Main thread ---", StringComparison.Ordinal) && !StartupProfiler.DeepEnabled)
        {
            return true;
        }

        EngineHost.Log.Message("[gamelog] " + __0);
        return true;
    }

    private static Assembly gameAssemblyRef;
    private static string isolatedModsFolder;
    private static MethodInfo startupLongEventWaitingGetter;
    private static MethodInfo startupWorldSelectedGetter;
    private static bool startupMenuMarked;
    private static bool startupPlayMarked;
    private static bool startupWorldMarked;

    private static void MarkStartupSceneReady(Assembly assembly, string scene)
    {
        if (!StartupProfiler.Enabled || (startupMenuMarked && startupPlayMarked && startupWorldMarked))
        {
            return;
        }

        if (startupLongEventWaitingGetter is null)
        {
            Type type = assembly.GetType("Verse.LongEventHandler");
            startupLongEventWaitingGetter = type?.GetProperty("AnyEventNowOrWaiting", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetMethod;
            Type worldUtilType = assembly.GetType("RimWorld.Planet.WorldRendererUtility");
            startupWorldSelectedGetter = worldUtilType?.GetProperty("WorldSelected", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetMethod;
        }

        if (startupLongEventWaitingGetter is null)
        {
            return;
        }

        object waitingValue = startupLongEventWaitingGetter.Invoke(null, null);
        if (!(waitingValue is bool waiting) || waiting)
        {
            return;
        }

        if (scene == "Entry" && !startupMenuMarked)
        {
            startupMenuMarked = true;
            StartupProfiler.Mark("menu-ready");
        }
        else if (scene == "Play")
        {
            if (!startupPlayMarked)
            {
                startupPlayMarked = true;
                StartupProfiler.Mark("play-ready");
            }

            if (!startupWorldMarked && startupWorldSelectedGetter is not null)
            {
                object selectedValue = startupWorldSelectedGetter.Invoke(null, null);
                if (selectedValue is bool selected && selected)
                {
                    startupWorldMarked = true;
                    StartupProfiler.Mark("world-ready");
                }
            }
        }
    }
    private static readonly bool TerrainCellCullingEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_TERRAIN_CELL_CULLING"), "1", StringComparison.Ordinal);
    private static bool terrainOccupancyDirty = true;
    private static bool terrainOccupancyComputedOnce;
    private static bool terrainOccupancyUnavailable;
    private static bool terrainOccupancyMembersResolved;
    private static bool terrainOccupancyLogged;
    private static double terrainOccupancyLastComputeSeconds = -100.0;
    private static PropertyInfo terrainOccupancyCurrentMapProperty;
    private static PropertyInfo terrainOccupancyMapSizeProperty;
    private static FieldInfo terrainOccupancyMapSizeField;
    private static PropertyInfo terrainOccupancyMapThingGridProperty;
    private static FieldInfo terrainOccupancyMapThingGridField;
    private static MethodInfo terrainOccupancyThingAtMethod;
    private static FieldInfo terrainOccupancyThingDefField;
    private static FieldInfo terrainOccupancyDefCoversFloorField;
    private static FieldInfo terrainOccupancyIntVecXField;
    private static FieldInfo terrainOccupancyIntVecZField;
    private static PropertyInfo terrainOccupancyThingPositionProperty;
    private static readonly bool RenderThreadDisabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_RENDER_THREAD"), "0", StringComparison.Ordinal);
    private static readonly bool GuiDiagnosticsEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_GUI_DIAGNOSTICS"), "1", StringComparison.Ordinal);
    private static int guiDiagnosticPasses;
    private static Type terrainOccupancyIntVec3Type;
    private static object terrainOccupancyBuildingCategory;

    private static void DictPostfix(Type dictType, ref object __result)
    {
        try
        {
            var method = typeof(Program).GetMethod(nameof(DictFieldSetter), BindingFlags.Static | BindingFlags.NonPublic);
            __result = Delegate.CreateDelegate(__result.GetType(), method);
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }
    }

    private static bool GameIsDef(Type type)
    {
        try
        {
            var genTypes = gameAssemblyRef?.GetType("Verse.GenTypes");
            var method = genTypes?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "IsDef" && m.GetParameters().Length == 1);
            return method?.Invoke(null, new object[] { type }) is bool result && result;
        }
        catch
        {
            return false;
        }
    }

    private static bool DictValidateListNode(System.Xml.XmlNode node, System.Xml.XmlNode parent, Type dictType)
    {
        try
        {
            var loader = gameAssemblyRef?.GetType("Verse.DirectXmlToObject");
            var method = loader?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "ValidateListNode" && m.GetParameters().Length == 3);
            return method?.Invoke(null, new object[] { node, parent, dictType }) is not bool result || result;
        }
        catch
        {
            return true;
        }
    }

    private static object ParseDictValue(Type valueType, System.Xml.XmlNode node)
    {
        if (node is null)
        {
            return valueType.IsValueType ? Activator.CreateInstance(valueType) : null;
        }

        var isNull = node.Attributes?["IsNull"];
        if (isNull is not null && isNull.Value == "true")
        {
            return valueType.IsValueType ? Activator.CreateInstance(valueType) : null;
        }

        if (valueType == typeof(string))
        {
            return node.InnerText;
        }

        if (valueType.IsEnum)
        {
            return Enum.Parse(valueType, node.InnerText);
        }

        try
        {
            var parseHelper = gameAssemblyRef?.GetType("Verse.ParseHelper");
            var fromString = parseHelper?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "FromString" && !m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
            if (fromString is not null)
            {
                return fromString.Invoke(null, new object[] { node.InnerText, valueType });
            }
        }
        catch
        {
        }

        object instance = Activator.CreateInstance(valueType);
        var setterType = gameAssemblyRef?.GetType("Verse.DirectXmlToObjectNew");
        var getSetter = setterType?.GetMethod("GetFieldSetterForType", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        foreach (System.Xml.XmlNode child in node.ChildNodes)
        {
            if (child.NodeType != System.Xml.XmlNodeType.Element || getSetter is null)
            {
                continue;
            }

            var childField = valueType.GetField(child.Name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (childField is null)
            {
                continue;
            }

            object childSetter = getSetter.Invoke(null, new object[] { childField.FieldType });
            ((Delegate)childSetter).DynamicInvoke(instance, childField, child, valueType);
        }

        return instance;
    }

    private static void DictFieldSetter(object target, FieldInfo field, System.Xml.XmlNode node, Type parentType)
    {
        Type dictType = field.FieldType;
        Type keyType = dictType.GetGenericArguments()[0];
        Type valueType = dictType.GetGenericArguments()[1];
        var isNull = node.Attributes?["IsNull"];
        if (isNull is not null && isNull.Value == "true")
        {
            field.SetValue(target, null);
            return;
        }

        var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictType);
        bool crossReference = GameIsDef(keyType) || GameIsDef(valueType);
        foreach (System.Xml.XmlNode child in node.ChildNodes)
        {
            if (child.NodeType != System.Xml.XmlNodeType.Element)
            {
                continue;
            }

            if (!DictValidateListNode(child, node, dictType))
            {
                continue;
            }

            if (crossReference)
            {
                try
                {
                    var crossRefType = gameAssemblyRef?.GetType("Verse.DirectXmlCrossRefLoader");
                    var register = crossRefType?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                        .FirstOrDefault(m => m.Name == "RegisterDictionaryWantsCrossRef" && m.IsGenericMethodDefinition);
                    register?.MakeGenericMethod(keyType, valueType).Invoke(null, new object[] { dictionary, child, node.Name });
                }
                catch
                {
                }

                continue;
            }

            var keyNode = child["key"];
            var valueNode = child["value"];
            if (keyNode is null || valueNode is null)
            {
                continue;
            }

            object key = ParseDictValue(keyType, keyNode);
            object value = ParseDictValue(valueType, valueNode);
            if (!dictionary.Contains(key))
            {
                dictionary.Add(key, value);
            }
            else
            {
                dictionary[key] = value;
            }
        }

        field.SetValue(target, dictionary);
    }

    private static bool ApplyPatches(Assembly assembly, string logDirectory = null, string isolatedMods = null)
    {
        gameAssemblyRef = assembly;
        isolatedModsFolder = isolatedMods;
        PatchAudit.Reset();
        try
        {
            var harmony = new Harmony("rimworld.opengl");

            var unityData = assembly.GetType("Verse.UnityData");
            var mainThreadProperty = unityData?.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(property => property.Name == "IsInMainThread");
            mainThreadId = Environment.CurrentManagedThreadId;
            PatchAudit.Patch(harmony, PatchRequirement.Critical, "unity-main-thread", "Verse.UnityData.IsInMainThread", unityData, mainThreadProperty?.GetMethod, prefix: ProgramPrefix(nameof(MainThreadPrefix)));

            if (!string.IsNullOrEmpty(isolatedModsFolder))
            {
                var filePaths = assembly.GetType("Verse.GenFilePaths");
                var getOrCreateModsFolder = filePaths?.GetMethod("GetOrCreateModsFolder", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                PatchAudit.Patch(harmony, PatchRequirement.Critical, "isolated-mods-folder", "Verse.GenFilePaths.GetOrCreateModsFolder", filePaths, getOrCreateModsFolder, prefix: ProgramPrefix(nameof(IsolatedModsFolderPrefix)));
            }

            var dictSetterType = assembly.GetType("Verse.DirectXmlToObjectNew");
            var createDict = dictSetterType?.GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "CreateFieldSetterForDict");
            PatchAudit.Patch(harmony, PatchRequirement.Critical, "direct-xml-dict-setter", "Verse.DirectXmlToObjectNew.CreateFieldSetterForDict", dictSetterType, createDict, postfix: ProgramPrefix(nameof(DictPostfix)));

            var logType = assembly.GetType("Verse.Log");
            var tryOpen = logType?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(method => method.Name == "TryOpenLogWindow" && method.GetParameters().Length == 0);
            PatchAudit.Patch(harmony, PatchRequirement.Optional, "log-open-window", "Verse.Log.TryOpenLogWindow", logType, tryOpen, prefix: ProgramPrefix(nameof(SkipPrefix)));

            var messagesType = assembly.GetType("Verse.Messages");
            var messageMethod = messagesType?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "Message" && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(string));
            PatchAudit.Patch(harmony, PatchRequirement.Optional, "messages-message", "Verse.Messages.Message", messagesType, messageMethod, prefix: ProgramPrefix(nameof(LogGameMessage)));

            var gameLogType = assembly.GetType("Verse.Log");
            var logError = gameLogType?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "Error" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));
            PatchAudit.Patch(harmony, PatchRequirement.Optional, "log-error", "Verse.Log.Error", gameLogType, logError, prefix: ProgramPrefix(nameof(LogGameError)));

            var logMessage = gameLogType?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "Message" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));
            PatchAudit.Patch(harmony, PatchRequirement.Optional, "log-message", "Verse.Log.Message", gameLogType, logMessage, prefix: ProgramPrefix(nameof(LogGameInfo)));

            var keyBindingDef = assembly.GetType("Verse.KeyBindingDef");
            foreach (string getterName in new[] { "get_KeyDownEvent", "get_JustPressed", "get_IsDown" })
            {
                var getter = keyBindingDef?.GetMethod(getterName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                PatchAudit.Patch(harmony, PatchRequirement.Critical, "keybinding-" + getterName, "Verse.KeyBindingDef." + getterName, keyBindingDef, getter, prefix: ProgramPrefix(nameof(GuardKeyBinding)));
            }

            var steamManager = assembly.GetType("Verse.Steam.SteamManager");
            var steamInit = steamManager?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "InitIfNeeded" && m.GetParameters().Length == 0);
            PatchAudit.Patch(harmony, PatchRequirement.Optional, "steam-init-skip-without-lib", "Verse.Steam.SteamManager.InitIfNeeded", steamManager, steamInit, prefix: ProgramPrefix(nameof(SkipSteamInitIfLibMissing)));

            var screenshotTaker = assembly.GetType("Verse.ScreenshotTaker");
            var screenshotUpdate = screenshotTaker?.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == "Update" && m.GetParameters().Length == 0);
            PatchAudit.Patch(harmony, PatchRequirement.Optional, "screenshot-taker-update", "Verse.ScreenshotTaker.Update", screenshotTaker, screenshotUpdate, prefix: ProgramPrefix(nameof(SkipScreenshotTakerWhenNoKeyPrefs)));

            GameUpdateProfiler.Install(harmony, assembly);
            StartupMethodProfiler.Install(harmony, assembly);

            var textType = assembly.GetType("Verse.Text");
            var tinySupported = textType?.GetProperty("TinyFontSupported", BindingFlags.Public | BindingFlags.Static)?.GetMethod;
            PatchAudit.Patch(harmony, PatchRequirement.Optional, "tiny-font-supported", "Verse.Text.TinyFontSupported", textType, tinySupported, prefix: ProgramPrefix(nameof(FalsePrefix)));

            if (TerrainCellCullingEnabled)
            {
                var thingGridType = assembly.GetType("Verse.ThingGrid");
                bool anyThingGrid = false;
                if (thingGridType is not null)
                {
                    foreach (var method in thingGridType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    {
                        if (method.Name == "Register" || method.Name == "Deregister")
                        {
                            anyThingGrid = true;
                            var postfix = ProgramPrefix(method.Name == "Register" ? nameof(RegisterTerrainOccupancyCell) : nameof(DeregisterTerrainOccupancyCell));
                            string target = $"Verse.ThingGrid.{method.Name}/{method.GetParameters().Length}";
                            PatchAudit.Patch(harmony, PatchRequirement.Optional, "thinggrid-" + method.Name, target, thingGridType, method, postfix: postfix);
                        }
                    }
                }
                if (!anyThingGrid)
                {
                    PatchAudit.Missing(PatchRequirement.Optional, "thinggrid-occupancy", "Verse.ThingGrid.Register/Deregister", "métodos de ocupación de terreno no encontrados");
                }
            }
        }
        catch (Exception exception)
        {
            PatchAudit.Failed(PatchRequirement.Critical, "apply-patches", "Program.ApplyPatches", exception);
        }
        PatchAudit.WriteReport(logDirectory);
        Console.WriteLine($"[compat] patches applied={PatchAudit.AppliedCount} missing={PatchAudit.MissingCount} failed={PatchAudit.FailedCount} critical_failures={(PatchAudit.HasCriticalFailure ? "yes" : "no")}");
        return !PatchAudit.HasCriticalFailure;
    }

    private static bool IsolatedModsFolderPrefix(string folderName, ref string __result)
    {
        if (!string.Equals(folderName, "Mods", StringComparison.Ordinal) || string.IsNullOrEmpty(isolatedModsFolder))
        {
            return true;
        }

        try
        {
            Directory.CreateDirectory(isolatedModsFolder);
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }

        // No caer al mods folder de la instalación: una falla debe ser visible,
        // no hacer que el juego cargue mods ajenos al runtime aislado.
        __result = isolatedModsFolder;
        return false;
    }

    private static HarmonyMethod ProgramPrefix(string methodName)
    {
        return new HarmonyMethod(typeof(Program).GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic));
    }

    private static bool TryGetThingCell(object thing, out int x, out int z)
    {
        x = 0;
        z = 0;
        if (thing is null || terrainOccupancyThingPositionProperty is null
            || terrainOccupancyIntVecXField is null || terrainOccupancyIntVecZField is null)
        {
            return false;
        }

        object position = terrainOccupancyThingPositionProperty.GetValue(thing);
        if (position is null)
        {
            return false;
        }

        x = (int)terrainOccupancyIntVecXField.GetValue(position);
        z = (int)terrainOccupancyIntVecZField.GetValue(position);
        return true;
    }

    private static bool ThingCoversFloor(object thing)
    {
        if (thing is null || terrainOccupancyThingDefField is null || terrainOccupancyDefCoversFloorField is null)
        {
            return false;
        }

        object def = terrainOccupancyThingDefField.GetValue(thing);
        return def is not null && terrainOccupancyDefCoversFloorField.GetValue(def) is true;
    }

    private static void RegisterTerrainOccupancyCell(object __0)
    {
        if (!ThingCoversFloor(__0))
        {
            return;
        }

        if (!TryGetThingCell(__0, out int x, out int z) || !TerrainOccupancy.SetCoveringCell(x, z, true))
        {
            terrainOccupancyDirty = true;
        }
    }

    private static void DeregisterTerrainOccupancyCell(object __0)
    {
        if (!ThingCoversFloor(__0))
        {
            return;
        }

        if (!TryGetThingCell(__0, out int x, out int z))
        {
            terrainOccupancyDirty = true;
            return;
        }

        bool covering = false;
        try
        {
            object map = terrainOccupancyCurrentMapProperty?.GetValue(null);
            object thingGrid = map is null ? null : GetReflectedMemberValue(map, terrainOccupancyMapThingGridProperty, terrainOccupancyMapThingGridField);
            if (thingGrid is not null && terrainOccupancyThingAtMethod is not null && terrainOccupancyIntVec3Type is not null)
            {
                object cell = Activator.CreateInstance(terrainOccupancyIntVec3Type, x, 0, z);
                object thing = terrainOccupancyThingAtMethod.Invoke(thingGrid, new object[] { cell, terrainOccupancyBuildingCategory });
                covering = ThingCoversFloor(thing);
            }
            else
            {
                terrainOccupancyDirty = true;
                return;
            }
        }
        catch
        {
            terrainOccupancyDirty = true;
            return;
        }

        if (!TerrainOccupancy.SetCoveringCell(x, z, covering))
        {
            terrainOccupancyDirty = true;
        }
    }

    private static void MaybeRefreshTerrainOccupancy(double nowSeconds)
    {
        if (!TerrainCellCullingEnabled || terrainOccupancyUnavailable || !terrainOccupancyDirty)
        {
            return;
        }

        if (terrainOccupancyComputedOnce && nowSeconds - terrainOccupancyLastComputeSeconds < 0.25)
        {
            return;
        }

        try
        {
            if (RecomputeTerrainOccupancy())
            {
                terrainOccupancyDirty = false;
                terrainOccupancyComputedOnce = true;
                terrainOccupancyLastComputeSeconds = nowSeconds;
            }
        }
        catch (Exception exception)
        {
            terrainOccupancyUnavailable = true;
            terrainOccupancyDirty = false;
            Console.WriteLine($"[terrain-culling] occupancy snapshot unavailable: {exception.Message}");
        }
    }

    private static bool RecomputeTerrainOccupancy()
    {
        if (!terrainOccupancyMembersResolved)
        {
            terrainOccupancyMembersResolved = true;
            if (!ResolveTerrainOccupancyMembers())
            {
                terrainOccupancyUnavailable = true;
                Console.WriteLine("[terrain-culling] occupancy reflection members unavailable");
                return false;
            }
        }

        object map = terrainOccupancyCurrentMapProperty.GetValue(null);
        if (map is null)
        {
            return false;
        }

        object sizeValue = GetReflectedMemberValue(map, terrainOccupancyMapSizeProperty, terrainOccupancyMapSizeField);
        if (sizeValue is null)
        {
            return false;
        }

        int width = (int)terrainOccupancyIntVecXField.GetValue(sizeValue);
        int height = (int)terrainOccupancyIntVecZField.GetValue(sizeValue);
        if (width <= 0 || height <= 0)
        {
            return false;
        }

        object thingGrid = GetReflectedMemberValue(map, terrainOccupancyMapThingGridProperty, terrainOccupancyMapThingGridField);
        if (thingGrid is null)
        {
            return false;
        }

        bool[] covered = BuildCoveredCellsViaThingGrid(thingGrid, width, height);

        TerrainOccupancy.SetCoveringCells(covered, width, height);
        if (!terrainOccupancyLogged)
        {
            terrainOccupancyLogged = true;
            Console.WriteLine($"[terrain-culling] occupancy snapshot {width}x{height} ready");
        }

        return true;
    }

    private static bool ResolveTerrainOccupancyMembers()
    {
        Assembly assembly = gameAssemblyRef;
        if (assembly is null)
        {
            return false;
        }

        Type findType = assembly.GetType("Verse.Find");
        terrainOccupancyCurrentMapProperty = findType?.GetProperties(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(p => p.Name == "CurrentMap");
        Type mapType = terrainOccupancyCurrentMapProperty?.PropertyType;
        Type intVec3Type = assembly.GetType("Verse.IntVec3");
        Type thingCategoryType = assembly.GetType("Verse.ThingCategory");
        Type thingGridType = assembly.GetType("Verse.ThingGrid");
        Type thingType = assembly.GetType("Verse.Thing");
        if (mapType is null || intVec3Type is null || thingCategoryType is null || thingGridType is null || thingType is null)
        {
            Console.WriteLine("[terrain-culling] missing terrain occupancy types");
            return false;
        }

        terrainOccupancyIntVec3Type = intVec3Type;
        (terrainOccupancyMapSizeProperty, terrainOccupancyMapSizeField) = FindReflectedMember(mapType, "Size");
        (terrainOccupancyMapThingGridProperty, terrainOccupancyMapThingGridField) = FindReflectedMember(mapType, "thingGrid");
        terrainOccupancyThingAtMethod = thingGridType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(m => m.Name == "ThingAt"
                && m.GetParameters().Length == 2
                && m.GetParameters()[0].ParameterType == intVec3Type
                && m.GetParameters()[1].ParameterType == thingCategoryType);
        terrainOccupancyThingDefField = thingType.GetField("def", BindingFlags.Public | BindingFlags.Instance);
        terrainOccupancyThingPositionProperty = thingType.GetProperty("Position", BindingFlags.Public | BindingFlags.Instance);
        Type thingDefType = terrainOccupancyThingDefField?.FieldType;
        terrainOccupancyDefCoversFloorField = thingDefType?.GetField("coversFloor", BindingFlags.Public | BindingFlags.Instance);
        terrainOccupancyIntVecXField = intVec3Type.GetField("x", BindingFlags.Public | BindingFlags.Instance);
        terrainOccupancyIntVecZField = intVec3Type.GetField("z", BindingFlags.Public | BindingFlags.Instance);
        try
        {
            terrainOccupancyBuildingCategory = Enum.Parse(thingCategoryType, "Building");
        }
        catch
        {
            terrainOccupancyBuildingCategory = null;
        }

        bool resolved = terrainOccupancyCurrentMapProperty is not null
            && (terrainOccupancyMapSizeProperty is not null || terrainOccupancyMapSizeField is not null)
            && (terrainOccupancyMapThingGridProperty is not null || terrainOccupancyMapThingGridField is not null)
            && terrainOccupancyThingAtMethod is not null
            && terrainOccupancyThingDefField is not null
            && terrainOccupancyDefCoversFloorField is not null
            && terrainOccupancyIntVecXField is not null
            && terrainOccupancyIntVecZField is not null
            && terrainOccupancyBuildingCategory is not null;
        if (!resolved)
        {
            Console.WriteLine("[terrain-culling] missing terrain occupancy members");
        }

        return resolved;
    }

    private static (PropertyInfo Property, FieldInfo Field) FindReflectedMember(Type type, string name)
    {
        PropertyInfo property = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .FirstOrDefault(p => p.Name == name && p.GetIndexParameters().Length == 0);
        FieldInfo field = property is null
            ? type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static).FirstOrDefault(f => f.Name == name)
            : null;
        return (property, field);
    }

    private static object GetReflectedMemberValue(object target, PropertyInfo property, FieldInfo field)
    {
        return property is not null ? property.GetValue(target) : field?.GetValue(target);
    }

    private static bool[] BuildCoveredCellsViaThingGrid(object thingGrid, int width, int height)
    {
        Type categoryType = terrainOccupancyBuildingCategory.GetType();
        Type thingType = terrainOccupancyThingDefField.DeclaringType;
        Delegate thingAtDelegate = null;
        try
        {
            Type delegateType = typeof(Func<,,>).MakeGenericType(terrainOccupancyIntVec3Type, categoryType, thingType);
            thingAtDelegate = Delegate.CreateDelegate(delegateType, thingGrid, terrainOccupancyThingAtMethod);
        }
        catch
        {
            thingAtDelegate = null;
        }

        if (thingAtDelegate is not null)
        {
            var helperType = typeof(TerrainOccupancyQuery<,,>).MakeGenericType(terrainOccupancyIntVec3Type, categoryType, thingType);
            var buildMethod = helperType.GetMethod("Build", BindingFlags.Public | BindingFlags.Static);
            return (bool[])buildMethod.Invoke(null, new object[]
            {
                thingAtDelegate,
                terrainOccupancyThingDefField,
                terrainOccupancyDefCoversFloorField,
                terrainOccupancyBuildingCategory,
                width,
                height
            });
        }

        bool[] covering = new bool[width * height];
        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                object cell = Activator.CreateInstance(terrainOccupancyIntVec3Type, x, 0, z);
                object thing = terrainOccupancyThingAtMethod.Invoke(thingGrid, new object[] { cell, terrainOccupancyBuildingCategory });
                if (thing is null)
                {
                    continue;
                }

                object def = terrainOccupancyThingDefField.GetValue(thing);
                if (def is not null && terrainOccupancyDefCoversFloorField.GetValue(def) is true)
                {
                    covering[z * width + x] = true;
                }
            }
        }

        return covering;
    }

    private static class TerrainOccupancyQuery<TIntVec3, TCategory, TThing>
    {
        public static bool[] Build(Func<TIntVec3, TCategory, TThing> thingAt, FieldInfo defField, FieldInfo coversFloorField, TCategory category, int width, int height)
        {
            bool[] covering = new bool[width * height];
            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    TIntVec3 cell = (TIntVec3)Activator.CreateInstance(typeof(TIntVec3), x, 0, z);
                    TThing thing = thingAt(cell, category);
                    if (thing is null)
                    {
                        continue;
                    }

                    object def = defField.GetValue(thing);
                    if (def is not null && coversFloorField.GetValue(def) is true)
                    {
                        covering[z * width + x] = true;
                    }
                }
            }

            return covering;
        }
    }

    private static int GlTest()
    {
        using var graphics = new GlGraphics(800, 600, "GLTest");
        for (int frame = 0; frame < 600 && EngineHost.Running; frame++)
        {
            graphics.Clear(0xFF202020);
            graphics.DrawTexture(-1, 80f, 80f, 400f, 200f, 0f, 0f, 1f, 1f, 0xFF0000FF);
            graphics.DrawTexture(-1, 520f, 80f, 200f, 200f, 0f, 0f, 1f, 1f, 0xFF00FF00);
            graphics.DrawText("GL OK", 80f, 320f, 600f, 120f, "", 48, 0xFFFFFFFF, 0, false);
            if (frame == 30)
            {
                Console.WriteLine("[gltest] drawn");
            }
            graphics.Present();
            Thread.Sleep(16);
        }

        return 0;
    }

    private static void MountModFolders(HostPaths paths)
    {
        try
        {
            string configPath = Path.Combine(paths.DataDir, "Config", "ModsConfig.xml");
            if (!File.Exists(configPath))
            {
                return;
            }

            var doc = new System.Xml.XmlDocument();
            doc.Load(configPath);
            var active = doc.DocumentElement?.SelectSingleNode("activeMods");
            if (active is null)
            {
                return;
            }

            var roots = new List<string>();
            // Si existe un Mods junto al runtime, el prueba está completamente
            // aislado: no se montan assets de la instalación original ni de Steam.
            string isolatedMods = Path.Combine(paths.DataDir, "Mods");
            bool hasIsolatedMods = Directory.Exists(isolatedMods);
            if (hasIsolatedMods)
            {
                roots.Add(isolatedMods);
            }
            else
            {
                string gameMods = Path.Combine(paths.GameDir, "Mods");
                if (Directory.Exists(gameMods))
                {
                    roots.Add(gameMods);
                }

                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                foreach (string workshop in new[]
                {
                    Path.Combine(userProfile, ".steam", "steamapps", "workshop", "content", "294100"),
                    Path.Combine(userProfile, ".local", "share", "Steam", "steamapps", "workshop", "content", "294100")
                })
                {
                    if (Directory.Exists(workshop))
                    {
                        roots.Add(workshop);
                    }
                }
            }

            var foldersByPackage = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                foreach (string dir in Directory.GetDirectories(root))
                {
                    string packageId = ReadModPackageId(dir);
                    if (!string.IsNullOrEmpty(packageId) && !foldersByPackage.ContainsKey(packageId))
                    {
                        foldersByPackage[packageId] = dir;
                    }
                }
            }

            var mounted = new List<string>();
            foreach (System.Xml.XmlNode node in active.ChildNodes)
            {
                string id = node.InnerText?.Trim();
                if (string.IsNullOrEmpty(id) || id.StartsWith("ludeon.", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (foldersByPackage.TryGetValue(id, out string folder))
                {
                    UnityStubs.ContentPacks.MountLoadFolder(folder);
                    mounted.Add(id);
                }
            }

            EngineHost.Log.Message($"[mods] carpetas montadas: {mounted.Count} ({string.Join(", ", mounted)})");
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }
    }

    private static string ReadModPackageId(string modDir)
    {
        try
        {
            string aboutPath = Path.Combine(modDir, "About", "About.xml");
            if (!File.Exists(aboutPath))
            {
                return null;
            }

            var doc = new System.Xml.XmlDocument();
            doc.Load(aboutPath);
            return doc.DocumentElement?.SelectSingleNode("packageId")?.InnerText?.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static (int Width, int Height, bool Fullscreen) ReadInitialWindowSettings(string persistent)
    {
        int width = 1600;
        int height = 900;
        bool fullscreen = false;
        string path = Path.Combine(persistent, "Config", "Prefs.xml");
        try
        {
            if (File.Exists(path))
            {
                var doc = new System.Xml.XmlDocument();
                doc.Load(path);
                var root = doc.DocumentElement;
                if (int.TryParse(root?.SelectSingleNode("screenWidth")?.InnerText, out int parsedWidth) && parsedWidth > 0)
                {
                    width = parsedWidth;
                }
                if (int.TryParse(root?.SelectSingleNode("screenHeight")?.InnerText, out int parsedHeight) && parsedHeight > 0)
                {
                    height = parsedHeight;
                }
                if (bool.TryParse(root?.SelectSingleNode("fullscreen")?.InnerText, out bool parsedFullscreen))
                {
                    fullscreen = parsedFullscreen;
                }
            }
        }
        catch (Exception)
        {
        }
        return (width, height, fullscreen);
    }

    private static int ModTest(HostPaths paths, string[] args)
    {
        modTestHadErrors = false;
        EngineHost.DataPath = paths.DataPath;
        EngineHost.PersistentDataPath = paths.DataDir;
        EngineHost.CachePath = paths.CacheDir;
        EngineHost.AssetsPath = paths.AssetsDir;
        EngineHost.TemporaryCachePath = paths.TempDir;
        EngineHost.ConsoleLogPath = Path.Combine(paths.LogsDir, "Player.log");
        EngineHost.LogPath = Path.Combine(paths.LogsDir, "modtest-runtime.log");
        EngineHost.GameDataPath = Path.Combine(paths.GameDir, "Data");
        EngineHost.FontsPath = Path.Combine(paths.AssetsDir, "fonts");
        TextureLibrary.Root = paths.TexturesDir;
        TextLibrary.Root = paths.TextsDir;
        SoundLibrary.Root = paths.SoundsDir;
        SoundLibrary.DlcRoot = paths.DlcSoundsDir;
        InitializeUnityCompatRuntime();
        string skipAccessChecks = AppContext.GetData("WaylithClr.SkipAccessChecks")?.ToString() ?? "<no>";
        string allowInitOnlyStaticWrites = AppContext.GetData("WaylithClr.AllowInitOnlyStaticWrites")?.ToString() ?? "<no>";
        Console.WriteLine($"[modtest][runtime] WaylithClr.SkipAccessChecks={skipAccessChecks}; WaylithClr.AllowInitOnlyStaticWrites={allowInitOnlyStaticWrites}");
        EngineHost.Headless = true;
        EngineHost.Graphics = new HeadlessGraphics();
        EngineHost.Audio = new HeadlessAudio();
        Directory.CreateDirectory(paths.LogsDir);
        MountModFolders(paths);

        var context = LoadDefaultContext(paths.ManagedDir, AppContext.BaseDirectory);
        var assembly = context.LoadFromAssemblyPath(paths.TargetAssembly);
        var core = context.LoadFromAssemblyName(new AssemblyName("UnityStubs"));
        Console.WriteLine($"[modtest] host UnityStubs={typeof(UnityStubs.ContentPacks).Assembly.Location}");
        Console.WriteLine($"[modtest] game UnityStubs={core.Location} context={AssemblyLoadContext.GetLoadContext(core)?.Name}");

        string isolatedMods = Path.Combine(paths.DataDir, "Mods");
        if (!ApplyPatches(assembly, paths.LogsDir, Directory.Exists(isolatedMods) ? isolatedMods : null))
        {
            return 4;
        }

        try
        {
            Type initializer = assembly.GetType("Verse.UnityDataInitializer");
            initializer?.GetMethod("CopyUnityData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
        }
        catch (Exception exception)
        {
            ModTestException("UnityDataInitializer.CopyUnityData", exception);
        }

        try
        {
            Type prefs = assembly.GetType("Verse.Prefs");
            prefs?.GetMethod("Init", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
            Console.WriteLine("[modtest] Prefs.Init returned");
        }
        catch (Exception exception)
        {
            ModTestException("Prefs.Init", exception);
        }

        ModTestField(assembly, "Verse.UnityData", "dataPath");
        ModTestField(assembly, "Verse.UnityData", "persistentDataPath");
        ModTestField(assembly, "Verse.UnityData", "platform");
        ModTestProperty(assembly, "Verse.GenFilePaths", "SaveDataFolderPath");
        ModTestProperty(assembly, "Verse.GenFilePaths", "ConfigFolderPath");
        ModTestProperty(assembly, "Verse.GenFilePaths", "ModsFolderPath");
        ModTestProperty(assembly, "Verse.GenFilePaths", "OfficialModsFolderPath");
        ModTestProperty(assembly, "Verse.GenFilePaths", "ModsConfigFilePath");

        try
        {
            Type lister = assembly.GetType("Verse.ModLister");
            var mods = lister?.GetProperty("AllInstalledMods", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as System.Collections.IEnumerable;
            int count = 0;
            if (mods is not null)
            {
                foreach (object mod in mods)
                {
                    count++;
                    string package = mod.GetType().GetProperty("PackageId")?.GetValue(mod)?.ToString();
                    string root = mod.GetType().GetProperty("RootDir")?.GetValue(mod)?.ToString();
                    object active = mod.GetType().GetProperty("Active")?.GetValue(mod);
                    Console.WriteLine($"[modtest] installed[{count}] package={package} active={active} root={root}");
                }
            }
            Console.WriteLine($"[modtest] installedCount={count}");
        }
        catch (Exception exception)
        {
            ModTestException("ModLister.AllInstalledMods", exception);
        }

        if (args.Contains("--modload") || args.Contains("--modasm"))
        {
            bool assemblyOnly = args.Contains("--modasm");
            try
            {
                Type manager = assembly.GetType("Verse.LoadedModManager");
                if (assemblyOnly)
                {
                    manager?.GetMethod("InitializeMods", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
                    var runningMods = manager?.GetField("runningMods", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as System.Collections.IEnumerable;
                    if (runningMods is not null)
                    {
                        foreach (object modPack in runningMods)
                        {
                            object handler = modPack.GetType().GetField("assemblies")?.GetValue(modPack);
                            handler?.GetType().GetMethod("ReloadAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(handler, null);
                        }
                    }
                    manager?.GetMethod("CreateModClasses", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
                    ModTestRunningClasses(manager);
                    Console.WriteLine("[modtest] InitializeMods/ReloadAll/CreateModClasses returned");
                }
                else
                {
                    ModTestRunPlayLoad(assembly);
                }
            }
            catch (Exception exception)
            {
                ModTestException(assemblyOnly ? "LoadedModManager assembly-only" : "Verse.PlayDataLoader.DoPlayLoad", exception);
            }

            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => !a.IsDynamic)
                .OrderBy(a => a.FullName, StringComparer.Ordinal))
            {
                string modMarker = $"{Path.DirectorySeparatorChar}Mods{Path.DirectorySeparatorChar}";
                if (loaded.Location.Contains(modMarker, StringComparison.OrdinalIgnoreCase) ||
                    loaded.FullName?.Contains("Harmony", StringComparison.OrdinalIgnoreCase) == true ||
                    loaded.FullName?.Contains("Lunar", StringComparison.OrdinalIgnoreCase) == true ||
                    loaded.FullName?.Contains("MapPreview", StringComparison.OrdinalIgnoreCase) == true)
                {
                    Console.WriteLine($"[modtest] assembly={loaded.FullName} location={loaded.Location} context={AssemblyLoadContext.GetLoadContext(loaded)?.Name}");
                }
            }
        }

        if (args.Contains("--modload") && modTestHadErrors)
        {
            Console.WriteLine("[modtest] resultado=fallido; no equivale a compatibilidad de mods");
            return 5;
        }

        return 0;
    }

    private static void ModTestRunPlayLoad(Assembly assembly)
    {
        Type longEventHandler = assembly.GetType("Verse.LongEventHandler", throwOnError: true);
        Type queuedLongEvent = assembly.GetType("Verse.LongEventHandler+QueuedLongEvent", throwOnError: true);
        MethodInfo doPlayLoad = assembly.GetType("Verse.PlayDataLoader", throwOnError: true)
            ?.GetMethod("DoPlayLoad", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException("Verse.PlayDataLoader.DoPlayLoad");
        Action playLoad = (Action)Delegate.CreateDelegate(typeof(Action), doPlayLoad);

        object queuedEvent = Activator.CreateInstance(queuedLongEvent)
            ?? throw new InvalidOperationException("No se pudo crear QueuedLongEvent");
        queuedLongEvent.GetField("eventAction")?.SetValue(queuedEvent, playLoad);
        queuedLongEvent.GetField("eventTextKey")?.SetValue(queuedEvent, null);
        queuedLongEvent.GetField("eventText")?.SetValue(queuedEvent, "ModTest");
        queuedLongEvent.GetField("alreadyDisplayed")?.SetValue(queuedEvent, true);
        queuedLongEvent.GetField("canEverUseStandardWindow")?.SetValue(queuedEvent, true);
        queuedLongEvent.GetField("doAsynchronously")?.SetValue(queuedEvent, false);
        queuedLongEvent.GetField("showExtraUIInfo")?.SetValue(queuedEvent, true);
        queuedLongEvent.GetField("forceHideUI")?.SetValue(queuedEvent, false);

        FieldInfo currentEvent = longEventHandler.GetField("currentEvent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingFieldException("Verse.LongEventHandler.currentEvent");
        MethodInfo updateSynchronous = longEventHandler.GetMethod("UpdateCurrentSynchronousEvent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException("Verse.LongEventHandler.UpdateCurrentSynchronousEvent");
        currentEvent.SetValue(null, queuedEvent);
        try
        {
            object[] updateArgs = { false };
            updateSynchronous.Invoke(null, updateArgs);
            Console.WriteLine($"[modtest] PlayDataLoader.DoPlayLoad returned; sceneChanged={updateArgs[0]}");
        }
        finally
        {
            currentEvent.SetValue(null, null);
        }

        var eventQueue = longEventHandler.GetField("eventQueue", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as System.Collections.ICollection;
        var deferred = longEventHandler.GetField("toExecuteWhenFinished", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as System.Collections.ICollection;
        Console.WriteLine($"[modtest] longEventQueue={eventQueue?.Count ?? -1} deferredActions={deferred?.Count ?? -1}");
        ModTestRunningClasses(assembly.GetType("Verse.LoadedModManager"));
    }

    private static void ModTestField(Assembly assembly, string typeName, string fieldName)
    {
        try
        {
            Type type = assembly.GetType(typeName);
            object value = type?.GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            Console.WriteLine($"[modtest] {typeName}.{fieldName}={value ?? "<null>"}");
        }
        catch (Exception exception)
        {
            ModTestException(typeName + "." + fieldName, exception);
        }
    }

    private static void ModTestProperty(Assembly assembly, string typeName, string propertyName)
    {
        try
        {
            Type type = assembly.GetType(typeName);
            object value = type?.GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            Console.WriteLine($"[modtest] {typeName}.{propertyName}={value ?? "<null>"}");
        }
        catch (Exception exception)
        {
            ModTestException(typeName + "." + propertyName, exception);
        }
    }

    private static void ModTestRunningClasses(Type manager)
    {
        try
        {
            var classes = manager?.GetField("runningModClasses", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as System.Collections.IDictionary;
            Console.WriteLine($"[modtest] runningModClasses={classes?.Count ?? -1}");
            if (classes is null)
            {
                return;
            }

            foreach (System.Collections.DictionaryEntry entry in classes)
            {
                Type type = entry.Key as Type;
                Console.WriteLine($"[modtest] modClass={type?.FullName} instance={(entry.Value is null ? "null" : "created")}");
                var harmonyField = type?.GetField("harmonyInstance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (harmonyField is not null)
                {
                    Console.WriteLine($"[modtest] harmonyInstance={harmonyField.GetValue(null) ?? "null"}");
                }
            }
        }
        catch (Exception exception)
        {
            ModTestException("LoadedModManager.runningModClasses", exception);
        }
    }

    private static void ModTestException(string stage, Exception exception)
    {
        modTestHadErrors = true;
        if (exception is TargetInvocationException invocation && invocation.InnerException is not null)
        {
            exception = invocation.InnerException;
        }
        Console.WriteLine($"[modtest][error] {stage}: {exception}");
        EngineHost.Log.Exception(exception);
    }

    private static int Run(HostPaths paths, string[] args, CompatibilityCheckResult compatibility)
    {
        int frames = paths.Frames;
        string gameDir = paths.GameDir;
        string managed = paths.ManagedDir;
        string target = paths.TargetAssembly;
        string runtimeCacheDir = Path.Combine(paths.CacheDir, compatibility.CacheNamespace);

        EngineHost.DataPath = paths.DataPath;
        EngineHost.PersistentDataPath = paths.DataDir;
        EngineHost.CachePath = runtimeCacheDir;
        EngineHost.AssetsPath = paths.AssetsDir;
        EngineHost.TemporaryCachePath = paths.TempDir;
        EngineHost.ConsoleLogPath = Path.Combine(paths.LogsDir, "Player.log");
        TextureLibrary.Root = paths.TexturesDir;
        TextLibrary.Root = paths.TextsDir;
        SoundLibrary.Root = paths.SoundsDir;
        SoundLibrary.DlcRoot = paths.DlcSoundsDir;
        MountModFolders(paths);
        EngineHost.GameDataPath = Path.Combine(gameDir, "Data");
        EngineHost.FontsPath = paths.FontsDir;
        EngineHost.LogPath = Path.Combine(paths.LogsDir, "runtime.log");
        InitializeUnityCompatRuntime();
        Directory.CreateDirectory(paths.LogsDir);
        paths.Print();
        Console.WriteLine($"[compat] cache={runtimeCacheDir}");
        Console.WriteLine($"texturas: {TextureLibrary.Root}");
        StartupProfiler.Mark("paths-ready");
        var initialWindow = ReadInitialWindowSettings(paths.DataDir);
        EngineHost.ScreenWidth = initialWindow.Width;
        EngineHost.ScreenHeight = initialWindow.Height;
        EngineHost.ActiveSceneName = "Entry";

        bool headless = paths.Headless || args.Contains("--headless");
        IGraphics graphics;
        RecordingGraphics recordingGraphics = null;
        GlGraphics diagnosticsGraphics = null;
        if (headless)
        {
            graphics = new HeadlessGraphics();
        }
        else if (RenderThreadDisabled)
        {
            var inlineGraphics = new GlGraphics(initialWindow.Width, initialWindow.Height, initialFullscreen: initialWindow.Fullscreen);
            graphics = inlineGraphics;
            diagnosticsGraphics = inlineGraphics;
        }
        else
        {
            var createdGraphics = new GlGraphics(initialWindow.Width, initialWindow.Height, initialFullscreen: initialWindow.Fullscreen);
            createdGraphics.RenderThreadMode = true;
            createdGraphics.ReleaseContextOnCurrentThread();
            diagnosticsGraphics = createdGraphics;
            recordingGraphics = new RecordingGraphics(createdGraphics);
            var renderThread = new Thread(recordingGraphics.RenderLoop);
            renderThread.IsBackground = true;
            renderThread.Name = "RimWorld Render";
            recordingGraphics.AttachThread(renderThread);
            renderThread.Start();
            graphics = recordingGraphics;
        }

        StartupProfiler.Mark("graphics-created");
        GlShaderCache.LogSummary();
        EngineHost.Graphics = graphics;
        EngineHost.Audio = headless ? new HeadlessAudio() : new OpenAlAudioEngine();
        EngineHost.Headless = headless;
        Console.WriteLine($"cargando {target} ({(headless ? "headless" : "opengl")})");

        var context = LoadDefaultContext(managed, AppContext.BaseDirectory);
        var assembly = context.LoadFromAssemblyPath(target);
        StartupProfiler.Mark("assembly-loaded");

        InitEventReflection(context);
        string isolatedMods = Path.Combine(paths.DataDir, "Mods");
        if (!ApplyPatches(assembly, paths.LogsDir, Directory.Exists(isolatedMods) ? isolatedMods : null))
        {
            Console.Error.WriteLine("[compat][error] compat.patch_failed: fallaron parches Harmony críticos; revisá data/logs/patches.log");
            AppendCompatibilityLog(paths, "compat.patch_failed", "Fallaron parches Harmony críticos; revisá data/logs/patches.log.");
            return 4;
        }
        StartupProfiler.Mark("patches-applied");

        Type rootType = assembly.GetType("Verse.Root_Entry");
        if (rootType is null)
        {
            Console.Error.WriteLine("no se encontro Verse.Root_Entry");
            return 3;
        }

        object root;
        try
        {
            root = Activator.CreateInstance(rootType);
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
            return 3;
        }

        try
        {
            var core = context.LoadFromAssemblyName(new AssemblyName("UnityStubs"));
            var gameObjectType = core.GetType("UnityEngine.GameObject");
            var createWith = gameObjectType?.GetMethod("CreateWith", BindingFlags.Public | BindingFlags.Static);
            var gameRoot = createWith?.Invoke(null, new object[] { "GameRoot", root });
            var find = gameObjectType?.GetMethod("Find", BindingFlags.Public | BindingFlags.Static);
            var addComponent = gameObjectType?.GetMethod("AddComponent", new[] { typeof(Type) });
            var cameraGo = find?.Invoke(null, new object[] { "Camera" });
            if (cameraGo is null && gameObjectType is not null)
            {
                var constructor = gameObjectType.GetConstructor(new[] { typeof(string) });
                cameraGo = constructor?.Invoke(new object[] { "Camera" });
            }
            if (cameraGo is not null && addComponent is not null)
            {
                object cameraComponent = addComponent.Invoke(cameraGo, new object[] { core.GetType("UnityEngine.Camera") });
                cameraComponent?.GetType().GetProperty("orthographic")?.SetValue(cameraComponent, true);
                addComponent.Invoke(cameraGo, new object[] { core.GetType("UnityEngine.AudioListener") });
            }

            try
            {
                var transformProperty = cameraGo?.GetType().GetProperty("transform");
                object transformObject = transformProperty?.GetValue(cameraGo);
                var quaternionType = core.GetType("UnityEngine.Quaternion");
                var euler = quaternionType?.GetMethods().FirstOrDefault(m => m.Name == "Euler" && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(float));
                object rotation = euler?.Invoke(null, new object[] { 90f, 0f, 0f });
                transformObject?.GetType().GetProperty("rotation")?.SetValue(transformObject, rotation);
            }
            catch (Exception exception)
            {
                EngineHost.Log.Exception(exception);
            }

            AddGameComponent(context, assembly, cameraGo, "Verse.CameraDriver");
            AddGameComponent(context, assembly, cameraGo, "ColorCorrectionCurves");

            try
            {
                object subcameras = find?.Invoke(null, new object[] { "Subcameras" });
                if (subcameras is null)
                {
                    var constructor = gameObjectType?.GetConstructor(new[] { typeof(string) });
                    subcameras = constructor?.Invoke(new object[] { "Subcameras" });
                }

                AddGameComponent(context, assembly, subcameras, "Verse.SubcameraDriver");
            }
            catch (Exception exception)
            {
                EngineHost.Log.Exception(exception);
            }

            AttachLatestVersionGetter(context, assembly, gameRoot);

            var getComponent = gameObjectType?.GetMethods().FirstOrDefault(m => m.Name == "GetComponent" && m.IsGenericMethodDefinition);
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }

        MethodInfo start = rootType.GetMethod("Start", BindingFlags.Public | BindingFlags.Instance);
        MethodInfo update = rootType.GetMethod("Update", BindingFlags.Public | BindingFlags.Instance);
        MethodInfo onGui = rootType.GetMethod("OnGUI", BindingFlags.Public | BindingFlags.Instance);
        MethodInfo lifecycleTick;
        MethodInfo lateUpdateTick;
        MethodInfo destroySceneAudioMethod;
        MethodInfo syncAudioSourcesMethod;
        MethodInfo syncAudioListenerMethod;
        MethodInfo createWithMethod;
        MethodInfo findMethod;
        MethodInfo destroyMethod;
        {
            var coreModule = context.LoadFromAssemblyName(new AssemblyName("UnityStubs"));
            var gameObjectTickType = coreModule.GetType("UnityEngine.GameObject");
            lifecycleTick = gameObjectTickType?.GetMethod("TickLifecycle", BindingFlags.Public | BindingFlags.Static);
            lateUpdateTick = gameObjectTickType?.GetMethod("TickLateUpdate", BindingFlags.Public | BindingFlags.Static);
            destroySceneAudioMethod = gameObjectTickType?.GetMethod("DestroySceneAudioObjects", BindingFlags.Public | BindingFlags.Static);
            createWithMethod = gameObjectTickType?.GetMethod("CreateWith", BindingFlags.Public | BindingFlags.Static);
            findMethod = gameObjectTickType?.GetMethod("Find", BindingFlags.Public | BindingFlags.Static);
            var audioSourceType = coreModule.GetType("UnityEngine.AudioSource");
            syncAudioSourcesMethod = audioSourceType?.GetMethod("SyncAllToEngine", BindingFlags.NonPublic | BindingFlags.Static);
            var audioListenerType = coreModule.GetType("UnityEngine.AudioListener");
            syncAudioListenerMethod = audioListenerType?.GetMethod("SyncToEngine", BindingFlags.Public | BindingFlags.Static);
            var objectTickType = coreModule.GetType("UnityEngine.Object");
            destroyMethod = objectTickType?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "Destroy" && m.GetParameters().Length == 1);
        }

        Type atlasManagerType = assembly.GetType("Verse.GlobalTextureAtlasManager");
        FieldInfo staticAtlasesField = atlasManagerType?.GetField("staticTextureAtlases", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        MethodInfo drainCacheWritesMethod = atlasManagerType?.GetMethod("DrainCacheWrites", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

        string currentScene = "Entry";
        int lastSceneLoadCounter = EngineHost.SceneLoadCounter;
        bool keyPrefsInitDone = false;

        double startTime = (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;
        double prevNow = 0.0;
        double levelLoadTime = 0.0;
        float lastMouseX = InputState.MouseX;
        float lastMouseY = InputState.MouseY;
        bool hasLastMouse = false;
        double lastClickTime = -10.0;
        int lastClickButton = -1;
        float lastClickX = 0f;
        float lastClickY = 0f;
        int lastClickCount = 1;
        string performancePath = Path.Combine(paths.LogsDir, $"performance-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Environment.ProcessId}.tsv");
        GlGraphics glGraphics = diagnosticsGraphics;
        PerformanceDiagnostics.ConfigureGpuTerrainModeTargets(glGraphics?.GpuProfileTerrainModes ?? Array.Empty<int>());
        PerformanceDiagnostics.Start(performancePath,
            glGraphics is null ? "unknown" : glGraphics.VSyncEnabled ? "on" : "off",
            glGraphics?.GlVersion ?? "", glGraphics?.GlVendor ?? "", glGraphics?.GlRenderer ?? "",
            glGraphics?.Width ?? EngineHost.ScreenWidth, glGraphics?.Height ?? EngineHost.ScreenHeight,
            glGraphics?.GlSampleCount ?? 0, glGraphics?.GlRequestedSampleCount ?? 0);
        double playStartedAt = -1.0;
        MethodInfo playCurrentMapGetter = assembly.GetType("Verse.Find")
            ?.GetProperty("CurrentMap", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetMethod;
        MethodInfo playLongEventWaitGetter = assembly.GetType("Verse.LongEventHandler")
            ?.GetProperty("ShouldWaitForEvent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetMethod;
        for (int frame = 0; frame < frames && EngineHost.Running; frame++)
        {
            long frameStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            long phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
            if (recordingGraphics is null)
            {
                glGraphics?.BeginGpuFrameTiming();
            }

            graphics.Clear(0xFF1E1E1E);
            PerformanceDiagnostics.RecordPhase(FramePhase.Clear, phaseStarted);
            phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
            double nowD = (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency - startTime;
            float now = (float)nowD;
            float frameDelta = frame == 0 ? 1f / 60f : Math.Clamp((float)(nowD - prevNow), 1f / 120f, 0.1f);
            prevNow = nowD;
            EngineHost.DeltaTime = frameDelta;
            EngineHost.UnscaledDeltaTime = frameDelta;
            EngineHost.RealtimeSinceStartup = now;
            EngineHost.TimeValue = now;
            EngineHost.TimeSinceLevelLoad = (float)(nowD - levelLoadTime);
            EngineHost.FrameCount = frame;
            PerformanceDiagnostics.RecordPhase(FramePhase.HostSetup, phaseStarted);

            try
            {
                phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                recordingGraphics?.AdoptLatestInput();
                if (frame == 0)
                {
                    start?.Invoke(root, null);
                }

                update?.Invoke(root, null);
                PerformanceDiagnostics.RecordPhase(FramePhase.GameUpdate, phaseStarted);
                string activeScene = EngineHost.ActiveSceneName;
                bool sceneLoadRequested = EngineHost.SceneLoadCounter != lastSceneLoadCounter;
                if ((!string.IsNullOrEmpty(activeScene) && activeScene != currentScene) || sceneLoadRequested)
                {
                    phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                    lastSceneLoadCounter = EngineHost.SceneLoadCounter;
                    try
                    {
                        Type newRootType = assembly.GetType(activeScene == "Play" ? "Verse.Root_Play" : "Verse.Root_Entry");
                        if (newRootType is not null)
                        {
                            destroySceneAudioMethod?.Invoke(null, null);
                            destroyMethod?.Invoke(null, new object[] { root });
                            object oldGameRoot = findMethod?.Invoke(null, new object[] { "GameRoot" });
                            if (oldGameRoot is not null)
                            {
                                destroyMethod?.Invoke(null, new object[] { oldGameRoot });
                            }

                            root = Activator.CreateInstance(newRootType);
                            object newGameRoot = createWithMethod?.Invoke(null, new object[] { "GameRoot", root });
                            AttachLatestVersionGetter(context, assembly, newGameRoot);
                            rootType = newRootType;
                            start = rootType.GetMethod("Start", BindingFlags.Public | BindingFlags.Instance);
                            update = rootType.GetMethod("Update", BindingFlags.Public | BindingFlags.Instance);
                            onGui = rootType.GetMethod("OnGUI", BindingFlags.Public | BindingFlags.Instance);
                            start?.Invoke(root, null);
                            levelLoadTime = nowD;
                            Console.WriteLine($"[scene] switched to {activeScene}");
                        }
                    }
                    catch (Exception exception)
                    {
                        EngineHost.Log.Exception(exception);
                    }

                    currentScene = activeScene;
                    PerformanceDiagnostics.RecordPhase(FramePhase.SceneSwitch, phaseStarted);
                }

                phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                lifecycleTick?.Invoke(null, new object[] { root });
                var coroutineTick = rootType.GetMethod("TickCoroutines", BindingFlags.Public | BindingFlags.Static);
                coroutineTick?.Invoke(null, null);
                PerformanceDiagnostics.RecordPhase(FramePhase.Lifecycle, phaseStarted);
                phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                syncAudioSourcesMethod?.Invoke(null, null);
                syncAudioListenerMethod?.Invoke(null, null);
                PerformanceDiagnostics.RecordPhase(FramePhase.AudioSync, phaseStarted);

                float mouseDeltaX = hasLastMouse ? InputState.MouseX - lastMouseX : 0f;
                float mouseDeltaY = hasLastMouse ? InputState.MouseY - lastMouseY : 0f;
                lastMouseX = InputState.MouseX;
                lastMouseY = InputState.MouseY;
                hasLastMouse = true;

                phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                RunGuiPass(onGui, root, "Layout");
                PerformanceDiagnostics.RecordPhase(FramePhase.GuiLayout, phaseStarted);

                phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                for (int button = 0; button < 3; button++)
                {
                    if (InputState.DownEdges[button])
                    {
                        if (button == lastClickButton &&
                            now - lastClickTime <= 0.35 &&
                            MathF.Abs(InputState.MouseX - lastClickX) <= 6f &&
                            MathF.Abs(InputState.MouseY - lastClickY) <= 6f)
                        {
                            lastClickCount++;
                        }
                        else
                        {
                            lastClickCount = 1;
                        }

                        lastClickTime = now;
                        lastClickButton = button;
                        lastClickX = InputState.MouseX;
                        lastClickY = InputState.MouseY;

                        RunGuiPass(onGui, root, "MouseDown", button, (mouseDeltaX, mouseDeltaY), null, lastClickCount);
                    }
                }

                if (mouseDeltaX != 0f || mouseDeltaY != 0f)
                {
                    for (int button = 0; button < 3; button++)
                    {
                        if (InputState.Buttons[button] && !InputState.DownEdges[button])
                        {
                            RunGuiPass(onGui, root, "MouseDrag", button, (mouseDeltaX, mouseDeltaY));
                        }
                    }
                }

                for (int button = 0; button < 3; button++)
                {
                    if (InputState.UpEdges[button])
                    {
                        RunGuiPass(onGui, root, "MouseUp", button, (mouseDeltaX, mouseDeltaY));
                        if (button == 0)
                        {
                            releaseMouseControlMethod?.Invoke(null, null);
                        }
                    }
                }

                if (InputState.PendingKeyEvents.Count > 0)
                {
                    foreach (var keyEvent in InputState.PendingKeyEvents.ToList())
                    {
                        RunGuiPass(onGui, root, keyEvent.Down ? "KeyDown" : "KeyUp", 0, (0f, 0f), keyEvent.Key, 1, keyEvent.Character);
                    }
                }

                if (InputState.WheelDelta != 0f)
                {
                    RunGuiPass(onGui, root, "ScrollWheel", 0, (0f, -InputState.WheelDelta * 3f));
                }

                PerformanceDiagnostics.RecordPhase(FramePhase.InputDispatch, phaseStarted);
                phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                lateUpdateTick?.Invoke(null, new object[] { root });
                PerformanceDiagnostics.RecordPhase(FramePhase.LateUpdate, phaseStarted);
                phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                MaybeRefreshTerrainOccupancy(now);
                graphics.FlushMeshes();
                PerformanceDiagnostics.RecordPhase(FramePhase.MeshFlush, phaseStarted);
                phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
                RunGuiPass(onGui, root, "Repaint", 0, (mouseDeltaX, mouseDeltaY));
                PerformanceDiagnostics.RecordPhase(FramePhase.GuiRepaint, phaseStarted);
                InputState.PendingKeyEvents.Clear();
                InputState.ClearEdges();
            }
            catch (Exception exception)
            {
                EngineHost.Log.Exception(exception);
            }

            if (recordingGraphics is null)
            {
                glGraphics?.EndGpuFrameTiming();
            }

            bool playReady = string.Equals(currentScene, "Play", StringComparison.Ordinal);
            if (playReady)
            {
                try
                {
                    if (playCurrentMapGetter is not null && playCurrentMapGetter.Invoke(null, null) is null)
                    {
                        playReady = false;
                    }

                    if (playReady && playLongEventWaitGetter is not null && playLongEventWaitGetter.Invoke(null, null) is true)
                    {
                        playReady = false;
                    }
                }
                catch
                {
                    playReady = false;
                }
            }

            if (playReady)
            {
                if (playStartedAt < 0.0)
                {
                    playStartedAt = nowD;
                }

                if (paths.StopAfterPlaySeconds > 0 && nowD - playStartedAt >= paths.StopAfterPlaySeconds)
                {
                    if (!string.IsNullOrWhiteSpace(paths.ScreenshotPath))
                    {
                        try
                        {
                            if (graphics is GlGraphics inlineGraphics)
                            {
                                inlineGraphics.CaptureScreenshot(paths.ScreenshotPath);
                            }
                            else if (graphics is RecordingGraphics recordedGraphics)
                            {
                                recordedGraphics.CaptureScreenshot(paths.ScreenshotPath);
                            }
                        }
                        catch (Exception exception)
                        {
                            EngineHost.Log.Exception(exception);
                        }
                    }

                    Console.WriteLine($"[bench] stop-after-play reached at {nowD - playStartedAt:F2}s");
                    break;
                }
            }

            graphics.Present();
            if (paths.BakeCache && TryGetBakedAtlasCount(staticAtlasesField, out int bakedPages))
            {
                try
                {
                    drainCacheWritesMethod?.Invoke(null, null);
                }
                catch (Exception exception)
                {
                    EngineHost.Log.Exception(exception);
                }

                Console.WriteLine($"[bakecache] done pages={bakedPages}");
                break;
            }

            MarkStartupSceneReady(assembly, currentScene);
            phaseStarted = PerformanceDiagnostics.BeginTimedOperation();
            if (headless)
            {
                Thread.Sleep(2);
            }

            PerformanceDiagnostics.RecordPhase(FramePhase.Sleep, phaseStarted);
            PerformanceDiagnostics.RecordFrame(frameStarted, System.Diagnostics.Stopwatch.GetTimestamp());
            GameUpdateProfiler.MaybeLog();
            if (PerformanceDiagnostics.SampleDue)
            {
                PerformanceDiagnostics.UpdateWindowMetrics(glGraphics?.Width ?? EngineHost.ScreenWidth,
                    glGraphics?.Height ?? EngineHost.ScreenHeight, glGraphics?.GlSampleCount ?? 0,
                    glGraphics?.GlRequestedSampleCount ?? 0);
                PerformanceDiagnostics.WriteSample(EngineHost.ActiveSceneName, ReadGameTicks(assembly));
            }

            if (!keyPrefsInitDone)
            {
                object uiRootValue = root?.GetType().GetField("uiRoot", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(root);
                if (uiRootValue is not null)
                {
                    keyPrefsInitDone = true;
                    try
                    {
                        var keyPrefsType = assembly.GetType("Verse.KeyPrefs");
                        object existingData = keyPrefsType?.GetProperty("KeyPrefsData", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                        if (existingData is null)
                        {
                            keyPrefsType?.GetMethod("Init", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
                        }
                    }
                    catch (Exception exception)
                    {
                        EngineHost.Log.Exception(exception);
                    }
                }
            }

        }

        PerformanceDiagnostics.UpdateWindowMetrics(glGraphics?.Width ?? EngineHost.ScreenWidth,
            glGraphics?.Height ?? EngineHost.ScreenHeight, glGraphics?.GlSampleCount ?? 0,
            glGraphics?.GlRequestedSampleCount ?? 0);
        PerformanceDiagnostics.WriteSample(EngineHost.ActiveSceneName, ReadGameTicks(assembly), true);
        PerformanceDiagnostics.Stop();

        string artifacts = paths.LogsDir;
        try
        {
            artifacts = Path.GetFullPath(artifacts);
            MissingLog.Dump(Path.Combine(artifacts, "missing.tsv"));
            if (graphics is HeadlessGraphics headlessGraphics)
            {
                headlessGraphics.Dump(Path.Combine(artifacts, "gui.log"));
            }
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }

        // Drains jobs antes de disposing audio/gráficos; ProcessExit queda como
        // respaldo para salidas abruptas.
        Unity.Jobs.JobScheduler.Shutdown();
        EngineHost.Audio?.Dispose();

        if (graphics is IDisposable disposable)
        {
            disposable.Dispose();
        }

        Console.WriteLine($"frames: {frames}");
        Console.WriteLine($"missing: {MissingLog.Snapshot().Count}");
        foreach (var pair in MissingLog.Snapshot().Take(20))
        {
            Console.WriteLine($"  {pair.Value}x {pair.Key}");
        }

        Environment.Exit(0);
        return 0;
    }

    private static bool TryGetBakedAtlasCount(FieldInfo staticAtlasesField, out int count)
    {
        count = 0;
        try
        {
            if (staticAtlasesField?.GetValue(null) is System.Collections.ICollection baked)
            {
                count = baked.Count;
                return count > 0;
            }
        }
        catch
        {
        }

        return false;
    }

    private static int? ReadGameTicks(Assembly assembly)
    {
        try
        {
            Type findType = assembly.GetType("Verse.Find");
            object tickManager = findType?.GetProperty("TickManager", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            object ticks = tickManager?.GetType().GetProperty("TicksGame", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(tickManager);
            return ticks is int value ? value : null;
        }
        catch
        {
            return null;
        }
    }

    private static void AttachLatestVersionGetter(AssemblyLoadContext context, Assembly gameAssembly, object gameRoot)
    {
        if (gameRoot is null)
        {
            return;
        }

        Type latestType = gameAssembly.GetType("RimWorld.LatestVersionGetter");
        if (latestType is null)
        {
            return;
        }

        try
        {
            var addComponent = gameRoot.GetType().GetMethod("AddComponent", new[] { typeof(Type) });
            object latest = addComponent?.Invoke(gameRoot, new object[] { latestType });
            var webField = latestType.GetField("webRequest", BindingFlags.NonPublic | BindingFlags.Instance);
            if (latest is not null && webField is not null)
            {
                var webAssembly = context.LoadFromAssemblyName(new AssemblyName("UnityStubs"));
                var webType = webAssembly.GetType("UnityEngine.Networking.UnityWebRequest");
                if (webType is not null)
                {
                    webField.SetValue(latest, Activator.CreateInstance(webType));
                }
            }
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }
    }

    private static void AddGameComponent(AssemblyLoadContext context, Assembly gameAssembly, object gameObject, string typeName)
    {
        if (gameObject is null)
        {
            return;
        }

        Type componentType = FindGameType(context, gameAssembly, typeName);
        if (componentType is null)
        {
            Console.WriteLine($"[setup] tipo no encontrado: {typeName}");
            return;
        }

        try
        {
            var addComponent = gameObject.GetType().GetMethod("AddComponent", new[] { typeof(Type) });
            object component = addComponent?.Invoke(gameObject, new object[] { componentType });
            Console.WriteLine($"[setup] componente {typeName} agregado");
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }
    }

    private static Type FindGameType(AssemblyLoadContext context, Assembly gameAssembly, string typeName)
    {
        Type direct = gameAssembly.GetType(typeName);
        if (direct is not null)
        {
            return direct;
        }

        string simple = typeName.Contains('.') ? typeName[(typeName.LastIndexOf('.') + 1)..] : typeName;
        foreach (var candidateAssembly in context.Assemblies)
        {
            foreach (var type in candidateAssembly.GetTypes())
            {
                if (type.Name == simple)
                {
                    return type;
                }
            }
        }

        return null;
    }

    private static Type eventInfoType;
    private static Type eventEnumType;
    private static Type keyCodeType;
    private static Type vector2Type;
    private static PropertyInfo currentEventProperty;
    private static PropertyInfo eventInternalTypeProperty;
    private static PropertyInfo eventClickCountProperty;
    private static MethodInfo resetGroupMethod;
    private static MethodInfo dispatchInputToWindowsMethod;
    private static MethodInfo processPendingWindowsMethod;
    private static MethodInfo isMouseOverWindowMethod;
    private static MethodInfo releaseMouseControlMethod;
    private static ConstructorInfo vector2Ctor;
    private static object eventUsedValue;

    private static void InitEventReflection(AssemblyLoadContext context)
    {
        try
        {
            var imgui = context.LoadFromAssemblyName(new AssemblyName("UnityStubs"));
            eventInfoType = imgui.GetType("UnityEngine.Event");
            eventEnumType = imgui.GetType("UnityEngine.EventType");
            var core = context.LoadFromAssemblyName(new AssemblyName("UnityStubs"));
            vector2Type = core.GetType("UnityEngine.Vector2");
            keyCodeType = core.GetType("UnityEngine.KeyCode");
            currentEventProperty = eventInfoType?.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            eventInternalTypeProperty = eventInfoType?.GetProperty("InternalType", BindingFlags.NonPublic | BindingFlags.Instance);
            eventClickCountProperty = eventInfoType?.GetProperty("clickCount", BindingFlags.Public | BindingFlags.Instance);
            eventUsedValue = eventEnumType is not null ? Enum.Parse(eventEnumType, "Used") : null;
            var guiType = imgui.GetType("UnityEngine.GUI");
            resetGroupMethod = guiType?.GetMethod("ResetGroupState", BindingFlags.Public | BindingFlags.Static);
            dispatchInputToWindowsMethod = guiType?.GetMethod("DispatchInputToWindows", BindingFlags.Public | BindingFlags.Static);
            processPendingWindowsMethod = guiType?.GetMethod("ProcessPendingWindows", BindingFlags.Public | BindingFlags.Static);
            isMouseOverWindowMethod = guiType?.GetMethod("IsMouseOverAnyLastWindow", BindingFlags.Public | BindingFlags.Static);
            releaseMouseControlMethod = guiType?.GetMethod("ReleaseMouseControl", BindingFlags.Public | BindingFlags.Static);
            vector2Ctor = vector2Type?.GetConstructor(new[] { typeof(float), typeof(float) });
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }
    }

    private static object MakeVector2(float x, float y)
    {
        return vector2Ctor?.Invoke(new object[] { x, y });
    }

    private static void ResetGroups()
    {
        resetGroupMethod?.Invoke(null, null);
    }

    private static void DumpGuiDiagnostics(string typeName, MethodInfo onGui, object root)
    {
        if (!GuiDiagnosticsEnabled)
        {
            return;
        }
        int pass = ++guiDiagnosticPasses;
        if (pass > 40)
        {
            return;
        }
        try
        {
            var assembly = root.GetType().Assembly;
            var handler = assembly.GetType("Verse.LongEventHandler");
            object current = handler?.GetField("currentEvent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            string longEvent = "null";
            if (current is not null)
            {
                var type = current.GetType();
                object already = type.GetField("alreadyDisplayed")?.GetValue(current);
                object canStandard = type.GetField("canEverUseStandardWindow")?.GetValue(current);
                object text = type.GetField("eventText")?.GetValue(current);
                object useStandard = type.GetProperty("UseStandardWindow", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(current);
                longEvent = $"already={already}, canStandard={canStandard}, useStandard={useStandard}, text={text}";
            }
            object currentUiEvent = currentEventProperty?.GetValue(null);
            string eventType = currentUiEvent is null
                ? "null"
                : $"{currentUiEvent.GetType().GetProperty("type")?.GetValue(currentUiEvent)}/{currentUiEvent.GetType().GetProperty("rawType")?.GetValue(currentUiEvent)}";
            Console.WriteLine($"[gui-diag] #{pass} {typeName} onGui={(onGui is null ? "null" : onGui.DeclaringType.FullName)} event={eventType} long={longEvent}");
        }
        catch (Exception exception)
        {
            Console.WriteLine($"[gui-diag] error: {exception}");
        }
    }

    private static void RunGuiPass(MethodInfo onGui, object root, string typeName, int button = 0, (float X, float Y) delta = default, string keyName = null, int clickCount = 1, char character = '\0')
    {
        ResetGroups();
        SetCurrentEvent(typeName, button, delta, keyName, clickCount, character);
        dispatchInputToWindowsMethod?.Invoke(null, null);
        bool isMousePass = typeName is "MouseDown" or "MouseUp" or "MouseDrag" or "ScrollWheel";
        bool masked = false;
        object ev = currentEventProperty?.GetValue(null);
        object prevType = null;
        if (isMousePass && ev is not null && eventUsedValue is not null && isMouseOverWindowMethod is not null)
        {
            bool overWindow = isMouseOverWindowMethod.Invoke(null, new object[] { MakeVector2(InputState.MouseX, InputState.MouseY) }) is bool b && b;
            if (overWindow)
            {
                prevType = eventInternalTypeProperty?.GetValue(ev);
                if (!Equals(prevType, eventUsedValue))
                {
                    eventInternalTypeProperty?.SetValue(ev, eventUsedValue);
                    masked = true;
                }
            }
        }

        try
        {
            onGui?.Invoke(root, null);
        }
        finally
        {
            if (masked && ev is not null && prevType is not null)
            {
                eventInternalTypeProperty?.SetValue(ev, prevType);
            }
        }

        processPendingWindowsMethod?.Invoke(null, null);
        DumpGuiDiagnostics(typeName, onGui, root);
    }

    private static void SetCurrentEvent(string typeName, int button = 0, (float X, float Y) delta = default, string keyName = null, int clickCount = 1, char character = '\0')
    {
        if (eventInfoType is null || currentEventProperty is null)
        {
            return;
        }

        try
        {
            object ev = Activator.CreateInstance(eventInfoType);
            object enumValue = Enum.Parse(eventEnumType, typeName);
            eventInfoType.GetProperty("type")?.SetValue(ev, enumValue);
            eventInfoType.GetProperty("rawType")?.SetValue(ev, enumValue);
            eventInfoType.GetProperty("mousePosition")?.SetValue(ev, MakeVector2(InputState.MouseX, InputState.MouseY));
            eventInfoType.GetProperty("button")?.SetValue(ev, button);
            eventClickCountProperty?.SetValue(ev, clickCount);
            eventInfoType.GetProperty("delta")?.SetValue(ev, MakeVector2(delta.X, delta.Y));
            eventInfoType.GetProperty("character")?.SetValue(ev, character);
            bool shift = InputState.Keys.Contains("LeftShift") || InputState.Keys.Contains("RightShift");
            bool control = InputState.Keys.Contains("LeftControl") || InputState.Keys.Contains("RightControl");
            bool alt = InputState.Keys.Contains("LeftAlt") || InputState.Keys.Contains("RightAlt");
            eventInfoType.GetProperty("shift")?.SetValue(ev, shift);
            eventInfoType.GetProperty("control")?.SetValue(ev, control);
            eventInfoType.GetProperty("alt")?.SetValue(ev, alt);
            eventInfoType.GetProperty("command")?.SetValue(ev, control);
            if (!string.IsNullOrEmpty(keyName) && keyCodeType is not null && Enum.TryParse(keyCodeType, keyName, out object keyValue))
            {
                eventInfoType.GetProperty("keyCode")?.SetValue(ev, keyValue);
            }

            currentEventProperty.SetValue(null, ev);
        }
        catch (Exception exception)
        {
            EngineHost.Log.Exception(exception);
        }
    }

    private sealed class DictHolder
    {
        public Dictionary<string, float> Values;
        public Dictionary<string, string> Names;
    }

    private static int DiffTest(string gameDir, string managed)
    {
        string target = Path.Combine(managed, "Assembly-CSharp.dll");
        var context = LoadDefaultContext(managed, AppContext.BaseDirectory);
        var assembly = context.LoadFromAssemblyPath(target);
        ApplyPatches(assembly);
        var setterType = assembly.GetType("Verse.DirectXmlToObjectNew");
        var create = setterType.GetMethod("CreateFieldSetterForDict", BindingFlags.NonPublic | BindingFlags.Static);
        try
        {
            object setter = create.Invoke(null, new object[] { typeof(Dictionary<string, float>) });
            var doc = new System.Xml.XmlDocument();
            doc.LoadXml("<Values><li><key>foo</key><value>1.5</value></li><li><key>bar</key><value>2.5</value></li></Values>");
            var holder = new DictHolder();
            var field = typeof(DictHolder).GetField("Values");
            ((Delegate)setter).DynamicInvoke(holder, field, doc.DocumentElement, typeof(DictHolder));
            Console.WriteLine($"float result: {holder.Values?.Count} foo={(holder.Values != null && holder.Values.TryGetValue("foo", out float v) ? v.ToString() : "MISSING")}");

            object stringSetter = create.Invoke(null, new object[] { typeof(Dictionary<string, string>) });
            var doc2 = new System.Xml.XmlDocument();
            doc2.LoadXml("<Values><li><key>foo</key><value>hello</value></li></Values>");
            var holder2 = new DictHolder();
            var field2 = typeof(DictHolder).GetField("Names");
            ((Delegate)stringSetter).DynamicInvoke(holder2, field2, doc2.DocumentElement, typeof(DictHolder));
            Console.WriteLine($"string result: {holder2.Names?.Count} foo={(holder2.Names != null && holder2.Names.TryGetValue("foo", out string sv) ? sv : "MISSING")}");
        }
        catch (Exception exception)
        {
            Console.WriteLine("EXC: " + exception);
        }

        return 0;
    }

    private static int Dump(HostPaths paths, string[] args)
    {
        string target = paths.TargetAssembly;
        var context = LoadDefaultContext(paths.ManagedDir, AppContext.BaseDirectory);
        var assembly = context.LoadFromAssemblyPath(target);
        EngineHost.DataPath = paths.DataPath;
        EngineHost.PersistentDataPath = paths.DataDir;
        EngineHost.AssetsPath = paths.AssetsDir;
        EngineHost.CachePath = paths.CacheDir;

        foreach (string typeName in args.Skip(args.ToList().IndexOf("--dump") + 1))
        {
            var type = assembly.GetType(typeName);
            if (type is null)
            {
                Console.WriteLine($"tipo no encontrado: {typeName}");
                continue;
            }

            Console.WriteLine($"== {type.FullName} : {type.BaseType?.FullName}");
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                string parameters = string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name));
                Console.WriteLine($"  {method.ReturnType.Name} {method.Name}({parameters})");
            }

            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                Console.WriteLine($"  campo {field.FieldType.Name} {field.Name}");
            }
        }

        return 0;
    }

    private static AssemblyLoadContext LoadDefaultContext(string gameManaged, string shimDirectory)
    {
        var context = AssemblyLoadContext.Default;
        context.Resolving += (sender, name) =>
        {
            string simpleName = name.Name ?? "";
            bool framework = simpleName is "mscorlib" or "netstandard" or "System" or "System.Core" ||
                simpleName.StartsWith("System.", StringComparison.Ordinal) ||
                (simpleName.StartsWith("Microsoft.", StringComparison.Ordinal) &&
                 !simpleName.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal));
            var existing = context.Assemblies.FirstOrDefault(a =>
                string.Equals(a.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase));
            if (framework)
            {
                return existing;
            }

            if (existing is not null)
            {
                return existing;
            }

            string shim = Path.Combine(shimDirectory, simpleName + ".dll");
            if (File.Exists(shim))
            {
                return context.LoadFromAssemblyPath(shim);
            }

            if (simpleName.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal))
            {
                string gameExtensions = Path.Combine(gameManaged, simpleName + ".dll");
                if (File.Exists(gameExtensions))
                {
                    return context.LoadFromAssemblyPath(gameExtensions);
                }

                return null;
            }

            if (simpleName.StartsWith("Microsoft.", StringComparison.Ordinal) ||
                simpleName.StartsWith("Unity", StringComparison.Ordinal) ||
                simpleName.StartsWith("TMPro", StringComparison.Ordinal))
            {
                return null;
            }

            string game = Path.Combine(gameManaged, simpleName + ".dll");
            if (File.Exists(game))
            {
                return context.LoadFromAssemblyPath(game);
            }

            return null;
        };
        AppDomain.CurrentDomain.AssemblyResolve += (_, resolveArgs) =>
        {
            if (string.IsNullOrEmpty(isolatedModsFolder))
            {
                return null;
            }

            string simpleName = new AssemblyName(resolveArgs.Name).Name ?? "";
            if (simpleName is "mscorlib" or "netstandard" or "System" or "System.Core" ||
                simpleName.StartsWith("System.", StringComparison.Ordinal) ||
                (simpleName.StartsWith("Microsoft.", StringComparison.Ordinal) &&
                 !simpleName.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal)))
            {
                return null;
            }

            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly =>
                !assembly.IsDynamic && string.IsNullOrEmpty(assembly.Location) &&
                string.Equals(assembly.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase));
        };
        return context;
    }

}
