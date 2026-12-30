using System.Collections.Concurrent;

namespace RimWorld.Engine;

public sealed class MeshDrawItem
{
    public long Sequence;
    public int PlantBatchSlot = -1;
    public int WorldBatchSlot = -1;
    public int MeshId;
    public int MeshVersion;
    public float[] Vertices = Array.Empty<float>();
    public float[] Normals = Array.Empty<float>();
    public float[] ViewProj = Array.Empty<float>();
    public float[] WorldToCamera = Array.Empty<float>();
    public float[] ModelM = Array.Empty<float>();
    public float[] Mvp = Array.Empty<float>();
    public MeshMatrix4 ViewProjValue;
    public MeshMatrix4 WorldToCameraValue;
    public MeshMatrix4 ModelMValue = MeshMatrix4.Identity;
    public float[] InstanceModels = Array.Empty<float>();
    public int InstanceCount;
    public float[] CamPos = Array.Empty<float>();
    public float CameraPositionX;
    public float CameraPositionY;
    public float CameraPositionZ;
    public float SunDirectionX;
    public float SunDirectionY;
    public float SunDirectionZ;
    public int Glow;
    public int TerrainMode;
    public int Additive;
    public string TextureName = "";
    public int SecondaryTexId = -1;
    public int MaskTexId = -1;
    public int MacroTexId = -1;
    public int CloudTexId = -1;
    public int NoiseTexId = -1;
    public int SunsetTexId = -1;
    public int AlphaAddTexId = -1;
    public int DetailTexId = -1;
    public int PollutedTexId = -1;
    public int WaterOutputTexId = -1;
    public int WaterRippleTexId = -1;
    public int WaterOffsetTexId = -1;
    public int RenderTargetTextureId = -1;
    public bool RenderTargetIsFloat;
    public bool RenderTargetNoClear;
    public int WaterReflectionTexId = -1;
    public int BurnTexId = -1;
    public int FallColorDestinationTexId = -1;
    public float CastX;
    public float CastY;
    public float CastZ;
    public int CastOffset;
    public float SeedX;
    public float SeedY;
    public float FinalOpacity = 1f;
    public float SunEnabled = 1f;
    public float BackgroundEnabled;
    public float UvScaleX = 1f;
    public float UvScaleY = 1f;
    public float UvOffsetX;
    public float UvOffsetY;
    public float AlphaCutoff = 0.5f;
    public float ColorTwoR = 1f;
    public float ColorTwoG = 1f;
    public float ColorTwoB = 1f;
    public float ColorTwoA = 1f;
    public float EffectAgeSecs;
    public float EffectInterval = 0.1f;
    public float PulseMin = -1f;
    public float PulseMax = 1f;
    public float MinOpacity;
    public float MaxOpacity = 1f;
    public float FlickerSpeed = 1f;
    public float UnmaskedContribution;
    public float GameSeconds;
    public float PlanetGameTime;
    public float WaterMapSizeX = 1f;
    public float WaterMapSizeY = 1f;
    public float WaterDepthIntensity = 1f;
    public float WaterRippleDensity = 1f;
    public float WaterUseOffset;
    public float WaterSunX;
    public float WaterSunY;
    public float WaterSunZ;
    public float WaterSunW;
    public float WaterMoonX;
    public float WaterMoonY;
    public float WaterMoonZ;
    public float WaterMoonW;
    public float CameraScreenWidth = 1f;
    public float CameraScreenHeight = 1f;
    public float DayPercent;
    public float LightSourceShineSizeReduction = 20f;
    public float LightSourceShineIntensity;
    public float BurnColorR = 1f;
    public float BurnColorG = 1f;
    public float BurnColorB = 1f;
    public float BurnColorA = 1f;
    public float BurnScaleX = 1f;
    public float BurnScaleY = 1f;
    public float ScrollSpeedX;
    public float ScrollSpeedY;
    public float SwayHead;
    public float PlantWindSwayEnabled = 1f;
    public float FallColorSourceR = 1f;
    public float FallColorSourceG = 1f;
    public float FallColorSourceB = 1f;
    public float FallTransitionRangeX;
    public float FallTransitionRangeY;
    public float FallBehaviorEnabled;
    public float FallIntensity;
    public float FallGlobalControls;
    public float FallSourceR;
    public float FallSourceG;
    public float FallSourceB;
    public float FallDestinationR;
    public float FallDestinationG;
    public float FallDestinationB;
    public float FallRangeX;
    public float FallRangeY;
    public float[] SunDir = Array.Empty<float>();
    public float[] Uvs = Array.Empty<float>();
    public float[] Uvs2 = Array.Empty<float>();
    public float[] Colors = Array.Empty<float>();
    public int[] Indices = Array.Empty<int>();
    public int TextureId = -1;
    public int TextureGeneration = -1;
    public float WorldBlend = 1f;
    public float R = 1f;
    public float G = 1f;
    public float B = 1f;
    public float A = 1f;
    public int CameraPass;
    public int RenderQueue = 2000;
    public byte OrderRank;
    public bool DepthTest = true;
    public bool DepthWrite = true;
    public const byte CullBack = 0;
    public const byte CullNone = 1;
    public const byte CullFront = 2;
    public byte CullMode = CullBack;
    public bool FlipTextureST = true;
    public IReadOnlyDictionary<string, byte> TextureWrapOverrides;
    public string KeywordVariant = string.Empty;

