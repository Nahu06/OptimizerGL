namespace RimWorld.Engine;

public sealed class InputStateSnapshot
{
    public float MouseX;
    public float MouseY;
    public float WheelDelta;
    public bool[] Buttons = new bool[3];
    public bool[] DownEdges = new bool[3];
    public bool[] UpEdges = new bool[3];
    public HashSet<String> Keys = new(StringComparer.Ordinal);
    public HashSet<String> KeyDownEdges = new(StringComparer.Ordinal);
    public HashSet<String> KeyUpEdges = new(StringComparer.Ordinal);
    public List<(string Key, bool Down, char Character)> PendingKeyEvents = new();
}

public static class InputState
{
    public static float MouseX = 960f;
    public static float MouseY = 540f;
    public static float WheelDelta;
    public static readonly bool[] Buttons = new bool[3];
    public static readonly bool[] DownEdges = new bool[3];
    public static readonly bool[] UpEdges = new bool[3];
    public static readonly HashSet<string> Keys = new(StringComparer.Ordinal);
    public static readonly HashSet<string> KeyDownEdges = new(StringComparer.Ordinal);
    public static readonly HashSet<string> KeyUpEdges = new(StringComparer.Ordinal);
    public static readonly List<(string Key, bool Down, char Character)> PendingKeyEvents = new();

    public static void ClearEdges()
    {
        Array.Clear(DownEdges);
        Array.Clear(UpEdges);
        KeyDownEdges.Clear();
        KeyUpEdges.Clear();
        WheelDelta = 0f;
    }

    public static void AdoptSnapshot(InputStateSnapshot snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        MouseX = snapshot.MouseX;
        MouseY = snapshot.MouseY;
        WheelDelta = snapshot.WheelDelta;
        Array.Copy(snapshot.Buttons, Buttons, Buttons.Length);
        Array.Copy(snapshot.DownEdges, DownEdges, DownEdges.Length);
        Array.Copy(snapshot.UpEdges, UpEdges, UpEdges.Length);
        Keys.Clear();
        Keys.UnionWith(snapshot.Keys);
        KeyDownEdges.Clear();
        KeyDownEdges.UnionWith(snapshot.KeyDownEdges);
        KeyUpEdges.Clear();
        KeyUpEdges.UnionWith(snapshot.KeyUpEdges);
        PendingKeyEvents.Clear();
        PendingKeyEvents.AddRange(snapshot.PendingKeyEvents);
    }
}
