using System.Collections;
using System.Reflection;
using RimWorld.Engine;
using UnityEngine;
using Unity.Jobs;
using Engine = RimWorld.Engine.Engine;

public sealed class Phase6Behaviour : MonoBehaviour
{
    public static int AwakeCount;
    public void Awake() => AwakeCount++;
}

public struct Phase6Job : IJob
{
    public static int Count;
    public void Execute() => Interlocked.Increment(ref Count);
}

public struct Phase6ParallelJob : IJobParallelFor
{
    public static int Count;
    public void Execute(int index) => Interlocked.Increment(ref Count);
}

public sealed class Phase6GraphicsStub : IGraphics
{
    public bool BlitResult { get; set; }
    public int WaitCalls { get; private set; }
    public int Width => 1;
    public int Height => 1;
    public bool IsFullscreen => false;
    public IReadOnlyList<DisplayResolution> AvailableResolutions => Array.Empty<DisplayResolution>();
    public void SetResolution(int width, int height, DisplayWindowMode mode, int refreshRate = 0) { }
    public void Clear(uint rgba) { }
    public void DrawTexture(int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba) { }
    public void DrawText(string text, float x, float y, float width, float height, string fontName, int fontSize, uint rgba, int alignment, bool wordWrap, bool richText = false, int fontStyle = 0, uint baseStyleRgba = 0xFFFFFFFF, float textScale = 1f) { }
    public void SetClip(float x, float y, float width, float height) { }
    public void ResetClip() { }
    public void Present() { }
    public void FlushMeshes() { }
    public bool BlitToRenderTargetAndWait(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        WaitCalls++;
        return BlitResult;
    }
}

public static class Program
{
    private static void Check(bool condition, string name)
    {
        if (!condition)
        {
            throw new InvalidOperationException("FAILED: " + name);
        }
        Console.WriteLine("OK " + name);
    }

    public static int Main(string[] args)
    {
        try
        {
            Engine.Headless = true;
            Engine.LogPath = null;
            Engine.Graphics = new HeadlessGraphics();
            Engine.Audio = new HeadlessAudio();
            Engine.Running = true;

            TestObjectsAndGui();
            TestJobs(args.Contains("--async"));
            TestShaders();
            TestTextures();
            TestTexturePixelReadback();
            TestGpuBakeConfirmation();
            TestDdsOverlays();

            Console.WriteLine("ALL PHASE6 CHECKS PASSED");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            try { JobScheduler.Shutdown(); } catch (Exception exception) { Console.Error.WriteLine("shutdown: " + exception.Message); }
        }
    }

