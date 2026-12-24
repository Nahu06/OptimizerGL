using System.Runtime.CompilerServices;

namespace UnityEngine;

internal sealed class MeshRaycastData
{
    private static readonly bool GridEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_RAYCAST_GRID"), "1", StringComparison.Ordinal);
    private static readonly ConditionalWeakTable<Mesh, MeshRaycastData> Cache = new();

    private int version = -1;
    private float[] positions = Array.Empty<float>();
    private int[] indices = Array.Empty<int>();
    private Vector3 min;
    private Vector3 max;
    private bool hasGrid;
    private int resX;
    private int resY;
    private int resZ;
    private float cellX;
    private float cellY;
    private float cellZ;
    private int[] cellStart = Array.Empty<int>();
    private int[] cellTriangles = Array.Empty<int>();

    public static MeshRaycastData For(Mesh mesh)
    {
        MeshRaycastData data = Cache.GetValue(mesh, static m => new MeshRaycastData());
        data.Update(mesh);
        return data;
    }

    private void Update(Mesh mesh)
    {
        if (version == mesh.Version && positions.Length > 0)
        {
            return;
        }

        mesh.GetPackedArrays(out positions, out _, out _, out _, out _, out indices);
        version = mesh.Version;
        Build();
    }

    private void Build()
    {
        hasGrid = false;
        cellStart = Array.Empty<int>();
        cellTriangles = Array.Empty<int>();
        int triangleCount = indices.Length / 3;
        if (positions.Length < 9 || triangleCount == 0)
        {
            return;
        }

        min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i + 2 < positions.Length; i += 3)
        {
            float x = positions[i];
            float y = positions[i + 1];
            float z = positions[i + 2];
            if (x < min.x) min.x = x;
            if (y < min.y) min.y = y;
            if (z < min.z) min.z = z;
            if (x > max.x) max.x = x;
            if (y > max.y) max.y = y;
            if (z > max.z) max.z = z;
        }

        if (!GridEnabled || triangleCount < 64)
        {
            return;
        }

        Vector3 extent = max - min;
        float maxExtent = MathF.Max(extent.x, MathF.Max(extent.y, extent.z));
        if (maxExtent <= 1e-6f)
        {
            return;
        }

        int resolution = (int)MathF.Ceiling(MathF.Sqrt(triangleCount / 32f));
        resolution = Math.Clamp(resolution, 2, 32);
        resX = Math.Max(1, (int)MathF.Round(resolution * extent.x / maxExtent));
        resY = Math.Max(1, (int)MathF.Round(resolution * extent.y / maxExtent));
        resZ = Math.Max(1, (int)MathF.Round(resolution * extent.z / maxExtent));
        cellX = extent.x > 1e-6f ? extent.x / resX : 1f;
        cellY = extent.y > 1e-6f ? extent.y / resY : 1f;
        cellZ = extent.z > 1e-6f ? extent.z / resZ : 1f;
        int cellCount = resX * resY * resZ;
        if (cellCount <= 0 || cellCount > 65536)
        {
            return;
        }

        int[] counts = new int[cellCount];
        for (int tri = 0; tri < triangleCount; tri++)
        {
            TriangleCellRange(tri, out int x0, out int y0, out int z0, out int x1, out int y1, out int z1);
            for (int z = z0; z <= z1; z++)
            {
                int zOffset = z * resX * resY;
                for (int y = y0; y <= y1; y++)
                {
                    int rowOffset = zOffset + y * resX;
                    for (int x = x0; x <= x1; x++)
                    {
                        counts[rowOffset + x]++;
                    }
                }
            }
        }

        cellStart = new int[cellCount + 1];
        int total = 0;
        for (int i = 0; i < cellCount; i++)
        {
            cellStart[i] = total;
            total += counts[i];
        }

        cellStart[cellCount] = total;
        if (total == 0)
        {
            return;
        }

