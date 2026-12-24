using System;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static readonly bool TerrainCellCullingEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_TERRAIN_CELL_CULLING"), "1", StringComparison.Ordinal);

    private static bool IsTerrainCullCandidate(MeshDrawItem item)
    {
        return TerrainCellCullingEnabled
            && TerrainOccupancy.Version > 0
            && (item.TerrainMode == 20 || item.TerrainMode == 26)
            && IsIdentityModel(item);
    }

    private static bool IsIdentityModel(MeshDrawItem item)
    {
        MeshMatrix4 m = item.ModelMValue;
        MeshMatrix4 identity = MeshMatrix4.Identity;
        return m.M00 == identity.M00 && m.M01 == identity.M01 && m.M02 == identity.M02 && m.M03 == identity.M03
            && m.M10 == identity.M10 && m.M11 == identity.M11 && m.M12 == identity.M12 && m.M13 == identity.M13
            && m.M20 == identity.M20 && m.M21 == identity.M21 && m.M22 == identity.M22 && m.M23 == identity.M23
            && m.M30 == identity.M30 && m.M31 == identity.M31 && m.M32 == identity.M32 && m.M33 == identity.M33;
    }

    private static int[] FilterCoveredTerrainIndices(MeshDrawItem item)
    {
        int[] source = item.Indices;
        float[] vertices = item.Vertices;
        if (source.Length == 0 || vertices.Length == 0)
        {
            return null;
        }

        int[] filtered = new int[source.Length];
        int kept = 0;
        int culled = 0;
        int i = 0;
        for (; i + 2 < source.Length; i += 3)
        {
            int a = source[i] * 3;
            int b = source[i + 1] * 3;
            int c = source[i + 2] * 3;
            bool valid = a >= 0 && b >= 0 && c >= 0
                && a + 2 < vertices.Length && b + 2 < vertices.Length && c + 2 < vertices.Length;
            if (valid)
            {
                float centerX = (vertices[a] + vertices[b] + vertices[c]) / 3f;
                float centerZ = (vertices[a + 2] + vertices[b + 2] + vertices[c + 2]) / 3f;
                int cellX = (int)MathF.Floor(centerX);
                int cellZ = (int)MathF.Floor(centerZ);
                if (TerrainOccupancy.IsCovered(cellX, cellZ))
                {
                    culled++;
                    continue;
                }
            }

            filtered[kept++] = source[i];
            filtered[kept++] = source[i + 1];
            filtered[kept++] = source[i + 2];
        }

        for (; i < source.Length; i++)
        {
            filtered[kept++] = source[i];
        }

        if (culled == 0)
        {
            return null;
        }

        PerformanceDiagnostics.RecordTerrainCulledTriangles(culled);
        if (kept == filtered.Length)
        {
            return filtered;
        }

        Array.Resize(ref filtered, kept);
        return filtered;
    }

    private static readonly bool PlantQuadOnlyEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_PLANT_QUAD_ONLY"), "1", StringComparison.Ordinal);

    private static bool IsPlantQuadCandidate(MeshDrawItem item)
    {
        return PlantQuadOnlyEnabled && item.TerrainMode == 35 && item.PlantBatchSlot < 0;
    }

    private static bool plantQuadLogApplied;
    private static bool plantQuadLogRejected;
    private static int plantQuadDiagCount;

    private static int[] TryBuildPlantQuadIndices(MeshDrawItem item, out string rejectReason)
    {
        rejectReason = null;
        float[] vertices = item.Vertices;
        int[] source = item.Indices;
        if (vertices.Length == 0 || source.Length == 0)
        {
            rejectReason = "empty";
            return null;
        }

        int vertexCount = vertices.Length / 3;
        if (vertexCount < 4)
        {
            rejectReason = "few-verts";
            return null;
        }

        if (vertexCount > 512)
        {
            rejectReason = "too-many-verts";
            return null;
        }

        float[] mins = { float.MaxValue, float.MaxValue, float.MaxValue };
        float[] maxs = { float.MinValue, float.MinValue, float.MinValue };
        for (int i = 0; i < vertexCount; i++)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                float value = vertices[i * 3 + axis];
                if (value < mins[axis]) mins[axis] = value;
                if (value > maxs[axis]) maxs[axis] = value;
            }
        }

        float extent0 = maxs[0] - mins[0];
        float extent1 = maxs[1] - mins[1];
        float extent2 = maxs[2] - mins[2];
        if (plantQuadDiagCount < 6)
        {
            plantQuadDiagCount++;
            Engine.Log.Message(
                $"[gl] plant mesh diag #{plantQuadDiagCount} verts={vertexCount} indices={source.Length} extents=({extent0:F3},{extent1:F3},{extent2:F3}) mins=({mins[0]:F3},{mins[1]:F3},{mins[2]:F3}) maxs=({maxs[0]:F3},{maxs[1]:F3},{maxs[2]:F3})");
        }
        int constAxis = extent0 <= extent1 && extent0 <= extent2 ? 0 : extent1 <= extent2 ? 1 : 2;
        float constExtent = constAxis == 0 ? extent0 : constAxis == 1 ? extent1 : extent2;
        if (constExtent > 0.0001f)
        {
            rejectReason = "not-flat";
            return null;
        }

        int axisU = (constAxis + 1) % 3;
        int axisV = (constAxis + 2) % 3;
        float extentU = maxs[axisU] - mins[axisU];
        float extentV = maxs[axisV] - mins[axisV];
        if (extentU <= 0f || extentV <= 0f)
        {
            rejectReason = "degenerate-extent";
            return null;
        }

        int corner00 = -1;
        int corner10 = -1;
        int corner01 = -1;
        int corner11 = -1;
        for (int i = 0; i < vertexCount; i++)
        {
            float u = vertices[i * 3 + axisU];
            float v = vertices[i * 3 + axisV];
            if (u == mins[axisU] && v == mins[axisV]) corner00 = i;
            else if (u == maxs[axisU] && v == mins[axisV]) corner10 = i;
            else if (u == mins[axisU] && v == maxs[axisV]) corner01 = i;
            else if (u == maxs[axisU] && v == maxs[axisV]) corner11 = i;
        }

        if (corner00 < 0 || corner10 < 0 || corner01 < 0 || corner11 < 0)
        {
            rejectReason = "corners-missing";
            return null;
        }

        float[] referenceNormal = null;
        for (int i = 0; i + 2 < source.Length; i += 3)
        {
            int a = source[i] * 3;
            int b = source[i + 1] * 3;
            int c = source[i + 2] * 3;
            if (a < 0 || b < 0 || c < 0 || a + 2 >= vertices.Length || b + 2 >= vertices.Length || c + 2 >= vertices.Length)
            {
                continue;
            }

            float[] normal = TriangleNormal(vertices, a, b, c);
            if (normal[0] != 0f || normal[1] != 0f || normal[2] != 0f)
            {
                referenceNormal = normal;
                break;
            }
        }

        if (referenceNormal is null)
        {
            rejectReason = "winding-zero";
            return null;
        }

        int[] orderA = { corner00, corner10, corner11, corner00, corner11, corner01 };
        float[] normalA = TriangleNormal(vertices, orderA[0] * 3, orderA[1] * 3, orderA[2] * 3);
        float dot = normalA[0] * referenceNormal[0] + normalA[1] * referenceNormal[1] + normalA[2] * referenceNormal[2];
        if (dot == 0f)
        {
            rejectReason = "winding-perpendicular";
            return null;
        }

        return dot > 0f
            ? orderA
            : new[] { corner00, corner11, corner10, corner00, corner01, corner11 };
    }

    private static float[] TriangleNormal(float[] vertices, int a, int b, int c)
    {
        float ux = vertices[b] - vertices[a];
        float uy = vertices[b + 1] - vertices[a + 1];
        float uz = vertices[b + 2] - vertices[a + 2];
        float vx = vertices[c] - vertices[a];
        float vy = vertices[c + 1] - vertices[a + 1];
        float vz = vertices[c + 2] - vertices[a + 2];
        return new[] { uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx };
    }

    private static int[] TryBuildPlantQuadIndicesLogged(MeshDrawItem item)
    {
        int[] quad = TryBuildPlantQuadIndices(item, out string rejectReason);
        if (quad is not null)
        {
            if (!plantQuadLogApplied)
            {
                plantQuadLogApplied = true;
                Engine.Log.Message($"[gl] plant quad-only applied ({item.Indices.Length} -> 6 indices)");
            }

            return quad;
        }

        if (!plantQuadLogRejected)
        {
            plantQuadLogRejected = true;
            Engine.Log.Message($"[gl] plant quad-only skipped first mesh: {rejectReason} verts={item.Vertices.Length / 3} indices={item.Indices.Length}");
        }

        return item.Indices;
    }
}
