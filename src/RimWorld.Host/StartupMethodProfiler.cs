using System.Reflection;
using HarmonyLib;
using RimWorld.Engine;

namespace RimWorld.Host;

internal static class StartupMethodProfiler
{
    private static readonly bool Enabled = StartupProfiler.Enabled;

    public static void Install(Harmony harmony, Assembly assembly)
    {
        if (!Enabled)
        {
            return;
        }

        Patch(harmony, assembly, "Verse.PlayDataLoader", "DoPlayLoad");
        Patch(harmony, assembly, "Verse.PlayDataLoader", "LoadAllPlayData");
        Patch(harmony, assembly, "Verse.StaticConstructorOnStartupUtility", "CallAll");
        Patch(harmony, assembly, "Verse.GlobalTextureAtlasManager", "BakeStaticAtlases");
        Patch(harmony, assembly, "Verse.SavedGameLoaderNow", "LoadGameFromSaveFileNow");
        Patch(harmony, assembly, "Verse.Game", "LoadGame");
        Patch(harmony, assembly, "Verse.Game", "FinalizeInit");
        Patch(harmony, assembly, "RimWorld.Planet.World", "FinalizeInit");
        Patch(harmony, assembly, "Verse.Map", "FinalizeLoading");
        Patch(harmony, assembly, "Verse.Map", "FinalizeInit");
        Patch(harmony, assembly, "Verse.MapDrawer", "RegenerateEverythingNow");
        Patch(harmony, assembly, "Verse.MapDrawer", "MapMeshDrawerUpdate_First");
        Patch(harmony, assembly, "Verse.MapDrawer", "DrawMapMesh");
        Patch(harmony, assembly, "Verse.PowerNetManager", "UpdatePowerNetsAndConnections_First");
        Patch(harmony, assembly, "Verse.RegionAndRoomUpdater", "TryRebuildDirtyRegionsAndRooms");
        Patch(harmony, assembly, "Verse.GlowGrid", "GlowGridUpdate_First");
        Patch(harmony, assembly, "Verse.DynamicDrawManager", "DrawDynamicThings");
        Patch(harmony, assembly, "Verse.OverlayDrawer", "DrawAllOverlays");
        Patch(harmony, assembly, "Verse.MapDrawLayer", "DrawLayer");
        Patch(harmony, assembly, "Verse.Map", "MapUpdate");
        Patch(harmony, assembly, "Verse.Map", "MapPostTick");
        Patch(harmony, assembly, "Verse.Game", "UpdatePlay");
        Patch(harmony, assembly, "Verse.TickManager", "TickManagerUpdate");
        Patch(harmony, assembly, "Verse.LetterStack", "LetterStackUpdate");
        Patch(harmony, assembly, "Verse.GameComponentUtility", "GameComponentUpdate");
        Patch(harmony, assembly, "RimWorld.Planet.World", "WorldUpdate");
        Patch(harmony, assembly, "Verse.ScribeLoader", "InitLoading");
        Patch(harmony, assembly, "Verse.ScribeLoader", "FinalizeLoading");
        Patch(harmony, assembly, "RimWorld.Planet.WorldDrawLayerBase", "FinalizeMesh");
        Patch(harmony, assembly, "RimWorld.SolidBioDatabase", "LoadAllBios");
        Patch(harmony, assembly, "Verse.LoadedLanguage", "LoadData");
        Patch(harmony, assembly, "Verse.LoadedLanguage", "InjectIntoData_AfterImpliedDefs");
        Patch(harmony, assembly, "Verse.LoadedLanguage", "InjectIntoData_BeforeImpliedDefs");
        Patch(harmony, assembly, "Verse.DefInjectionPackage", "InjectIntoDefs");
        Patch(harmony, assembly, "RimWorld.IO.TarDirectory", "ParseTAR");
        Patch(harmony, assembly, "Verse.LongEventHandler", "ExecuteToExecuteWhenFinished");
        PatchType(harmony, typeof(UnityEngine.Material), "ResolveAllDeferred");
        PatchType(harmony, typeof(UnityEngine.Resources), "UnloadUnusedAssets");
        Patch(harmony, assembly, "Verse.ShaderWarmup", "KickPrewarmOnce");
        Patch(harmony, assembly, "Verse.ShaderWarmup", "BuildPlan");
        Type prefsType = assembly.GetType("Verse.Prefs");
        MethodInfo verboseGetter = prefsType?.GetProperty("LogVerbose", BindingFlags.Public | BindingFlags.Static)?.GetMethod;
        if (StartupProfiler.DeepEnabled)
        {
            if (verboseGetter is not null)
            {
                try
                {
                    harmony.Patch(verboseGetter, prefix: new HarmonyMethod(typeof(StartupMethodProfiler).GetMethod(nameof(EnablePrefix), BindingFlags.Static | BindingFlags.NonPublic)));
                }
                catch (Exception exception)
                {
                    Console.WriteLine($"[compat][patch-failed] requirement=Optional id=startup-profile-logverbose target=Verse.Prefs.LogVerbose: {exception.Message}");
                }
            }
            else
            {
                Console.WriteLine("[compat][patch-missing] requirement=Optional id=startup-profile-logverbose target=Verse.Prefs.LogVerbose");
            }
        }
        Console.WriteLine("[profile] startup method profiling enabled");
    }

    private static bool EnablePrefix(ref bool __result)
    {
        __result = true;
        return false;
    }

    private static void Patch(Harmony harmony, Assembly assembly, string typeName, string methodName)
    {
        try
        {
            Type type = assembly.GetType(typeName);
            if (type is null)
            {
                Console.WriteLine($"[compat][patch-missing] requirement=Optional id=startup-profile target={typeName}.{methodName}");
                return;
            }

            PatchType(harmony, type, methodName);
        }
        catch (Exception exception)
        {
            Console.WriteLine($"[compat][patch-failed] requirement=Optional id=startup-profile target={typeName}.{methodName}: {exception.Message}");
        }
    }

    private static void PatchType(Harmony harmony, Type type, string methodName)
    {
        int matched = 0;
        foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
        {
            if (method.Name != methodName || method.IsGenericMethodDefinition)
            {
                continue;
            }
            matched++;
            try
            {
                harmony.Patch(method,
                    prefix: new HarmonyMethod(typeof(StartupMethodProfiler).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)),
                    postfix: new HarmonyMethod(typeof(StartupMethodProfiler).GetMethod(nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic)));
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[compat][patch-failed] requirement=Optional id=startup-profile target={type.FullName}.{methodName}: {exception.Message}");
            }
        }
        if (matched == 0)
        {
            Console.WriteLine($"[compat][patch-missing] requirement=Optional id=startup-profile target={type.FullName}.{methodName}");
        }
    }

    private static void Prefix(ref long __state)
    {
        __state = StartupProfiler.Begin();
    }

    private static void Postfix(long __state, MethodBase __originalMethod, object __instance)
    {
        if (__state == 0)
        {
            return;
        }

        double elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __state) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        if (elapsedMs < 25.0)
        {
            return;
        }

        string owner = __originalMethod.DeclaringType?.Name ?? "?";
        if (__instance is not null && __originalMethod.Name == "FinalizeMesh")
        {
            owner = __instance.GetType().Name;
        }

        StartupProfiler.End($"{owner}.{__originalMethod.Name}", __state);
    }
}
