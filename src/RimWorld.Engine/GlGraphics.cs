using System.ComponentModel;
using System.Diagnostics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using SkiaSharp;

namespace RimWorld.Engine;

public sealed partial class GlGraphics : IGraphics, IDisposable
{
    private const string VertexSource = """
        #version 330 core
        layout(location = 0) in vec2 aPos;
        layout(location = 1) in vec2 aUv;
        layout(location = 2) in vec4 aColor;
        layout(location = 3) in vec4 aMatColor;
        layout(location = 4) in vec4 aColorTwo;
        uniform vec2 uScreen;
        out vec2 vUv;
        out vec4 vColor;
        out vec4 vMatColor;
        out vec4 vColorTwo;
        void main()
        {
            vUv = aUv;
            vColor = aColor;
            vMatColor = aMatColor;
            vColorTwo = aColorTwo;
            vec2 p = vec2(aPos.x / uScreen.x * 2.0 - 1.0, 1.0 - aPos.y / uScreen.y * 2.0);
            gl_Position = vec4(p, 0.0, 1.0);
        }
        """;

    private const string FragmentSource = """
        #version 330 core
        in vec2 vUv;
        in vec4 vColor;
        in vec4 vMatColor;
        in vec4 vColorTwo;
        out vec4 FragColor;
        uniform sampler2D uTex;
        uniform sampler2D uMaskTex;
        uniform int uUiMode;
        void main()
        {
            if (uUiMode == 1)
            {
                vec4 f = texture(uTex, vUv);
                vec4 colPower = texture(uMaskTex, vUv);
                f *= colPower.r * vMatColor + (1.0 - colPower.r);
                f *= colPower.g * vColorTwo + (1.0 - colPower.g);
                float gray = dot(f.rgb, vec3(0.2126, 0.7152, 0.0722));
                FragColor = vec4(gray, gray, gray, f.a * vColor.a);
                return;
            }
            if (uUiMode == 2)
            {
                vec4 f = texture(uTex, vUv);
                vec4 colPower = texture(uMaskTex, vUv);
                float maskGate = clamp(colPower.a * 255.0, 0.0, 1.0);
                float redPower = colPower.r * maskGate;
                float greenPower = colPower.g * maskGate;
                f *= redPower * (vMatColor * vColor) + (1.0 - redPower);
                f *= greenPower * vColorTwo + (1.0 - greenPower);
                FragColor = f;
                return;
            }
            FragColor = texture(uTex, vUv) * vColor;
        }
        """;

    private readonly GameWindow window;
    private readonly int program;
    private readonly int vao;
    private readonly int vbo;
    private readonly int whiteTexture;
    private readonly int blackTexture;
    private readonly int neutralTexture;
    private readonly int screenLocation;
    private readonly int textureLocation;
    private readonly int maskTextureLocation;
    private readonly int uiModeLocation;
    private const int UiQuadCapacity = 2048;
    private const int UiVertexFloatCount = 16;
    private const int UiQuadVertexCount = 6;
    private const int UiQuadFloatCount = UiQuadVertexCount * UiVertexFloatCount;
    private const int UiQuadStageFloatCount = 24;
    private const int UiQuadByteCount = UiQuadFloatCount * sizeof(float);
    private const int UiBufferByteCount = UiQuadCapacity * UiQuadByteCount;
    private readonly float[] quad = new float[UiQuadStageFloatCount];
    private readonly UiGlStateCache uiStateCache;
    private static readonly bool UiStateCacheDisabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_UI_STATE_CACHE"), "1", StringComparison.Ordinal);
    private static readonly bool PlantWindSwayDisabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_PLANT_WIND_SWAY"), "1", StringComparison.Ordinal);
    private static readonly bool UiVertexRingDisabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_UI_VERTEX_RING"), "1", StringComparison.Ordinal);
    private static readonly bool UiVertexBufferDataForced = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_UI_VERTEX_MODE"), "bufferdata", StringComparison.OrdinalIgnoreCase);
    private static readonly bool UiVertexRingActive = !UiVertexRingDisabled && !UiVertexBufferDataForced;
    private static readonly bool MeshTextureBindFastSkipDisabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_MESH_TEXTURE_BIND_FAST_SKIP"), "1", StringComparison.Ordinal);
    private static readonly bool MultisampleRasterizationDisabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_ENABLE_MULTISAMPLE_RASTERIZATION"), "1", StringComparison.Ordinal)
        || string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_MULTISAMPLE_RASTERIZATION"), "1", StringComparison.Ordinal);
    private static readonly bool GenericTextureCompressionEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_ENABLE_GENERIC_TEXTURE_COMPRESSION"), "1", StringComparison.Ordinal);
    private static bool genericTextureCompressionFormatLogged;
    public static bool S3tcSupported { get; private set; }

