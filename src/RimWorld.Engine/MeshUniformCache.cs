using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

internal enum MeshUniformSlot
{
    CastVect,
    WorldBlend,
    WaterDepthParams,
    WaterUseOffset,
    Seed,
    FinalOpacity,
    PlanetGameTime,
    SunEnabled,
    BackgroundEnabled,
    MainTexSt,
    FlipTextureST,
    AlphaCutoff,
    ColorTwo,
    EffectParams,
    EffectParams2,
    EffectGameSeconds,
    WaterSun,
    WaterMoon,
    MainCameraScreen,
    DayPercent,
    LightSourceShineSizeReduction,
    LightSourceShineIntensity,
    BurnColor,
    BurnScale,
    ScrollSpeed,
    SwayHead,
    PlantWindSwayEnabled,
    FallColorSource,
    FallTransitionRange,
    FallParams,
    FallSource,
    FallDestination,
    FallRange,
    MeshColor,
    Count
}

internal enum MeshIntegerUniformSlot
{
    Glow,
    TerrainMode,
    Instanced,
    WorldFastPath,
    Count
}

internal sealed class MeshUniformCache
{
    private readonly float[] values = new float[(int)MeshUniformSlot.Count * 4];
    private readonly int[] integers = new int[(int)MeshIntegerUniformSlot.Count];
    private readonly bool[] valid = new bool[(int)MeshUniformSlot.Count];
    private readonly bool[] integerValid = new bool[(int)MeshIntegerUniformSlot.Count];

    public void Reset()
    {
        Array.Clear(valid);
        Array.Clear(integerValid);
    }

    public void SetInt(MeshIntegerUniformSlot slot, int location, int value)
    {
        int index = (int)slot;
        if (integerValid[index] && integers[index] == value)
        {
            return;
        }

        GL.Uniform1(location, value);
        integers[index] = value;
        integerValid[index] = true;
    }

    public void Set1(MeshUniformSlot slot, int location, float x)
    {
        int index = (int)slot;
        int offset = index * 4;
        if (valid[index] && values[offset] == x)
        {
            return;
        }

        GL.Uniform1(location, x);
        values[offset] = x;
        valid[index] = true;
    }

    public void Set2(MeshUniformSlot slot, int location, float x, float y)
    {
        int index = (int)slot;
        int offset = index * 4;
        if (valid[index] && values[offset] == x && values[offset + 1] == y)
        {
            return;
        }

        GL.Uniform2(location, x, y);
        values[offset] = x;
        values[offset + 1] = y;
        valid[index] = true;
    }

    public void Set3(MeshUniformSlot slot, int location, float x, float y, float z)
    {
        int index = (int)slot;
        int offset = index * 4;
        if (valid[index] && values[offset] == x && values[offset + 1] == y && values[offset + 2] == z)
        {
            return;
        }

        GL.Uniform3(location, x, y, z);
        values[offset] = x;
        values[offset + 1] = y;
        values[offset + 2] = z;
        valid[index] = true;
    }

    public void Set4(MeshUniformSlot slot, int location, float x, float y, float z, float w)
    {
        int index = (int)slot;
        int offset = index * 4;
        if (valid[index] && values[offset] == x && values[offset + 1] == y && values[offset + 2] == z && values[offset + 3] == w)
        {
            return;
        }

        GL.Uniform4(location, x, y, z, w);
        values[offset] = x;
        values[offset + 1] = y;
        values[offset + 2] = z;
        values[offset + 3] = w;
        valid[index] = true;
    }
}
