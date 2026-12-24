using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;

namespace RimWorld.Engine;

public enum FramePhase
{
    HostSetup,
    Clear,
    GameUpdate,
    SceneSwitch,
    Lifecycle,
    AudioSync,
    GuiLayout,
    InputDispatch,
    LateUpdate,
    MeshFlush,
    GuiRepaint,
    SwapBuffers,
    PresentEvents,
    Sleep,
    Unattributed,
    PresentWait,
    Count
}

public enum MeshFlushSubphase
{
    State,
    Buffers,
    Textures,
    Uniforms,
    DrawSubmit,
    Count
}

public static class PerformanceDiagnostics
{
    private const int FrameHistoryCapacity = 2048;
    private const int TerrainModeCapacity = 128;
    private const long SampleIntervalSeconds = 5;
    private static readonly long[] FrameDurations = new long[FrameHistoryCapacity];
    private static readonly long[] SortedFrameDurations = new long[FrameHistoryCapacity];
    private static readonly long[] CurrentPhaseDurations = new long[(int)FramePhase.Count];
    private static readonly long[] PhaseDurations = new long[(int)FramePhase.Count * FrameHistoryCapacity];
    private static readonly long[] SortedPhaseDurations = new long[(int)FramePhase.Count * FrameHistoryCapacity];
    private static readonly long[] PhaseDurationTotals = new long[(int)FramePhase.Count];
    private static readonly long[] FlushSubphaseTotals = new long[(int)MeshFlushSubphase.Count];
    private static readonly long[] CurrentFlushSubphaseDurations = new long[(int)MeshFlushSubphase.Count];
    private static readonly long[] FlushSubphaseDurations = new long[(int)MeshFlushSubphase.Count * FrameHistoryCapacity];
    private static readonly long[] SortedFlushSubphaseDurations = new long[(int)MeshFlushSubphase.Count * FrameHistoryCapacity];
    private static readonly long[] TerrainModeDraws = new long[TerrainModeCapacity];
    private static readonly long[] TerrainModeTriangles = new long[TerrainModeCapacity];
    private static readonly long[] TerrainModeInstances = new long[TerrainModeCapacity];
    private static StreamWriter writer;
    private static Process process;
    private static volatile bool enabled;
    private static int frameHistoryNext;
    private static int frameHistoryCount;
    private static long frameCount;
    private static long frameDurationTotal;
    private static long frameDurationMax;
    private static long intervalStart;
    private static long nextSample;
    private static long previousProcessorTicks;
    private static long previousCpuTimestamp;
    private static long previousAllocatedBytes;
    private static int previousGc0;
    private static int previousGc1;
    private static int previousGc2;
    private static int? previousGameTicks;
    private static string vsyncMode;
    private static string glVersion;
    private static string glVendor;
    private static string glRenderer;
    private static int windowWidth;
    private static int windowHeight;
    private static int glSamples;
    private static int glRequestedSamples;
    private static long meshQueueItems;
    private static long meshDrainTicks;
    private static long meshSortTicks;
    private static long meshTextureBindCalls;
    private static long meshTextureBindSkips;
    private static long meshActiveTextureSwitches;
    private static long textureGpuEvictions;
    private static long textureGpuEvictedBytes;
    private static long glDrawCalls;
    private static long meshTriangles;
    private static long instancedDrawCalls;
    private static long instances;
    private static long meshFlushTicks;
    private static long meshCacheHits;
    private static long meshCacheUploads;
    private static long meshCacheCreates;
    private static long meshBufferUploadCalls;
    private static long meshBufferUploadBytes;
    private static long meshBufferUploadTicks;
    private static long textureUploadCalls;
    private static long textureUploadBytes;
    private static long textureUploadTicks;
    private static long renderTargetCreates;
    private static long renderTargetBytes;
    private static long jobsCalls;
    private static long jobsItems;
    private static long jobsTicks;
    private static long cameraCaptureCalls;
    private static long cameraCaptureTicks;
    private static long gpuFrameNanoseconds;
    private static long gpuFrameSamples;
    private static long gpuQuerySkipped;
    private static int gpuTerrainModeTarget = -1;
    private static long gpuTerrainModeNanoseconds;
    private static long gpuTerrainModeSamples;
    private static long gpuTerrainModeQuerySkipped;
    private static long uiDrawCalls;
    private static long uiTextureBindCalls;
    private static long uiTextureBindSkips;
    private static long uiActiveTextureSwitches;
    private static long uiUniformCalls;
    private static long uiUniformSkips;
    private static long uiGlUniformApiTicks;
    private static long uiBufferUploadCalls;
    private static long uiBufferUploadBytes;
    private static long uiEngineTicks;
    private static long uiGlSubmitTicks;
    private static long uiGlStateTicks;
    private static long uiGlProgramTicks;
    private static long uiGlUniformTicks;
    private static long uiGlBindTicks;
    private static long uiGlUploadTicks;
    private static long uiGlDrawTicks;
    private static long enqueueTicks;
    private static long enqueueMaterialTicks;
    private static long uiUniformCacheTicks;
    private static long uiRecordTicks;
    private static long meshProgramSwitches;
    private static long meshSpecializedDraws;
    private static readonly long[] GpuModeNanoseconds = new long[TerrainModeCapacity];
    private static readonly long[] GpuModeSamples = new long[TerrainModeCapacity];
    private static int[] gpuModeTargets = Array.Empty<int>();
    private static bool uiDiagnosticsEnabled = true;
    private static string plantWindSwaySetting = "1";
    private static float mapCameraX;
    private static float mapCameraY;
    private static float mapCameraZ;
    private static float mapCameraOrthoSize;
    private static bool hasMapCamera;
    private static long terrainCulledTriangles;
    private static long bakeTileFullBakes;
    private static long bakeTileUpdates;
    private static long bakeTileRawDraws;
    private static long bakeTileDeferred;
    private static long bakeTileMipmaps;
    private static long meshConsecutiveSameMeshPairs;
    private static int gpuHistoryNext;
    private static int gpuHistoryCount;
    private static readonly long[] GpuFrameNanoseconds = new long[FrameHistoryCapacity];
    private static readonly long[] SortedGpuFrameNanoseconds = new long[FrameHistoryCapacity];

