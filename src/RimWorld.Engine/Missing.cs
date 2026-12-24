using System.Collections.Concurrent;

namespace RimWorld.Engine;

public static class Missing
{
    private static readonly ConcurrentDictionary<string, int> Counts = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, byte> Reported = new(StringComparer.Ordinal);

    public static void Method(string id)
    {
        Counts.AddOrUpdate(id, 1, (_, value) => value + 1);
        if (Reported.TryAdd(id, 0))
        {
            Engine.Log.Warning("[missing] " + id);
        }
    }

    public static IReadOnlyList<KeyValuePair<string, int>> Snapshot()
    {
        return Counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).ToList();
    }

    public static void Dump(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        using var writer = new StreamWriter(path);
        foreach (var pair in Snapshot())
        {
            writer.WriteLine($"{pair.Value}\t{pair.Key}");
        }
    }
}
