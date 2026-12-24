using System.Diagnostics;

namespace RimWorld.Engine;

public static class StartupProfiler
{
    public static readonly bool Enabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_PROFILE_STARTUP"), "1", StringComparison.Ordinal);
    public static readonly bool DeepEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_PROFILE_DEEP"), "1", StringComparison.Ordinal);
    private static readonly long origin = Stopwatch.GetTimestamp();
    private static readonly object Sync = new();
    private static long lastTimestamp = origin;

    public static void Init()
    {
        if (Enabled)
        {
            Mark("process-start");
        }
    }

    public static void Mark(string label)
    {
        if (!Enabled)
        {
            return;
        }

        lock (Sync)
        {
            long now = Stopwatch.GetTimestamp();
            double total = (now - origin) * 1000.0 / Stopwatch.Frequency;
            double delta = (now - lastTimestamp) * 1000.0 / Stopwatch.Frequency;
            lastTimestamp = now;
            Engine.Log.Message($"[startup] {label} delta={delta:F1}ms total={total:F1}ms");
        }
    }

    public static long Begin()
    {
        return Enabled ? Stopwatch.GetTimestamp() : 0;
    }

    public static void End(string label, long started)
    {
        if (!Enabled || started == 0)
        {
            return;
        }

        double delta = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
        lock (Sync)
        {
            double total = (Stopwatch.GetTimestamp() - origin) * 1000.0 / Stopwatch.Frequency;
            Engine.Log.Message($"[startup] {label} delta={delta:F1}ms total={total:F1}ms");
        }
    }
}