    private static readonly (FramePhase Phase, string Name)[] ReportedPhases =
    {
        (FramePhase.HostSetup, "host_setup"),
        (FramePhase.Clear, "clear"),
        (FramePhase.GameUpdate, "game_update"),
        (FramePhase.SceneSwitch, "scene_switch"),
        (FramePhase.Lifecycle, "lifecycle"),
        (FramePhase.AudioSync, "audio_sync"),
        (FramePhase.GuiLayout, "gui_layout"),
        (FramePhase.InputDispatch, "input_dispatch"),
        (FramePhase.LateUpdate, "late_update"),
        (FramePhase.GuiRepaint, "gui_repaint"),
        (FramePhase.SwapBuffers, "swap_buffers"),
        (FramePhase.PresentEvents, "present_events"),
        (FramePhase.Sleep, "sleep"),
        (FramePhase.Unattributed, "unattributed"),
        (FramePhase.PresentWait, "present_wait")
    };

    private static readonly (MeshFlushSubphase Phase, string Name)[] ReportedFlushSubphases =
    {
        (MeshFlushSubphase.State, "mesh_state_avg_ms"),
        (MeshFlushSubphase.Buffers, "mesh_buffers_avg_ms"),
        (MeshFlushSubphase.Textures, "mesh_textures_avg_ms"),
        (MeshFlushSubphase.Uniforms, "mesh_uniforms_avg_ms"),
        (MeshFlushSubphase.DrawSubmit, "mesh_draw_submit_avg_ms")
    };

    public static bool IsEnabled => enabled;
    public static bool UiDiagnosticsEnabled => uiDiagnosticsEnabled;
    public static bool SampleDue => enabled && Stopwatch.GetTimestamp() >= nextSample;

    public static void RecordMapCamera(float x, float y, float z, float orthoSize)
    {
        mapCameraX = x;
        mapCameraY = y;
        mapCameraZ = z;
        mapCameraOrthoSize = orthoSize;
        hasMapCamera = true;
    }

    public static void Start(string path, string selectedVsyncMode, string selectedGlVersion, string selectedGlVendor,
        string selectedGlRenderer, int selectedWidth, int selectedHeight, int selectedGlSamples, int selectedRequestedSamples)
    {
        if (enabled)
        {
            return;
        }

        uiDiagnosticsEnabled = !string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_UI_DIAGNOSTICS"), "1", StringComparison.Ordinal);
        plantWindSwaySetting = string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_PLANT_WIND_SWAY"), "1", StringComparison.Ordinal) ? "0" : "1";

        if (string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_PERFORMANCE_DIAGNOSTICS"), "1", StringComparison.Ordinal))
        {
            Console.WriteLine("[perf] disabled (env)");
            return;
        }

        try
        {
            string fullPath = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            process = Process.GetCurrentProcess();
            vsyncMode = SafeField(selectedVsyncMode);
            glVersion = SafeField(selectedGlVersion);
            glVendor = SafeField(selectedGlVendor);
            glRenderer = SafeField(selectedGlRenderer);
            windowWidth = selectedWidth;
            windowHeight = selectedHeight;
            glSamples = selectedGlSamples;
            glRequestedSamples = selectedRequestedSamples;
            writer = new StreamWriter(new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false), 4096);
            writer.WriteLine(BuildHeader());
            writer.Flush();
            long now = Stopwatch.GetTimestamp();
            intervalStart = now;
            previousCpuTimestamp = now;
            nextSample = now + Stopwatch.Frequency * SampleIntervalSeconds;
            previousProcessorTicks = process.TotalProcessorTime.Ticks;
            previousAllocatedBytes = GC.GetTotalAllocatedBytes(false);
            previousGc0 = GC.CollectionCount(0);
            previousGc1 = GC.CollectionCount(1);
            previousGc2 = GC.CollectionCount(2);
            enabled = true;
            Console.WriteLine($"[perf] TSV: {fullPath}");
        }
        catch (Exception exception)
        {
            try
            {
                writer?.Dispose();
                process?.Dispose();
            }
            catch
            {
            }

            writer = null;
            process = null;
            enabled = false;
            Console.Error.WriteLine($"[perf] no se pudo iniciar: {exception.Message}");
        }
    }

    public static long BeginTimedOperation()
    {
        return enabled ? Stopwatch.GetTimestamp() : 0;
    }

    public static void UpdateWindowMetrics(int width, int height, int samples, int requestedSamples)
    {
        if (!enabled)
        {
            return;
        }

        windowWidth = width;
        windowHeight = height;
        glSamples = Math.Max(0, samples);
        glRequestedSamples = Math.Max(0, requestedSamples);
    }