    private static void TestObjectsAndGui()
    {
        var root = new GameObject("phase6-root");
        var child = new GameObject("phase6-child");
        child.transform.SetParent(root.transform);
        Check(root.transform.childCount == 1, "hierarchy childCount");
        Check(ReferenceEquals(root.transform.GetChild(0), child.transform), "hierarchy GetChild");
        Check(ReferenceEquals(root.transform.Find("phase6-child"), child.transform), "hierarchy Find");

        root.transform.localPosition = new Vector3(10f, 0f, 0f);
        child.transform.localPosition = new Vector3(1f, 2f, 3f);
        Vector3 world = child.transform.position;
        Check(MathF.Abs(world.x - 11f) < 0.001f && MathF.Abs(world.y - 2f) < 0.001f && MathF.Abs(world.z - 3f) < 0.001f,
            "transform compound");

        bool cycleRejected = false;
        try { root.transform.SetParent(child.transform); }
        catch (ArgumentException) { cycleRejected = true; }
        Check(cycleRejected && root.transform.parent is null, "transform cycle rejection");

        var behaviourObject = new GameObject("phase6-awake");
        behaviourObject.AddComponent<Phase6Behaviour>();
        Check(Phase6Behaviour.AwakeCount == 1, "Awake once on add");
        GameObject.TickLifecycle(null);
        Check(Phase6Behaviour.AwakeCount == 1, "Awake not repeated by lifecycle");
        Check(Resources.FindObjectsOfTypeAll<GameObject>().Any(value => ReferenceEquals(value, root)), "Resources FindObjectsOfTypeAll");

        var offset = new RectOffset(1, 2, 3, 4);
        Check(offset.horizontal == 3 && offset.vertical == 7, "RectOffset dimensions");
        var rect = new Rect(10f, 20f, 100f, 200f);
        Rect added = offset.Add(rect);
        Rect removed = offset.Remove(rect);
        Check(added.xMin == 9f && added.yMin == 17f && added.xMax == 112f && added.yMax == 224f, "RectOffset Add");
        Check(removed.xMin == 11f && removed.yMin == 23f && removed.xMax == 108f && removed.yMax == 216f, "RectOffset Remove");

        const int controlId = 987654;
        object state = GUIUtility.GetStateObject(typeof(TextEditor), controlId);
        Check(ReferenceEquals(state, GUIUtility.GetStateObject(typeof(TextEditor), controlId)), "GUI state reuse");
        Check(GUIUtility.QueryStateObject(typeof(TextEditor), controlId + 1) is null, "GUI QueryStateObject missing");
        Check(ReferenceEquals(state, GUIUtility.QueryStateObject(typeof(TextEditor), controlId)), "GUI QueryStateObject existing");

        var editor = new TextEditor { devicePosition = new Rect(1f, 2f, 3f, 4f), readOnly = true };
        Check(UnityStubs.Internal.TextFocus.IsReadOnly(editor), "TextFocus readOnly");
        Check(UnityStubs.Internal.TextFocus.GetDeviceRect(editor).x == 1f, "TextFocus deviceRect");
        Check(!UnityStubs.Internal.TextFocus.IsReadOnly(null) && UnityStubs.Internal.TextFocus.GetDeviceRect(null) == Rect.zero,
            "TextFocus null fallback");
    }

    private static void TestJobs(bool async)
    {
        Phase6Job.Count = 0;
        JobHandle job = IJobExtensions.Schedule(new Phase6Job(), default);
        job.Complete();
        Check(Phase6Job.Count == 1 && job.IsCompleted, async ? "async IJob completion" : "inline IJob completion");

        Phase6ParallelJob.Count = 0;
        JobHandle parallel = IJobParallelForExtensions.Schedule(new Phase6ParallelJob(), 16, 1, default);
        parallel.Complete();
        Check(Phase6ParallelJob.Count == 16 && parallel.IsCompleted, async ? "async IJobParallelFor completion" : "inline IJobParallelFor completion");
    }