    private static bool DetectS3tcSupport()
    {
        try
        {
            GL.GetInteger(GetPName.NumExtensions, out int count);
            for (int i = 0; i < count; i++)
            {
                string ext = GL.GetString(StringNameIndexed.Extensions, i);
                if (ext is not null && ext.Contains("texture_compression_s3tc", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    private bool uiProgramBound;
    private bool uiVertexArrayBound;
    private bool uiArrayBufferBound;
    private bool uiBufferNeedsReset = true;
    private int uiQuadCursor;
    private int uiScreenWidth = -1;
    private int uiScreenHeight = -1;
    private int uiFrameWidth = -1;
    private int uiFrameHeight = -1;
    private int lastViewportWidth = -1;
    private int lastViewportHeight = -1;
    private readonly int meshProgram;
    private readonly Dictionary<int, SpecializedMeshProgram> specializedMeshPrograms = new();
    private SpecializedMeshProgram specializedCutoutPlantNoFallProgram;
    private readonly int instanceMatrixBuffer;
    private readonly int meshInstancedLocation;
    private readonly int meshViewProjLocation;
    private readonly int meshWorldToCameraLocation;
    private readonly int meshCastVectLocation;
    private readonly int meshWorldBlendLocation;
    private readonly int meshColorLocation;
    private readonly int meshTextureLocation;
    private readonly int meshModelLocation;
    private readonly int meshCamPosLocation;
    private readonly int meshGlowLocation;
    private readonly int meshMacroTexLocation;
    private readonly int meshSecondaryTexLocation;
    private readonly int meshMaskTexLocation;
    private readonly int meshTerrainModeLocation;
    private readonly int meshSunDirLocation;
    private readonly int meshCloudTexLocation;
    private readonly int meshNoiseTexLocation;
    private readonly int meshSunsetTexLocation;
    private readonly int meshSeedLocation;
    private readonly int meshFinalOpacityLocation;
    private readonly int meshGameTimeLocation;
    private readonly int meshSunEnabledLocation;
    private readonly int meshBackgroundEnabledLocation;
    private readonly int meshMainTexStLocation;
    private readonly int meshFlipTextureSTLocation;
    private readonly int meshAlphaCutoffLocation;
    private readonly int meshColorTwoLocation;
    private readonly int meshEffectParamsLocation;
    private readonly int meshEffectParams2Location;
    private readonly int meshEffectGameSecondsLocation;
    private readonly int meshAlphaAddTexLocation;
    private readonly int meshDetailTexLocation;
    private readonly int meshWaterOutputTexLocation;
    private readonly int meshRippleTexLocation;
    private readonly int meshWaterOffsetTexLocation;
    private readonly int meshWaterDepthParamsLocation;
    private readonly int meshWaterUseOffsetLocation;
    private readonly int meshWaterReflectionTexLocation;
    private readonly int meshPollutedTexLocation;
    private readonly int meshBurnTexLocation;
    private readonly int meshFallColorDestinationLocation;
    private readonly int meshWaterCastVectSunLocation;
    private readonly int meshWaterCastVectMoonLocation;
    private readonly int meshMainCameraScreenParamsLocation;
    private readonly int meshDayPercentLocation;
    private readonly int meshLightsourceShineSizeReductionLocation;
    private readonly int meshLightsourceShineIntensityLocation;
    private readonly int meshBurnColorLocation;
    private readonly int meshBurnScaleLocation;
    private readonly int meshScrollSpeedLocation;
    private readonly int meshSwayHeadLocation;
    private readonly int meshPlantWindSwayEnabledLocation;
    private readonly int meshFallColorSourceLocation;
    private readonly int meshFallTransitionRangeLocation;
    private readonly int meshFallParamsLocation;
    private readonly int meshFallSourceLocation;
    private readonly int meshFallDestinationLocation;
    private readonly int meshFallRangeLocation;
    private readonly Dictionary<long, MeshBuffers> meshCache = new();
    private readonly int[] meshBoundTextures = new int[16];
    private readonly int[] meshSamplers = new int[16];
    private readonly bool[] meshSamplerActive = new bool[16];
    private readonly int[] meshSamplerTextures = new int[16];
    private readonly byte[] meshSamplerWrap = new byte[16];
    private MeshDrawItem activeMeshItem;
    private readonly HashSet<int> clearedMeshRenderTargets = new();
    private readonly int[] gpuTimerQueryIds = new int[8];
    private readonly bool[] gpuTimerQueryPending = new bool[8];
    private readonly TerrainModeGpuTimer terrainModeGpuTimer;
    private int meshActiveTextureUnit = -1;
    private bool meshSamplerUnitsConfigured;
    private int gpuTimerWriteIndex;
    private int activeGpuTimerQueryIndex = -1;
    private bool gpuTimerQueriesEnabled;
    private bool gpuTimerFailureLogged;

    private readonly TextRenderer textRenderer;
    private readonly float maxAnisotropy;
    public bool VSyncEnabled { get; }
    public bool FullscreenEnabled { get; private set; }
    public int GlSampleCount { get; private set; }
    public int GlRequestedSampleCount { get; private set; }
    public int GpuProfileTerrainMode => terrainModeGpuTimer?.TerrainMode ?? -1;

    public int[] GpuProfileTerrainModes => terrainModeGpuTimer?.Modes ?? Array.Empty<int>();
    public string GlVersion { get; private set; } = "";
    public string GlVendor { get; private set; } = "";
    public string GlRenderer { get; private set; } = "";
    private bool disposed;
    private bool missingWaterDepthTargetLogged;
    private readonly Dictionary<int, RenderTargetBuffers> renderTargetBuffers = new();
    private readonly Dictionary<long, int> textureGlByGeneration = new();
    private readonly HashSet<int> renderTargetErrorsLogged = new();

    private sealed class RenderTargetBuffers
    {
        public int Framebuffer;
        public int Texture;
        public int DepthRenderbuffer;
        public int Width;
        public int Height;
        public int DepthBits;
        public EngineTextureFormat Format;
        public bool IsFloat;
    }

    public GlGraphics(int width, int height, string title = "RimWorld OpenGL", bool initialFullscreen = false)
    {
        string vsyncSetting = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_VSYNC");
        VSyncEnabled = string.Equals(vsyncSetting, "on", StringComparison.OrdinalIgnoreCase);
        string fullscreenSetting = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_FULLSCREEN");
        FullscreenEnabled = string.Equals(fullscreenSetting, "on", StringComparison.OrdinalIgnoreCase)
            || (initialFullscreen && !string.Equals(fullscreenSetting, "off", StringComparison.OrdinalIgnoreCase));
        int fullscreenWidth = int.TryParse(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_FULLSCREEN_WIDTH"), out int requestedWidth)
            && requestedWidth > 0 ? requestedWidth : width;
        int fullscreenHeight = int.TryParse(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_FULLSCREEN_HEIGHT"), out int requestedHeight)
            && requestedHeight > 0 ? requestedHeight : height;
        var settings = new GameWindowSettings { UpdateFrequency = 60.0 };
        var native = new NativeWindowSettings
        {
            ClientSize = new Vector2i(FullscreenEnabled ? fullscreenWidth : width, FullscreenEnabled ? fullscreenHeight : height),
            Title = title,
            WindowState = FullscreenEnabled ? WindowState.Fullscreen : WindowState.Normal,
            APIVersion = new Version(4, 5),
            Profile = ContextProfile.Core,
            Vsync = VSyncEnabled ? VSyncMode.On : VSyncMode.Off,
            NumberOfSamples = MultisampleRasterizationDisabled ? 0 : 2,
            StencilBits = 8
        };

        Exception lastWindowError = null;
        foreach ((int glMajor, int glMinor) in new[] { (4, 5), (4, 3), (3, 3) })
        {
            native.APIVersion = new Version(glMajor, glMinor);
            try
            {
                window = new GameWindow(settings, native);
                lastWindowError = null;
                break;
            }
            catch (OpenTK.Windowing.GraphicsLibraryFramework.GLFWException ex)
            {
                lastWindowError = ex;
                Engine.Log.Warning($"[gl] sin contexto OpenGL {glMajor}.{glMinor}: {ex.Message}");
            }
        }

        if (window is null)
        {
            throw new InvalidOperationException("No se pudo crear la ventana OpenGL (se requiere al menos OpenGL 3.3 core; revisá el driver de video).", lastWindowError);
        }
        if (FullscreenEnabled)
        {
            MonitorInfo monitor = Monitors.GetPrimaryMonitor();
            window.MakeFullscreen(monitor.Handle, fullscreenWidth, fullscreenHeight, null);
        }
        InitializeSupportedResolutions();
        GL.GetInteger(GetPName.Samples, out int windowSamples);
        GlRequestedSampleCount = native.NumberOfSamples;
        GlSampleCount = Math.Max(0, windowSamples);

        GL.Viewport(0, 0, Width, Height);
        if (MultisampleRasterizationDisabled)
        {
            GL.Disable(EnableCap.Multisample);
        }
        else
        {
            GL.Enable(EnableCap.Multisample);
        }
        GL.Disable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Lequal);
        GL.ClearDepth(1.0);
        GL.ClearStencil(0);
        GL.GetFloat((GetPName)0x84FF, out float hwMaxAniso);
        bool anisotropyDisabled = string.Equals(
            Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_ANISOTROPY"), "1", StringComparison.Ordinal);
        if (!anisotropyDisabled && GL.GetError() == ErrorCode.NoError && hwMaxAniso >= 2f)
        {
        maxAnisotropy = MathF.Min(4f, hwMaxAniso);
        }
        textRenderer = new TextRenderer(maxAnisotropy);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        GL.GetInteger(GetPName.MajorVersion, out int major);
        GL.GetInteger(GetPName.MinorVersion, out int minor);
        uiStateCache = new UiGlStateCache(major > 4 || major == 4 && minor >= 5);
        GlVersion = $"{major}.{minor}";
        GlVendor = GL.GetString(StringName.Vendor) ?? "";
        GlRenderer = GL.GetString(StringName.Renderer) ?? "";
        Engine.Log.Message($"GL {GlVersion} {GlVendor} {GlRenderer}");
        Engine.Log.Message($"[gl] VSync {(VSyncEnabled ? "on" : "off")}; fullscreen={(FullscreenEnabled ? "on" : "off")}; fullscreen-size={fullscreenWidth}x{fullscreenHeight}; requested-samples={GlRequestedSampleCount}; samples={GlSampleCount}; framebuffer={Width}x{Height}");
        Engine.Log.Message($"[gl] Multisample rasterization {(MultisampleRasterizationDisabled ? "off (performance default)" : "on (4-sample framebuffer)")}");
        Engine.Log.Message($"[gl] Generic RGBA texture compression {(GenericTextureCompressionEnabled ? "requested" : "off")}");
        Engine.Log.Message($"[gl] Texture anisotropy {(anisotropyDisabled ? "off (env)" : maxAnisotropy >= 2f ? "on" : "off")} max={maxAnisotropy}");
        S3tcSupported = DetectS3tcSupport();
        Engine.Log.Message($"[gl] S3TC DXT1/DXT5 {(S3tcSupported ? "on" : "off")}");
        if (PlantWindSwayDisabled)
        {
            Engine.Log.Message("[gl] Plant wind sway off for terrain mode 35 (env)");
        }
        try
        {
            for (int i = 0; i < gpuTimerQueryIds.Length; i++)
            {
                gpuTimerQueryIds[i] = GL.GenQuery();
            }

            gpuTimerQueriesEnabled = true;
        }
        catch (Exception exception)
        {
            DisableGpuTimerQueries(exception);
        }
        terrainModeGpuTimer = TerrainModeGpuTimer.TryCreateFromEnvironment();
        GL.ClearColor(0.05f, 0.05f, 0.05f, 1f);
        GL.DepthMask(true);
        GL.StencilMask(0xFF);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit | ClearBufferMask.StencilBufferBit);
        GL.DepthMask(false);

        meshProgram = BuildMeshProgram();
        instanceMatrixBuffer = GL.GenBuffer();
        meshInstancedLocation = GL.GetUniformLocation(meshProgram, "uInstanced");
        meshViewProjLocation = GL.GetUniformLocation(meshProgram, "uViewProj");
        meshWorldToCameraLocation = GL.GetUniformLocation(meshProgram, "uWorldToCamera");
        meshCastVectLocation = GL.GetUniformLocation(meshProgram, "uCastVect");
        meshWorldBlendLocation = GL.GetUniformLocation(meshProgram, "uWorldBlend");
        meshColorLocation = GL.GetUniformLocation(meshProgram, "uColor");
        meshTextureLocation = GL.GetUniformLocation(meshProgram, "uTex");
        meshModelLocation = GL.GetUniformLocation(meshProgram, "uModel");
        meshCamPosLocation = GL.GetUniformLocation(meshProgram, "uCamPos");
        meshGlowLocation = GL.GetUniformLocation(meshProgram, "uGlow");
        meshMacroTexLocation = GL.GetUniformLocation(meshProgram, "uMacroTex");
        meshSecondaryTexLocation = GL.GetUniformLocation(meshProgram, "uSecondaryTex");
        meshMaskTexLocation = GL.GetUniformLocation(meshProgram, "uMaskTex");
        meshTerrainModeLocation = GL.GetUniformLocation(meshProgram, "uTerrainMode");
        meshSunDirLocation = GL.GetUniformLocation(meshProgram, "uSunDir");
        meshCloudTexLocation = GL.GetUniformLocation(meshProgram, "uCloudTex");
        meshNoiseTexLocation = GL.GetUniformLocation(meshProgram, "uNoiseTex");
        meshSunsetTexLocation = GL.GetUniformLocation(meshProgram, "uSunsetTex");
        meshSeedLocation = GL.GetUniformLocation(meshProgram, "uSeed");
        meshFinalOpacityLocation = GL.GetUniformLocation(meshProgram, "uFinalOpacity");
        InitializeWorldPassProgram(meshProgram);
        meshGameTimeLocation = GL.GetUniformLocation(meshProgram, "uGameTime");
        meshSunEnabledLocation = GL.GetUniformLocation(meshProgram, "uSunEnabled");
        meshBackgroundEnabledLocation = GL.GetUniformLocation(meshProgram, "uBackgroundEnabled");
        meshMainTexStLocation = GL.GetUniformLocation(meshProgram, "uMainTexST");
        meshFlipTextureSTLocation = GL.GetUniformLocation(meshProgram, "uFlipTextureST");
        meshAlphaCutoffLocation = GL.GetUniformLocation(meshProgram, "uAlphaCutoff");
        meshColorTwoLocation = GL.GetUniformLocation(meshProgram, "uColorTwo");
        meshEffectParamsLocation = GL.GetUniformLocation(meshProgram, "uEffectParams");
        meshEffectParams2Location = GL.GetUniformLocation(meshProgram, "uEffectParams2");
        meshEffectGameSecondsLocation = GL.GetUniformLocation(meshProgram, "uEffectGameSeconds");
        meshAlphaAddTexLocation = GL.GetUniformLocation(meshProgram, "uAlphaAddTex");
        meshDetailTexLocation = GL.GetUniformLocation(meshProgram, "uDetailTex");
        meshWaterOutputTexLocation = GL.GetUniformLocation(meshProgram, "uWaterOutputTex");
        meshRippleTexLocation = GL.GetUniformLocation(meshProgram, "uRippleTex");
        meshWaterOffsetTexLocation = GL.GetUniformLocation(meshProgram, "uWaterOffsetTex");
        meshWaterDepthParamsLocation = GL.GetUniformLocation(meshProgram, "uWaterDepthParams");
        meshWaterUseOffsetLocation = GL.GetUniformLocation(meshProgram, "uWaterUseOffset");
        meshWaterReflectionTexLocation = GL.GetUniformLocation(meshProgram, "uWaterReflectionTex");
        meshPollutedTexLocation = GL.GetUniformLocation(meshProgram, "uPollutedTex");
        meshBurnTexLocation = GL.GetUniformLocation(meshProgram, "uBurnTex");
        meshFallColorDestinationLocation = GL.GetUniformLocation(meshProgram, "uFallColorDestination");
        meshWaterCastVectSunLocation = GL.GetUniformLocation(meshProgram, "uWaterCastVectSun");
        meshWaterCastVectMoonLocation = GL.GetUniformLocation(meshProgram, "uWaterCastVectMoon");
        meshMainCameraScreenParamsLocation = GL.GetUniformLocation(meshProgram, "uMainCameraScreenParams");
        meshDayPercentLocation = GL.GetUniformLocation(meshProgram, "uDayPercent");
        meshLightsourceShineSizeReductionLocation = GL.GetUniformLocation(meshProgram, "uLightsourceShineSizeReduction");
        meshLightsourceShineIntensityLocation = GL.GetUniformLocation(meshProgram, "uLightsourceShineIntensity");
        meshBurnColorLocation = GL.GetUniformLocation(meshProgram, "uBurnColor");
        meshBurnScaleLocation = GL.GetUniformLocation(meshProgram, "uBurnScale");
        meshScrollSpeedLocation = GL.GetUniformLocation(meshProgram, "uScrollSpeed");
        meshSwayHeadLocation = GL.GetUniformLocation(meshProgram, "uSwayHead");
        meshPlantWindSwayEnabledLocation = GL.GetUniformLocation(meshProgram, "uPlantWindSwayEnabled");
        meshFallColorSourceLocation = GL.GetUniformLocation(meshProgram, "uFallColorSource");
        meshFallTransitionRangeLocation = GL.GetUniformLocation(meshProgram, "uFallTransitionRange");
        meshFallParamsLocation = GL.GetUniformLocation(meshProgram, "uFallParams");
        meshFallSourceLocation = GL.GetUniformLocation(meshProgram, "uFallSource");
        meshFallDestinationLocation = GL.GetUniformLocation(meshProgram, "uFallDestination");
        meshFallRangeLocation = GL.GetUniformLocation(meshProgram, "uFallRange");
        foreach (int terrainMode in new[] { 35, 26, 21, 25, 29, 32 })
        {
            string settingName = terrainMode == 35
                ? "RIMWORLD_OPENGL_CUTOUTPLANT_SHADER"
                : $"RIMWORLD_OPENGL_TERRAIN_MODE{terrainMode}_SHADER";
            bool enabled = !string.Equals(Environment.GetEnvironmentVariable(settingName), "off", StringComparison.OrdinalIgnoreCase);
            try
            {
                if (enabled)
                {
                    specializedMeshPrograms[terrainMode] = SpecializedMeshProgram.Create(terrainMode);
                    EngineMeshQueue.SpecializedTerrainModes.Add(terrainMode);
                    if (terrainMode == 35
                        && !string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_CUTOUTPLANT_NOFALL_SHADER"), "off", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            specializedCutoutPlantNoFallProgram = SpecializedMeshProgram.Create(35, true);
                            EngineMeshQueue.SpecializedCutoutPlantNoFallAvailable = true;
                        }
                        catch (Exception exception)
                        {
                            Engine.Log.Warning($"[gl] CutoutPlant no-fall shader specialization unavailable: {exception.Message}");
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                Engine.Log.Warning($"[gl] TerrainMode {terrainMode} shader specialization unavailable: {exception.Message}");
            }

            Engine.Log.Message($"[gl] TerrainMode {terrainMode} shader specialization {(specializedMeshPrograms.ContainsKey(terrainMode) ? "on" : "off")}");
        }
        InitializeWorldSpecializedPrograms();
        Engine.Log.Message($"[gl] CutoutPlant no-fall shader specialization {(specializedCutoutPlantNoFallProgram is null ? "off" : "on")}");
        Engine.Log.Message($"[gl] CutoutPlant alpha0 no-depth {(MeshShaderSources.CutoutPlantAlpha0Enabled ? "on" : "off")}");
        Engine.Log.Message($"[gl] Plant draw batching {(PlantBatchEnabled ? "on" : "off")}");
        Engine.Log.Message($"[gl] Mesh buffer upload mode {(MeshBufferUploadMode == 1 ? "orphan" : MeshBufferUploadMode == 2 ? "bufferdata" : "subdata")}");
        LogActiveAttributes("mesh", meshProgram);
        if (specializedMeshPrograms.TryGetValue(35, out SpecializedMeshProgram plantProgram))
        {
            LogActiveAttributes("cutout35", plantProgram.Program);
        }

        if (specializedCutoutPlantNoFallProgram is not null)
        {
            LogActiveAttributes("cutout35-nofall", specializedCutoutPlantNoFallProgram.Program);
        }

        program = BuildProgram();
        screenLocation = GL.GetUniformLocation(program, "uScreen");
        textureLocation = GL.GetUniformLocation(program, "uTex");
        maskTextureLocation = GL.GetUniformLocation(program, "uMaskTex");
        uiModeLocation = GL.GetUniformLocation(program, "uUiMode");
        GL.UseProgram(program);
        GL.Uniform1(textureLocation, 0);
        GL.Uniform1(maskTextureLocation, 1);
        GL.UseProgram(0);

        vao = GL.GenVertexArray();
        vbo = GL.GenBuffer();
        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BufferData(BufferTarget.ArrayBuffer,
            UiVertexRingActive ? UiBufferByteCount : UiQuadByteCount,
            IntPtr.Zero, BufferUsageHint.StreamDraw);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, UiVertexFloatCount * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, UiVertexFloatCount * sizeof(float), 2 * sizeof(float));
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, UiVertexFloatCount * sizeof(float), 4 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(3, 4, VertexAttribPointerType.Float, false, UiVertexFloatCount * sizeof(float), 8 * sizeof(float));
        GL.EnableVertexAttribArray(3);
        GL.VertexAttribPointer(4, 4, VertexAttribPointerType.Float, false, UiVertexFloatCount * sizeof(float), 12 * sizeof(float));
        GL.EnableVertexAttribArray(4);

        whiteTexture = GL.GenTexture();
        BindTextureExternal(whiteTexture);
        byte[] white = { 255, 255, 255, 255 };
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, 1, 1, 0, PixelFormat.Rgba, PixelType.UnsignedByte, white);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

        blackTexture = GL.GenTexture();
        BindTextureExternal(blackTexture);
        byte[] black = { 0, 0, 0, 0 };
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, 1, 1, 0, PixelFormat.Rgba, PixelType.UnsignedByte, black);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

        neutralTexture = GL.GenTexture();
        BindTextureExternal(neutralTexture);
        byte[] neutral = { 128, 128, 128, 255 };
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, 1, 1, 0, PixelFormat.Rgba, PixelType.UnsignedByte, neutral);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

        Engine.ScreenWidth = Width;
        Engine.ScreenHeight = Height;
        window.Resize += OnResize;
        window.Closing += OnClosing;
        window.MouseMove += OnMouseMoveEvent;
        window.MouseDown += OnMouseButtonEvent;
        window.MouseUp += OnMouseButtonEvent;
        window.MouseWheel += OnMouseWheelEvent;
        window.KeyDown += args => OnKeyEvent(args, true);
        window.KeyUp += args => OnKeyEvent(args, false);
        window.TextInput += OnTextInputEvent;
    }

    public int Width => window.ClientSize.X;
    public int Height => window.ClientSize.Y;

    public void Clear(uint rgba)
    {
        FlushUiBatch();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        uiQuadCursor = 0;
        uiBufferNeedsReset = true;
        uiFrameWidth = Width;
        uiFrameHeight = Height;
        GL.Viewport(0, 0, uiFrameWidth, uiFrameHeight);
        Decode(rgba, out float r, out float g, out float b, out float a);
        GL.DepthMask(true);
        GL.StencilMask(0xFF);
        GL.ClearColor(r, g, b, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit | ClearBufferMask.StencilBufferBit);
        GL.DepthMask(false);
    }

    public void DrawUiQuad(int texture, int maskTexture, int uiMode, float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, float u0, float v0, float u1, float v1, uint vColor, uint matColor, uint colorTwo)
    {
        long engineStart = PerformanceDiagnostics.BeginTimedOperation();
        Decode(vColor, out float r, out float g, out float b, out float a);
        Decode(matColor, out float mr, out float mg, out float mb, out float ma);
        Decode(colorTwo, out float c2r, out float c2g, out float c2b, out float c2a);
        int glTexture = EnsureUiTexture(texture);
        if (glTexture < 0)
        {
            if (texture >= 0)
            {
                r = 0.55f;
                g = 0.55f;
                b = 0.55f;
                a *= 0.25f;
            }

            glTexture = whiteTexture;
        }

        int glMask = EnsureUiTexture(maskTexture);
        if (glMask < 0)
        {
            glMask = blackTexture;
        }

        quad[0] = x0; quad[1] = y0; quad[2] = u0; quad[3] = v0;
        quad[4] = x1; quad[5] = y1; quad[6] = u1; quad[7] = v0;
        quad[8] = x3; quad[9] = y3; quad[10] = u0; quad[11] = v1;
        quad[12] = x1; quad[13] = y1; quad[14] = u1; quad[15] = v0;
        quad[16] = x2; quad[17] = y2; quad[18] = u1; quad[19] = v1;
        quad[20] = x3; quad[21] = y3; quad[22] = u0; quad[23] = v1;

        DrawQuadCore(glTexture, glMask, uiMode, r, g, b, a, mr, mg, mb, ma, c2r, c2g, c2b, c2a, texture, maskTexture);
        PerformanceDiagnostics.RecordUiEngine(engineStart);
    }

    public void DrawTexture(int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        if (width <= 0f || height <= 0f)
        {
            return;
        }

        long engineStart = PerformanceDiagnostics.BeginTimedOperation();
        Decode(rgba, out float r, out float g, out float b, out float a);
        int glTexture = EnsureUiTexture(texture);
        if (glTexture < 0)
        {
            if (texture >= 0)
            {
                r = 0.55f;
                g = 0.55f;
                b = 0.55f;
                a *= 0.25f;
            }

            DrawQuad(whiteTexture, x, y, width, height, u0, v0, u1, v1, r, g, b, a, texture);
            PerformanceDiagnostics.RecordUiEngine(engineStart);
            return;
        }

        DrawQuad(glTexture, x, y, width, height, u0, v0, u1, v1, r, g, b, a, texture);
        PerformanceDiagnostics.RecordUiEngine(engineStart);
    }

    public void DrawText(string text, float x, float y, float width, float height, string fontName, int fontSize, uint rgba, int alignment, bool wordWrap, bool richText = false, int fontStyle = 0, uint baseStyleRgba = 0xFFFFFFFF, float textScale = 1f)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        FlushUiBatch();
        long engineStart = PerformanceDiagnostics.BeginTimedOperation();
        int size = Math.Max(8, fontSize);
        int hAlign = alignment is 1 or 4 or 7 ? 1 : alignment is 2 or 5 or 8 ? 2 : 0;
        var entry = textRenderer.GetOrCreateTextTexture(text, fontName, size, wordWrap ? width : 0f, hAlign, richText, fontStyle, baseStyleRgba, textScale, out bool bakedColors);
        if (entry is null)
        {
            PerformanceDiagnostics.RecordUiEngine(engineStart);
            return;
        }

        uiStateCache.InvalidateBindings();

        float tx = x;
        if (alignment is 1 or 4 or 7)
        {
            tx = x + (width - entry.Value.Width) / 2f;
        }
        else if (alignment is 2 or 5 or 8)
        {
            tx = x + width - entry.Value.Width;
        }

        float ty = y;
        if (alignment is 3 or 4 or 5)
        {
            ty = y + (height - entry.Value.Height) / 2f;
        }
        else if (alignment is 6 or 7 or 8)
        {
            ty = y + height - entry.Value.Height;
        }

        Decode(rgba, out float r, out float g, out float b, out float a);
        if (bakedColors)
        {
            DrawQuad(entry.Value.Texture, tx, ty, entry.Value.Width, entry.Value.Height, 0f, 0f, 1f, 1f, r, g, b, a);
        }
        else
        {
            Decode(baseStyleRgba, out float sr, out float sg, out float sb, out float sa);
            DrawQuad(entry.Value.Texture, tx, ty, entry.Value.Width, entry.Value.Height, 0f, 0f, 1f, 1f, r * sr, g * sg, b * sb, a * sa);
        }

        PerformanceDiagnostics.RecordUiEngine(engineStart);
    }

    public void MeasureText(string text, string fontName, int fontSize, float wrapWidth, out float width, out float height, bool richText = false, int fontStyle = 0)
    {
        textRenderer.MeasureText(text, fontName, fontSize, wrapWidth, out width, out height, richText, fontStyle);
    }

    public void SetClip(float x, float y, float width, float height)
    {
        FlushUiBatch();
        GL.Enable(EnableCap.ScissorTest);
        int sx = (int)MathF.Floor(x);
        int syTop = (int)MathF.Floor(y);
        int sxMax = (int)MathF.Ceiling(x + Math.Max(0f, width));
        int syMax = (int)MathF.Ceiling(y + Math.Max(0f, height));
        GL.Scissor(sx, Height - syMax, Math.Max(0, sxMax - sx), Math.Max(0, syMax - syTop));
    }

    public void ResetClip()
    {
        FlushUiBatch();
        GL.Disable(EnableCap.ScissorTest);
    }

    public void BeginGpuFrameTiming()
    {
        if (!PerformanceDiagnostics.IsEnabled)
        {
            return;
        }

        terrainModeGpuTimer?.BeginFrame();
        if (!PerformanceDiagnostics.IsEnabled || !gpuTimerQueriesEnabled || activeGpuTimerQueryIndex >= 0)
        {
            return;
        }

        int slot = gpuTimerWriteIndex;
        int query = gpuTimerQueryIds[slot];
        if (gpuTimerQueryPending[slot])
        {
            try
            {
                GL.GetQueryObject(query, GetQueryObjectParam.QueryResultAvailable, out int available);
                if (available == 0)
                {
                    PerformanceDiagnostics.RecordGpuQuerySkipped();
                    gpuTimerWriteIndex = (slot + 1) % gpuTimerQueryIds.Length;
                    return;
                }

                GL.GetQueryObject(query, GetQueryObjectParam.QueryResult, out long elapsedNanoseconds);
                gpuTimerQueryPending[slot] = false;
                PerformanceDiagnostics.RecordGpuFrameNanoseconds(elapsedNanoseconds);
            }
            catch (Exception exception)
            {
                DisableGpuTimerQueries(exception);
                return;
            }
        }

        try
        {
            GL.BeginQuery(QueryTarget.TimeElapsed, query);
            activeGpuTimerQueryIndex = slot;
        }
        catch (Exception exception)
        {
            DisableGpuTimerQueries(exception);
        }
    }

    public void EndGpuFrameTiming()
    {
        FlushUiBatch();
        terrainModeGpuTimer?.EndFrame();
        if (activeGpuTimerQueryIndex < 0)
        {
            return;
        }

        int slot = activeGpuTimerQueryIndex;
        try
        {
            GL.EndQuery(QueryTarget.TimeElapsed);
            gpuTimerQueryPending[slot] = true;
            gpuTimerWriteIndex = (slot + 1) % gpuTimerQueryIds.Length;
            activeGpuTimerQueryIndex = -1;
        }
        catch (Exception exception)
        {
            activeGpuTimerQueryIndex = -1;
            DisableGpuTimerQueries(exception);
        }
    }

    private void DisableGpuTimerQueries(Exception exception)
    {
        gpuTimerQueriesEnabled = false;
        if (gpuTimerFailureLogged)
        {
            return;
        }

        gpuTimerFailureLogged = true;
        Engine.Log.Warning($"[perf] GPU timer queries disabled: {exception.Message}");
    }

    public void Present()
    {
        FlushUiBatch();
        long swapStart = PerformanceDiagnostics.BeginTimedOperation();
        window.SwapBuffers();
        PerformanceDiagnostics.RecordSwap(swapStart);
        long eventsStart = PerformanceDiagnostics.BeginTimedOperation();
        window.ProcessEvents(0.0);
        CaptureInput();
        Engine.ScreenWidth = window.ClientSize.X;
        Engine.ScreenHeight = window.ClientSize.Y;
        Engine.Running = !window.IsExiting;
        PerformanceDiagnostics.RecordPresentEvents(eventsStart);
    }

    internal void MakeCurrentOnRenderThread()
    {
        window.MakeCurrent();
    }

    public unsafe void ReleaseContextOnCurrentThread()
    {
        OpenTK.Windowing.GraphicsLibraryFramework.GLFW.MakeContextCurrent(null);
    }

    internal void ApplyPendingViewport()
    {
        FlushUiBatch();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        int width = Width;
        int height = Height;
        GL.Viewport(0, 0, width, height);
        lastViewportWidth = width;
        lastViewportHeight = height;
    }

    internal void SwapBuffersOnRenderThread()
    {
        FlushUiBatch();
        long swapStart = PerformanceDiagnostics.BeginTimedOperation();
        window.SwapBuffers();
        PerformanceDiagnostics.RecordSwap(swapStart);
    }

    internal void PumpEventsOnMainThread()
    {
        long eventsStart = PerformanceDiagnostics.BeginTimedOperation();
        window.ProcessEvents(0.0);
        CaptureInput();
        Engine.ScreenWidth = window.ClientSize.X;
        Engine.ScreenHeight = window.ClientSize.Y;
        Engine.Running = !window.IsExiting;
        PublishPendingInput();
        PerformanceDiagnostics.RecordPresentEvents(eventsStart);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        FlushUiBatch();
        DisposeAtlasBlit();
        ResetMeshSamplers();
        for (int unit = 0; unit < meshSamplers.Length; unit++)
        {
            if (meshSamplers[unit] != 0)
            {
                GL.DeleteSampler(meshSamplers[unit]);
                meshSamplers[unit] = 0;
            }
        }

        EndGpuFrameTiming();
        terrainModeGpuTimer?.Dispose();
        foreach (int query in gpuTimerQueryIds)
        {
            if (query > 0)
            {
                GL.DeleteQuery(query);
            }
        }
        textRenderer.Dispose();
        GL.DeleteTexture(whiteTexture);
        GL.DeleteTexture(neutralTexture);
        GL.DeleteBuffer(vbo);
        GL.DeleteBuffer(instanceMatrixBuffer);
        GL.DeleteVertexArray(vao);
        GL.DeleteProgram(program);
        GL.DeleteProgram(meshProgram);
        foreach (var specializedProgram in specializedMeshPrograms.Values)
        {
            GL.DeleteProgram(specializedProgram.Program);
        }
        if (specializedCutoutPlantNoFallProgram is not null)
        {
            GL.DeleteProgram(specializedCutoutPlantNoFallProgram.Program);
        }
        DeleteWorldSpecializedPrograms();
        foreach (var buffers in meshCache.Values)
        {
            GL.DeleteVertexArray(buffers.Vao);
            GL.DeleteBuffer(buffers.Vbo);
            GL.DeleteBuffer(buffers.Uvbo);
            GL.DeleteBuffer(buffers.Uv2bo);
            GL.DeleteBuffer(buffers.Colbo);
            GL.DeleteBuffer(buffers.Ibo);
        }

        meshCache.Clear();
        foreach (var target in renderTargetBuffers.Values)
        {
            GL.DeleteFramebuffer(target.Framebuffer);
            GL.DeleteTexture(target.Texture);
        }
        renderTargetBuffers.Clear();
        window.Close();
        window.Dispose();
    }

    private void LogError(string stage)
    {
        ErrorCode error = GL.GetError();
        if (error != ErrorCode.NoError)
        {
            Engine.Log.Error($"GL error {error} at {stage}");
        }
    }

    private void BindTextureExternal(int texture)
    {
        GL.BindTexture(TextureTarget.Texture2D, texture);
        uiStateCache?.InvalidateBindings();
    }

    private int EnsureTexture(int id)
    {
        return EnsureTexture(id, out _);
    }

    private int EnsureUiTexture(int id)
    {
        // Si el lote actual ya referencia una textura que cambio, vaciarlo
        // antes de que EnsureTexture altere bindings o actualice el GL id.
        FlushUiBatchIfBatchTextureDirty();
        int texture = EnsureTexture(id, out bool textureBound);
        if (textureBound)
        {
            uiStateCache.InvalidateBindings();
            PerformanceDiagnostics.RecordUiTextureBind(true);
        }

        return texture;
    }

    private void PruneTextureGenerations()
    {
        if (textureGlByGeneration.Count == 0)
        {
            return;
        }

        List<long> stale = null;
        var currentGenerations = new Dictionary<int, int>();
        foreach (long key in textureGlByGeneration.Keys)
        {
            int id = (int)(key >> 32);
            int generation = (int)(key & 0xffffffff);
            if (!currentGenerations.TryGetValue(id, out int current))
            {
                current = Engine.GetTextureGeneration(id);
                currentGenerations[id] = current;
            }

            if (generation < current - 3)
            {
                (stale ??= new List<long>()).Add(key);
            }
        }

        if (stale is null)
        {
            return;
        }

        for (int i = 0; i < stale.Count; i++)
        {
            if (textureGlByGeneration.TryGetValue(stale[i], out int gl))
            {
                GL.DeleteTexture(gl);
                textureGlByGeneration.Remove(stale[i]);
            }
        }
    }

    private int EnsureTexture(int id, out bool textureBound)
    {
        return EnsureTexture(id, -1, out textureBound);
    }

    private int EnsureTexture(int id, int generation, out bool textureBound)
    {
        textureBound = false;
        if (id < 0)
        {
            return -1;
        }

        var info = Engine.GetTexture(id);
        if (info is null || info.Width <= 0 || info.Height <= 0)
        {
            return -1;
        }

        if (info.Rgba is null && info.CompressedData is null && info.RgFloat is null && info.AliasId < 0)
        {
            Engine.TryReloadTextureData(info);
            if (info.Rgba is null && info.CompressedData is null && info.RgFloat is null)
            {
                return -1;
            }
        }

        if (info.AliasId >= 0)
        {
            EnsureRenderTarget(info.AliasId, false);
            Engine.TextureInfo aliasSource = Engine.GetTexture(info.AliasId);
            if (aliasSource is null || aliasSource.GlId < 0)
            {
                return -1;
            }

            if (info.SamplingDirty)
            {
                BindTextureExternal(aliasSource.GlId);
                textureBound = true;
                ApplyTextureSampling(info);
                info.SamplingDirty = false;
            }

            return aliasSource.GlId;
        }

        if (renderTargetBuffers.TryGetValue(id, out var renderTarget) && renderTarget.Texture == info.GlId &&
            renderTarget.Width == info.Width && renderTarget.Height == info.Height)
        {
            textureBound = UploadRenderTargetIfDirty(info, renderTarget);
            info.SamplingDirty = false;
            return renderTarget.Texture;
        }

        int requestedGeneration = generation >= 0 ? generation : info.Generation;
        long generationKey = ((long)id << 32) | (uint)requestedGeneration;
        if (textureGlByGeneration.TryGetValue(generationKey, out int generationGl))
        {
            return generationGl;
        }

        Engine.TextureInfo generationInfo = Engine.GetTextureForGeneration(id, requestedGeneration);
        if (generationInfo is not null && generationInfo.Generation == requestedGeneration && generationInfo.AliasId < 0
            && !renderTargetBuffers.ContainsKey(id))
        {
            if (generationInfo.GlId >= 0 && !generationInfo.Dirty && !generationInfo.SamplingDirty)
            {
                textureGlByGeneration[generationKey] = generationInfo.GlId;
                return generationInfo.GlId;
            }

            if (generationInfo.GlId < 0
                && (generationInfo.Rgba is not null || generationInfo.CompressedData is not null || generationInfo.RgFloat is not null))
            {
                int gl = GL.GenTexture();
                BindTextureExternal(gl);
                textureBound = true;
                UploadTextureData(generationInfo);
                ApplyTextureSampling(generationInfo);
                generationInfo.Dirty = false;
                generationInfo.SamplingDirty = false;
                generationInfo.GlId = gl;
                textureGlByGeneration[generationKey] = gl;
                return gl;
            }
        }

        if (info.GlId >= 0)
        {
            if (info.Dirty || info.SamplingDirty)
            {
                BindTextureExternal(info.GlId);
                textureBound = true;
                if (info.Dirty)
                {
                    UploadTextureData(info);
                }

                ApplyTextureSampling(info);
                info.Dirty = false;
                info.SamplingDirty = false;
            }
            return info.GlId;
        }

        int texture = GL.GenTexture();
        BindTextureExternal(texture);
        textureBound = true;
        UploadTextureData(info);
        ApplyTextureSampling(info);
        info.GlId = texture;
        info.Dirty = false;
        info.SamplingDirty = false;
        return texture;
    }

    private void ProcessTextureEvictions()
    {
        while (Engine.TryDequeueTextureEviction(out int id))
        {
            if (renderTargetBuffers.ContainsKey(id))
            {
                continue;
            }

            Engine.TextureInfo info = Engine.GetTexture(id);
            int bytesPerPixel = info?.RgFloat is not null ? sizeof(float) * 2 : 4;
            long estimatedBytes = info is null ? 0 : (long)info.Width * info.Height * bytesPerPixel;
            int glId = Engine.MarkTextureEvicted(id);
            if (glId >= 0)
            {
                GL.DeleteTexture(glId);
                PerformanceDiagnostics.RecordTextureGpuEviction(estimatedBytes);
            }

            if (info is not null && !string.IsNullOrEmpty(info.ReloadPath))
            {
                Engine.ReleaseTextureCpuData(id);
            }
        }
    }

    private static void UploadTextureData(Engine.TextureInfo info, bool renderTarget = false)
    {
        long uploadStart = PerformanceDiagnostics.BeginTimedOperation();
        byte[] renderTargetRgba = null;
        if (renderTarget && info.CompressedData is not null)
        {
            if (info.CompressedFormat == TextureLibrary.CompressedFormatRgba8Unorm
                && info.CompressedData.Length >= (long)info.Width * info.Height * 4)
            {
                renderTargetRgba = info.CompressedData;
            }
            else if (info.CompressedFormat == TextureLibrary.CompressedFormatBc7Unorm
                && TextureCompression.TryDecodeBc7(info.CompressedData, info.Width, info.Height,
                    Math.Max(1, info.MipLevels), out byte[] decoded)
                && decoded is not null
                && decoded.Length >= (long)info.Width * info.Height * 4)
            {
                renderTargetRgba = decoded;
            }
        }

        if (info.CompressedData is not null && renderTargetRgba is null)
        {
            if (info.CompressedFormat == TextureLibrary.CompressedFormatRgba8Unorm)
            {
                var rgbaHandle = System.Runtime.InteropServices.GCHandle.Alloc(info.CompressedData, System.Runtime.InteropServices.GCHandleType.Pinned);
                try
                {
                    long rgbaBase = rgbaHandle.AddrOfPinnedObject().ToInt64();
                    int rgbaOffset = 0;
                    int rgbaWidth = info.Width;
                    int rgbaHeight = info.Height;
                    for (int level = 0; level < info.MipLevels; level++)
                    {
                        GL.TexImage2D(TextureTarget.Texture2D, level, PixelInternalFormat.Rgba8,
                            rgbaWidth, rgbaHeight, 0, PixelFormat.Rgba, PixelType.UnsignedByte, new IntPtr(rgbaBase + rgbaOffset));
                        rgbaOffset += rgbaWidth * rgbaHeight * 4;
                        rgbaWidth = Math.Max(1, rgbaWidth / 2);
                        rgbaHeight = Math.Max(1, rgbaHeight / 2);
                    }
                }
                finally
                {
                    rgbaHandle.Free();
                }

                PerformanceDiagnostics.RecordTextureUpload(info.CompressedData.Length, uploadStart);
                return;
            }

            int blockBytes = info.CompressedFormat == TextureLibrary.CompressedFormatBc4Unorm ? 8 : 16;
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(info.CompressedData, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                long baseAddress = handle.AddrOfPinnedObject().ToInt64();
                int offset = 0;
                int levelWidth = info.Width;
                int levelHeight = info.Height;
                for (int level = 0; level < info.MipLevels; level++)
                {
                    int levelBytes = Math.Max(1, (levelWidth + 3) / 4) * Math.Max(1, (levelHeight + 3) / 4) * blockBytes;
                    GL.CompressedTexImage2D(TextureTarget.Texture2D, level, (InternalFormat)info.CompressedFormat,
                        levelWidth, levelHeight, 0, levelBytes, new IntPtr(baseAddress + offset));
                    offset += levelBytes;
                    levelWidth = Math.Max(1, levelWidth / 2);
                    levelHeight = Math.Max(1, levelHeight / 2);
                }
            }
            finally
            {
                handle.Free();
            }

            PerformanceDiagnostics.RecordTextureUpload(info.CompressedData.Length, uploadStart);
            return;
        }

        if (info.RgFloat is not null && renderTargetRgba is null)
        {
            GL.TexImage2D(TextureTarget.Texture2D, 0, GetInternalFormat(info.Format), info.Width, info.Height, 0,
                GetExternalFormat(info.Format, true), PixelType.Float, info.RgFloat);
        }
        else
        {
            byte[] rgba = renderTargetRgba ?? info.Rgba;
            PixelInternalFormat internalFormat = !renderTarget && GenericTextureCompressionEnabled
                ? PixelInternalFormat.CompressedRgba
                : GetInternalFormat(info.Format);
            GL.TexImage2D(TextureTarget.Texture2D, 0, internalFormat, info.Width, info.Height, 0,
                GetExternalFormat(info.Format, false), PixelType.UnsignedByte, rgba);
            if (!renderTarget && GenericTextureCompressionEnabled && !genericTextureCompressionFormatLogged)
            {
                GL.GetTexLevelParameter(TextureTarget.Texture2D, 0, GetTextureParameter.TextureInternalFormat, out int actualInternalFormat);
                GL.GetTexLevelParameter(TextureTarget.Texture2D, 0, GetTextureParameter.TextureCompressed, out int compressed);
                GL.GetTexLevelParameter(TextureTarget.Texture2D, 0, GetTextureParameter.TextureCompressedImageSize, out int compressedBytes);
                Engine.Log.Message($"[gl] Generic RGBA texture result format=0x{actualInternalFormat:X} compressed={(compressed != 0)} base-level-bytes={compressedBytes}");
                genericTextureCompressionFormatLogged = true;
            }
        }
        long bytesPerPixel = info.RgFloat is not null ? GetChannelCount(info.Format) * sizeof(float) : 4;
        PerformanceDiagnostics.RecordTextureUpload((long)info.Width * info.Height * bytesPerPixel, uploadStart);
    }

    public bool BlitFramebuffer(int sourceId, int targetId)
    {
        FlushUiBatch();
        var source = EnsureRenderTarget(sourceId, false);
        var target = EnsureRenderTarget(targetId, false);
        if (source is null || target is null || source.Width != target.Width || source.Height != target.Height)
        {
            return false;
        }

        GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, source.Framebuffer);
        GL.ReadBuffer(ReadBufferMode.ColorAttachment0);
        GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, target.Framebuffer);
        GL.DrawBuffer(DrawBufferMode.ColorAttachment0);
        GL.BlitFramebuffer(0, 0, source.Width, source.Height, 0, 0, target.Width, target.Height, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, 0);
        GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, 0);
        var info = Engine.GetTexture(targetId);
        if (info is not null)
        {
            info.SamplingDirty = true;
        }

        return true;
    }

