using System;
using System.Collections.Generic;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private const int PlantBatchMaxSlots = 1024;
    private const int PlantBatchMeshIdBase = 0x50424E48;
    private const long PlantBatchFnvOffset = 1469598103934665603L;
    private const long PlantBatchFnvPrime = 1099511628211L;

    private static readonly bool PlantBatchEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BATCH_PLANTS"), "off", StringComparison.OrdinalIgnoreCase);

    private readonly struct PlantBatchKey : IEquatable<PlantBatchKey>
    {
        public readonly int TextureId;
        public readonly float UvOffsetX;
        public readonly float UvOffsetY;
        public readonly float UvScaleX;
        public readonly float UvScaleY;
        public readonly float AlphaCutoff;
        public readonly float SwayHead;
        public readonly float PlantWindSway;
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;
        public readonly int FallVariant;
        public readonly int FallDestinationTexId;
        public readonly float FallBehaviorEnabled;
        public readonly float FallIntensity;
        public readonly float FallGlobalControls;
        public readonly float FallColorSourceR;
        public readonly float FallColorSourceG;
        public readonly float FallColorSourceB;
        public readonly float FallTransitionRangeX;
        public readonly float FallTransitionRangeY;
        public readonly float FallSourceR;
        public readonly float FallSourceG;
        public readonly float FallSourceB;
        public readonly float FallDestinationR;
        public readonly float FallDestinationG;
        public readonly float FallDestinationB;
        public readonly float FallRangeX;
        public readonly float FallRangeY;
        public readonly int CameraPass;
        public readonly int RenderQueue;
        public readonly bool DepthTest;
        public readonly bool DepthWrite;
        public readonly int Ordinal;

        public PlantBatchKey(int textureId, float uvOffsetX, float uvOffsetY, float uvScaleX, float uvScaleY,
            float alphaCutoff, float swayHead, float plantWindSway, float r, float g, float b, float a,
            int fallVariant, int fallDestinationTexId, float fallBehaviorEnabled, float fallIntensity, float fallGlobalControls,
            float fallColorSourceR, float fallColorSourceG, float fallColorSourceB,
            float fallTransitionRangeX, float fallTransitionRangeY,
            float fallSourceR, float fallSourceG, float fallSourceB,
            float fallDestinationR, float fallDestinationG, float fallDestinationB,
            float fallRangeX, float fallRangeY,
            int cameraPass, int renderQueue, bool depthTest, bool depthWrite, int ordinal)
        {
            TextureId = textureId;
            UvOffsetX = uvOffsetX;
            UvOffsetY = uvOffsetY;
            UvScaleX = uvScaleX;
            UvScaleY = uvScaleY;
            AlphaCutoff = alphaCutoff;
            SwayHead = swayHead;
            PlantWindSway = plantWindSway;
            R = r;
            G = g;
            B = b;
            A = a;
            FallVariant = fallVariant;
            FallDestinationTexId = fallDestinationTexId;
            FallBehaviorEnabled = fallBehaviorEnabled;
            FallIntensity = fallIntensity;
            FallGlobalControls = fallGlobalControls;
            FallColorSourceR = fallColorSourceR;
            FallColorSourceG = fallColorSourceG;
            FallColorSourceB = fallColorSourceB;
            FallTransitionRangeX = fallTransitionRangeX;
            FallTransitionRangeY = fallTransitionRangeY;
            FallSourceR = fallSourceR;
            FallSourceG = fallSourceG;
            FallSourceB = fallSourceB;
            FallDestinationR = fallDestinationR;
            FallDestinationG = fallDestinationG;
            FallDestinationB = fallDestinationB;
            FallRangeX = fallRangeX;
            FallRangeY = fallRangeY;
            CameraPass = cameraPass;
            RenderQueue = renderQueue;
            DepthTest = depthTest;
            DepthWrite = depthWrite;
            Ordinal = ordinal;
        }

        public PlantBatchKey WithOrdinal(int ordinal)
        {
            return new PlantBatchKey(TextureId, UvOffsetX, UvOffsetY, UvScaleX, UvScaleY,
                AlphaCutoff, SwayHead, PlantWindSway, R, G, B, A,
                FallVariant, FallDestinationTexId, FallBehaviorEnabled, FallIntensity, FallGlobalControls,
                FallColorSourceR, FallColorSourceG, FallColorSourceB, FallTransitionRangeX, FallTransitionRangeY,
                FallSourceR, FallSourceG, FallSourceB, FallDestinationR, FallDestinationG, FallDestinationB,
                FallRangeX, FallRangeY,
                CameraPass, RenderQueue, DepthTest, DepthWrite, ordinal);
        }

        public bool Equals(PlantBatchKey other)
        {
            return TextureId == other.TextureId
                && UvOffsetX == other.UvOffsetX
                && UvOffsetY == other.UvOffsetY
                && UvScaleX == other.UvScaleX
                && UvScaleY == other.UvScaleY
                && AlphaCutoff == other.AlphaCutoff
                && SwayHead == other.SwayHead
                && PlantWindSway == other.PlantWindSway
                && R == other.R
                && G == other.G
                && B == other.B
                && A == other.A
                && FallVariant == other.FallVariant
                && FallDestinationTexId == other.FallDestinationTexId
                && FallBehaviorEnabled == other.FallBehaviorEnabled
                && FallIntensity == other.FallIntensity
                && FallGlobalControls == other.FallGlobalControls
                && FallColorSourceR == other.FallColorSourceR
                && FallColorSourceG == other.FallColorSourceG
                && FallColorSourceB == other.FallColorSourceB
                && FallTransitionRangeX == other.FallTransitionRangeX
                && FallTransitionRangeY == other.FallTransitionRangeY
                && FallSourceR == other.FallSourceR
                && FallSourceG == other.FallSourceG
                && FallSourceB == other.FallSourceB
                && FallDestinationR == other.FallDestinationR
                && FallDestinationG == other.FallDestinationG
                && FallDestinationB == other.FallDestinationB
                && FallRangeX == other.FallRangeX
                && FallRangeY == other.FallRangeY
                && CameraPass == other.CameraPass
                && RenderQueue == other.RenderQueue
                && DepthTest == other.DepthTest
                && DepthWrite == other.DepthWrite
                && Ordinal == other.Ordinal;
        }

        public override bool Equals(object obj)
        {
            return obj is PlantBatchKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(TextureId);
            hash.Add(UvOffsetX);
            hash.Add(UvOffsetY);
            hash.Add(UvScaleX);
            hash.Add(UvScaleY);
            hash.Add(AlphaCutoff);
            hash.Add(SwayHead);
            hash.Add(PlantWindSway);
            hash.Add(R);
            hash.Add(G);
            hash.Add(B);
            hash.Add(A);
            hash.Add(FallVariant);
            hash.Add(FallDestinationTexId);
            hash.Add(FallBehaviorEnabled);
            hash.Add(FallIntensity);
            hash.Add(FallGlobalControls);
            hash.Add(FallColorSourceR);
            hash.Add(FallColorSourceG);
            hash.Add(FallColorSourceB);
            hash.Add(FallTransitionRangeX);
            hash.Add(FallTransitionRangeY);
            hash.Add(FallSourceR);
            hash.Add(FallSourceG);
            hash.Add(FallSourceB);
            hash.Add(FallDestinationR);
            hash.Add(FallDestinationG);
            hash.Add(FallDestinationB);
            hash.Add(FallRangeX);
            hash.Add(FallRangeY);
            hash.Add(CameraPass);
            hash.Add(RenderQueue);
            hash.Add(DepthTest);
            hash.Add(DepthWrite);
            hash.Add(Ordinal);
            return hash.ToHashCode();
        }
    }

    private readonly struct PlantBatchSlotKey : IEquatable<PlantBatchSlotKey>
    {
        public readonly int TextureId;
        public readonly int FallVariant;
        public readonly int CameraPass;
        public readonly int RenderQueue;
        public readonly bool DepthTest;
        public readonly bool DepthWrite;
        public readonly int Ordinal;

        public PlantBatchSlotKey(int textureId, int fallVariant, int cameraPass, int renderQueue, bool depthTest, bool depthWrite, int ordinal)
        {
            TextureId = textureId;
            FallVariant = fallVariant;
            CameraPass = cameraPass;
            RenderQueue = renderQueue;
            DepthTest = depthTest;
            DepthWrite = depthWrite;
            Ordinal = ordinal;
        }

        public PlantBatchSlotKey WithOrdinal(int ordinal)
        {
            return new PlantBatchSlotKey(TextureId, FallVariant, CameraPass, RenderQueue, DepthTest, DepthWrite, ordinal);
        }

        public bool Equals(PlantBatchSlotKey other)
        {
            return TextureId == other.TextureId
                && FallVariant == other.FallVariant
                && CameraPass == other.CameraPass
                && RenderQueue == other.RenderQueue
                && DepthTest == other.DepthTest
                && DepthWrite == other.DepthWrite
                && Ordinal == other.Ordinal;
        }

        public override bool Equals(object obj)
        {
            return obj is PlantBatchSlotKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(TextureId, FallVariant, CameraPass, RenderQueue, DepthTest, DepthWrite, Ordinal);
        }
    }

    private sealed class PlantBatchGroup
    {
        public PlantBatchKey Key;
        public readonly List<MeshDrawItem> Items = new();
        public long Signature;
        public int VertexCount;
        public int IndexCount;
        public bool Merged;
        public MeshDrawItem Batch;
    }

    private sealed class PlantBatchCacheEntry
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

    private readonly Dictionary<PlantBatchSlotKey, int> plantBatchSlots = new();
    private readonly List<PlantBatchCacheEntry> plantBatchCache = new();
    private readonly List<PlantBatchGroup> plantBatchGroups = new();
    private readonly Dictionary<PlantBatchKey, int> plantBatchGroupIndex = new();
    private readonly Dictionary<PlantBatchSlotKey, int> plantBatchOrdinals = new();
    private readonly List<MeshDrawItem> plantBatchRebuild = new();
    private readonly List<MeshDrawItem> plantBatchReleased = new();
    private int plantBatchRevisionCounter;
    private int plantBatchFrames;
    private bool plantBatchDiagnosticLogged;
    private int plantBatchLastItemsBefore;
    private int plantBatchLastItemsAfter;
    private int plantBatchLastCandidates;
    private int plantBatchLastSources;
    private int plantBatchLastBatches;
    private int plantBatchLastSegments;
    private int plantBatchLastGroups;
    private int plantBatchLastMaxGroup;
    private int plantBatchLastCacheHits;
    private int plantBatchLastCacheMisses;
    private int plantBatchLastVertices;
    private int plantBatchLastIndices;

    private bool IsPlantBatchCandidate(MeshDrawItem item)
    {
        if (item.TerrainMode != 35
            || item.CameraPass != 2
            || item.RenderTargetTextureId >= 0
            || item.Glow != 0
            || item.InstanceCount != 0
            || item.Additive != 0
            || !item.DepthTest
            || item.CullMode != MeshDrawItem.CullBack
            || !item.FlipTextureST
            || item.TextureWrapOverrides is not null
            || !string.IsNullOrEmpty(item.KeywordVariant)
            || !IsIdentityModel(item))
        {
            return false;
        }

        if (item.FallBehaviorEnabled != 0f)
        {
            if (!specializedMeshPrograms.ContainsKey(35))
            {
                return false;
            }
        }
        else if (specializedCutoutPlantNoFallProgram is null)
        {
            return false;
        }

        if (item.Vertices is null || item.Indices is null
            || item.Vertices.Length < 12 || item.Indices.Length < 6
            || item.Vertices.Length % 3 != 0 || item.Indices.Length % 3 != 0)
        {
            return false;
        }

        int vertexCount = item.Vertices.Length / 3;
        return item.Uvs is not null && item.Uvs.Length == vertexCount * 3
            && item.Colors is not null && item.Colors.Length == vertexCount * 4
            && item.Normals is not null && item.Normals.Length == vertexCount * 3
            && item.Uvs2 is not null && item.Uvs2.Length == vertexCount * 2;
    }

    private static long GetMeshCacheKey(MeshDrawItem item)
    {
        if (item.PlantBatchSlot >= 0)
        {
            return 0x100000000L | (uint)item.PlantBatchSlot;
        }

        if (item.WorldBatchSlot >= 0)
        {
            return 0x200000000L | (uint)item.WorldBatchSlot;
        }

        return (long)(uint)item.MeshId;
    }

    private static bool IsPlantBatchCrossable(MeshDrawItem item, int cameraPass, int renderQueue)
    {
        if (item.CameraPass != cameraPass
            || item.RenderQueue != renderQueue
            || item.RenderTargetTextureId >= 0
            || item.Glow != 0
            || item.InstanceCount != 0
            || !item.DepthTest
            || item.CullMode != MeshDrawItem.CullBack
            || !item.FlipTextureST
            || item.TextureWrapOverrides is not null
            || !string.IsNullOrEmpty(item.KeywordVariant)
            || ResolveBlendMode(item) != 0)
        {
            return false;
        }

        bool opaqueCutout = item.DepthWrite && item.TerrainMode is 21 or 22 or 23;
        bool transparentDecal = !item.DepthWrite
            && item.TerrainMode == 25
            && !string.IsNullOrEmpty(item.TextureName)
            && item.TextureName.StartsWith("TextureAtlas_", StringComparison.Ordinal);
        return opaqueCutout || transparentDecal;
    }

    private static bool SamePlantBatchMatrix(in MeshMatrix4 left, in MeshMatrix4 right)
    {
        return left.M00 == right.M00 && left.M01 == right.M01 && left.M02 == right.M02 && left.M03 == right.M03
            && left.M10 == right.M10 && left.M11 == right.M11 && left.M12 == right.M12 && left.M13 == right.M13
            && left.M20 == right.M20 && left.M21 == right.M21 && left.M22 == right.M22 && left.M23 == right.M23
            && left.M30 == right.M30 && left.M31 == right.M31 && left.M32 == right.M32 && left.M33 == right.M33;
    }

    private static PlantBatchKey BuildPlantBatchKey(MeshDrawItem item, int ordinal)
    {
        float sway = PlantWindSwayDisabled && item.TerrainMode == 35 ? 0f : item.PlantWindSwayEnabled;
        int fallVariant = item.FallBehaviorEnabled != 0f ? 1 : 0;
        return new PlantBatchKey(item.TextureId, item.UvOffsetX, item.UvOffsetY, item.UvScaleX, item.UvScaleY,
            item.AlphaCutoff, item.SwayHead, sway, item.R, item.G, item.B, item.A,
            fallVariant, item.FallColorDestinationTexId, item.FallBehaviorEnabled, item.FallIntensity, item.FallGlobalControls,
            item.FallColorSourceR, item.FallColorSourceG, item.FallColorSourceB,
            item.FallTransitionRangeX, item.FallTransitionRangeY,
            item.FallSourceR, item.FallSourceG, item.FallSourceB,
            item.FallDestinationR, item.FallDestinationG, item.FallDestinationB,
            item.FallRangeX, item.FallRangeY,
            item.CameraPass, item.RenderQueue, item.DepthTest, item.DepthWrite, ordinal);
    }

    private static long HashPlantBatchItem(long signature, MeshDrawItem item)
    {
        signature = (signature ^ item.MeshId) * PlantBatchFnvPrime;
        signature = (signature ^ item.MeshVersion) * PlantBatchFnvPrime;
        signature = (signature ^ item.Vertices.Length) * PlantBatchFnvPrime;
        signature = (signature ^ item.Indices.Length) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(item.Vertices[0])) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(item.Vertices[item.Vertices.Length - 1])) * PlantBatchFnvPrime;
        return signature;
    }

    private static void FillPlantBatchArrays(PlantBatchCacheEntry entry, PlantBatchGroup group)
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

    private void ProcessPlantBatchSegment(List<MeshDrawItem> items, int start, int end)
    {
        plantBatchGroupIndex.Clear();
        int groupCount = 0;
        for (int i = start; i < end; i++)
        {
            MeshDrawItem item = items[i];
            if (!IsPlantBatchCandidate(item))
            {
                continue;
            }

            plantBatchLastCandidates++;
            PlantBatchKey key = BuildPlantBatchKey(item, 0);
            if (!plantBatchGroupIndex.TryGetValue(key, out int groupIndex))
            {
                if (groupCount == plantBatchGroups.Count)
                {
                    plantBatchGroups.Add(new PlantBatchGroup());
                }

                groupIndex = groupCount++;
                PlantBatchGroup fresh = plantBatchGroups[groupIndex];
                fresh.Key = key;
                fresh.Items.Clear();
                fresh.Signature = PlantBatchFnvOffset;
                fresh.VertexCount = 0;
                fresh.IndexCount = 0;
                fresh.Merged = false;
                fresh.Batch = null;
                plantBatchGroupIndex[key] = groupIndex;
            }

            PlantBatchGroup group = plantBatchGroups[groupIndex];
            group.Items.Add(item);
            group.VertexCount += item.Vertices.Length / 3;
            group.IndexCount += item.Indices.Length;
            group.Signature = HashPlantBatchItem(group.Signature, item);
        }

        plantBatchLastGroups += groupCount;
        for (int g = 0; g < groupCount; g++)
        {
            int groupItems = plantBatchGroups[g].Items.Count;
            if (groupItems > plantBatchLastMaxGroup)
            {
                plantBatchLastMaxGroup = groupItems;
            }
        }

        for (int g = 0; g < groupCount; g++)
        {
            PlantBatchGroup group = plantBatchGroups[g];
            if (group.Items.Count < 2)
            {
                continue;
            }

            PlantBatchSlotKey canonical = new(group.Key.TextureId, group.Key.FallVariant,
                group.Key.CameraPass, group.Key.RenderQueue, group.Key.DepthTest, group.Key.DepthWrite, 0);
            if (!plantBatchOrdinals.TryGetValue(canonical, out int ordinal))
            {
                ordinal = 0;
            }

            plantBatchOrdinals[canonical] = ordinal + 1;
            PlantBatchSlotKey slotKey = canonical.WithOrdinal(ordinal);
            if (!plantBatchSlots.TryGetValue(slotKey, out int slot))
            {
                if (plantBatchCache.Count >= PlantBatchMaxSlots)
                {
                    continue;
                }

                slot = plantBatchCache.Count;
                plantBatchCache.Add(new PlantBatchCacheEntry());
                plantBatchSlots[slotKey] = slot;
            }

            PlantBatchCacheEntry entry = plantBatchCache[slot];
            if (entry.Revision > 0
                && entry.Signature == group.Signature
                && entry.VertexCount == group.VertexCount
                && entry.IndexCount == group.IndexCount)
            {
                plantBatchLastCacheHits++;
            }
            else
            {
                FillPlantBatchArrays(entry, group);
                entry.Signature = group.Signature;
                entry.VertexCount = group.VertexCount;
                entry.IndexCount = group.IndexCount;
                entry.Revision = ++plantBatchRevisionCounter;
                plantBatchLastCacheMisses++;
            }

            MeshDrawItem batch = group.Items[0];
            batch.PlantBatchSlot = slot;
            batch.MeshId = PlantBatchMeshIdBase + slot;
            batch.MeshVersion = entry.Revision;
            batch.Vertices = entry.Vertices;
            batch.Uvs = entry.Uvs;
            batch.Uvs2 = entry.Uvs2;
            batch.Colors = entry.Colors;
            batch.Normals = entry.Normals;
            batch.Indices = entry.Indices;
            group.Merged = true;
            group.Batch = batch;
            plantBatchLastBatches++;
            plantBatchLastSources += group.Items.Count;
            plantBatchLastVertices += group.VertexCount;
            plantBatchLastIndices += group.IndexCount;
        }

        for (int i = start; i < end; i++)
        {
            MeshDrawItem item = items[i];
            if (IsPlantBatchCandidate(item))
            {
                PlantBatchKey key = BuildPlantBatchKey(item, 0);
                int groupIndex = plantBatchGroupIndex[key];
                PlantBatchGroup group = plantBatchGroups[groupIndex];
                if (group.Merged)
                {
                    if (!ReferenceEquals(item, group.Items[0]))
                    {
                        plantBatchReleased.Add(item);
                    }

                    continue;
                }
            }

            plantBatchRebuild.Add(item);
        }

        for (int g = 0; g < groupCount; g++)
        {
            PlantBatchGroup group = plantBatchGroups[g];
            if (group.Merged)
            {
                plantBatchRebuild.Add(group.Batch);
            }
        }
    }

    private void ApplyPlantBatch(List<MeshDrawItem> items)
    {
        if (!PlantBatchEnabled
            || (specializedCutoutPlantNoFallProgram is null && !specializedMeshPrograms.ContainsKey(35))
            || items.Count < 2)
        {
            return;
        }

        int itemsBefore = items.Count;
        plantBatchRebuild.Clear();
        plantBatchReleased.Clear();
        plantBatchOrdinals.Clear();
        plantBatchLastCandidates = 0;
        plantBatchLastSources = 0;
        plantBatchLastBatches = 0;
        plantBatchLastSegments = 0;
        plantBatchLastGroups = 0;
        plantBatchLastMaxGroup = 0;
        plantBatchLastCacheHits = 0;
        plantBatchLastCacheMisses = 0;
        plantBatchLastVertices = 0;
        plantBatchLastIndices = 0;
        int index = 0;
        while (index < items.Count)
        {
            MeshDrawItem item = items[index];
            if (!IsPlantBatchCandidate(item))
            {
                plantBatchRebuild.Add(item);
                index++;
                continue;
            }

            int segmentStart = index;
            MeshMatrix4 viewProj = item.ViewProjValue;
            MeshMatrix4 worldToCamera = item.WorldToCameraValue;
            int cameraPass = item.CameraPass;
            int renderQueue = item.RenderQueue;
            int segmentEnd = index + 1;
            while (segmentEnd < items.Count)
            {
                MeshDrawItem next = items[segmentEnd];
                if (IsPlantBatchCandidate(next))
                {
                    if (!SamePlantBatchMatrix(next.ViewProjValue, viewProj)
                        || !SamePlantBatchMatrix(next.WorldToCameraValue, worldToCamera))
                    {
                        break;
                    }

                    segmentEnd++;
                    continue;
                }

                if (IsPlantBatchCrossable(next, cameraPass, renderQueue))
                {
                    segmentEnd++;
                    continue;
                }

                break;
            }

            plantBatchLastSegments++;
            ProcessPlantBatchSegment(items, segmentStart, segmentEnd);
            index = segmentEnd;
        }

        if (plantBatchReleased.Count > 0)
        {
            EngineMeshQueue.Return(plantBatchReleased);
        }

        items.Clear();
        items.AddRange(plantBatchRebuild);
        plantBatchLastItemsBefore = itemsBefore;
        plantBatchLastItemsAfter = items.Count;
        plantBatchFrames++;
        if (!plantBatchDiagnosticLogged && plantBatchFrames >= 240)
        {
            plantBatchDiagnosticLogged = true;
            Engine.Log.Message(
                $"[gl] plant batch on: items {plantBatchLastItemsBefore}->{plantBatchLastItemsAfter} sources={plantBatchLastSources} batches={plantBatchLastBatches} candidates={plantBatchLastCandidates} groups={plantBatchLastGroups} maxGroup={plantBatchLastMaxGroup} segments={plantBatchLastSegments} cacheHits={plantBatchLastCacheHits} cacheMisses={plantBatchLastCacheMisses} verts={plantBatchLastVertices} tris={plantBatchLastIndices / 3}");
        }
    }
}