    public MeshDrawItem Clone()
    {
        return (MeshDrawItem)MemberwiseClone();
    }

    public void Reset()
    {
        Sequence = 0;
        PlantBatchSlot = -1;
        WorldBatchSlot = -1;
        MeshId = 0;
        MeshVersion = 0;
        Vertices = Array.Empty<float>();
        Normals = Array.Empty<float>();
        ViewProj = Array.Empty<float>();
        WorldToCamera = Array.Empty<float>();
        ModelM = Array.Empty<float>();
        Mvp = Array.Empty<float>();
        ViewProjValue = default;
        WorldToCameraValue = default;
        ModelMValue = MeshMatrix4.Identity;
        InstanceModels = Array.Empty<float>();
        InstanceCount = 0;
        CamPos = Array.Empty<float>();
        CameraPositionX = 0f;
        CameraPositionY = 0f;
        CameraPositionZ = 0f;
        SunDirectionX = 0f;
        SunDirectionY = 0f;
        SunDirectionZ = 0f;
        Glow = 0;
        TerrainMode = 0;
        Additive = 0;
        TextureName = string.Empty;
        SecondaryTexId = -1;
        MaskTexId = -1;
        MacroTexId = -1;
        CloudTexId = -1;
        NoiseTexId = -1;
        SunsetTexId = -1;
        AlphaAddTexId = -1;
        DetailTexId = -1;
        PollutedTexId = -1;
        WaterOutputTexId = -1;
        WaterRippleTexId = -1;
        WaterOffsetTexId = -1;
        RenderTargetTextureId = -1;
        RenderTargetIsFloat = false;
        RenderTargetNoClear = false;
        WaterReflectionTexId = -1;
        BurnTexId = -1;
        FallColorDestinationTexId = -1;
        CastX = 0f;
        CastY = 0f;
        CastZ = 0f;
        CastOffset = 0;
        SeedX = 0f;
        SeedY = 0f;
        FinalOpacity = 1f;
        SunEnabled = 1f;
        BackgroundEnabled = 0f;
        UvScaleX = 1f;
        UvScaleY = 1f;
        UvOffsetX = 0f;
        UvOffsetY = 0f;
        AlphaCutoff = 0.5f;
        ColorTwoR = 1f;
        ColorTwoG = 1f;
        ColorTwoB = 1f;
        ColorTwoA = 1f;
        EffectAgeSecs = 0f;
        EffectInterval = 0.1f;
        PulseMin = -1f;
        PulseMax = 1f;
        MinOpacity = 0f;
        MaxOpacity = 1f;
        FlickerSpeed = 1f;
        UnmaskedContribution = 0f;
        GameSeconds = 0f;
        PlanetGameTime = 0f;
        WaterMapSizeX = 1f;
        WaterMapSizeY = 1f;
        WaterDepthIntensity = 1f;
        WaterRippleDensity = 1f;
        WaterUseOffset = 0f;
        WaterSunX = 0f;
        WaterSunY = 0f;
        WaterSunZ = 0f;
        WaterSunW = 0f;
        WaterMoonX = 0f;
        WaterMoonY = 0f;
        WaterMoonZ = 0f;
        WaterMoonW = 0f;
        CameraScreenWidth = 1f;
        CameraScreenHeight = 1f;
        DayPercent = 0f;
        LightSourceShineSizeReduction = 20f;
        LightSourceShineIntensity = 0f;
        BurnColorR = 1f;
        BurnColorG = 1f;
        BurnColorB = 1f;
        BurnColorA = 1f;
        BurnScaleX = 1f;
        BurnScaleY = 1f;
        ScrollSpeedX = 0f;
        ScrollSpeedY = 0f;
        SwayHead = 0f;
        PlantWindSwayEnabled = 1f;
        FallColorSourceR = 1f;
        FallColorSourceG = 1f;
        FallColorSourceB = 1f;
        FallTransitionRangeX = 0f;
        FallTransitionRangeY = 0f;
        FallBehaviorEnabled = 0f;
        FallIntensity = 0f;
        FallGlobalControls = 0f;
        FallSourceR = 0f;
        FallSourceG = 0f;
        FallSourceB = 0f;
        FallDestinationR = 0f;
        FallDestinationG = 0f;
        FallDestinationB = 0f;
        FallRangeX = 0f;
        FallRangeY = 0f;
        SunDir = Array.Empty<float>();
        Uvs = Array.Empty<float>();
        Uvs2 = Array.Empty<float>();
        Colors = Array.Empty<float>();
        Indices = Array.Empty<int>();
        TextureId = -1;
        TextureGeneration = -1;
        WorldBlend = 1f;
        R = 1f;
        G = 1f;
        B = 1f;
        A = 1f;
        CameraPass = 0;
        RenderQueue = 2000;
        OrderRank = 0;
        DepthTest = true;
        DepthWrite = true;
        CullMode = CullBack;
        FlipTextureST = true;
        TextureWrapOverrides = null;
        KeywordVariant = string.Empty;
    }
}