    public byte[] ReadTexturePixels(int textureId)
    {
        FlushUiBatch();
        var info = Engine.GetTexture(textureId);
        if (info is null)
        {
            return null;
        }

        if (info.AliasId >= 0 || renderTargetBuffers.ContainsKey(textureId))
        {
            int sourceId = info.AliasId >= 0 ? info.AliasId : textureId;
            var target = EnsureRenderTarget(sourceId, false);
            if (target is null)
            {
                return null;
            }

            GL.BindFramebuffer(FramebufferTarget.Framebuffer, target.Framebuffer);
            GL.ReadBuffer(ReadBufferMode.ColorAttachment0);
            GL.PixelStore(PixelStoreParameter.PackAlignment, 1);
            byte[] pixels = ReadRenderTargetPixels(target);
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            return pixels;
        }

        if (info.RgFloat is not null && info.Rgba is null)
        {
            int channels = GetChannelCount(info.Format);
            int pixelCount = checked(info.Width * info.Height);
            if (info.RgFloat.Length >= pixelCount * channels)
            {
                return ConvertFloatPixelsToRgba(info.RgFloat, channels, pixelCount);
            }
        }

        return info.Rgba;
    }

    public Task<byte[]> ReadTexturePixelsAsync(int textureId)
    {
        return Task.FromResult(ReadTexturePixels(textureId));
    }

