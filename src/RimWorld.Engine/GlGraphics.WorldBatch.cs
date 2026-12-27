using System;
using System.Collections.Generic;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private const int WorldBatchMeshIdBase = 0x57424C54;
    private const int WorldBatchMaxSlots = 64;
    private const long WorldBatchFnvOffset = 1469598103934665603L;
    private const long WorldBatchFnvPrime = 1099511628211L;
    private static readonly bool WorldBatchEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BATCH_WORLD"), "off", StringComparison.OrdinalIgnoreCase);

    private readonly struct WorldBatchContent : IEquatable<WorldBatchContent>
    {
        public readonly int TextureId;
        public readonly int CameraPass;
        public readonly int RenderQueue;
        public readonly int Additive;
        public readonly int Glow;
        public readonly bool DepthTest;
        public readonly bool DepthWrite;
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;
        public readonly float UvOffsetX;
        public readonly float UvOffsetY;
        public readonly float UvScaleX;
        public readonly float UvScaleY;
        public readonly float AlphaCutoff;

        public WorldBatchContent(MeshDrawItem item)
        {
            TextureId = item.TextureId;
            CameraPass = item.CameraPass;
            RenderQueue = item.RenderQueue;
            Additive = item.Additive;
            Glow = item.Glow;
            DepthTest = item.DepthTest;
            DepthWrite = item.DepthWrite;
            R = item.R;
            G = item.G;
            B = item.B;
            A = item.A;
            UvOffsetX = item.UvOffsetX;
            UvOffsetY = item.UvOffsetY;
            UvScaleX = item.UvScaleX;
            UvScaleY = item.UvScaleY;
            AlphaCutoff = item.AlphaCutoff;
        }

        public bool Equals(WorldBatchContent other)
        {
            return TextureId == other.TextureId
                && CameraPass == other.CameraPass
                && RenderQueue == other.RenderQueue
                && Additive == other.Additive
                && Glow == other.Glow
                && DepthTest == other.DepthTest
                && DepthWrite == other.DepthWrite
                && R == other.R
                && G == other.G
                && B == other.B
                && A == other.A
                && UvOffsetX == other.UvOffsetX
                && UvOffsetY == other.UvOffsetY
                && UvScaleX == other.UvScaleX
                && UvScaleY == other.UvScaleY
                && AlphaCutoff == other.AlphaCutoff;
        }

        public override bool Equals(object obj)
        {
            return obj is WorldBatchContent other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(TextureId, CameraPass, RenderQueue, R, G, B, A);
        }
    }

    private readonly struct WorldBatchKey : IEquatable<WorldBatchKey>
    {
        public readonly WorldBatchContent Content;
        public readonly MeshMatrix4 Model;
        public readonly MeshMatrix4 ViewProj;
        public readonly MeshMatrix4 WorldToCamera;

        public WorldBatchKey(MeshDrawItem item)
        {
            Content = new WorldBatchContent(item);
            Model = item.ModelMValue;
            ViewProj = item.ViewProjValue;
            WorldToCamera = item.WorldToCameraValue;
        }

        public bool Equals(WorldBatchKey other)
        {
            return Content.Equals(other.Content)
                && SameWorldBatchMatrix(Model, other.Model)
                && SameWorldBatchMatrix(ViewProj, other.ViewProj)
                && SameWorldBatchMatrix(WorldToCamera, other.WorldToCamera);
        }

        public override bool Equals(object obj)
        {
            return obj is WorldBatchKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Content.GetHashCode();
        }
    }

    private readonly struct WorldBatchCacheKey : IEquatable<WorldBatchCacheKey>
    {
        public readonly WorldBatchContent Content;
        public readonly long Signature;

        public WorldBatchCacheKey(WorldBatchContent content, long signature)
        {
            Content = content;
            Signature = signature;
        }

        public bool Equals(WorldBatchCacheKey other)
        {
            return Signature == other.Signature && Content.Equals(other.Content);
        }

        public override bool Equals(object obj)
        {
            return obj is WorldBatchCacheKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Content, Signature);
        }
    }

    private sealed class WorldBatchGroup
    {
        public WorldBatchKey Key;
        public readonly List<MeshDrawItem> Items = new();
        public long Signature;
        public int VertexCount;
        public int IndexCount;
        public bool Merged;
        public MeshDrawItem Batch;
    }

    private sealed class WorldBatchCacheEntry
    {
        public long Signature;
        public int Revision;
        public int VertexCount;
        public int IndexCount;
        public float[] Vertices = Array.Empty<float>();
        public float[] Uvs = Array.Empty<float>();
        public float[] Uvs2 = Array.Empty<float>();
        public float[] Colors = Array.Empty<float>();
        public float[] Normals = Array.Empty<float>();
        public int[] Indices = Array.Empty<int>();
    }

    private readonly Dictionary<WorldBatchCacheKey, int> worldBatchSlots = new();
    private readonly List<WorldBatchCacheEntry> worldBatchCache = new();
    private readonly List<WorldBatchGroup> worldBatchGroups = new();
    private readonly Dictionary<WorldBatchKey, int> worldBatchGroupIndex = new();
    private readonly List<MeshDrawItem> worldBatchRebuild = new();
    private readonly List<MeshDrawItem> worldBatchReleased = new();
    private readonly List<int> worldBatchItemGroups = new();
    private int worldBatchRevisionCounter;
    private int worldBatchSlotCursor;
    private int worldBatchFrames;
    private bool worldBatchLogged;

    private static bool SameWorldBatchMatrix(in MeshMatrix4 left, in MeshMatrix4 right)
    {
        return left.M00 == right.M00 && left.M01 == right.M01 && left.M02 == right.M02 && left.M03 == right.M03
            && left.M10 == right.M10 && left.M11 == right.M11 && left.M12 == right.M12 && left.M13 == right.M13
            && left.M20 == right.M20 && left.M21 == right.M21 && left.M22 == right.M22 && left.M23 == right.M23
            && left.M30 == right.M30 && left.M31 == right.M31 && left.M32 == right.M32 && left.M33 == right.M33;
    }

    private static bool IsWorldBatchCandidate(MeshDrawItem item)
    {
        if (!WorldBatchEnabled
            || item.TerrainMode != 5
            || item.CameraPass != 1
            || item.RenderTargetTextureId >= 0
            || item.InstanceCount != 0
            || item.Additive != 0
            || item.Glow != 0
            || item.RenderQueue != 3510
            || !item.DepthTest
            || item.DepthWrite
            || item.CullMode != MeshDrawItem.CullBack
            || !item.FlipTextureST
            || item.TextureWrapOverrides is not null
            || !string.IsNullOrEmpty(item.KeywordVariant))
        {
            return false;
        }

        if (item.Vertices is null || item.Indices is null || item.Vertices.Length < 9 || item.Indices.Length < 3
            || item.Vertices.Length % 3 != 0 || item.Indices.Length % 3 != 0)
        {
            return false;
        }

        int vertexCount = item.Vertices.Length / 3;
        return item.Uvs is not null && item.Uvs.Length == vertexCount * 3
            && item.Uvs2 is not null && item.Uvs2.Length == vertexCount * 2
            && item.Colors is not null && item.Colors.Length == vertexCount * 4
            && item.Normals is not null && item.Normals.Length == vertexCount * 3;
    }

    private static long HashWorldBatchItem(long signature, MeshDrawItem item)
    {
        signature = (signature ^ item.MeshId) * WorldBatchFnvPrime;
        signature = (signature ^ item.MeshVersion) * WorldBatchFnvPrime;
        signature = (signature ^ item.Vertices.Length) * WorldBatchFnvPrime;
        signature = (signature ^ item.Indices.Length) * WorldBatchFnvPrime;
        signature = (signature ^ item.Uvs.Length) * WorldBatchFnvPrime;
        signature = (signature ^ item.Colors.Length) * WorldBatchFnvPrime;
        return signature;
    }

    private static void FillWorldBatchArrays(WorldBatchCacheEntry entry, WorldBatchGroup group)
    {
        int vertices = group.VertexCount;
        int indices = group.IndexCount;
        if (entry.Vertices.Length != vertices * 3) entry.Vertices = new float[vertices * 3];
        if (entry.Uvs.Length != vertices * 3) entry.Uvs = new float[vertices * 3];
        if (entry.Uvs2.Length != vertices * 2) entry.Uvs2 = new float[vertices * 2];
        if (entry.Colors.Length != vertices * 4) entry.Colors = new float[vertices * 4];
        if (entry.Normals.Length != vertices * 3) entry.Normals = new float[vertices * 3];
        if (entry.Indices.Length != indices) entry.Indices = new int[indices];
        int vertexOffset = 0;
        int indexOffset = 0;
        for (int i = 0; i < group.Items.Count; i++)
        {
            MeshDrawItem item = group.Items[i];
            int itemVertices = item.Vertices.Length / 3;
            int itemIndices = item.Indices.Length;
            Array.Copy(item.Vertices, 0, entry.Vertices, vertexOffset * 3, item.Vertices.Length);
            Array.Copy(item.Uvs, 0, entry.Uvs, vertexOffset * 3, item.Uvs.Length);
            Array.Copy(item.Uvs2, 0, entry.Uvs2, vertexOffset * 2, item.Uvs2.Length);
            Array.Copy(item.Colors, 0, entry.Colors, vertexOffset * 4, item.Colors.Length);
            Array.Copy(item.Normals, 0, entry.Normals, vertexOffset * 3, item.Normals.Length);
            for (int k = 0; k < itemIndices; k++)
            {
                entry.Indices[indexOffset + k] = item.Indices[k] + vertexOffset;
            }

            vertexOffset += itemVertices;
            indexOffset += itemIndices;
        }
    }

    private void ProcessWorldBatchRun(List<MeshDrawItem> items, int start, int end, ref int sources, ref int batches)
    {
        worldBatchGroupIndex.Clear();
        worldBatchItemGroups.Clear();
        int groupCount = 0;
        for (int i = start; i < end; i++)
        {
            MeshDrawItem item = items[i];
            WorldBatchKey key = new WorldBatchKey(item);
            if (!worldBatchGroupIndex.TryGetValue(key, out int groupIndex))
            {
                if (groupCount == worldBatchGroups.Count)
                {
                    worldBatchGroups.Add(new WorldBatchGroup());
                }

                groupIndex = groupCount++;
                WorldBatchGroup fresh = worldBatchGroups[groupIndex];
                fresh.Key = key;
                fresh.Items.Clear();
                fresh.Signature = WorldBatchFnvOffset;
                fresh.VertexCount = 0;
                fresh.IndexCount = 0;
                fresh.Merged = false;
                fresh.Batch = null;
                worldBatchGroupIndex[key] = groupIndex;
            }

            worldBatchItemGroups.Add(groupIndex);
            WorldBatchGroup group = worldBatchGroups[groupIndex];
            group.Items.Add(item);
            group.VertexCount += item.Vertices.Length / 3;
            group.IndexCount += item.Indices.Length;
            group.Signature = HashWorldBatchItem(group.Signature, item);
        }

        for (int g = 0; g < groupCount; g++)
        {
            WorldBatchGroup group = worldBatchGroups[g];
            if (group.Items.Count < 2)
            {
                continue;
            }

            WorldBatchCacheKey cacheKey = new WorldBatchCacheKey(group.Key.Content, group.Signature);
            if (!worldBatchSlots.TryGetValue(cacheKey, out int slot))
            {
                if (worldBatchSlotCursor >= WorldBatchMaxSlots)
                {
                    continue;
                }

                if (worldBatchSlotCursor == worldBatchCache.Count)
                {
                    worldBatchCache.Add(new WorldBatchCacheEntry());
                }

                slot = worldBatchSlotCursor++;
                worldBatchSlots[cacheKey] = slot;
            }

            WorldBatchCacheEntry entry = worldBatchCache[slot];
            if (entry.Revision == 0
                || entry.Signature != group.Signature
                || entry.VertexCount != group.VertexCount
                || entry.IndexCount != group.IndexCount)
            {
                FillWorldBatchArrays(entry, group);
                entry.Signature = group.Signature;
                entry.VertexCount = group.VertexCount;
                entry.IndexCount = group.IndexCount;
                entry.Revision = ++worldBatchRevisionCounter;
            }

            MeshDrawItem batch = group.Items[0];
            batch.WorldBatchSlot = slot;
            batch.MeshId = WorldBatchMeshIdBase + slot;
            batch.MeshVersion = entry.Revision;
            batch.Vertices = entry.Vertices;
            batch.Uvs = entry.Uvs;
            batch.Uvs2 = entry.Uvs2;
            batch.Colors = entry.Colors;
            batch.Normals = entry.Normals;
            batch.Indices = entry.Indices;
            group.Merged = true;
            group.Batch = batch;
            batches++;
            sources += group.Items.Count;
        }

        for (int i = start; i < end; i++)
        {
            MeshDrawItem item = items[i];
            int groupIndex = worldBatchItemGroups[i - start];
            WorldBatchGroup group = worldBatchGroups[groupIndex];
            if (group.Merged)
            {
                if (ReferenceEquals(item, group.Batch))
                {
                    worldBatchRebuild.Add(group.Batch);
                }
                else
                {
                    worldBatchReleased.Add(item);
                }

                continue;
            }

            worldBatchRebuild.Add(item);
        }
    }

    private void ApplyWorldBatch(List<MeshDrawItem> items)
    {
        if (!WorldBatchEnabled || items.Count < 2)
        {
            return;
        }

        if (worldBatchSlotCursor >= WorldBatchMaxSlots)
        {
            worldBatchSlots.Clear();
            worldBatchSlotCursor = 0;
        }

        int itemsBefore = items.Count;
        int sources = 0;
        int batches = 0;
        worldBatchRebuild.Clear();
        worldBatchReleased.Clear();
        int index = 0;
        while (index < items.Count)
        {
            if (!IsWorldBatchCandidate(items[index]))
            {
                worldBatchRebuild.Add(items[index]);
                index++;
                continue;
            }

            int start = index;
            while (index < items.Count && IsWorldBatchCandidate(items[index]))
            {
                index++;
            }

            ProcessWorldBatchRun(items, start, index, ref sources, ref batches);
        }

        if (worldBatchReleased.Count > 0)
        {
            EngineMeshQueue.Return(worldBatchReleased);
        }

        items.Clear();
        items.AddRange(worldBatchRebuild);
        worldBatchFrames++;
        if (!worldBatchLogged && batches > 0)
        {
            worldBatchLogged = true;
            Engine.Log.Message($"[gl] world batch on: items {itemsBefore}->{items.Count} sources={sources} batches={batches} frames={worldBatchFrames}");
        }
    }
}
