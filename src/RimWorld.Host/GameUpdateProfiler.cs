using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace RimWorld.Host;

internal static class GameUpdateProfiler
{
    private static readonly bool Enabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_PROFILE_GAME_SUBPHASES"), "1", StringComparison.Ordinal);
    private static readonly object Sync = new();
    private static readonly Dictionary<string, long> Totals = new();
    private static readonly Dictionary<string, long> Calls = new();
    private static long intervalStart = Stopwatch.GetTimestamp();

    public static void Install(Harmony harmony, Assembly assembly)
    {
        if (!Enabled)
        {
            return;
        }

        Patch(harmony, assembly, "RimWorld.Planet.World", "WorldUpdate");
        Patch(harmony, assembly, "RimWorld.Planet.WorldRenderer", "DrawWorldLayers");
        Patch(harmony, assembly, "RimWorld.Planet.WorldFeatures", "UpdateFeatures");
        Patch(harmony, assembly, "RimWorld.Planet.WorldFeatures", "CreateTextsAndSetPosition");
        Patch(harmony, assembly, "RimWorld.Planet.WorldDynamicDrawManager", "DrawDynamicWorldObjects");
        Patch(harmony, assembly, "RimWorld.Planet.WorldComponentUtility", "WorldComponentUpdate");
        Patch(harmony, assembly, "RimWorld.Planet.ExpandableWorldObjectsUtility", "ExpandableWorldObjectsUpdate");
        Patch(harmony, assembly, "RimWorld.Planet.WorldRendererUtility", "UpdateGlobalShadersParams");
        Patch(harmony, assembly, "RimWorld.WorldInterface", "WorldInterfaceUpdate");
        Patch(harmony, assembly, "Verse.UIRoot", "UIRootUpdate");
        Patch(harmony, assembly, "RimWorld.WorldFeatureTextMesh_TextMeshPro", "WrapAroundPlanetSurface");
        Patch(harmony, assembly, "Verse.Game", "UpdatePlay");
        foreach (Type type in assembly.GetTypes())
        {
            if (type.FullName is null || !type.FullName.Contains("WorldDrawLayer", StringComparison.Ordinal))
            {
                continue;
            }

            Patch(harmony, assembly, type.FullName, "Render");
            Patch(harmony, assembly, type.FullName, "get_Visible");
        }

        foreach (MethodInfo method in typeof(UnityEngine.Graphics).GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (method.Name == "DrawMesh" && method.GetParameters().Length > 0 && method.GetParameters()[0].ParameterType == typeof(UnityEngine.Mesh))
            {
                PatchMethod(harmony, method);
            }
        }

        Patch(harmony, assembly, "RimWorld.Planet.WorldDrawLayerBase", "get_Alpha");
        Patch(harmony, assembly, "RimWorld.Planet.WorldDrawLayerBase", "get_Position");
        Patch(harmony, assembly, "RimWorld.Planet.WorldDrawLayerBase", "get_ShouldRegenerate");
        Console.WriteLine("[profile] game subphase profiling enabled");
    }

    private static void Patch(Harmony harmony, Assembly assembly, string typeName, string methodName)
    {
        try
        {
            Type type = assembly.GetType(typeName);
            if (type is null)
            {
                Console.WriteLine($"[compat][patch-missing] requirement=Optional id=game-profile target={typeName}.{methodName}");
                return;
            }

            MethodInfo method = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
                .FirstOrDefault(m => m.DeclaringType == type && m.Name == methodName && !m.IsGenericMethodDefinition && m.GetParameters().Length <= 1);
            if (method is null)
            {
                Console.WriteLine($"[compat][patch-missing] requirement=Optional id=game-profile target={typeName}.{methodName}");
                return;
            }

            PatchMethod(harmony, method);
        }
        catch (Exception exception)
        {
            Console.WriteLine($"[compat][patch-failed] requirement=Optional id=game-profile target={typeName}.{methodName}: {exception.Message}");
        }
    }

    private static void PatchMethod(Harmony harmony, MethodInfo method)
    {
        try
        {
            harmony.Patch(method,
                prefix: new HarmonyMethod(typeof(GameUpdateProfiler).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)),
                postfix: new HarmonyMethod(typeof(GameUpdateProfiler).GetMethod(nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic)));
        }
        catch (Exception exception)
        {
            Console.WriteLine($"[compat][patch-failed] requirement=Optional id=game-profile target={method.DeclaringType?.FullName}.{method.Name}: {exception.Message}");
        }
    }

    private static void Prefix(ref long __state)
    {
        if (Enabled)
        {
            __state = Stopwatch.GetTimestamp();
        }
    }

    private static void Postfix(long __state, MethodBase __originalMethod, object __instance)
    {
        if (!Enabled || __state == 0)
        {
            return;
        }

        long elapsed = Stopwatch.GetTimestamp() - __state;
        string owner = __originalMethod.DeclaringType?.Name ?? "?";
        if (__instance is not null && __originalMethod.Name == "Render")
        {
            owner = __instance.GetType().Name;
        }

        string key = owner + "." + __originalMethod.Name + "/" + __originalMethod.GetParameters().Length;
        lock (Sync)
        {
            Totals.TryGetValue(key, out long total);
            Totals[key] = total + elapsed;
            Calls.TryGetValue(key, out long count);
            Calls[key] = count + 1;
        }
    }

    public static void MaybeLog()
    {
        if (!Enabled)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        double seconds = (now - intervalStart) / (double)Stopwatch.Frequency;
        if (seconds < 5.0)
        {
            return;
        }

        intervalStart = now;
        lock (Sync)
        {
            if (Calls.Count == 0)
            {
                return;
            }

            var entries = Calls
                .Select(pair => (Name: pair.Key, Calls: pair.Value, Total: Totals[pair.Key]))
                .OrderByDescending(entry => entry.Total)
                .ToArray();
            string text = string.Join(" | ", entries.Select(entry =>
                $"{entry.Name}={entry.Total * 1000.0 / Stopwatch.Frequency / Math.Max(1, entry.Calls):F2}ms x{entry.Calls}"));
            Console.WriteLine($"[profile] {text}");
            Totals.Clear();
            Calls.Clear();
        }
    }
}