    private static void TestShaders()
    {
        Assembly assembly = typeof(Shader).Assembly;
        Type registry = assembly.GetType("UnityEngine.ShaderDefRegistry", throwOnError: true);
        var defs = (IDictionary)registry.GetField("Defs", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        Check(defs.Count == 194, "shader registry count");

        int flipFalse = 0;
        int wrapOverrides = 0;
        int cullNone = 0;
        foreach (DictionaryEntry entry in defs)
        {
            object info = entry.Value;
            Type type = info.GetType();
            bool flip = (bool)type.GetField("FlipTextureST").GetValue(info);
            if (!flip) flipFalse++;
            if (type.GetField("TextureWrapOverrides").GetValue(info) is IDictionary wraps && wraps.Count > 0) wrapOverrides++;
            if (string.Equals((string)type.GetField("CullMode").GetValue(info), "None", StringComparison.Ordinal)) cullNone++;
        }
        Check(flipFalse == 108, "shader flipTextureST count");
        Check(wrapOverrides == 90, "shader textureWrapOverrides count");
        Check(cullNone == 13, "shader cullMode None count");

        object terrain = defs["TerrainHard"];
        object cutout = defs["Cutout"];
        Check(!(bool)terrain.GetType().GetField("FlipTextureST").GetValue(terrain), "TerrainHard flipTextureST false");
        Check((bool)cutout.GetType().GetField("FlipTextureST").GetValue(cutout), "Cutout flipTextureST default true");

        Shader.EnableKeyword("Z_TEST");
        Shader.EnableKeyword("A_TEST");
        Check(Shader.GlobalKeywordKey == "A_TEST;Z_TEST", "global keyword sorted key");
        Shader.DisableKeyword("A_TEST");
        Check(Shader.GlobalKeywordKey == "Z_TEST", "global keyword invalidation");
        Shader.DisableKeyword("Z_TEST");
        Check(Shader.GlobalKeywordKey == string.Empty, "global keyword empty");

        Matrix4x4 matrix = Matrix4x4.identity;
        matrix.m00 = 2f;
        Shader.SetGlobalMatrix("_Phase6Matrix", matrix);
        MethodInfo getMatrix = typeof(Shader).GetMethod("GetGlobalMatrix", BindingFlags.Static | BindingFlags.NonPublic);
        var stored = (Matrix4x4)getMatrix.Invoke(null, new object[] { Shader.PropertyToID("_Phase6Matrix") });
        Check(stored.m00 == 2f, "global matrix storage");
    }

    private static void TestTextures()
    {
        const int sourceId = 9101;
        const int aliasId = 9102;
        Engine.RegisterTexture(sourceId, 2, 2, new byte[16], false, true, false, 1, EngineTextureFormat.RFloat, 24);
        var info = Engine.GetTexture(sourceId);
        Check(info is not null && info.Format == EngineTextureFormat.RFloat && info.DepthBits == 24 && info.MipCount == 1,
            "texture format depth mip metadata");
        Engine.RegisterTextureAlias(aliasId, 2, 2, sourceId, false, true, false, 1);
        var alias = Engine.GetTexture(aliasId);
        Check(alias is not null && alias.AliasId == sourceId && alias.Format == EngineTextureFormat.RFloat && alias.DepthBits == 24,
            "texture alias metadata");

        byte[] rgba = new byte[4 * 4 * 4];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = (byte)(i * 7);
            rgba[i + 1] = (byte)(255 - i);
            rgba[i + 2] = (byte)(i * 3);
            rgba[i + 3] = 255;
        }
        Check(TextureCompression.TryEncodeBc7(rgba, 4, 4, 1, 1f, out byte[] compressed, out int levels)
            && compressed.Length > 0 && levels == 1, "BC7 CPU encode");
        Check(TextureCompression.TryDecodeBc7(compressed, 4, 4, levels, out byte[] decoded) && decoded.Length == rgba.Length,
            "BC7 CPU decode");
        Check(!TextureCompression.TryEncodeBc7(new byte[3], 4, 4, 1, 1f, out _, out _), "BC7 invalid input rejected");
    }

    private static void TestTexturePixelReadback()
    {
        var texture = new Texture2D(2, 2);
        texture.SetPixels(new[] { Color.red, Color.green, Color.blue, Color.white });
        Color[] all = texture.GetPixels();
        Check(all.Length == 4 && all[0] == Color.red && all[1] == Color.green && all[2] == Color.blue && all[3] == Color.white,
            "Unity pixels bottom-up roundtrip");
        Check(texture.GetPixel(0, 0) == Color.red && texture.GetPixel(0, 1) == Color.blue,
            "Unity pixel coordinates flip rows");

        Color[] bottom = texture.GetPixels(0, 0, 2, 1);
        Color[] top = texture.GetPixels(0, 1, 2, 1);
        Check(bottom.Length == 2 && bottom[0] == Color.red && bottom[1] == Color.green,
            "GetPixels region bottom row");
        Check(top.Length == 2 && top[0] == Color.blue && top[1] == Color.white,
            "GetPixels region top row");
        Color[] clipped = texture.GetPixels(-1, 0, 2, 1);
        Check(clipped.Length == 2 && clipped[0] == Color.clear && clipped[1] == Color.red,
            "GetPixels region clips outside coordinates");
        Check(texture.GetPixels32(1).Length == 1, "GetPixels32 CPU mipmap");

        var raw = new Texture2D(2, 2);
        raw.SetRgbaData(new byte[]
        {
            0, 0, 255, 255, 255, 255, 255, 255,
            255, 0, 0, 255, 0, 255, 0, 255
        }, 2, 2, TextureFormat.RGBA32);
        Check(raw.GetPixel(0, 0) == Color.red && raw.GetPixel(0, 1) == Color.blue,
            "top-down raw data exposed as Unity bottom-up");
    }