    public static void RecordPhase(FramePhase phase, long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        int index = (int)phase;
        if ((uint)index >= (uint)FramePhase.Count)
        {
            return;
        }

        CurrentPhaseDurations[index] += Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp);
    }

    public static void RecordFrame(long frameStartTimestamp, long frameEndTimestamp)
    {
        if (!enabled)
        {
            return;
        }

        long duration = Math.Max(0, frameEndTimestamp - frameStartTimestamp);
        int slot = frameHistoryNext;
        FrameDurations[slot] = duration;
        frameHistoryNext = (slot + 1) % FrameHistoryCapacity;
        if (frameHistoryCount < FrameHistoryCapacity)
        {
            frameHistoryCount++;
        }

        frameCount++;
        frameDurationTotal += duration;
        frameDurationMax = Math.Max(frameDurationMax, duration);
        long measuredPhaseTicks = 0;
        for (int i = 0; i < (int)FramePhase.Count; i++)
        {
            if (i != (int)FramePhase.Unattributed)
            {
                measuredPhaseTicks += CurrentPhaseDurations[i];
            }
        }

        CurrentPhaseDurations[(int)FramePhase.Unattributed] = Math.Max(0, duration - measuredPhaseTicks);
        for (int phase = 0; phase < (int)FramePhase.Count; phase++)
        {
            long phaseDuration = CurrentPhaseDurations[phase];
            int historyIndex = phase * FrameHistoryCapacity + slot;
            PhaseDurations[historyIndex] = phaseDuration;
            PhaseDurationTotals[phase] += phaseDuration;
            CurrentPhaseDurations[phase] = 0;
        }

        for (int phase = 0; phase < (int)MeshFlushSubphase.Count; phase++)
        {
            FlushSubphaseDurations[phase * FrameHistoryCapacity + slot] = CurrentFlushSubphaseDurations[phase];
            CurrentFlushSubphaseDurations[phase] = 0;
        }
    }

    public static void RecordSwap(long startTimestamp)
    {
        RecordPhase(FramePhase.SwapBuffers, startTimestamp);
    }

    public static void RecordPresentEvents(long startTimestamp)
    {
        RecordPhase(FramePhase.PresentEvents, startTimestamp);
    }

    public static void RecordMeshDrain(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref meshDrainTicks, Stopwatch.GetTimestamp() - startTimestamp);
    }

    public static void RecordMeshSort(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref meshSortTicks, Stopwatch.GetTimestamp() - startTimestamp);
    }

    public static void RecordMeshFlush(long queuedItems, long drawCalls, long instancedCalls, long instanceCount,
        long textureBindCalls, long textureBindSkips, long consecutiveSameMeshPairs, long elapsedTicks,
        long programSwitches = 0, long specializedDraws = 0)
    {
        if (!enabled)
        {
            return;
        }

        Interlocked.Add(ref meshQueueItems, queuedItems);
        Interlocked.Add(ref glDrawCalls, drawCalls);
        Interlocked.Add(ref instancedDrawCalls, instancedCalls);
        Interlocked.Add(ref instances, instanceCount);
        Interlocked.Add(ref meshTextureBindCalls, textureBindCalls);
        Interlocked.Add(ref meshTextureBindSkips, textureBindSkips);
        Interlocked.Add(ref meshConsecutiveSameMeshPairs, consecutiveSameMeshPairs);
        Interlocked.Add(ref meshFlushTicks, elapsedTicks);
        Interlocked.Add(ref meshProgramSwitches, programSwitches);
        Interlocked.Add(ref meshSpecializedDraws, specializedDraws);
    }

    public static void RecordMeshFlushSubphase(MeshFlushSubphase phase, long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        int index = (int)phase;
        if ((uint)index < (uint)MeshFlushSubphase.Count)
        {
            long elapsed = Stopwatch.GetTimestamp() - startTimestamp;
            Interlocked.Add(ref FlushSubphaseTotals[index], elapsed);
            Interlocked.Add(ref CurrentFlushSubphaseDurations[index], elapsed);
        }
    }

    public static void RecordMeshActiveTextureSwitch()
    {
        if (enabled)
        {
            Interlocked.Increment(ref meshActiveTextureSwitches);
        }
    }

    public static void RecordMeshMode(int terrainMode, int indexCount, int itemInstances)
    {
        if (!enabled)
        {
            return;
        }

        int mode = terrainMode >= 0 && terrainMode < TerrainModeCapacity ? terrainMode : TerrainModeCapacity - 1;
        int count = Math.Max(1, itemInstances);
        Interlocked.Increment(ref TerrainModeDraws[mode]);
        long triangles = (long)Math.Max(0, indexCount / 3) * count;
        Interlocked.Add(ref TerrainModeTriangles[mode], triangles);
        Interlocked.Add(ref meshTriangles, triangles);
        Interlocked.Add(ref TerrainModeInstances[mode], count);
    }

    public static void RecordBakeTiles(long fullBakes, long updates, long rawDraws, long deferred, long mipmaps)
    {
        if (!enabled)
        {
            return;
        }

        if (fullBakes != 0) Interlocked.Add(ref bakeTileFullBakes, fullBakes);
        if (updates != 0) Interlocked.Add(ref bakeTileUpdates, updates);
        if (rawDraws != 0) Interlocked.Add(ref bakeTileRawDraws, rawDraws);
        if (deferred != 0) Interlocked.Add(ref bakeTileDeferred, deferred);
        if (mipmaps != 0) Interlocked.Add(ref bakeTileMipmaps, mipmaps);
    }

    public static void RecordMeshCache(bool hit, bool created)
    {
        if (!enabled)
        {
            return;
        }

        if (hit)
        {
            Interlocked.Increment(ref meshCacheHits);
        }
        else
        {
            Interlocked.Increment(ref meshCacheUploads);
            if (created)
            {
                Interlocked.Increment(ref meshCacheCreates);
            }
        }
    }

    public static void RecordMeshBufferUpload(int callCount, long byteCount, long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref meshBufferUploadCalls, Math.Max(0, callCount));
        Interlocked.Add(ref meshBufferUploadBytes, Math.Max(0, byteCount));
        Interlocked.Add(ref meshBufferUploadTicks, Stopwatch.GetTimestamp() - startTimestamp);
    }

    public static void RecordTextureUpload(long byteCount, long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Increment(ref textureUploadCalls);
        Interlocked.Add(ref textureUploadBytes, Math.Max(0, byteCount));
        Interlocked.Add(ref textureUploadTicks, Stopwatch.GetTimestamp() - startTimestamp);
    }

    public static void RecordRenderTargetCreate(long byteCount)
    {
        if (!enabled)
        {
            return;
        }

        Interlocked.Increment(ref renderTargetCreates);
        Interlocked.Add(ref renderTargetBytes, Math.Max(0, byteCount));
    }

    public static void RecordTextureGpuEviction(long estimatedBytes)
    {
        if (!enabled)
        {
            return;
        }

        Interlocked.Increment(ref textureGpuEvictions);
        Interlocked.Add(ref textureGpuEvictedBytes, Math.Max(0, estimatedBytes));
    }

    public static void RecordGpuFrameNanoseconds(long elapsedNanoseconds)
    {
        if (!enabled || elapsedNanoseconds <= 0)
        {
            return;
        }

        int slot = gpuHistoryNext;
        GpuFrameNanoseconds[slot] = elapsedNanoseconds;
        gpuHistoryNext = (slot + 1) % FrameHistoryCapacity;
        if (gpuHistoryCount < FrameHistoryCapacity)
        {
            gpuHistoryCount++;
        }

        Interlocked.Add(ref gpuFrameNanoseconds, elapsedNanoseconds);
        Interlocked.Increment(ref gpuFrameSamples);
    }

    public static void RecordGpuQuerySkipped()
    {
        if (enabled)
        {
            Interlocked.Increment(ref gpuQuerySkipped);
        }
    }

    public static void ConfigureGpuTerrainModeTarget(int terrainMode)
    {
        if (enabled)
        {
            gpuTerrainModeTarget = terrainMode;
        }
    }

    public static void ConfigureGpuTerrainModeTargets(int[] terrainModes)
    {
        gpuModeTargets = terrainModes ?? Array.Empty<int>();
        gpuTerrainModeTarget = gpuModeTargets.Length > 0 ? gpuModeTargets[0] : -1;
    }

    public static void RecordGpuTerrainModeNanoseconds(long elapsedNanoseconds)
    {
        if (!enabled || elapsedNanoseconds <= 0)
        {
            return;
        }

        Interlocked.Add(ref gpuTerrainModeNanoseconds, elapsedNanoseconds);
        Interlocked.Increment(ref gpuTerrainModeSamples);
    }

    public static void RecordGpuTerrainModeNanoseconds(int terrainMode, long elapsedNanoseconds)
    {
        if (!enabled || elapsedNanoseconds <= 0 || (uint)terrainMode >= TerrainModeCapacity)
        {
            return;
        }

        Interlocked.Add(ref GpuModeNanoseconds[terrainMode], elapsedNanoseconds);
        Interlocked.Increment(ref GpuModeSamples[terrainMode]);
        if (terrainMode == gpuTerrainModeTarget)
        {
            Interlocked.Add(ref gpuTerrainModeNanoseconds, elapsedNanoseconds);
            Interlocked.Increment(ref gpuTerrainModeSamples);
        }
    }

    public static void RecordUiUniformCache(long startTimestamp)
    {
        if (!enabled || !uiDiagnosticsEnabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiUniformCacheTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiRecord(long startTimestamp)
    {
        if (!enabled || !uiDiagnosticsEnabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiRecordTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordEnqueueMaterial(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref enqueueMaterialTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordGpuTerrainModeQuerySkipped()
    {
        if (enabled)
        {
            Interlocked.Increment(ref gpuTerrainModeQuerySkipped);
        }
    }

    public static void RecordJobs(int itemCount, long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Increment(ref jobsCalls);
        Interlocked.Add(ref jobsItems, Math.Max(0, itemCount));
        Interlocked.Add(ref jobsTicks, Stopwatch.GetTimestamp() - startTimestamp);
    }

    public static void RecordCameraCapture(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Increment(ref cameraCaptureCalls);
        Interlocked.Add(ref cameraCaptureTicks, Stopwatch.GetTimestamp() - startTimestamp);
    }

    public static void RecordUiDrawCall()
    {
        if (enabled && uiDiagnosticsEnabled)
        {
            Interlocked.Increment(ref uiDrawCalls);
        }
    }

    public static void RecordUiTextureBind(bool bound)
    {
        if (!enabled || !uiDiagnosticsEnabled)
        {
            return;
        }

        if (bound)
        {
            Interlocked.Increment(ref uiTextureBindCalls);
        }
        else
        {
            Interlocked.Increment(ref uiTextureBindSkips);
        }
    }

    public static void RecordUiActiveTextureSwitch()
    {
        if (enabled && uiDiagnosticsEnabled)
        {
            Interlocked.Increment(ref uiActiveTextureSwitches);
        }
    }

    public static void RecordUiUniform(bool uploaded)
    {
        if (!enabled || !uiDiagnosticsEnabled)
        {
            return;
        }

        if (uploaded)
        {
            Interlocked.Increment(ref uiUniformCalls);
        }
        else
        {
            Interlocked.Increment(ref uiUniformSkips);
        }
    }

    public static void RecordUiUniforms(int attempts, int uploads)
    {
        if (!enabled || !uiDiagnosticsEnabled || attempts <= 0)
        {
            return;
        }

        Interlocked.Add(ref uiUniformCalls, uploads);
        Interlocked.Add(ref uiUniformSkips, attempts - uploads);
    }

    public static void RecordUiUniformApiSubmit(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiGlUniformApiTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiBufferUpload(long byteCount)
    {
        if (!enabled || !uiDiagnosticsEnabled)
        {
            return;
        }

        Interlocked.Increment(ref uiBufferUploadCalls);
        Interlocked.Add(ref uiBufferUploadBytes, Math.Max(0, byteCount));
    }

    public static void RecordUiEngine(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiEngineTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiGlSubmit(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiGlSubmitTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiStateSubmit(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiGlStateTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiProgramSubmit(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiGlProgramTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiUniformSubmit(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiGlUniformTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiBindSubmit(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiGlBindTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiUploadSubmit(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiGlUploadTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordUiDrawSubmit(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref uiGlDrawTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordEnqueue(long startTimestamp)
    {
        if (!enabled || startTimestamp == 0)
        {
            return;
        }

        Interlocked.Add(ref enqueueTicks, Math.Max(0, Stopwatch.GetTimestamp() - startTimestamp));
    }

    public static void RecordTerrainCulledTriangles(int count)
    {
        if (!enabled || count <= 0)
        {
            return;
        }

        Interlocked.Add(ref terrainCulledTriangles, count);
    }

    public static void WriteSample(string scene, int? ticksGame, bool force = false)
    {
        if (!enabled)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        if (!force && now < nextSample)
        {
            return;
        }

        try
        {
            double intervalSeconds = (now - intervalStart) / (double)Stopwatch.Frequency;
            if (intervalSeconds <= 0)
            {
                return;
            }

            int frameSamples = frameHistoryCount;
            int gpuSamples = gpuHistoryCount;
            Array.Copy(FrameDurations, SortedFrameDurations, frameSamples);
            Array.Sort(SortedFrameDurations, 0, frameSamples);
            Array.Copy(GpuFrameNanoseconds, SortedGpuFrameNanoseconds, gpuSamples);
            Array.Sort(SortedGpuFrameNanoseconds, 0, gpuSamples);
            for (int phase = 0; phase < (int)FramePhase.Count; phase++)
            {
                int offset = phase * FrameHistoryCapacity;
                Array.Copy(PhaseDurations, offset, SortedPhaseDurations, offset, frameSamples);
                Array.Sort(SortedPhaseDurations, offset, frameSamples);
            }
            for (int phase = 0; phase < (int)MeshFlushSubphase.Count; phase++)
            {
                int offset = phase * FrameHistoryCapacity;
                Array.Copy(FlushSubphaseDurations, offset, SortedFlushSubphaseDurations, offset, frameSamples);
                Array.Sort(SortedFlushSubphaseDurations, offset, frameSamples);
            }

            double fps = frameCount / intervalSeconds;
            double frameAverageMs = frameCount == 0 ? 0 : frameDurationTotal * 1000d / Stopwatch.Frequency / frameCount;
            double frameP95Ms = PercentileMilliseconds(SortedFrameDurations, 0, frameSamples, 0.95, Stopwatch.Frequency);
            double frameMaxMs = frameCount == 0 ? 0 : frameDurationMax * 1000d / Stopwatch.Frequency;
            double gameTps = ticksGame.HasValue && previousGameTicks.HasValue
                ? (ticksGame.Value - previousGameTicks.Value) / intervalSeconds
                : double.NaN;
            string tickValue = ticksGame?.ToString(CultureInfo.InvariantCulture) ?? "";
            string tpsValue = double.IsFinite(gameTps) ? gameTps.ToString("F2", CultureInfo.InvariantCulture) : "";
            previousGameTicks = ticksGame;

            process.Refresh();
            long cpuTimestamp = now;
            long processorTicks = process.TotalProcessorTime.Ticks;
            double cpuCores = (processorTicks - previousProcessorTicks) / (double)TimeSpan.TicksPerSecond
                / Math.Max(0.001, (cpuTimestamp - previousCpuTimestamp) / (double)Stopwatch.Frequency);
            previousProcessorTicks = processorTicks;
            previousCpuTimestamp = cpuTimestamp;
            long allocatedBytes = GC.GetTotalAllocatedBytes(false);
            double allocatedMbPerSecond = (allocatedBytes - previousAllocatedBytes) / 1048576d / intervalSeconds;
            int gc0 = GC.CollectionCount(0);
            int gc1 = GC.CollectionCount(1);
            int gc2 = GC.CollectionCount(2);

            long queuedItems = Interlocked.Exchange(ref meshQueueItems, 0);
            long drainTicks = Interlocked.Exchange(ref meshDrainTicks, 0);
            long sortTicks = Interlocked.Exchange(ref meshSortTicks, 0);
            long draws = Interlocked.Exchange(ref glDrawCalls, 0);
            long triangles = Interlocked.Exchange(ref meshTriangles, 0);
            long textureBindCount = Interlocked.Exchange(ref meshTextureBindCalls, 0);
            long textureBindSkipCount = Interlocked.Exchange(ref meshTextureBindSkips, 0);
            long activeTextureSwitchCount = Interlocked.Exchange(ref meshActiveTextureSwitches, 0);
            long textureEvictionCount = Interlocked.Exchange(ref textureGpuEvictions, 0);
            long textureEvictedBytes = Interlocked.Exchange(ref textureGpuEvictedBytes, 0);
            long instancedCalls = Interlocked.Exchange(ref instancedDrawCalls, 0);
            long instanceCount = Interlocked.Exchange(ref instances, 0);
            long cacheHits = Interlocked.Exchange(ref meshCacheHits, 0);
            long cacheUploads = Interlocked.Exchange(ref meshCacheUploads, 0);
            long cacheCreates = Interlocked.Exchange(ref meshCacheCreates, 0);
            long bufferUploadCalls = Interlocked.Exchange(ref meshBufferUploadCalls, 0);
            long bufferUploadBytes = Interlocked.Exchange(ref meshBufferUploadBytes, 0);
            long bufferUploadTicks = Interlocked.Exchange(ref meshBufferUploadTicks, 0);
            long textureUploads = Interlocked.Exchange(ref textureUploadCalls, 0);
            long textureUploadByteCount = Interlocked.Exchange(ref textureUploadBytes, 0);
            long textureUploadElapsed = Interlocked.Exchange(ref textureUploadTicks, 0);
            long renderTargetCount = Interlocked.Exchange(ref renderTargetCreates, 0);
            long renderTargetByteCount = Interlocked.Exchange(ref renderTargetBytes, 0);
            long flushTicks = Interlocked.Exchange(ref meshFlushTicks, 0);
            long jobCount = Interlocked.Exchange(ref jobsCalls, 0);
            long jobItemCount = Interlocked.Exchange(ref jobsItems, 0);
            long jobElapsed = Interlocked.Exchange(ref jobsTicks, 0);
            long captureCount = Interlocked.Exchange(ref cameraCaptureCalls, 0);
            long captureElapsed = Interlocked.Exchange(ref cameraCaptureTicks, 0);
            long gpuElapsedNs = Interlocked.Exchange(ref gpuFrameNanoseconds, 0);
            long gpuSampleCount = Interlocked.Exchange(ref gpuFrameSamples, 0);
            long gpuSkippedCount = Interlocked.Exchange(ref gpuQuerySkipped, 0);
            long gpuTerrainModeElapsedNs = Interlocked.Exchange(ref gpuTerrainModeNanoseconds, 0);
            long gpuTerrainModeSampleCount = Interlocked.Exchange(ref gpuTerrainModeSamples, 0);
            long gpuTerrainModeSkippedCount = Interlocked.Exchange(ref gpuTerrainModeQuerySkipped, 0);
            long uiDrawCount = Interlocked.Exchange(ref uiDrawCalls, 0);
            long uiTextureBindCount = Interlocked.Exchange(ref uiTextureBindCalls, 0);
            long uiTextureBindSkipCount = Interlocked.Exchange(ref uiTextureBindSkips, 0);
            long uiActiveTextureSwitchCount = Interlocked.Exchange(ref uiActiveTextureSwitches, 0);
            long uiUniformCount = Interlocked.Exchange(ref uiUniformCalls, 0);
            long uiUniformSkipCount = Interlocked.Exchange(ref uiUniformSkips, 0);
            long uiGlUniformApiElapsed = Interlocked.Exchange(ref uiGlUniformApiTicks, 0);
            long uiUploadCount = Interlocked.Exchange(ref uiBufferUploadCalls, 0);
            long uiUploadBytes = Interlocked.Exchange(ref uiBufferUploadBytes, 0);
            long uiEngineElapsed = Interlocked.Exchange(ref uiEngineTicks, 0);
            long uiGlSubmitElapsed = Interlocked.Exchange(ref uiGlSubmitTicks, 0);
            long uiGlStateElapsed = Interlocked.Exchange(ref uiGlStateTicks, 0);
            long uiGlProgramElapsed = Interlocked.Exchange(ref uiGlProgramTicks, 0);
            long uiGlUniformElapsed = Interlocked.Exchange(ref uiGlUniformTicks, 0);
            long uiGlBindElapsed = Interlocked.Exchange(ref uiGlBindTicks, 0);
            long uiGlUploadElapsed = Interlocked.Exchange(ref uiGlUploadTicks, 0);
            long uiGlDrawElapsed = Interlocked.Exchange(ref uiGlDrawTicks, 0);
            long enqueueElapsed = Interlocked.Exchange(ref enqueueTicks, 0);
            long enqueueMaterialElapsed = Interlocked.Exchange(ref enqueueMaterialTicks, 0);
            long uiUniformCacheElapsed = Interlocked.Exchange(ref uiUniformCacheTicks, 0);
            long uiRecordElapsed = Interlocked.Exchange(ref uiRecordTicks, 0);
            long programSwitchCount = Interlocked.Exchange(ref meshProgramSwitches, 0);
            long specializedDrawCount = Interlocked.Exchange(ref meshSpecializedDraws, 0);
            long terrainCulledCount = Interlocked.Exchange(ref terrainCulledTriangles, 0);
            long bakeFullCount = Interlocked.Exchange(ref bakeTileFullBakes, 0);
            long bakeUpdateCount = Interlocked.Exchange(ref bakeTileUpdates, 0);
            long bakeRawCount = Interlocked.Exchange(ref bakeTileRawDraws, 0);
            long bakeDeferredCount = Interlocked.Exchange(ref bakeTileDeferred, 0);
            long bakeMipmapCount = Interlocked.Exchange(ref bakeTileMipmaps, 0);
            long sameMeshPairCount = Interlocked.Exchange(ref meshConsecutiveSameMeshPairs, 0);
            string terrainModeProfile = BuildTerrainModeProfile(frameCount);
            string safeScene = SafeField(scene);
            string utc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

            var values = new List<string>(128)
            {
                utc,
                "15",
                safeScene,
                vsyncMode,
                glVersion,
                glVendor,
                glRenderer,
                windowWidth.ToString(CultureInfo.InvariantCulture),
                windowHeight.ToString(CultureInfo.InvariantCulture),
                glSamples.ToString(CultureInfo.InvariantCulture),
                glRequestedSamples.ToString(CultureInfo.InvariantCulture),
                intervalSeconds.ToString("F2", CultureInfo.InvariantCulture),
                frameCount.ToString(CultureInfo.InvariantCulture),
                frameSamples.ToString(CultureInfo.InvariantCulture),
                fps.ToString("F2", CultureInfo.InvariantCulture),
                frameAverageMs.ToString("F3", CultureInfo.InvariantCulture),
                frameP95Ms.ToString("F3", CultureInfo.InvariantCulture),
                frameMaxMs.ToString("F3", CultureInfo.InvariantCulture),
                AverageNanosecondsMilliseconds(gpuElapsedNs, gpuSampleCount),
                PercentileGpuMilliseconds(0.95, gpuSamples),
                gpuSampleCount.ToString(CultureInfo.InvariantCulture),
                gpuSamples.ToString(CultureInfo.InvariantCulture),
                gpuSkippedCount.ToString(CultureInfo.InvariantCulture),
                gpuTerrainModeTarget.ToString(CultureInfo.InvariantCulture),
                AverageNanosecondsMilliseconds(gpuTerrainModeElapsedNs, gpuTerrainModeSampleCount),
                gpuTerrainModeSampleCount.ToString(CultureInfo.InvariantCulture),
                gpuTerrainModeSkippedCount.ToString(CultureInfo.InvariantCulture),
                tickValue,
                tpsValue,
                PerFrame(queuedItems, frameCount),
                PerFrame(draws, frameCount),
                PerFrame(instancedCalls, frameCount),
                PerFrame(sameMeshPairCount, frameCount),
                PerFrame(instanceCount, frameCount),
                PerFrame(triangles, frameCount),
                PerFrame(textureBindCount, frameCount),
                PerFrame(textureBindSkipCount, frameCount),
                PerFrame(activeTextureSwitchCount, frameCount),
                PerFrame(cacheHits, frameCount),
                PerFrame(cacheUploads, frameCount),
                PerFrame(cacheCreates, frameCount),
                PerFrame(bufferUploadCalls, frameCount),
                MegabytesPerFrame(bufferUploadBytes, frameCount),
                PerFrameMilliseconds(bufferUploadTicks, frameCount),
                PerFrameMilliseconds(drainTicks, frameCount),
                PerFrameMilliseconds(sortTicks, frameCount),
                PerFrameMilliseconds(flushTicks, frameCount),
                PhasePercentile(FramePhase.MeshFlush, 0.95, frameSamples),
                terrainModeProfile,
                PerFrame(textureUploads, frameCount),
                MegabytesPerFrame(textureUploadByteCount, frameCount),
                PerFrameMilliseconds(textureUploadElapsed, frameCount),
                renderTargetCount.ToString(CultureInfo.InvariantCulture),
                Megabytes(renderTargetByteCount),
                textureEvictionCount.ToString(CultureInfo.InvariantCulture),
                Megabytes(textureEvictedBytes),
                PerFrame(jobCount, frameCount),
                PerFrame(jobItemCount, frameCount),
                PerFrameMilliseconds(jobElapsed, frameCount),
                PerFrame(captureCount, frameCount),
                PerFrameMilliseconds(captureElapsed, frameCount),
                cpuCores.ToString("F2", CultureInfo.InvariantCulture),
                (process.WorkingSet64 / 1048576d).ToString("F1", CultureInfo.InvariantCulture),
                allocatedMbPerSecond.ToString("F2", CultureInfo.InvariantCulture),
                (allocatedBytes / 1048576d).ToString("F1", CultureInfo.InvariantCulture),
                (gc0 - previousGc0).ToString(CultureInfo.InvariantCulture),
                (gc1 - previousGc1).ToString(CultureInfo.InvariantCulture),
                (gc2 - previousGc2).ToString(CultureInfo.InvariantCulture),
                PerFrame(uiDrawCount, frameCount),
                PerFrame(uiTextureBindCount, frameCount),
                PerFrame(uiTextureBindSkipCount, frameCount),
                PerFrame(uiActiveTextureSwitchCount, frameCount),
                PerFrame(uiUniformCount, frameCount),
                PerFrame(uiUniformSkipCount, frameCount),
                PerFrameMilliseconds(uiGlUniformApiElapsed, frameCount),
                PerFrame(uiUploadCount, frameCount),
                MegabytesPerFrame(uiUploadBytes, frameCount),
                PerFrameMilliseconds(uiEngineElapsed, frameCount),
                PerFrameMilliseconds(uiGlSubmitElapsed, frameCount),
                PerFrameMilliseconds(uiGlStateElapsed, frameCount),
                PerFrameMilliseconds(uiGlProgramElapsed, frameCount),
                PerFrameMilliseconds(uiGlUniformElapsed, frameCount),
                PerFrameMilliseconds(uiGlBindElapsed, frameCount),
                PerFrameMilliseconds(uiGlUploadElapsed, frameCount),
                PerFrameMilliseconds(uiGlDrawElapsed, frameCount),
                PerFrameMilliseconds(enqueueElapsed, frameCount),
                PerFrame(terrainCulledCount, frameCount),
                PerFrame(bakeFullCount, frameCount),
                PerFrame(bakeUpdateCount, frameCount),
                PerFrame(bakeRawCount, frameCount),
                PerFrame(bakeDeferredCount, frameCount),
                PerFrame(bakeMipmapCount, frameCount)
            };

            foreach (var subphase in ReportedFlushSubphases)
            {
                values.Add(PerFrameMilliseconds(Interlocked.Exchange(ref FlushSubphaseTotals[(int)subphase.Phase], 0), frameCount));
                values.Add(FlushSubphasePercentile(subphase.Phase, 0.95, frameSamples));
            }

            foreach (var phase in ReportedPhases)
            {
                values.Add(PerFrameMilliseconds(PhaseDurationTotals[(int)phase.Phase], frameCount));
                values.Add(PhasePercentile(phase.Phase, 0.95, frameSamples));
            }

            values.Add(plantWindSwaySetting);
            values.Add(uiDiagnosticsEnabled ? "1" : "0");
            values.Add(hasMapCamera ? mapCameraX.ToString("F2", CultureInfo.InvariantCulture) : "");
            values.Add(hasMapCamera ? mapCameraY.ToString("F2", CultureInfo.InvariantCulture) : "");
            values.Add(hasMapCamera ? mapCameraZ.ToString("F2", CultureInfo.InvariantCulture) : "");
            values.Add(hasMapCamera ? mapCameraOrthoSize.ToString("F3", CultureInfo.InvariantCulture) : "");
            values.Add(PerFrame(programSwitchCount, frameCount));
            values.Add(PerFrame(specializedDrawCount, frameCount));
            values.Add(PerFrameMilliseconds(enqueueMaterialElapsed, frameCount));
            values.Add(PerFrameMilliseconds(uiUniformCacheElapsed, frameCount));
            values.Add(PerFrameMilliseconds(uiRecordElapsed, frameCount));
            foreach (int mode in gpuModeTargets)
            {
                long modeElapsed = Interlocked.Exchange(ref GpuModeNanoseconds[mode], 0);
                long modeSamples = Interlocked.Exchange(ref GpuModeSamples[mode], 0);
                values.Add(AverageNanosecondsMilliseconds(modeElapsed, modeSamples));
                values.Add(modeSamples.ToString(CultureInfo.InvariantCulture));
            }

            writer.WriteLine(string.Join('\t', values));
            writer.Flush();

            previousGc0 = gc0;
            previousGc1 = gc1;
            previousGc2 = gc2;
            previousAllocatedBytes = allocatedBytes;
            frameHistoryCount = 0;
            frameHistoryNext = 0;
            frameCount = 0;
            frameDurationTotal = 0;
            frameDurationMax = 0;
            gpuHistoryCount = 0;
            gpuHistoryNext = 0;
            Array.Clear(PhaseDurationTotals);
            intervalStart = now;
            nextSample = now + Stopwatch.Frequency * SampleIntervalSeconds;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    public static void Stop()
    {
        if (!enabled)
        {
            return;
        }

        enabled = false;
        try
        {
            writer?.Flush();
            writer?.Dispose();
            process?.Dispose();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"[perf] no se pudo cerrar: {exception.Message}");
        }
        finally
        {
            writer = null;
            process = null;
        }
    }

    private static string BuildHeader()
    {
        var fields = new List<string>(128)
        {
            "utc", "profile_version", "scene", "vsync_mode", "gl_version", "gl_vendor", "gl_renderer",
            "window_width", "window_height", "gl_samples", "gl_requested_samples", "interval_s", "frames", "frame_percentile_samples", "fps", "frame_avg_ms",
            "frame_p95_ms", "frame_max_ms", "gpu_frame_avg_ms", "gpu_frame_p95_ms", "gpu_frame_samples",
            "gpu_frame_p95_samples", "gpu_query_skipped", "gpu_mode_target", "gpu_mode_span_avg_ms", "gpu_mode_samples",
            "gpu_mode_query_skipped", "ticks_game", "tps", "mesh_queue_items_per_frame", "mesh_gl_draw_calls_per_frame",
            "mesh_instanced_calls_per_frame", "mesh_consecutive_same_mesh_pairs_per_frame",
            "mesh_instances_per_frame", "mesh_triangles_per_frame",
            "mesh_texture_bind_calls_per_frame", "mesh_texture_bind_skips_per_frame",
            "mesh_active_texture_switches_per_frame", "mesh_cache_hits_per_frame", "mesh_cache_uploads_per_frame",
            "mesh_cache_creates_per_frame", "mesh_buffer_upload_calls_per_frame", "mesh_buffer_upload_mb_per_frame",
            "mesh_buffer_upload_ms_per_frame", "mesh_drain_avg_ms", "mesh_sort_avg_ms", "mesh_flush_avg_ms",
            "mesh_flush_p95_ms", "mesh_mode_profile", "texture_data_uploads_per_frame",
            "texture_data_upload_mb_per_frame", "texture_data_upload_ms_per_frame", "render_target_creates_interval",
            "render_target_alloc_mb_interval", "texture_gpu_evictions_interval", "texture_gpu_evicted_mb_est",
            "jobs_calls_per_frame", "jobs_items_per_frame", "jobs_avg_ms", "camera_capture_calls_per_frame",
            "camera_capture_avg_ms", "cpu_cores", "working_set_mb", "allocated_mb_s", "allocated_total_mb",
            "gc0", "gc1", "gc2", "ui_draw_calls_per_frame", "ui_texture_bind_calls_per_frame",
            "ui_texture_bind_skips_per_frame", "ui_active_texture_switches_per_frame", "ui_uniform_calls_per_frame",
            "ui_uniform_skips_per_frame", "ui_gl_uniform_api_avg_ms", "ui_buffer_upload_calls_per_frame", "ui_buffer_upload_mb_per_frame",
            "ui_engine_avg_ms", "ui_gl_submit_avg_ms", "ui_gl_state_avg_ms", "ui_gl_program_avg_ms",
            "ui_gl_uniform_avg_ms", "ui_gl_bind_avg_ms", "ui_gl_upload_avg_ms",
            "ui_gl_draw_avg_ms", "enqueue_avg_ms", "terrain_culled_tris_per_frame",
            "bake_tile_full_per_frame", "bake_tile_updates_per_frame", "bake_tile_raw_draws_per_frame",
            "bake_tile_deferred_per_frame", "bake_tile_mipmaps_per_frame"
        };

        foreach (var subphase in ReportedFlushSubphases)
        {
            fields.Add(subphase.Name);
            fields.Add(subphase.Name.Replace("_avg_ms", "_p95_ms", StringComparison.Ordinal));
        }

        foreach (var phase in ReportedPhases)
        {
            fields.Add($"phase_{phase.Name}_avg_ms");
            fields.Add($"phase_{phase.Name}_p95_ms");
        }

        fields.Add("plant_wind_sway");
        fields.Add("ui_diagnostics_enabled");
        fields.Add("map_camera_x");
        fields.Add("map_camera_y");
        fields.Add("map_camera_z");
        fields.Add("map_camera_ortho_size");
        fields.Add("mesh_program_switches_per_frame");
        fields.Add("mesh_specialized_draws_per_frame");
        fields.Add("enqueue_material_avg_ms");
        fields.Add("ui_uniform_cache_avg_ms");
        fields.Add("ui_record_avg_ms");
        foreach (int mode in gpuModeTargets)
        {
            fields.Add($"gpu_mode_{mode}_blocks_avg_ms");
            fields.Add($"gpu_mode_{mode}_blocks_samples");
        }

        return string.Join('\t', fields);
    }

    private static string BuildTerrainModeProfile(long frameSamples)
    {
        var builder = new StringBuilder(256);
        for (int mode = 0; mode < TerrainModeCapacity; mode++)
        {
            long draws = Interlocked.Exchange(ref TerrainModeDraws[mode], 0);
            long triangles = Interlocked.Exchange(ref TerrainModeTriangles[mode], 0);
            long modeInstances = Interlocked.Exchange(ref TerrainModeInstances[mode], 0);
            if (draws == 0)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(';');
            }

            builder.Append(mode == TerrainModeCapacity - 1 ? "other" : mode.ToString(CultureInfo.InvariantCulture));
            builder.Append(':').Append(PerFrame(draws, frameSamples));
            builder.Append('/').Append(PerFrame(triangles, frameSamples));
            builder.Append('/').Append(PerFrame(modeInstances, frameSamples));
        }

        return builder.ToString();
    }

    private static double PercentileMilliseconds(long[] sorted, int offset, int count, double percentile, long frequency)
    {
        if (count == 0)
        {
            return 0;
        }

        int index = Math.Clamp((int)Math.Ceiling(count * percentile) - 1, 0, count - 1);
        return sorted[offset + index] * 1000d / frequency;
    }

    private static string PhasePercentile(FramePhase phase, double percentile, int count)
    {
        return PercentileMilliseconds(SortedPhaseDurations, (int)phase * FrameHistoryCapacity, count, percentile, Stopwatch.Frequency)
            .ToString("F3", CultureInfo.InvariantCulture);
    }

    private static string FlushSubphasePercentile(MeshFlushSubphase phase, double percentile, int count)
    {
        return PercentileMilliseconds(SortedFlushSubphaseDurations, (int)phase * FrameHistoryCapacity, count, percentile, Stopwatch.Frequency)
            .ToString("F3", CultureInfo.InvariantCulture);
    }

    private static string PercentileGpuMilliseconds(double percentile, int count)
    {
        if (count == 0)
        {
            return "0.000";
        }

        int index = Math.Clamp((int)Math.Ceiling(count * percentile) - 1, 0, count - 1);
        return (SortedGpuFrameNanoseconds[index] / 1_000_000d).ToString("F3", CultureInfo.InvariantCulture);
    }

    private static string AverageNanosecondsMilliseconds(long nanoseconds, long count)
    {
        return (count == 0 ? 0 : nanoseconds / 1_000_000d / count).ToString("F3", CultureInfo.InvariantCulture);
    }

    private static string PerFrame(long value, long frames)
    {
        return (frames == 0 ? 0 : (double)value / frames).ToString("F2", CultureInfo.InvariantCulture);
    }

    private static string PerFrameMilliseconds(long stopwatchTicks, long frames)
    {
        return (frames == 0 ? 0 : stopwatchTicks * 1000d / Stopwatch.Frequency / frames).ToString("F3", CultureInfo.InvariantCulture);
    }

    private static string MegabytesPerFrame(long bytes, long frames)
    {
        return (frames == 0 ? 0 : bytes / 1048576d / frames).ToString("F3", CultureInfo.InvariantCulture);
    }

    private static string Megabytes(long bytes)
    {
        return (bytes / 1048576d).ToString("F2", CultureInfo.InvariantCulture);
    }

    private static string SafeField(string value)
    {
        return (value ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }

    private static void Disable(Exception exception)
    {
        enabled = false;
        try
        {
            writer?.Dispose();
            process?.Dispose();
        }
        catch
        {
        }

        writer = null;
        process = null;
        Console.Error.WriteLine($"[perf] detenido por error: {exception.Message}");
    }
}