    private RenderTargetBuffers EnsureRenderTarget(int id, bool isFloat)
    {
        Engine.TextureInfo info = Engine.GetTexture(id);
        if (info is null || info.Width <= 0 || info.Height <= 0)
        {
            if (renderTargetErrorsLogged.Add(id))
            {
                Engine.Log.Error($"WaterDepth render target texture {id} is not registered with the OpenGL engine");
            }

            return null;
        }

        EngineTextureFormat format = info.Format;
        if (isFloat && format == EngineTextureFormat.Rgba8)
        {
            // Compatibilidad con los draw items que solo conocen el flag float.
            format = EngineTextureFormat.RFloat;
        }

        if (format == EngineTextureFormat.Unknown)
        {
            if (renderTargetErrorsLogged.Add(id))
            {
                Engine.Log.Error($"Render target {id} uses an unsupported texture format");
            }

            return null;
        }

        int depthBits = Math.Max(0, info.DepthBits);
        bool actualFloat = IsFloatFormat(format) && info.CompressedData is null;
        info.Format = format;
        info.DepthBits = depthBits;
        renderTargetBuffers.TryGetValue(id, out var existing);
        if (existing is not null && existing.Width == info.Width && existing.Height == info.Height
            && existing.Format == format && existing.DepthBits == depthBits
            && existing.IsFloat == actualFloat && existing.Texture == info.GlId)
        {
            UploadRenderTargetIfDirty(info, existing);
            info.SamplingDirty = false;
            return existing;
        }

        int oldDepth = existing?.DepthRenderbuffer ?? 0;
        int texture = info.GlId >= 0 ? info.GlId : existing?.Texture ?? 0;
        bool createdTexture = false;
        if (texture == 0)
        {
            texture = GL.GenTexture();
            createdTexture = true;
        }

        int framebuffer = existing?.Framebuffer ?? 0;
        bool createdFramebuffer = false;
        if (framebuffer == 0)
        {
            framebuffer = GL.GenFramebuffer();
            createdFramebuffer = true;
        }

        GL.ActiveTexture(TextureUnit.Texture0);
        BindTextureExternal(texture);
        UploadTextureData(info, true);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, texture, 0);
        GL.DrawBuffer(DrawBufferMode.ColorAttachment0);