    private static bool GpuBaked(RenderTexture texture)
    {
        return (bool)typeof(RenderTexture).GetField("GpuBaked", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(texture);
    }

    private static void TestGpuBakeConfirmation()
    {
        var backend = new Phase6GraphicsStub();
        Engine.Graphics = backend;
        Engine.Headless = false;
        Environment.SetEnvironmentVariable("RIMWORLD_OPENGL_GPU_ATLAS", "on");

        var source = new Texture2D(1, 1);
        Check(source.LoadImage(File.ReadAllBytes(Fixture("red.png"))), "GPU bake test source");
        var target = new RenderTexture(1, 1, 0);
        RenderTexture.active = target;
        var screen = new Rect(0f, 0f, 1f, 1f);
        var sourceRect = new Rect(0f, 0f, 1f, 1f);

        backend.BlitResult = false;
        Graphics.DrawTexture(screen, source, sourceRect, 0, 0, 0, 0, Color.white, null);
        Check(backend.WaitCalls == 1 && !GpuBaked(target), "GPU blit false uses CPU fallback");

        backend.BlitResult = true;
        Graphics.DrawTexture(screen, source, sourceRect, 0, 0, 0, 0, Color.white, null);
        Check(backend.WaitCalls == 2 && GpuBaked(target), "GPU blit true confirms bake");

        backend.BlitResult = false;
        Graphics.DrawTexture(screen, source, sourceRect, 0, 0, 0, 0, Color.white, null);
        Check(backend.WaitCalls == 3 && !GpuBaked(target), "GPU blit failure clears previous bake");

        RenderTexture.active = null;
        Engine.Headless = true;
        Engine.Graphics = new HeadlessGraphics();
        Environment.SetEnvironmentVariable("RIMWORLD_OPENGL_GPU_ATLAS", null);
    }

    private static string Fixture(string name)
    {
        return Path.Combine(AppContext.BaseDirectory, "fixtures", name);
    }

    private static void TestDdsOverlays()
    {
        string root = Path.Combine(Path.GetTempPath(), "phase6-dds-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "Textures"));
        TextureLibrary.Root = root;
        byte[] red = { 255, 0, 0, 255 };

        bool same = TextureLibrary.TryPrepareLooseOverlay(
            "Textures/Same", Fixture("red.png"), red, TextureLibrary.CompressedFormatRgba8Unorm,
            1, 1, 1, out int sameWidth, out int sameHeight, out byte[] sameRgba, out bool useSame);
        Check(same && !useSame && sameWidth == 1 && sameHeight == 1 && sameRgba.Length == 4,
            "DDS overlay same pixels uses compressed");

        bool different = TextureLibrary.TryPrepareLooseOverlay(
            "Textures/Different", Fixture("blue.png"), red, TextureLibrary.CompressedFormatRgba8Unorm,
            1, 1, 1, out _, out _, out byte[] differentRgba, out bool useDifferent);
        Check(different && useDifferent && differentRgba.Length == 4,
            "DDS overlay different pixels uses loose raster");

        bool noCompressed = TextureLibrary.TryPrepareLooseOverlay(
            "Textures/NoCompressed", Fixture("red.png"), null, 0,
            0, 0, 0, out _, out _, out _, out bool useNoCompressed);
        Check(noCompressed && useNoCompressed, "DDS overlay without compressed data uses loose raster");
    }
}
