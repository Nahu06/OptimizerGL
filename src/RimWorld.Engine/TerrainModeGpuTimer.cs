using System.Globalization;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

internal sealed class TerrainModeGpuTimer : IDisposable
{
    private const int RingSize = 2048;
    private const byte KindStart = 0;
    private const byte KindEnd = 1;
    private const byte KindFrameEnd = 2;
    private readonly int[] queries = new int[RingSize];
    private readonly byte[] kinds = new byte[RingSize];
    private readonly int[] slotModes = new int[RingSize];
    private readonly bool[] pending = new bool[RingSize];
    private int writeIndex;
    private int readIndex;
    private int inFlight;
    private bool enabled = true;
    private bool canSampleFrame;
    private bool activeSegment;
    private bool frameHasBlocks;
    private bool frameTruncated;
    private long pendingStartNanoseconds;
    private bool hasPendingStart;
    private int segmentMode = -1;
    private int pendingSegmentMode = -1;
    private readonly bool[] targetModes;
    private readonly long[] frameModeNanoseconds = new long[128];

    public int[] Modes { get; }

    public int TerrainMode => Modes.Length > 0 ? Modes[0] : -1;

    public bool IsTarget(int terrainMode)
    {
        return (uint)terrainMode < 128 && targetModes[terrainMode];
    }

    private TerrainModeGpuTimer(int[] terrainModes)
    {
        Modes = terrainModes;
        targetModes = new bool[128];
        foreach (int mode in terrainModes)
        {
            targetModes[mode] = true;
        }
        try
        {
            for (int i = 0; i < RingSize; i++)
            {
                queries[i] = GL.GenQuery();
            }
        }
        catch
        {
            DeleteQueries();
            throw;
        }
    }

    public static TerrainModeGpuTimer TryCreateFromEnvironment()
    {
        string setting = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_PROFILE_GPU_MODE");
        if (string.IsNullOrWhiteSpace(setting))
        {
            return null;
        }

        var modes = new System.Collections.Generic.List<int>();
        foreach (string part in setting.Split(','))
        {
            if (!int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int terrainMode)
                || terrainMode < 0 || terrainMode >= 128)
            {
                Engine.Log.Warning($"[perf] Ignoring invalid TerrainMode GPU profile value: {setting}");
                return null;
            }

            if (!modes.Contains(terrainMode))
            {
                modes.Add(terrainMode);
            }
        }

        if (modes.Count == 0)
        {
            return null;
        }

        try
        {
            var timer = new TerrainModeGpuTimer(modes.ToArray());
            Engine.Log.Message($"[perf] GPU timing enabled for TerrainModes {string.Join(",", modes)}");
            return timer;
        }
        catch (Exception exception)
        {
            Engine.Log.Warning($"[perf] TerrainMode GPU timing unavailable: {exception.Message}");
            return null;
        }
    }

    public void BeginFrame()
    {
        if (!enabled)
        {
            return;
        }

        activeSegment = false;
        frameHasBlocks = false;
        frameTruncated = false;
        canSampleFrame = true;
        PollCompleted();
    }

    public void MarkDraw(int terrainMode)
    {
        if (!enabled || !canSampleFrame)
        {
            return;
        }

        if (IsTarget(terrainMode))
        {
            if (activeSegment && segmentMode != terrainMode)
            {
                CloseSegment();
            }

            if (!activeSegment && !frameTruncated)
            {
                segmentMode = terrainMode;
                if (inFlight <= RingSize - 2 && IssueStamp(KindStart))
                {
                    activeSegment = true;
                    frameHasBlocks = true;
                }
                else
                {
                    segmentMode = -1;
                    frameTruncated = true;
                }
            }
        }
        else if (activeSegment)
        {
            CloseSegment();
        }
    }

    public void EndTargetDraw(bool isLastTargetDraw)
    {
        if (!enabled || !canSampleFrame)
        {
            return;
        }

        if (activeSegment && isLastTargetDraw)
        {
            CloseSegment();
        }
    }

    public void EndFrame()
    {
        if (!enabled)
        {
            return;
        }

        if (activeSegment)
        {
            CloseSegment();
        }

        if (frameTruncated)
        {
            PerformanceDiagnostics.RecordGpuTerrainModeQuerySkipped();
        }

        if (canSampleFrame && frameHasBlocks)
        {
            IssueStamp(KindFrameEnd);
        }

        canSampleFrame = false;
    }

    public void Dispose()
    {
        EndFrame();
        enabled = false;
        DeleteQueries();
    }

    private void CloseSegment()
    {
        if (!activeSegment)
        {
            return;
        }

        activeSegment = false;
        IssueStamp(KindEnd);
        segmentMode = -1;
    }

    private bool IssueStamp(byte kind)
    {
        if (inFlight >= RingSize)
        {
            return false;
        }

        try
        {
            int slot = writeIndex;
            GL.QueryCounter(queries[slot], QueryCounterTarget.Timestamp);
            kinds[slot] = kind;
            slotModes[slot] = segmentMode;
            pending[slot] = true;
            inFlight++;
            writeIndex = (slot + 1) % RingSize;
            return true;
        }
        catch (Exception exception)
        {
            Disable(exception);
            return false;
        }
    }

    private void PollCompleted()
    {
        try
        {
            while (inFlight > 0 && pending[readIndex])
            {
                int slot = readIndex;
                GL.GetQueryObject(queries[slot], GetQueryObjectParam.QueryResultAvailable, out int available);
                if (available == 0)
                {
                    break;
                }

                GL.GetQueryObject(queries[slot], GetQueryObjectParam.QueryResult, out long nanoseconds);
                pending[slot] = false;
                inFlight--;
                readIndex = (slot + 1) % RingSize;
                switch (kinds[slot])
                {
                    case KindStart:
                        pendingStartNanoseconds = nanoseconds;
                        pendingSegmentMode = slotModes[slot];
                        hasPendingStart = true;
                        break;
                    case KindEnd:
                        if (hasPendingStart && (uint)pendingSegmentMode < 128)
                        {
                            frameModeNanoseconds[pendingSegmentMode] += nanoseconds - pendingStartNanoseconds;
                        }

                        hasPendingStart = false;
                        pendingSegmentMode = -1;
                        break;
                    case KindFrameEnd:
                        foreach (int mode in Modes)
                        {
                            if (frameModeNanoseconds[mode] > 0)
                            {
                                PerformanceDiagnostics.RecordGpuTerrainModeNanoseconds(mode, frameModeNanoseconds[mode]);
                            }

                            frameModeNanoseconds[mode] = 0;
                        }

                        hasPendingStart = false;
                        pendingSegmentMode = -1;
                        break;
                }
            }
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private void Disable(Exception exception)
    {
        enabled = false;
        activeSegment = false;
        Engine.Log.Warning($"[perf] TerrainMode GPU timing disabled: {exception.Message}");
    }

    private void DeleteQueries()
    {
        for (int i = 0; i < RingSize; i++)
        {
            if (queries[i] > 0)
            {
                GL.DeleteQuery(queries[i]);
                queries[i] = 0;
            }
        }
    }
}