public readonly struct MeshMatrix4
{
    public static MeshMatrix4 Identity => new(
        1f, 0f, 0f, 0f,
        0f, 1f, 0f, 0f,
        0f, 0f, 1f, 0f,
        0f, 0f, 0f, 1f);

    public readonly float M00;
    public readonly float M01;
    public readonly float M02;
    public readonly float M03;
    public readonly float M10;
    public readonly float M11;
    public readonly float M12;
    public readonly float M13;
    public readonly float M20;
    public readonly float M21;
    public readonly float M22;
    public readonly float M23;
    public readonly float M30;
    public readonly float M31;
    public readonly float M32;
    public readonly float M33;

    public MeshMatrix4(
        float m00, float m01, float m02, float m03,
        float m10, float m11, float m12, float m13,
        float m20, float m21, float m22, float m23,
        float m30, float m31, float m32, float m33)
    {
        M00 = m00;
        M01 = m01;
        M02 = m02;
        M03 = m03;
        M10 = m10;
        M11 = m11;
        M12 = m12;
        M13 = m13;
        M20 = m20;
        M21 = m21;
        M22 = m22;
        M23 = m23;
        M30 = m30;
        M31 = m31;
        M32 = m32;
        M33 = m33;
    }
}

public static partial class EngineMeshQueue
{
    public static readonly HashSet<int> SpecializedTerrainModes = new();
    public static bool SpecializedCutoutPlantNoFallAvailable;

    public static bool UsesSpecializedProgram(int terrainMode, float fallBehaviorEnabled)
    {
        return SpecializedTerrainModes.Contains(terrainMode)
            || (terrainMode == 35 && fallBehaviorEnabled == 0f && SpecializedCutoutPlantNoFallAvailable);
    }

    private static readonly bool ShadowOrderEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_SHADOW_ORDER"), "off", StringComparison.OrdinalIgnoreCase);
    private static readonly bool DeferSkyboxEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DEFER_SKYBOX"), "off", StringComparison.OrdinalIgnoreCase);

    internal static bool IsDeferredSkyboxItem(MeshDrawItem item)
    {
        return DeferSkyboxEnabled && item.CameraPass == 0 && item.TerrainMode is 54 or 55;
    }
    private static List<MeshDrawItem> pending = new(2048);
    private static readonly ConcurrentStack<MeshDrawItem> available = new();
    private static long nextSequence;
    private static bool shadowOrderLogged;
    private static readonly Comparison<MeshDrawItem> DrawOrder = CompareDrawItems;