        cellTriangles = new int[total];
        Array.Copy(cellStart, counts, cellCount);
        for (int tri = 0; tri < triangleCount; tri++)
        {
            TriangleCellRange(tri, out int x0, out int y0, out int z0, out int x1, out int y1, out int z1);
            for (int z = z0; z <= z1; z++)
            {
                int zOffset = z * resX * resY;
                for (int y = y0; y <= y1; y++)
                {
                    int rowOffset = zOffset + y * resX;
                    for (int x = x0; x <= x1; x++)
                    {
                        int cell = rowOffset + x;
                        cellTriangles[counts[cell]++] = tri;
                    }
                }
            }
        }

        hasGrid = true;
    }

    private void TriangleCellRange(int tri, out int x0, out int y0, out int z0, out int x1, out int y1, out int z1)
    {
        int baseIndex = tri * 3;
        int i0 = indices[baseIndex] * 3;
        int i1 = indices[baseIndex + 1] * 3;
        int i2 = indices[baseIndex + 2] * 3;
        if ((uint)i0 + 2 >= (uint)positions.Length || (uint)i1 + 2 >= (uint)positions.Length || (uint)i2 + 2 >= (uint)positions.Length)
        {
            x0 = y0 = z0 = x1 = y1 = z1 = 0;
            return;
        }

        float minX = MathF.Min(positions[i0], MathF.Min(positions[i1], positions[i2]));
        float minY = MathF.Min(positions[i0 + 1], MathF.Min(positions[i1 + 1], positions[i2 + 1]));
        float minZ = MathF.Min(positions[i0 + 2], MathF.Min(positions[i1 + 2], positions[i2 + 2]));
        float maxX = MathF.Max(positions[i0], MathF.Max(positions[i1], positions[i2]));
        float maxY = MathF.Max(positions[i0 + 1], MathF.Max(positions[i1 + 1], positions[i2 + 1]));
        float maxZ = MathF.Max(positions[i0 + 2], MathF.Max(positions[i1 + 2], positions[i2 + 2]));
        x0 = CellIndex(minX - min.x, cellX, resX);
        y0 = CellIndex(minY - min.y, cellY, resY);
        z0 = CellIndex(minZ - min.z, cellZ, resZ);
        x1 = CellIndex(maxX - min.x, cellX, resX);
        y1 = CellIndex(maxY - min.y, cellY, resY);
        z1 = CellIndex(maxZ - min.z, cellZ, resZ);
    }

    private static int CellIndex(float offset, float cellSize, int resolution)
    {
        int index = (int)MathF.Floor(offset / cellSize);
        return Math.Clamp(index, 0, resolution - 1);
    }

    public bool Raycast(Vector3 localOrigin, Vector3 localDir, Vector3 rayOrigin, Matrix4x4 localToWorld,
        ref float bestWorldDist, ref MeshCollider bestCollider, ref int bestTriangle, ref Vector3 bestWorldPoint, MeshCollider collider)
    {
        int triangleCount = indices.Length / 3;
        if (triangleCount == 0)
        {
            return false;
        }

        bool hit = false;
        if (!hasGrid)
        {
            for (int tri = 0; tri < triangleCount; tri++)
            {
                if (TestTriangle(tri, localOrigin, localDir, rayOrigin, localToWorld, ref bestWorldDist, ref bestTriangle, ref bestWorldPoint))
                {
                    bestCollider = collider;
                    hit = true;
                }
            }

            return hit;
        }

        if (!Physics.RayIntersectsBox(localOrigin, localDir, min, max, out float enter, out float exit) || exit < 0f)
        {
            return false;
        }

        float t = MathF.Max(0f, enter);
        Vector3 start = localOrigin + localDir * t;
        int cx = Math.Clamp((int)MathF.Floor((start.x - min.x) / cellX), 0, resX - 1);
        int cy = Math.Clamp((int)MathF.Floor((start.y - min.y) / cellY), 0, resY - 1);
        int cz = Math.Clamp((int)MathF.Floor((start.z - min.z) / cellZ), 0, resZ - 1);
        int stepX = localDir.x > 0f ? 1 : localDir.x < 0f ? -1 : 0;
        int stepY = localDir.y > 0f ? 1 : localDir.y < 0f ? -1 : 0;
        int stepZ = localDir.z > 0f ? 1 : localDir.z < 0f ? -1 : 0;
        float tDeltaX = stepX != 0 ? MathF.Abs(cellX / localDir.x) : float.PositiveInfinity;
        float tDeltaY = stepY != 0 ? MathF.Abs(cellY / localDir.y) : float.PositiveInfinity;
        float tDeltaZ = stepZ != 0 ? MathF.Abs(cellZ / localDir.z) : float.PositiveInfinity;
        float tMaxX = NextBoundary(stepX, cx, min.x, cellX, localDir.x, localOrigin.x, t);
        float tMaxY = NextBoundary(stepY, cy, min.y, cellY, localDir.y, localOrigin.y, t);
        float tMaxZ = NextBoundary(stepZ, cz, min.z, cellZ, localDir.z, localOrigin.z, t);
        int plane = resX * resY;
        while (t <= exit + 1e-4f)
        {
            int cell = cz * plane + cy * resX + cx;
            int startIndex = cellStart[cell];
            int endIndex = cellStart[cell + 1];
            for (int k = startIndex; k < endIndex; k++)
            {
                int tri = cellTriangles[k];
                if (TestTriangle(tri, localOrigin, localDir, rayOrigin, localToWorld, ref bestWorldDist, ref bestTriangle, ref bestWorldPoint))
                {
                    bestCollider = collider;
                    hit = true;
                }
            }

            if (tMaxX <= tMaxY && tMaxX <= tMaxZ)
            {
                if (stepX == 0) break;
                t = tMaxX;
                tMaxX += tDeltaX;
                cx += stepX;
                if ((uint)cx >= (uint)resX) break;
            }
            else if (tMaxY <= tMaxZ)
            {
                if (stepY == 0) break;
                t = tMaxY;
                tMaxY += tDeltaY;
                cy += stepY;
                if ((uint)cy >= (uint)resY) break;
            }
            else
            {
                if (stepZ == 0) break;
                t = tMaxZ;
                tMaxZ += tDeltaZ;
                cz += stepZ;
                if ((uint)cz >= (uint)resZ) break;
            }
        }

        return hit;
    }

    private static float NextBoundary(int step, int cell, float minBound, float cellSize, float dir, float origin, float fallback)
    {
        if (step == 0)
        {
            return float.PositiveInfinity;
        }

        float boundary = step > 0 ? minBound + (cell + 1) * cellSize : minBound + cell * cellSize;
        return (boundary - origin) / dir;
    }

    private bool TestTriangle(int tri, Vector3 localOrigin, Vector3 localDir, Vector3 rayOrigin, Matrix4x4 localToWorld,
        ref float bestWorldDist, ref int bestTriangle, ref Vector3 bestWorldPoint)
    {
        int baseIndex = tri * 3;
        int i0 = indices[baseIndex] * 3;
        int i1 = indices[baseIndex + 1] * 3;
        int i2 = indices[baseIndex + 2] * 3;
        if ((uint)i0 + 2 >= (uint)positions.Length || (uint)i1 + 2 >= (uint)positions.Length || (uint)i2 + 2 >= (uint)positions.Length)
        {
            return false;
        }

        Vector3 v0 = new Vector3(positions[i0], positions[i0 + 1], positions[i0 + 2]);
        Vector3 v1 = new Vector3(positions[i1], positions[i1 + 1], positions[i1 + 2]);
        Vector3 v2 = new Vector3(positions[i2], positions[i2 + 1], positions[i2 + 2]);
        if (!Physics.RayIntersectsTriangle(localOrigin, localDir, v0, v1, v2, out float localT))
        {
            return false;
        }

        Vector3 worldHit = localToWorld.MultiplyPoint3x4(localOrigin + localDir * localT);
        float worldDist = (worldHit - rayOrigin).magnitude;
        if (worldDist <= bestWorldDist)
        {
            bestWorldDist = worldDist;
            bestTriangle = tri;
            bestWorldPoint = worldHit;
            return true;
        }

        return false;
    }

}
