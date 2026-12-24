using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace RimWorld.Engine;

public static class PlantQuadProfiler
{
    private static readonly bool Enabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_PROFILE_PLANT_QUADS"), "1", StringComparison.Ordinal);

    private static readonly object Gate = new();
    private static readonly Dictionary<int, int> LiveMeshQuads = new();
    private static long firstTimestamp;
    private static bool logged;
    private static long uploads;
    private static long singleQuadMeshes;
    private static long smallMeshes;
    private static long maxMeshQuads;
    private static long uploadQuadTotal;

    public static void RecordMeshUpload(MeshDrawItem item)
    {
        if (!Enabled || item.TerrainMode != 35)
        {
            return;
        }

        int quads = item.Indices.Length / 6;
        if (quads <= 0)
        {
            return;
        }

        lock (Gate)
        {
            LiveMeshQuads[item.MeshId] = quads;
            uploads++;
            if (quads == 1)
            {
                singleQuadMeshes++;
            }
            else if (quads <= 64)
            {
                smallMeshes++;
            }

            if (quads > maxMeshQuads)
            {
                maxMeshQuads = quads;
            }

            uploadQuadTotal += quads;
            if (firstTimestamp == 0)
            {
                firstTimestamp = Stopwatch.GetTimestamp();
            }
        }
    }

    public static void Tick()
    {
        if (!Enabled || logged || firstTimestamp == 0
            || Stopwatch.GetTimestamp() - firstTimestamp < Stopwatch.Frequency * 90)
        {
            return;
        }

        lock (Gate)
        {
            if (logged)
            {
                return;
            }

            logged = true;
            long liveQuads = 0;
            foreach (int value in LiveMeshQuads.Values)
            {
                liveQuads += value;
            }

            double windowSeconds = (Stopwatch.GetTimestamp() - firstTimestamp) / (double)Stopwatch.Frequency;
            Engine.Log.Message(
                $"[gl] plant quad profile meshes={LiveMeshQuads.Count} liveQuads={liveQuads} singleQuadMeshes={singleQuadMeshes} meshes2to64={smallMeshes} maxMeshQuads={maxMeshQuads} uploads={uploads} uploadQuads={uploadQuadTotal} windowS={windowSeconds:F0}");
        }
    }
}