    public static MeshDrawItem Rent()
    {
        return available.TryPop(out MeshDrawItem item) ? item : new MeshDrawItem();
    }

    public static void Enqueue(MeshDrawItem item)
    {
        item.Sequence = Interlocked.Increment(ref nextSequence);
        pending.Add(item);
    }

    public static List<MeshDrawItem> Drain()
    {
        long start = PerformanceDiagnostics.BeginTimedOperation();
        List<MeshDrawItem> items = pending;
        pending = new List<MeshDrawItem>(1024);
        PerformanceDiagnostics.RecordMeshDrain(start);
        if (ShadowOrderEnabled)
        {
            AssignOrderRanks(items);
        }
        else if (!shadowOrderLogged && items.Count > 0)
        {
            shadowOrderLogged = true;
            Engine.Log.Message("[gl] shadow order off");
        }
        if (items.Count > 1)
        {
            long sortStart = PerformanceDiagnostics.BeginTimedOperation();
            items.Sort(DrawOrder);
            PerformanceDiagnostics.RecordMeshSort(sortStart);
        }
        return items;
    }

    private static void AssignOrderRanks(List<MeshDrawItem> items)
    {
        int masks = 0;
        int staticShadows = 0;
        int dynamicShadows = 0;
        for (int i = 0; i < items.Count; i++)
        {
            MeshDrawItem item = items[i];
            if (item.CameraPass != 2)
            {
                item.OrderRank = 0;
                continue;
            }

            if (item.TerrainMode is 32 or 37 or 38 or 60)
            {
                item.OrderRank = 1;
                masks++;
                continue;
            }

            bool isStaticShadow = item.TerrainMode == 29 && item.RenderTargetTextureId < 0 && item.InstanceCount == 0 && IsIdentityModel(item.ModelMValue);
            if (isStaticShadow)
            {
                staticShadows++;
            }
            else if (item.TerrainMode == 29 && item.RenderTargetTextureId < 0)
            {
                dynamicShadows++;
            }

            item.OrderRank = item.RenderQueue < 2900 ? (byte)0 : (byte)3;
        }

        if (!shadowOrderLogged && staticShadows > 0)
        {
            shadowOrderLogged = true;
            Engine.Log.Message($"[gl] shadow order on: masks={masks} staticShadows={staticShadows} dynamicShadows={dynamicShadows}");
        }
    }

    private static bool IsIdentityModel(in MeshMatrix4 m)
    {
        return m.M00 == 1f && m.M01 == 0f && m.M02 == 0f && m.M03 == 0f
            && m.M10 == 0f && m.M11 == 1f && m.M12 == 0f && m.M13 == 0f
            && m.M20 == 0f && m.M21 == 0f && m.M22 == 1f && m.M23 == 0f
            && m.M30 == 0f && m.M31 == 0f && m.M32 == 0f && m.M33 == 1f;
    }

    public static void Return(List<MeshDrawItem> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            MeshDrawItem item = items[i];
            item.Reset();
            if (available.Count < 4096)
            {
                available.Push(item);
            }
        }

        items.Clear();
    }

    private static int DrawBucket(MeshDrawItem item)
    {
        if (!DeferSkyboxEnabled)
        {
            return item.CameraPass;
        }

        if (item.CameraPass == 1 && item.TerrainMode is 1 or 2 or 57)
        {
            return 0;
        }

        if (item.CameraPass == 0)
        {
            return 1;
        }

        if (item.CameraPass == 1)
        {
            return 2;
        }

        return 3;
    }

    private static int CompareDrawItems(MeshDrawItem left, MeshDrawItem right)
    {
        int result = DrawBucket(left).CompareTo(DrawBucket(right));
        if (result != 0)
        {
            return result;
        }

        result = left.CameraPass.CompareTo(right.CameraPass);
        if (result != 0)
        {
            return result;
        }

        if (ShadowOrderEnabled)
        {
            result = left.OrderRank.CompareTo(right.OrderRank);
            if (result != 0)
            {
                return result;
            }
        }

        result = left.RenderQueue.CompareTo(right.RenderQueue);
        return result != 0 ? result : left.Sequence.CompareTo(right.Sequence);
    }
}
