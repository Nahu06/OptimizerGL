using System;
using System.Collections.Generic;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private sealed class BakeGroupState
    {
        public int TargetId;
        public int TerrainModeA;
        public int TerrainModeB;
        public int QuadMode;
        public bool Registered;
        public bool HasBake;
        public long Signature;
        public int Revision;
        public int LogCount;
        public int Size;
    }

    private static readonly bool TerrainBakeEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BAKE_TERRAIN"), "off", StringComparison.OrdinalIgnoreCase);
    private readonly List<MeshDrawItem> terrainBakeReturnScratch = new();
    private readonly BakeGroupState terrainBakeGroup = new() { TargetId = 0x54455242, TerrainModeA = 20, TerrainModeB = 26, QuadMode = 6 };

    private static bool MatchesBakeMode(BakeGroupState group, int terrainMode)
    {
        return terrainMode == group.TerrainModeA || terrainMode == group.TerrainModeB;
    }

    private static bool IsBakeItem(BakeGroupState group, MeshDrawItem item)
    {
        return MatchesBakeMode(group, item.TerrainMode)
            && item.CameraPass == 2
            && item.RenderTargetTextureId < 0
            && item.Glow == 0
            && item.InstanceCount == 0
            && item.Additive == 0
            && item.Indices is not null && item.Indices.Length > 0
            && item.Vertices is not null && item.Vertices.Length >= 9
            && IsIdentityModel(item);
    }

    private void ApplyTerrainBake(List<MeshDrawItem> items)
    {
        bool hasMapPass = false;
        bool hasWorldBatch = false;
        for (int i = 0; i < items.Count; i++)
        {
            MeshDrawItem item = items[i];
            if (item.CameraPass == 2)
            {
                hasMapPass = true;
            }
            else if (item.CameraPass == 1 && item.TerrainMode == 5)
            {
                hasWorldBatch = true;
            }
        }

        if (hasMapPass)
        {
            if (TerrainBakeEnabled)
            {
                if (BakeTilesEnabled)
                {
                    ApplyTerrainTileBake(items);
                }
                else
                {
                    ApplyBakeGroup(items, terrainBakeGroup);
                }
            }

            ApplyFogBake(items);
            if (LightOverlayBakeEnabled)
            {
                if (BakeTilesEnabled)
                {
                    ApplyLightOverlayTileBake(items);
                }
                else
                {
                    ApplyLightOverlayBake(items);
                }
            }

            ApplyPlantBatch(items);
        }

        if (hasWorldBatch)
        {
            ApplyWorldBatch(items);
        }
    }

    private void ApplyBakeGroup(List<MeshDrawItem> items, BakeGroupState group)
    {
        int first = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].TextureId == group.TargetId && items[i].TerrainMode == group.QuadMode)
            {
                items.RemoveAt(i);
                i--;
                continue;
            }

            if (first < 0 && IsBakeItem(group, items[i]))
            {
                first = i;
            }
        }

        if (first < 0)
        {
            return;
        }

        MeshDrawItem baseItem = items[first];
        int last = first;
        while (last + 1 < items.Count)
        {
            MeshDrawItem next = items[last + 1];
            if (!IsBakeItem(group, next)
                || next.CameraPass != baseItem.CameraPass
                || next.DepthTest != baseItem.DepthTest
                || next.DepthWrite != baseItem.DepthWrite)
            {
                break;
            }

            last++;
        }

        int runLength = last - first + 1;
        if (runLength < 4)
        {
            return;
        }

        float minX = float.MaxValue;
        float minZ = float.MaxValue;
        float maxX = float.MinValue;
        float maxZ = float.MinValue;
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        long signature = 1469598103934665603L;
        for (int i = first; i <= last; i++)
        {
            MeshDrawItem item = items[i];
            float[] vertices = item.Vertices;
            for (int v = 0; v + 2 < vertices.Length; v += 3)
            {
                float x = vertices[v];
                float y = vertices[v + 1];
                float z = vertices[v + 2];
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
            }

            signature = (signature ^ item.MeshId) * 1099511628211L;
            signature = (signature ^ item.MeshVersion) * 1099511628211L;
            signature = (signature ^ item.Vertices.Length) * 1099511628211L;
            signature = (signature ^ item.Indices.Length) * 1099511628211L;
            signature = (signature ^ BitConverter.SingleToInt32Bits(vertices[0])) * 1099511628211L;
            signature = (signature ^ BitConverter.SingleToInt32Bits(vertices[vertices.Length - 1])) * 1099511628211L;
        }

        if (maxX - minX < 1f || maxZ - minZ < 1f)
        {
            return;
        }

        signature = (signature ^ BitConverter.SingleToInt32Bits(minX)) * 1099511628211L;
        signature = (signature ^ BitConverter.SingleToInt32Bits(maxX)) * 1099511628211L;
        signature = (signature ^ BitConverter.SingleToInt32Bits(minZ)) * 1099511628211L;
        signature = (signature ^ BitConverter.SingleToInt32Bits(maxZ)) * 1099511628211L;
        signature = (signature ^ group.TargetId) * 1099511628211L;

        if (group.Size <= 0)
        {
            int requested = 2048;
            if (int.TryParse(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BAKE_TERRAIN_SIZE"), out int parsed)
                && parsed >= 512 && parsed <= 8192)
            {
                requested = parsed;
            }

            group.Size = requested;
        }

        bool needsBake = !group.HasBake || signature != group.Signature;
        if (needsBake)
        {
            if (!group.Registered)
            {
                Engine.RegisterTexture(group.TargetId, group.Size, group.Size, new byte[group.Size * group.Size * 4], false, true);
                group.Registered = true;
            }

            float sx = 2f / (maxX - minX);
            float tx = -(maxX + minX) / (maxX - minX);
            float sz = 2f / (maxZ - minZ);
            float tz = -(maxZ + minZ) / (maxZ - minZ);
            var ortho = new MeshMatrix4(
                sx, 0f, 0f, tx,
                0f, 0f, sz, tz,
                0f, 0f, 0f, 0f,
                0f, 0f, 0f, 1f);
            group.Revision++;
            MeshDrawItem quad = CreateBakeQuad(group, baseItem, minX, minZ, maxX, maxZ, minY);
            for (int i = first; i <= last; i++)
            {
                MeshDrawItem item = items[i];
                item.RenderTargetTextureId = group.TargetId;
                item.RenderTargetIsFloat = false;
                item.DepthTest = false;
                item.DepthWrite = false;
                item.ViewProjValue = ortho;
            }

            items.Insert(last + 1, quad);
            group.HasBake = true;
            group.Signature = signature;
            if (group.LogCount++ < 6)
            {
                Engine.Log.Message($"[gl] bake {group.TargetId:X} rev {group.Revision}: run={runLength} queue={baseItem.RenderQueue} bounds=({minX:F1},{minZ:F1})-({maxX:F1},{maxZ:F1}) y=[{minY:F2},{maxY:F2}] size={group.Size}");
            }

            return;
        }

        MeshDrawItem cachedQuad = CreateBakeQuad(group, baseItem, minX, minZ, maxX, maxZ, minY);
        terrainBakeReturnScratch.Clear();
        for (int i = first; i <= last; i++)
        {
            terrainBakeReturnScratch.Add(items[i]);
        }

        items.RemoveRange(first, runLength);
        items.Insert(first, cachedQuad);
        EngineMeshQueue.Return(terrainBakeReturnScratch);
    }

    private MeshDrawItem CreateBakeQuad(BakeGroupState group, MeshDrawItem baseItem, float minX, float minZ, float maxX, float maxZ, float y)
    {
        MeshDrawItem quad = EngineMeshQueue.Rent();
        quad.MeshId = group.TargetId ^ 0x51;
        quad.MeshVersion = group.Revision;
        quad.Vertices = new[] { minX, y, minZ, maxX, y, minZ, maxX, y, maxZ, minX, y, maxZ };
        quad.Uvs = new[] { 0f, 0f, 0f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, 1f, 0f };
        quad.Indices = new[] { 0, 1, 2, 0, 2, 3 };
        quad.Colors = Array.Empty<float>();
        quad.Normals = Array.Empty<float>();
        quad.Uvs2 = Array.Empty<float>();
        quad.TextureId = group.TargetId;
        quad.TerrainMode = group.QuadMode;
        quad.CullMode = MeshDrawItem.CullNone;
        quad.CameraPass = baseItem.CameraPass;
        quad.RenderQueue = baseItem.RenderQueue;
        quad.DepthTest = baseItem.DepthTest;
        quad.DepthWrite = baseItem.DepthWrite;
        quad.ViewProjValue = baseItem.ViewProjValue;
        quad.WorldToCameraValue = baseItem.WorldToCameraValue;
        quad.CameraPositionX = baseItem.CameraPositionX;
        quad.CameraPositionY = baseItem.CameraPositionY;
        quad.CameraPositionZ = baseItem.CameraPositionZ;
        quad.SunDirectionX = baseItem.SunDirectionX;
        quad.SunDirectionY = baseItem.SunDirectionY;
        quad.SunDirectionZ = baseItem.SunDirectionZ;
        quad.CameraScreenWidth = baseItem.CameraScreenWidth;
        quad.CameraScreenHeight = baseItem.CameraScreenHeight;
        quad.R = 1f;
        quad.G = 1f;
        quad.B = 1f;
        quad.A = 1f;
        quad.RenderTargetTextureId = -1;
        return quad;
    }
}