        int depthRenderbuffer = oldDepth;
        bool createdDepth = false;
        bool reuseDepth = existing is not null && oldDepth != 0 && existing.DepthBits == depthBits && depthBits > 0;
        if (depthBits > 0 && !reuseDepth)
        {
            depthRenderbuffer = GL.GenRenderbuffer();
            createdDepth = true;
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, depthRenderbuffer);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, GetDepthStorage(depthBits), info.Width, info.Height);
        }

        if (depthBits > 0)
        {
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                RenderbufferTarget.Renderbuffer, depthRenderbuffer);
        }
        else
        {
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                RenderbufferTarget.Renderbuffer, 0);
            depthRenderbuffer = 0;
        }

        FramebufferErrorCode status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
        if (status != FramebufferErrorCode.FramebufferComplete)
        {
            if (existing is not null)
            {
                // Restaurar el attachment previo si la nueva configuracion no es valida.
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, existing.Framebuffer);
                GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                    TextureTarget.Texture2D, existing.Texture, 0);
                GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                    RenderbufferTarget.Renderbuffer, existing.DepthRenderbuffer);
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                info.GlId = existing.Texture;
            }

            if (createdDepth && depthRenderbuffer != 0)
            {
                GL.DeleteRenderbuffer(depthRenderbuffer);
            }

            if (createdFramebuffer)
            {
                GL.DeleteFramebuffer(framebuffer);
            }

            if (createdTexture)
            {
                GL.DeleteTexture(texture);
                info.GlId = -1;
            }

            if (renderTargetErrorsLogged.Add(id))
            {
                Engine.Log.Error($"WaterDepth render target {info.Width}x{info.Height} is incomplete: {status}");
            }

            return null;
        }

        if (oldDepth != 0 && oldDepth != depthRenderbuffer)
        {
            GL.DeleteRenderbuffer(oldDepth);
        }

        PerformanceDiagnostics.RecordRenderTargetCreate((long)info.Width * info.Height * 4);
        info.GlId = texture;
        info.Dirty = false;
        info.SamplingDirty = false;
        var target = new RenderTargetBuffers
        {
            Framebuffer = framebuffer,
            Texture = texture,
            DepthRenderbuffer = depthRenderbuffer,
            Width = info.Width,
            Height = info.Height,
            DepthBits = depthBits,
            Format = format,
            IsFloat = actualFloat
        };
        renderTargetBuffers[id] = target;
        return target;
    }

    private bool BindRenderTarget(MeshDrawItem item, HashSet<int> clearedTargets)
    {
        if (item.RenderTargetTextureId < 0)
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            GL.Viewport(0, 0, Engine.ScreenWidth, Engine.ScreenHeight);
            return true;
        }

        RenderTargetBuffers target = EnsureRenderTarget(item.RenderTargetTextureId, item.RenderTargetIsFloat);
        if (target is null)
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            GL.Viewport(0, 0, Engine.ScreenWidth, Engine.ScreenHeight);
            return false;
        }

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, target.Framebuffer);
        GL.Viewport(0, 0, target.Width, target.Height);
        if (clearedTargets.Add(item.RenderTargetTextureId) && !item.RenderTargetNoClear)
        {
            bool scissorWasEnabled = GL.IsEnabled(EnableCap.ScissorTest);
            GL.Disable(EnableCap.ScissorTest);
            GL.ColorMask(true, true, true, true);
            GL.ClearColor(0f, 0f, 0f, 0f);
            GL.DepthMask(true);
            GL.Clear(ClearBufferMask.ColorBufferBit |
                (target.DepthRenderbuffer != 0 ? ClearBufferMask.DepthBufferBit : 0));
            if (scissorWasEnabled)
            {
                GL.Enable(EnableCap.ScissorTest);
            }
        }

        return true;
    }

    private void ApplyTextureSampling(Engine.TextureInfo info)
    {
        bool mipmapped = info.Mipmapped && info.Linear && (info.Width > 1 || info.Height > 1);
        bool compressedChainComplete = info.CompressedData is not null && info.MipLevels >= ExpectedMipLevels(info.Width, info.Height);
        if (mipmapped && !compressedChainComplete)
        {
            GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        }

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            mipmapped ? (int)TextureMinFilter.LinearMipmapLinear : (info.Linear ? (int)TextureMinFilter.Linear : (int)TextureMinFilter.Nearest));
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            info.Linear ? (int)TextureMagFilter.Linear : (int)TextureMagFilter.Nearest);
        if (mipmapped && maxAnisotropy >= 2f)
        {
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, maxAnisotropy);
        }

        TextureWrapMode wrap = info.Repeat ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge;
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)wrap);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)wrap);
        if (info.CompressedData is not null)
        {
            ApplyCompressedSwizzle(info.CompressedSwizzle);
        }
    }

    public void FlushMeshes()
    {
        SubmitMeshItems(EngineMeshQueue.Drain());
    }

    internal void SubmitMeshItems(List<MeshDrawItem> items)
    {
        FlushUiBatch();
        PlantQuadProfiler.Tick();
        long flushStart = PerformanceDiagnostics.IsEnabled ? Stopwatch.GetTimestamp() : 0;
        long drawCalls = 0;
        long instancedCalls = 0;
        long instances = 0;
        long textureBindCalls = 0;
        long textureBindSkips = 0;
        long consecutiveSameMeshPairs = 0;
        long programSwitches = 0;
        long specializedDraws = 0;
        if (PerformanceDiagnostics.IsEnabled)
        {
            for (int i = 1; i < items.Count; i++)
            {
                MeshDrawItem previous = items[i - 1];
                MeshDrawItem current = items[i];
                if (previous.MeshId == current.MeshId
                    && previous.MeshVersion == current.MeshVersion
                    && previous.InstanceCount == 0
                    && current.InstanceCount == 0
                    && previous.CameraPass == current.CameraPass
                    && previous.RenderQueue == current.RenderQueue)
                {
                    consecutiveSameMeshPairs++;
                }
            }
        }

        if (items.Count == 0)
        {
            PerformanceDiagnostics.RecordMeshFlush(0, 0, 0, 0, 0, 0, 0,
                flushStart == 0 ? 0 : Stopwatch.GetTimestamp() - flushStart);
            EngineMeshQueue.Return(items);
            return;
        }

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        GL.Viewport(0, 0, Engine.ScreenWidth, Engine.ScreenHeight);
        try
        {
            ProcessTextureEvictions();
            ApplyTerrainBake(items);
            GL.UseProgram(meshProgram);
            int activeMeshProgram = meshProgram;
            MeshProgramUniformState activeProgramState = GetMeshProgramUniformState(meshProgram);
            MeshUniformCache meshUniformCache = activeProgramState.Uniforms;
            uiProgramBound = false;
            uiVertexArrayBound = false;
            uiArrayBufferBound = false;
            if (!meshSamplerUnitsConfigured)
            {
                ConfigureMeshSamplerUniforms(meshProgram);
                meshSamplerUnitsConfigured = true;
            }
            Array.Fill(meshBoundTextures, -1);
            meshActiveTextureUnit = -1;
            SetMeshActiveTextureUnit(0);
            int lastCameraPass = -1;
            int lastRenderTargetId = -1;
            bool lastRenderTargetBound = true;
            int lastStencilMode = int.MinValue;
            int lastBlendMode = -1;
            bool? depthTestState = null;
            bool? depthWriteState = null;
            bool? polygonOffsetState = null;
            int cullModeState = -1;
            int frontFaceState = -1;
            int lastBoundVao = -1;
            clearedMeshRenderTargets.Clear();
            int terrainModeLastDrawIndex = -1;
            if (terrainModeGpuTimer is not null)
            {
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    MeshDrawItem candidate = items[i];
                    if (terrainModeGpuTimer.IsTarget(candidate.TerrainMode)
                        && candidate.Indices is not null && candidate.Indices.Length > 0
                        && candidate.Vertices is not null && candidate.Vertices.Length > 0
                        && !(candidate.TerrainMode == 52 && candidate.RenderTargetTextureId < 0))
                    {
                        terrainModeLastDrawIndex = i;
                        break;
                    }
                }
            }

            for (int itemIndex = 0; itemIndex < items.Count; itemIndex++)
            {
                var item = items[itemIndex];
                activeMeshItem = item;
                if (item.Indices is null || item.Indices.Length == 0 || item.Vertices is null || item.Vertices.Length == 0)
                {
                    continue;
                }

                if (item.TerrainMode == 52 && item.RenderTargetTextureId < 0)
                {
                    if (!missingWaterDepthTargetLogged)
                    {
                        missingWaterDepthTargetLogged = true;
                        Engine.Log.Error("WaterDepth shader was queued without the WaterOutputTex render target");
                    }

                    continue;
                }

                if (ShouldSkipWorldItem(item))
                {
                    continue;
                }

                terrainModeGpuTimer?.MarkDraw(item.TerrainMode);
                SpecializedMeshProgram specializedProgram = null;
                if (item.TerrainMode == 35 && item.FallBehaviorEnabled == 0f && specializedCutoutPlantNoFallProgram is not null)
                {
                    specializedProgram = specializedCutoutPlantNoFallProgram;
                }
                else
                {
                    specializedMeshPrograms.TryGetValue(item.TerrainMode, out specializedProgram);
                }
                bool specializedTerrain = specializedProgram is not null;
                SpecializedWorldProgram worldProgram = SelectWorldSpecializedProgram(item);
                bool specializedWorld = worldProgram is not null;
                if (specializedTerrain || specializedWorld)
                {
                    specializedDraws++;
                }

                int targetMeshProgram = specializedTerrain ? specializedProgram.Program : specializedWorld ? worldProgram.Program : meshProgram;
                if (targetMeshProgram != activeMeshProgram)
                {
                    programSwitches++;
                    GL.UseProgram(targetMeshProgram);
                    activeMeshProgram = targetMeshProgram;
                    activeProgramState = GetMeshProgramUniformState(targetMeshProgram);
                    meshUniformCache = activeProgramState.Uniforms;
                }

                int flipTextureSTLocation = specializedTerrain
                    ? specializedProgram.FlipTextureSTLocation
                    : specializedWorld ? worldProgram.FlipTextureSTLocation : meshFlipTextureSTLocation;
                if (flipTextureSTLocation >= 0)
                {
                    meshUniformCache.Set1(MeshUniformSlot.FlipTextureST, flipTextureSTLocation, item.FlipTextureST ? 1f : 0f);
                }

                long stateStart = PerformanceDiagnostics.BeginTimedOperation();
                int effectiveCameraPass = EffectiveCameraPass(item);
                UpdateWorldCullState(item, effectiveCameraPass, ref cullModeState, ref frontFaceState);
                if (effectiveCameraPass != lastCameraPass)
                {
                    if (lastCameraPass >= 0)
                    {
                        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                        GL.Viewport(0, 0, Engine.ScreenWidth, Engine.ScreenHeight);
                        GL.DepthMask(true);
                        depthWriteState = true;
                        GL.Clear(ClearBufferMask.DepthBufferBit);
                        lastRenderTargetId = -1;
                        lastRenderTargetBound = true;
                    }

                    lastCameraPass = effectiveCameraPass;
                }

                if (item.RenderTargetTextureId != lastRenderTargetId)
                {
                    lastRenderTargetId = item.RenderTargetTextureId;
                    lastRenderTargetBound = BindRenderTarget(item, clearedMeshRenderTargets);
                    if (item.RenderTargetTextureId >= 0)
                    {
                        meshBoundTextures[0] = -1;
                        meshActiveTextureUnit = -1;
                        SetMeshActiveTextureUnit(0);
                    }
                    lastStencilMode = int.MinValue;
                }

                if (!lastRenderTargetBound)
                {
                    PerformanceDiagnostics.RecordMeshFlushSubphase(MeshFlushSubphase.State, stateStart);
                    continue;
                }

                bool worldDepthTest = effectiveCameraPass == 1 && item.Glow == 0 && item.TerrainMode != 12;
                bool mapDepthTest = effectiveCameraPass == 2 && item.DepthTest;
                bool depthTest = worldDepthTest || mapDepthTest;
                bool worldDepthWrite = worldDepthTest && (item.TerrainMode is 1 or 2 or 7 or 8 or 9 or 57);
                bool mapDepthWrite = effectiveCameraPass == 2 && item.DepthWrite;
                bool depthWrite = worldDepthWrite || mapDepthWrite;
                if (item.TerrainMode == 35 && MeshShaderSources.CutoutPlantAlpha0Enabled) depthWrite = false;
                bool polygonOffset = depthTest && !depthWrite && worldDepthTest && item.TerrainMode is not (54 or 55);
                if (depthTestState != depthTest)
                {
                    if (depthTest)
                    {
                        GL.Enable(EnableCap.DepthTest);
                    }
                    else
                    {
                        GL.Disable(EnableCap.DepthTest);
                    }
                    depthTestState = depthTest;
                }
                if (polygonOffsetState != polygonOffset)
                {
                    if (polygonOffset)
                    {
                        GL.Enable(EnableCap.PolygonOffsetFill);
                        GL.PolygonOffset(-1f, -1f);
                    }
                    else
                    {
                        GL.Disable(EnableCap.PolygonOffsetFill);
                    }
                    polygonOffsetState = polygonOffset;
                }
                if (depthWriteState != depthWrite)
                {
                    GL.DepthMask(depthWrite);
                    depthWriteState = depthWrite;
                }

                if (lastStencilMode != item.TerrainMode)
                {
                    switch (item.TerrainMode)
                    {
                        case 1:
                            GL.ColorMask(true, true, true, true);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Always, 3, 3);
                            GL.StencilMask(3);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
                            break;
                        case 2:
                            GL.ColorMask(true, true, true, true);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Always, 1, 1);
                            GL.StencilMask(1);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
                            break;
                        case 3:
                            GL.ColorMask(true, true, true, true);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Equal, 1, 1);
                            GL.StencilMask(0);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Keep);
                            break;
                        case 11:
                            GL.ColorMask(true, true, true, true);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Equal, 2, 2);
                            GL.StencilMask(0);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Keep);
                            break;
                        case 32:
                        case 60:
                            GL.ColorMask(false, false, false, false);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Always, 255, 0xFF);
                            GL.StencilMask(23);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
                            break;
                        case 37:
                            GL.ColorMask(false, false, false, false);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Always, 255, 0xFF);
                            GL.StencilMask(20);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
                            break;
                        case 38:
                            GL.ColorMask(false, false, false, false);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Always, 4, 0xFF);
                            GL.StencilMask(4);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
                            break;
                        case 39:
                            GL.ColorMask(false, false, false, false);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Always, 255, 0xFF);
                            GL.StencilMask(64);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
                            break;
                        case 28:
                            GL.ColorMask(true, true, true, true);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Greater, 12, 4);
                            GL.StencilMask(12);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
                            break;
                        case 29:
                            GL.ColorMask(true, true, true, true);
                            GL.Enable(EnableCap.StencilTest);
                            GL.StencilFunc(StencilFunction.Greater, 4, 4);
                            GL.StencilMask(4);
                            GL.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
                            break;
                        default:
                            GL.ColorMask(true, true, true, true);
                            GL.Disable(EnableCap.StencilTest);
                            break;
                    }
                    lastStencilMode = item.TerrainMode;
                }

                PerformanceDiagnostics.RecordMeshFlushSubphase(MeshFlushSubphase.State, stateStart);
                PrepareBakeTileMipmaps(item);
                long buffersStart = PerformanceDiagnostics.BeginTimedOperation();
                var buffers = GetMeshBuffers(item, ref lastBoundVao);
                PerformanceDiagnostics.RecordMeshFlushSubphase(MeshFlushSubphase.Buffers, buffersStart);
                long texturesStart = PerformanceDiagnostics.BeginTimedOperation();
                if (specializedWorld)
                {
                    BindWorldSpecializedTextures(worldProgram, item, ref textureBindCalls, ref textureBindSkips);
                }
                else
                {
                    if (specializedProgram is not { TerrainMode: 29 or 32 })
                    {
                        BindMeshTexture(0, item.TextureId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    }
                    if (specializedProgram is { TerrainMode: 35, CutoutPlantNoFall: false })
                    {
                        BindMeshTexture(13, item.FallColorDestinationTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    }
                    else if (specializedProgram?.TerrainMode == 26)
                    {
                        BindMeshTexture(7, item.AlphaAddTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    }
                }
                PerformanceDiagnostics.RecordMeshFlushSubphase(MeshFlushSubphase.Textures, texturesStart);
                long uniformsStart = PerformanceDiagnostics.BeginTimedOperation();
                MeshMatrix4 viewProjValue = item.ViewProjValue;
                Matrix4 viewProjMatrix = new(
                    viewProjValue.M00, viewProjValue.M01, viewProjValue.M02, viewProjValue.M03,
                    viewProjValue.M10, viewProjValue.M11, viewProjValue.M12, viewProjValue.M13,
                    viewProjValue.M20, viewProjValue.M21, viewProjValue.M22, viewProjValue.M23,
                    viewProjValue.M30, viewProjValue.M31, viewProjValue.M32, viewProjValue.M33);
                int viewProjLocation = specializedTerrain ? specializedProgram.ViewProjLocation : specializedWorld ? worldProgram.ViewProjLocation : meshViewProjLocation;
                if (!activeProgramState.HasViewProj || !viewProjMatrix.Equals(activeProgramState.LastViewProj))
                {
                    GL.UniformMatrix4(viewProjLocation, true, ref viewProjMatrix);
                    activeProgramState.LastViewProj = viewProjMatrix;
                    activeProgramState.HasViewProj = true;
                }
                MeshMatrix4 modelValue = item.ModelMValue;
                Matrix4 modelMatrix = new(
                    modelValue.M00, modelValue.M01, modelValue.M02, modelValue.M03,
                    modelValue.M10, modelValue.M11, modelValue.M12, modelValue.M13,
                    modelValue.M20, modelValue.M21, modelValue.M22, modelValue.M23,
                    modelValue.M30, modelValue.M31, modelValue.M32, modelValue.M33);
                if (!activeProgramState.HasModelMatrix || !modelMatrix.Equals(activeProgramState.LastModelMatrix))
                {
                    GL.UniformMatrix4(specializedTerrain ? specializedProgram.ModelLocation : specializedWorld ? worldProgram.ModelLocation : meshModelLocation, true, ref modelMatrix);
                    activeProgramState.LastModelMatrix = modelMatrix;
                    activeProgramState.HasModelMatrix = true;
                }
                if (specializedProgram?.TerrainMode == 35)
                {
                    meshUniformCache.Set1(MeshUniformSlot.SwayHead, specializedProgram.SwayHeadLocation, item.SwayHead);
                    meshUniformCache.Set1(MeshUniformSlot.PlantWindSwayEnabled, specializedProgram.PlantWindSwayEnabledLocation,
                        PlantWindSwayDisabled && item.TerrainMode == 35 ? 0f : item.PlantWindSwayEnabled);
                }
                if (!specializedTerrain)
                {
                    MeshMatrix4 worldToCameraValue = item.WorldToCameraValue;
                    Matrix4 worldToCameraMatrix = new(
                        worldToCameraValue.M00, worldToCameraValue.M01, worldToCameraValue.M02, worldToCameraValue.M03,
                        worldToCameraValue.M10, worldToCameraValue.M11, worldToCameraValue.M12, worldToCameraValue.M13,
                        worldToCameraValue.M20, worldToCameraValue.M21, worldToCameraValue.M22, worldToCameraValue.M23,
                        worldToCameraValue.M30, worldToCameraValue.M31, worldToCameraValue.M32, worldToCameraValue.M33);
                    int worldToCameraLocation = specializedWorld ? worldProgram.WorldToCameraLocation : meshWorldToCameraLocation;
                    if (worldToCameraLocation >= 0 && (!activeProgramState.HasWorldToCamera || !worldToCameraMatrix.Equals(activeProgramState.LastWorldToCamera)))
                    {
                        GL.UniformMatrix4(worldToCameraLocation, true, ref worldToCameraMatrix);
                        activeProgramState.LastWorldToCamera = worldToCameraMatrix;
                        activeProgramState.HasWorldToCamera = true;
                    }
                    if (!specializedWorld)
                    {
                        meshUniformCache.Set3(MeshUniformSlot.CastVect, meshCastVectLocation, item.CastX, item.CastY, item.CastZ);
                        meshUniformCache.Set1(MeshUniformSlot.WorldBlend, meshWorldBlendLocation, item.WorldBlend);
                        float cameraX = item.CameraPositionX;
                        float cameraY = item.CameraPositionY;
                        float cameraZ = item.CameraPositionZ;
                        if (!activeProgramState.HasCameraPosition || cameraX != activeProgramState.LastCameraX || cameraY != activeProgramState.LastCameraY || cameraZ != activeProgramState.LastCameraZ)
                        {
                            GL.Uniform3(meshCamPosLocation, cameraX, cameraY, cameraZ);
                            activeProgramState.LastCameraX = cameraX;
                            activeProgramState.LastCameraY = cameraY;
                            activeProgramState.LastCameraZ = cameraZ;
                            activeProgramState.HasCameraPosition = true;
                        }
                        meshUniformCache.SetInt(MeshIntegerUniformSlot.Glow, meshGlowLocation, item.Glow);
                    }
                }
                PerformanceDiagnostics.RecordMeshFlushSubphase(MeshFlushSubphase.Uniforms, uniformsStart);
                texturesStart = PerformanceDiagnostics.BeginTimedOperation();
                if (!specializedTerrain && !specializedWorld)
                {
                    int fallbackMaskTexture = item.TerrainMode is 1 or 57 ? whiteTexture : blackTexture;
                    BindMeshTexture(1, item.MacroTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(2, item.SecondaryTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(3, item.MaskTexId, fallbackMaskTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(4, item.CloudTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(5, item.NoiseTexId, neutralTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(6, item.SunsetTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(7, item.AlphaAddTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(8, item.DetailTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(9, item.WaterOutputTexId, neutralTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(10, item.WaterReflectionTexId, neutralTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(11, item.PollutedTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(12, item.BurnTexId, neutralTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(13, item.FallColorDestinationTexId, whiteTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(14, item.WaterRippleTexId, neutralTexture, ref textureBindCalls, ref textureBindSkips);
                    BindMeshTexture(15, item.WaterOffsetTexId, blackTexture, ref textureBindCalls, ref textureBindSkips);
                }
                SetMeshActiveTextureUnit(0);
                PerformanceDiagnostics.RecordMeshFlushSubphase(MeshFlushSubphase.Textures, texturesStart);
                uniformsStart = PerformanceDiagnostics.BeginTimedOperation();
                if (specializedWorld)
                {
                    ApplyWorldSpecializedUniforms(meshUniformCache, activeProgramState, worldProgram, item);
                }
                else if (specializedProgram?.TerrainMode == 35)
                {
                    var plantProgram = specializedProgram;
                    meshUniformCache.Set4(MeshUniformSlot.MainTexSt, plantProgram.MainTexStLocation, item.UvOffsetX, item.UvOffsetY, item.UvScaleX, item.UvScaleY);
                    meshUniformCache.Set1(MeshUniformSlot.AlphaCutoff, plantProgram.AlphaCutoffLocation, item.AlphaCutoff);
                    if (!plantProgram.CutoutPlantNoFall)
                    {
                        meshUniformCache.Set3(MeshUniformSlot.FallColorSource, plantProgram.FallColorSourceLocation, item.FallColorSourceR, item.FallColorSourceG, item.FallColorSourceB);
                        meshUniformCache.Set2(MeshUniformSlot.FallTransitionRange, plantProgram.FallTransitionRangeLocation, item.FallTransitionRangeX, item.FallTransitionRangeY);
                        meshUniformCache.Set3(MeshUniformSlot.FallParams, plantProgram.FallParamsLocation, item.FallBehaviorEnabled, item.FallIntensity, item.FallGlobalControls);
                        meshUniformCache.Set3(MeshUniformSlot.FallSource, plantProgram.FallSourceLocation, item.FallSourceR, item.FallSourceG, item.FallSourceB);
                        meshUniformCache.Set3(MeshUniformSlot.FallDestination, plantProgram.FallDestinationLocation, item.FallDestinationR, item.FallDestinationG, item.FallDestinationB);
                        meshUniformCache.Set2(MeshUniformSlot.FallRange, plantProgram.FallRangeLocation, item.FallRangeX, item.FallRangeY);
                    }
                }
                else if (specializedProgram?.TerrainMode == 26)
                {
                    meshUniformCache.Set4(MeshUniformSlot.MeshColor, specializedProgram.ColorLocation, item.R, item.G, item.B, item.A);
                }
                else if (specializedProgram?.TerrainMode == 21)
                {
                    meshUniformCache.Set4(MeshUniformSlot.MainTexSt, specializedProgram.MainTexStLocation, item.UvOffsetX, item.UvOffsetY, item.UvScaleX, item.UvScaleY);
                    meshUniformCache.Set1(MeshUniformSlot.AlphaCutoff, specializedProgram.AlphaCutoffLocation, item.AlphaCutoff);
                    meshUniformCache.Set4(MeshUniformSlot.MeshColor, specializedProgram.ColorLocation, item.R, item.G, item.B, item.A);
                }
                else if (specializedProgram?.TerrainMode == 25)
                {
                    meshUniformCache.Set4(MeshUniformSlot.MainTexSt, specializedProgram.MainTexStLocation, item.UvOffsetX, item.UvOffsetY, item.UvScaleX, item.UvScaleY);
                    meshUniformCache.Set4(MeshUniformSlot.MeshColor, specializedProgram.ColorLocation, item.R, item.G, item.B, item.A);
                }
                else if (specializedProgram?.TerrainMode == 29)
                {
                    meshUniformCache.Set4(MeshUniformSlot.MeshColor, specializedProgram.ColorLocation, item.R, item.G, item.B, item.A);
                    meshUniformCache.Set3(MeshUniformSlot.CastVect, specializedProgram.CastVectorLocation, item.CastX, item.CastY, item.CastZ);
                }
                else if (specializedProgram?.TerrainMode != 32)
                {
                    meshUniformCache.Set4(MeshUniformSlot.WaterDepthParams, meshWaterDepthParamsLocation, item.WaterMapSizeX, item.WaterMapSizeY,
                        item.WaterDepthIntensity, item.WaterRippleDensity);
                    meshUniformCache.Set1(MeshUniformSlot.WaterUseOffset, meshWaterUseOffsetLocation, item.WaterUseOffset);
                    meshUniformCache.Set2(MeshUniformSlot.Seed, meshSeedLocation, item.SeedX, item.SeedY);
                    meshUniformCache.Set1(MeshUniformSlot.FinalOpacity, meshFinalOpacityLocation, item.FinalOpacity);
                    meshUniformCache.Set1(MeshUniformSlot.PlanetGameTime, meshGameTimeLocation, item.PlanetGameTime);
                    meshUniformCache.Set1(MeshUniformSlot.SunEnabled, meshSunEnabledLocation, item.SunEnabled);
                    meshUniformCache.Set1(MeshUniformSlot.BackgroundEnabled, meshBackgroundEnabledLocation, item.BackgroundEnabled);
                    meshUniformCache.Set4(MeshUniformSlot.MainTexSt, meshMainTexStLocation, item.UvOffsetX, item.UvOffsetY, item.UvScaleX, item.UvScaleY);
                    meshUniformCache.Set1(MeshUniformSlot.AlphaCutoff, meshAlphaCutoffLocation, item.AlphaCutoff);
                    meshUniformCache.Set4(MeshUniformSlot.ColorTwo, meshColorTwoLocation, item.ColorTwoR, item.ColorTwoG, item.ColorTwoB, item.ColorTwoA);
                    meshUniformCache.Set4(MeshUniformSlot.EffectParams, meshEffectParamsLocation, item.EffectAgeSecs, item.EffectInterval, item.PulseMin, item.PulseMax);
                    meshUniformCache.Set4(MeshUniformSlot.EffectParams2, meshEffectParams2Location, item.MinOpacity, item.MaxOpacity, item.FlickerSpeed, item.UnmaskedContribution);
                    meshUniformCache.Set1(MeshUniformSlot.EffectGameSeconds, meshEffectGameSecondsLocation, item.GameSeconds);
                    meshUniformCache.Set4(MeshUniformSlot.WaterSun, meshWaterCastVectSunLocation, item.WaterSunX, item.WaterSunY, item.WaterSunZ, item.WaterSunW);
                    meshUniformCache.Set4(MeshUniformSlot.WaterMoon, meshWaterCastVectMoonLocation, item.WaterMoonX, item.WaterMoonY, item.WaterMoonZ, item.WaterMoonW);
                    meshUniformCache.Set2(MeshUniformSlot.MainCameraScreen, meshMainCameraScreenParamsLocation, item.CameraScreenWidth, item.CameraScreenHeight);
                    meshUniformCache.Set1(MeshUniformSlot.DayPercent, meshDayPercentLocation, item.DayPercent);
                    meshUniformCache.Set1(MeshUniformSlot.LightSourceShineSizeReduction, meshLightsourceShineSizeReductionLocation, item.LightSourceShineSizeReduction);
                    meshUniformCache.Set1(MeshUniformSlot.LightSourceShineIntensity, meshLightsourceShineIntensityLocation, item.LightSourceShineIntensity);
                    meshUniformCache.Set4(MeshUniformSlot.BurnColor, meshBurnColorLocation, item.BurnColorR, item.BurnColorG, item.BurnColorB, item.BurnColorA);
                    meshUniformCache.Set4(MeshUniformSlot.BurnScale, meshBurnScaleLocation, item.BurnScaleX, item.BurnScaleY, 1f, 1f);
                    meshUniformCache.Set2(MeshUniformSlot.ScrollSpeed, meshScrollSpeedLocation, item.ScrollSpeedX, item.ScrollSpeedY);
                    meshUniformCache.Set1(MeshUniformSlot.SwayHead, meshSwayHeadLocation, item.SwayHead);
                    meshUniformCache.Set1(MeshUniformSlot.PlantWindSwayEnabled, meshPlantWindSwayEnabledLocation,
                        PlantWindSwayDisabled && item.TerrainMode == 35 ? 0f : item.PlantWindSwayEnabled);
                    meshUniformCache.Set3(MeshUniformSlot.FallColorSource, meshFallColorSourceLocation, item.FallColorSourceR, item.FallColorSourceG, item.FallColorSourceB);
                    meshUniformCache.Set2(MeshUniformSlot.FallTransitionRange, meshFallTransitionRangeLocation, item.FallTransitionRangeX, item.FallTransitionRangeY);
                    meshUniformCache.Set3(MeshUniformSlot.FallParams, meshFallParamsLocation, item.FallBehaviorEnabled, item.FallIntensity, item.FallGlobalControls);
                    meshUniformCache.Set3(MeshUniformSlot.FallSource, meshFallSourceLocation, item.FallSourceR, item.FallSourceG, item.FallSourceB);
                    meshUniformCache.Set3(MeshUniformSlot.FallDestination, meshFallDestinationLocation, item.FallDestinationR, item.FallDestinationG, item.FallDestinationB);
                    meshUniformCache.Set2(MeshUniformSlot.FallRange, meshFallRangeLocation, item.FallRangeX, item.FallRangeY);
                    meshUniformCache.SetInt(MeshIntegerUniformSlot.TerrainMode, meshTerrainModeLocation, item.TerrainMode);
                    if (!activeProgramState.HasSunDirection
                        || item.SunDirectionX != activeProgramState.LastSunX
                        || item.SunDirectionY != activeProgramState.LastSunY
                        || item.SunDirectionZ != activeProgramState.LastSunZ)
                    {
                        GL.Uniform3(meshSunDirLocation, item.SunDirectionX, item.SunDirectionY, item.SunDirectionZ);
                        activeProgramState.LastSunX = item.SunDirectionX;
                        activeProgramState.LastSunY = item.SunDirectionY;
                        activeProgramState.LastSunZ = item.SunDirectionZ;
                        activeProgramState.HasSunDirection = true;
                    }
                    meshUniformCache.Set4(MeshUniformSlot.MeshColor, meshColorLocation, item.R, item.G, item.B, item.A);
                    UpdateWorldPassUniforms(meshUniformCache, item);
                }
                PerformanceDiagnostics.RecordMeshFlushSubphase(MeshFlushSubphase.Uniforms, uniformsStart);
                long drawSubmitStart = PerformanceDiagnostics.BeginTimedOperation();
                ApplyBlendMode(item, ref lastBlendMode);
                bool instanced = item.InstanceCount > 0
                    && item.InstanceModels is not null
                    && item.InstanceModels.Length >= item.InstanceCount * 16;
                PerformanceDiagnostics.RecordMeshMode(item.TerrainMode, buffers.Count, instanced ? item.InstanceCount : 1);
                meshUniformCache.SetInt(MeshIntegerUniformSlot.Instanced,
                    specializedTerrain ? specializedProgram.InstancedLocation : specializedWorld ? worldProgram.InstancedLocation : meshInstancedLocation,
                    instanced ? 1 : 0);
                if (instanced)
                {
                    GL.BindBuffer(BufferTarget.ArrayBuffer, instanceMatrixBuffer);
                    long instanceUploadStart = PerformanceDiagnostics.BeginTimedOperation();
                    GL.BufferData(BufferTarget.ArrayBuffer, item.InstanceModels.Length * sizeof(float), item.InstanceModels, BufferUsageHint.DynamicDraw);
                    PerformanceDiagnostics.RecordMeshBufferUpload(1, (long)item.InstanceModels.Length * sizeof(float), instanceUploadStart);
                    if (!buffers.InstanceAttributesConfigured)
                    {
                        for (int column = 0; column < 4; column++)
                        {
                            int attribute = 5 + column;
                            GL.EnableVertexAttribArray(attribute);
                            GL.VertexAttribPointer(attribute, 4, VertexAttribPointerType.Float, false, 16 * sizeof(float), column * 4 * sizeof(float));
                            GL.VertexAttribDivisor(attribute, 1);
                        }

                        buffers.InstanceAttributesConfigured = true;
                        buffers.InstanceAttributesEnabled = true;
                    }
                    else if (!buffers.InstanceAttributesEnabled)
                    {
                        for (int column = 0; column < 4; column++)
                        {
                            GL.EnableVertexAttribArray(5 + column);
                        }

                        buffers.InstanceAttributesEnabled = true;
                    }

                    GL.DrawElementsInstanced(PrimitiveType.Triangles, buffers.Count, DrawElementsType.UnsignedInt, IntPtr.Zero, item.InstanceCount);
                    drawCalls++;
                    instancedCalls++;
                    instances += item.InstanceCount;
                }
                else if (buffers.InstanceAttributesEnabled)
                {
                    for (int column = 0; column < 4; column++)
                    {
                        GL.DisableVertexAttribArray(5 + column);
                    }

                    buffers.InstanceAttributesEnabled = false;
                    GL.DrawElements(PrimitiveType.Triangles, buffers.Count, DrawElementsType.UnsignedInt, IntPtr.Zero);
                    drawCalls++;
                }
                else
                {
                    GL.DrawElements(PrimitiveType.Triangles, buffers.Count, DrawElementsType.UnsignedInt, IntPtr.Zero);
                    drawCalls++;
                }
                terrainModeGpuTimer?.EndTargetDraw(itemIndex == terrainModeLastDrawIndex);
                PerformanceDiagnostics.RecordMeshFlushSubphase(MeshFlushSubphase.DrawSubmit, drawSubmitStart);
            }

            GL.ColorMask(true, true, true, true);
            GL.Disable(EnableCap.StencilTest);
            GL.Disable(EnableCap.CullFace);
            GL.StencilMask(0xFF);
            GL.Disable(EnableCap.PolygonOffsetFill);
            GL.Disable(EnableCap.DepthTest);
            GL.DepthMask(false);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            GL.Viewport(0, 0, Engine.ScreenWidth, Engine.ScreenHeight);
            GL.BindVertexArray(0);
            GL.UseProgram(0);
            uiProgramBound = false;
            uiVertexArrayBound = false;
            uiArrayBufferBound = false;
            uiStateCache.InvalidateBindings();
            FogBakeEndOfFlush();
            LightOverlayBakeEndOfFlush();
            BakeTileEndOfFlush();
            PerformanceDiagnostics.RecordMeshFlush(items.Count, drawCalls, instancedCalls, instances, textureBindCalls,
                textureBindSkips, consecutiveSameMeshPairs,
                flushStart == 0 ? 0 : Stopwatch.GetTimestamp() - flushStart, programSwitches, specializedDraws);
            PruneTextureGenerations();
        }
        finally
        {
            activeMeshItem = null;
            EngineMeshQueue.Return(items);
        }
    }

    private MeshBuffers GetMeshBuffers(MeshDrawItem item, ref int lastBoundVao)
    {
        long cacheKey = GetMeshCacheKey(item);
        bool found = meshCache.TryGetValue(cacheKey, out var buffers);
        bool terrainCullCandidate = IsTerrainCullCandidate(item);
        bool plantQuadCandidate = !terrainCullCandidate && IsPlantQuadCandidate(item);
        if (found && buffers.Version == item.MeshVersion && buffers.VertexLength == item.Vertices.Length)
        {
            bool indicesValid;
            if (terrainCullCandidate)
            {
                indicesValid = buffers.UnfilteredCount == item.Indices.Length && buffers.OccupancyVersion == TerrainOccupancy.Version;
            }
            else if (plantQuadCandidate)
            {
                indicesValid = buffers.UnfilteredCount == item.Indices.Length;
            }
            else
            {
                indicesValid = buffers.Count == item.Indices.Length;
            }
            if (indicesValid)
            {
                PerformanceDiagnostics.RecordMeshCache(true, false);
                if (lastBoundVao != buffers.Vao)
                {
                    GL.BindVertexArray(buffers.Vao);
                    lastBoundVao = buffers.Vao;
                }

                return buffers;
            }
        }

        bool created = buffers is null;
        if (buffers is null)
        {
            buffers = new MeshBuffers
            {
                Vao = GL.GenVertexArray(),
                Vbo = GL.GenBuffer(),
                Uvbo = GL.GenBuffer(),
                Uv2bo = GL.GenBuffer(),
                Colbo = GL.GenBuffer(),
                Nbo = GL.GenBuffer(),
                Ibo = GL.GenBuffer()
            };
            meshCache[cacheKey] = buffers;
        }

        PerformanceDiagnostics.RecordMeshCache(false, created);

        GL.BindVertexArray(buffers.Vao);
        lastBoundVao = buffers.Vao;
        long uploadStart = PerformanceDiagnostics.BeginTimedOperation();
        int[] uploadIndices = terrainCullCandidate
            ? FilterCoveredTerrainIndices(item) ?? item.Indices
            : plantQuadCandidate ? TryBuildPlantQuadIndicesLogged(item) : item.Indices;
        if (item.PlantBatchSlot < 0)
        {
            PlantQuadProfiler.RecordMeshUpload(item);
        }
        int vertexCount = item.Vertices.Length / 3;
        UploadIndexBuffer(buffers.Ibo, uploadIndices, uploadIndices.Length, ref buffers.IboBytes);

        UploadFloatBuffer(buffers.Vbo, item.Vertices, item.Vertices.Length, ref buffers.VboBytes);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 0, 0);
        GL.EnableVertexAttribArray(0);

        bool hasUvs = item.Uvs is not null && item.Uvs.Length > 0;
        int uvCount = hasUvs ? item.Uvs.Length : vertexCount * 3;
        float[] uvs = hasUvs ? item.Uvs : EnsureScratch(ref meshScratchUvs, uvCount, 0f);
        UploadFloatBuffer(buffers.Uvbo, uvs, uvCount, ref buffers.UvboBytes);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 0, 0);
        GL.EnableVertexAttribArray(1);

        bool hasUvs2 = item.Uvs2 is not null && item.Uvs2.Length > 0;
        int uv2Count = hasUvs2 ? item.Uvs2.Length : vertexCount * 2;
        float[] uvs2 = hasUvs2 ? item.Uvs2 : EnsureScratch(ref meshScratchUvs2, uv2Count, 0f);
        UploadFloatBuffer(buffers.Uv2bo, uvs2, uv2Count, ref buffers.Uv2boBytes);
        GL.VertexAttribPointer(4, 2, VertexAttribPointerType.Float, false, 0, 0);
        GL.EnableVertexAttribArray(4);

        bool hasColors = item.Colors is not null && item.Colors.Length > 0;
        int colorCount = hasColors ? item.Colors.Length : vertexCount * 4;
        float[] colors = hasColors ? item.Colors : EnsureScratch(ref meshScratchColors, colorCount, 1f);
        UploadFloatBuffer(buffers.Colbo, colors, colorCount, ref buffers.ColboBytes);
        GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, 0, 0);
        GL.EnableVertexAttribArray(2);

        bool hasNormals = item.Normals is not null && item.Normals.Length > 0;
        int normalCount = hasNormals ? item.Normals.Length : vertexCount * 3;
        float[] normals = hasNormals ? item.Normals : EnsureScratch(ref meshScratchNormals, normalCount, 0f);
        UploadFloatBuffer(buffers.Nbo, normals, normalCount, ref buffers.NboBytes);
        GL.VertexAttribPointer(3, 3, VertexAttribPointerType.Float, false, 0, 0);
        GL.EnableVertexAttribArray(3);
        long uploadBytes = (long)uploadIndices.Length * sizeof(int)
            + (long)item.Vertices.Length * sizeof(float)
            + (long)uvCount * sizeof(float)
            + (long)uv2Count * sizeof(float)
            + (long)colorCount * sizeof(float)
            + (long)normalCount * sizeof(float);
        PerformanceDiagnostics.RecordMeshBufferUpload(6, uploadBytes, uploadStart);

        buffers.Count = uploadIndices.Length;
        buffers.UnfilteredCount = item.Indices.Length;
        buffers.OccupancyVersion = TerrainOccupancy.Version;
        buffers.VertexLength = item.Vertices.Length;
        buffers.Version = item.MeshVersion;
        return buffers;
    }

    private static int BuildMeshProgram()
    {
        return BuildMeshProgram(MeshShaderSources.Vertex, MeshShaderSources.Fragment);
    }

    internal static int BuildMeshProgram(string vertexSource, string fragmentSource)
    {
        return GlShaderCache.Build(vertexSource, fragmentSource);
    }

    private static int BuildProgram()
    {
        return GlShaderCache.Build(VertexSource, FragmentSource);
    }

    private static void Decode(uint rgba, out float r, out float g, out float b, out float a)
    {
        r = (rgba & 0xFF) / 255f;
        g = ((rgba >> 8) & 0xFF) / 255f;
        b = ((rgba >> 16) & 0xFF) / 255f;
        a = ((rgba >> 24) & 0xFF) / 255f;
    }

    private void OnResize(ResizeEventArgs args)
    {
        if (!RenderThreadMode)
        {
            GL.Viewport(0, 0, args.Width, args.Height);
        }

        Engine.ScreenWidth = args.Width;
        Engine.ScreenHeight = args.Height;
    }

    private void OnClosing(CancelEventArgs args)
    {
        Engine.Running = false;
    }
}
