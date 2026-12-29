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
    private static readonly bool CutoutBatchEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BATCH_CUTOUTS"), "off", StringComparison.OrdinalIgnoreCase);
    private static readonly bool TerrainBatchEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BATCH_TERRAIN"), "off", StringComparison.OrdinalIgnoreCase);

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
        public readonly int TerrainMode;
        public readonly float ColorTwoR;
        public readonly float ColorTwoG;
        public readonly float ColorTwoB;
        public readonly float ColorTwoA;
        public readonly float FinalOpacity;
        public readonly float SunEnabled;
        public readonly float SeedX;
        public readonly float SeedY;

        public PlantBatchKey(int textureId, float uvOffsetX, float uvOffsetY, float uvScaleX, float uvScaleY,
            float alphaCutoff, float swayHead, float plantWindSway, float r, float g, float b, float a,
            int fallVariant, int fallDestinationTexId, float fallBehaviorEnabled, float fallIntensity, float fallGlobalControls,
            float fallColorSourceR, float fallColorSourceG, float fallColorSourceB,
            float fallTransitionRangeX, float fallTransitionRangeY,
            float fallSourceR, float fallSourceG, float fallSourceB,
            float fallDestinationR, float fallDestinationG, float fallDestinationB,
            float fallRangeX, float fallRangeY,
            int cameraPass, int renderQueue, bool depthTest, bool depthWrite, int ordinal,
            int terrainMode, float colorTwoR, float colorTwoG, float colorTwoB, float colorTwoA,
            float finalOpacity, float sunEnabled, float seedX, float seedY)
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
            TerrainMode = terrainMode;
            ColorTwoR = colorTwoR;
            ColorTwoG = colorTwoG;
            ColorTwoB = colorTwoB;
            ColorTwoA = colorTwoA;
            FinalOpacity = finalOpacity;
            SunEnabled = sunEnabled;
            SeedX = seedX;
            SeedY = seedY;
        }

        public PlantBatchKey WithOrdinal(int ordinal)
        {
            return new PlantBatchKey(TextureId, UvOffsetX, UvOffsetY, UvScaleX, UvScaleY,
                AlphaCutoff, SwayHead, PlantWindSway, R, G, B, A,
                FallVariant, FallDestinationTexId, FallBehaviorEnabled, FallIntensity, FallGlobalControls,
                FallColorSourceR, FallColorSourceG, FallColorSourceB, FallTransitionRangeX, FallTransitionRangeY,
                FallSourceR, FallSourceG, FallSourceB, FallDestinationR, FallDestinationG, FallDestinationB,
                FallRangeX, FallRangeY,
                CameraPass, RenderQueue, DepthTest, DepthWrite, ordinal,
                TerrainMode, ColorTwoR, ColorTwoG, ColorTwoB, ColorTwoA, FinalOpacity, SunEnabled, SeedX, SeedY);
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
                && Ordinal == other.Ordinal
                && TerrainMode == other.TerrainMode
                && ColorTwoR == other.ColorTwoR
                && ColorTwoG == other.ColorTwoG
                && ColorTwoB == other.ColorTwoB
                && ColorTwoA == other.ColorTwoA
                && FinalOpacity == other.FinalOpacity
                && SunEnabled == other.SunEnabled
                && SeedX == other.SeedX
                && SeedY == other.SeedY;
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
            hash.Add(TerrainMode);
            hash.Add(ColorTwoR);
            hash.Add(ColorTwoG);
            hash.Add(ColorTwoB);
            hash.Add(ColorTwoA);
            hash.Add(FinalOpacity);
            hash.Add(SunEnabled);
            hash.Add(SeedX);
            hash.Add(SeedY);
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
        public readonly int TerrainMode;

        public PlantBatchSlotKey(int textureId, int fallVariant, int cameraPass, int renderQueue, bool depthTest, bool depthWrite, int ordinal, int terrainMode)
        {
            TextureId = textureId;
            FallVariant = fallVariant;
            CameraPass = cameraPass;
            RenderQueue = renderQueue;
            DepthTest = depthTest;
            DepthWrite = depthWrite;
            Ordinal = ordinal;
            TerrainMode = terrainMode;
        }

        public PlantBatchSlotKey WithOrdinal(int ordinal)
        {
            return new PlantBatchSlotKey(TextureId, FallVariant, CameraPass, RenderQueue, DepthTest, DepthWrite, ordinal, TerrainMode);
        }

        public bool Equals(PlantBatchSlotKey other)
        {
            return TextureId == other.TextureId
                && FallVariant == other.FallVariant
                && CameraPass == other.CameraPass
                && RenderQueue == other.RenderQueue
                && DepthTest == other.DepthTest
                && DepthWrite == other.DepthWrite
                && Ordinal == other.Ordinal
                && TerrainMode == other.TerrainMode;
        }

        public override bool Equals(object obj)
        {
            return obj is PlantBatchSlotKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(TextureId, FallVariant, CameraPass, RenderQueue, DepthTest, DepthWrite, Ordinal, TerrainMode);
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
        bool isPlant = item.TerrainMode == 35;
        bool isCutout = item.TerrainMode is 21 or 22 or 23;
        bool isTerrain = item.TerrainMode is 20 or 26;
        if ((!isPlant && !isCutout && !isTerrain)
            || (isPlant && !PlantBatchEnabled)
            || (isCutout && !CutoutBatchEnabled)
            || (isTerrain && !TerrainBatchEnabled)
            || item.CameraPass != 2
            || item.RenderTargetTextureId >= 0
            || item.Glow != 0
            || item.InstanceCount != 0
            || item.Additive != 0
            || ResolveBlendMode(item) != 0
            || !item.DepthTest
            || item.CullMode != MeshDrawItem.CullBack
            || !item.FlipTextureST
            || item.TextureWrapOverrides is not null
            || !string.IsNullOrEmpty(item.KeywordVariant))
        {
            return false;
        }

        if (isPlant)
        {
            if (!IsIdentityModel(item))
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
        }
        else if (isTerrain)
        {
            if (!IsIdentityModel(item)
                || item.MaskTexId >= 0
                || item.SecondaryTexId >= 0)
            {
                return false;
            }
        }
        else
        {
            MeshMatrix4 model = item.ModelMValue;
            if (!item.DepthWrite
                || item.MaskTexId >= 0
                || item.SecondaryTexId >= 0
                || model.M30 != 0f || model.M31 != 0f || model.M32 != 0f || model.M33 != 1f)
            {
                return false;
            }
        }

        if (item.Vertices is null || item.Indices is null
            || item.Vertices.Length == 0 || item.Indices.Length == 0
            || item.Vertices.Length % 3 != 0 || item.Indices.Length % 3 != 0)
        {
            return false;
        }

        int vertexCount = item.Vertices.Length / 3;
        if (isPlant)
        {
            return item.Vertices.Length >= 12 && item.Indices.Length >= 6
                && item.Uvs is not null && item.Uvs.Length == vertexCount * 3
                && item.Colors is not null && item.Colors.Length == vertexCount * 4
                && item.Normals is not null && item.Normals.Length == vertexCount * 3
                && item.Uvs2 is not null && item.Uvs2.Length == vertexCount * 2;
        }

        return HasPackedLength(item.Uvs, vertexCount, 2, 3)
            && HasPackedLength(item.Colors, vertexCount, 3, 4)
            && HasPackedLength(item.Normals, vertexCount, 3)
            && HasPackedLength(item.Uvs2, vertexCount, 2, 3);
    }

    private static bool HasPackedLength(float[] data, int vertexCount, params int[] components)
    {
        if (data is null || data.Length == 0)
        {
            return true;
        }

        for (int i = 0; i < components.Length; i++)
        {
            if (data.Length == vertexCount * components[i])
            {
                return true;
            }
        }

        return false;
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

    private static bool IsPlantBatchCrossable(MeshDrawItem item, int renderQueue)
    {
        return item.TerrainMode is 21 or 22 or 23 or 35
            && item.CameraPass == 2
            && item.RenderQueue == renderQueue
            && item.RenderTargetTextureId < 0
            && item.Glow == 0
            && item.InstanceCount == 0
            && item.Additive == 0
            && ResolveBlendMode(item) == 0
            && item.DepthTest
            && item.DepthWrite
            && item.CullMode == MeshDrawItem.CullBack;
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
            item.CameraPass, item.RenderQueue, item.DepthTest, item.DepthWrite, ordinal,
            item.TerrainMode, item.ColorTwoR, item.ColorTwoG, item.ColorTwoB, item.ColorTwoA,
            item.FinalOpacity, item.SunEnabled, item.SeedX, item.SeedY);
    }

    private static long HashPlantBatchItem(long signature, MeshDrawItem item)
    {
        signature = (signature ^ item.MeshId) * PlantBatchFnvPrime;
        signature = (signature ^ item.MeshVersion) * PlantBatchFnvPrime;
        signature = (signature ^ item.Vertices.Length) * PlantBatchFnvPrime;
        signature = (signature ^ item.Indices.Length) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(item.Vertices[0])) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(item.Vertices[item.Vertices.Length - 1])) * PlantBatchFnvPrime;
        MeshMatrix4 m = item.ModelMValue;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M00)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M01)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M02)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M03)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M10)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M11)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M12)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M13)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M20)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M21)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M22)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M23)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M30)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M31)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M32)) * PlantBatchFnvPrime;
        signature = (signature ^ BitConverter.SingleToInt32Bits(m.M33)) * PlantBatchFnvPrime;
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
            int vo = vertexOffset * 3;
            if (IsIdentityModel(item))
            {
                Array.Copy(item.Vertices, 0, entry.Vertices, vo, item.Vertices.Length);
                CopyPackedFloats(entry.Normals, vo, item.Normals, itemVertices, 3, 0f, 0f, 0f, 1f);
            }
            else
            {
                MeshMatrix4 m = item.ModelMValue;
                for (int v = 0; v < itemVertices; v++)
                {
                    int s = v * 3;
                    float x = item.Vertices[s];
                    float y = item.Vertices[s + 1];
                    float z = item.Vertices[s + 2];
                    entry.Vertices[vo + s] = m.M00 * x + m.M01 * y + m.M02 * z + m.M03;
                    entry.Vertices[vo + s + 1] = m.M10 * x + m.M11 * y + m.M12 * z + m.M13;
                    entry.Vertices[vo + s + 2] = m.M20 * x + m.M21 * y + m.M22 * z + m.M23;
                    if (item.Normals is not null && item.Normals.Length == itemVertices * 3)
                    {
                        float nx = m.M00 * item.Normals[s] + m.M01 * item.Normals[s + 1] + m.M02 * item.Normals[s + 2];
                        float ny = m.M10 * item.Normals[s] + m.M11 * item.Normals[s + 1] + m.M12 * item.Normals[s + 2];
                        float nz = m.M20 * item.Normals[s] + m.M21 * item.Normals[s + 1] + m.M22 * item.Normals[s + 2];
                        float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
                        if (len > 1e-6f)
                        {
                            nx /= len;
                            ny /= len;
                            nz /= len;
                        }

                        entry.Normals[vo + s] = nx;
                        entry.Normals[vo + s + 1] = ny;
                        entry.Normals[vo + s + 2] = nz;
                    }
                    else
                    {
                        entry.Normals[vo + s] = 0f;
                        entry.Normals[vo + s + 1] = 0f;
                        entry.Normals[vo + s + 2] = 0f;
                    }
                }
            }

            CopyPackedFloats(entry.Uvs, vo, item.Uvs, itemVertices, 3, 0f, 0f, 0f, 0f);
            CopyPackedFloats(entry.Uvs2, vertexOffset * 2, item.Uvs2, itemVertices, 2, 0f, 0f, 0f, 0f);
            CopyPackedFloats(entry.Colors, vertexOffset * 4, item.Colors, itemVertices, 4, 1f, 1f, 1f, 1f);
            for (int k = 0; k < itemIndices; k++)
            {
                entry.Indices[indexOffset + k] = item.Indices[k] + vertexOffset;
            }

            vertexOffset += itemVertices;
            indexOffset += itemIndices;
        }
    }

    private static void CopyPackedFloats(float[] dest, int destOffset, float[] src, int vertexCount, int destComponents,
        float fill0, float fill1, float fill2, float fill3)
    {
        int destCount = vertexCount * destComponents;
        if (src is null || src.Length == 0)
        {
            for (int i = 0; i < destCount; i++)
            {
                dest[destOffset + i] = i % destComponents switch { 0 => fill0, 1 => fill1, 2 => fill2, _ => fill3 };
            }

            return;
        }

        if (src.Length == destCount)
        {
            Array.Copy(src, 0, dest, destOffset, destCount);
            return;
        }

        int srcComponents = src.Length / vertexCount;
        for (int v = 0; v < vertexCount; v++)
        {
            int s = v * srcComponents;
            int d = destOffset + v * destComponents;
            dest[d] = src[s];
            if (destComponents > 1)
            {
                dest[d + 1] = srcComponents > 1 ? src[s + 1] : fill1;
            }

            if (destComponents > 2)
            {
                dest[d + 2] = srcComponents > 2 ? src[s + 2] : fill2;
            }

            if (destComponents > 3)
            {
                dest[d + 3] = srcComponents > 3 ? src[s + 3] : fill3;
            }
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
                group.Key.CameraPass, group.Key.RenderQueue, group.Key.DepthTest, group.Key.DepthWrite, 0, group.Key.TerrainMode);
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
            batch.ModelMValue = MeshMatrix4.Identity;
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
                    if (ReferenceEquals(item, group.Items[0]))
                    {
                        plantBatchRebuild.Add(group.Batch);
                    }
                    else
                    {
                        plantBatchReleased.Add(item);
                    }

                    continue;
                }
            }

            plantBatchRebuild.Add(item);
        }
    }

    private void ApplyPlantBatch(List<MeshDrawItem> items)
    {
        if ((!PlantBatchEnabled && !CutoutBatchEnabled && !TerrainBatchEnabled)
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
            int renderQueue = item.RenderQueue;
            bool canCross = item.DepthWrite;
            int segmentEnd = index + 1;
            int lastCandidateEnd = segmentEnd;
            bool crossedPending = false;
            while (segmentEnd < items.Count)
            {
                MeshDrawItem next = items[segmentEnd];
                if (IsPlantBatchCandidate(next)
                    && SamePlantBatchMatrix(next.ViewProjValue, viewProj)
                    && SamePlantBatchMatrix(next.WorldToCameraValue, worldToCamera)
                    && (!crossedPending || next.DepthWrite))
                {
                    segmentEnd++;
                    lastCandidateEnd = segmentEnd;
                    crossedPending = false;
                    continue;
                }

                if (canCross && IsPlantBatchCrossable(next, renderQueue))
                {
                    segmentEnd++;
                    crossedPending = true;
                    continue;
                }

                break;
            }

            plantBatchLastSegments++;
            ProcessPlantBatchSegment(items, segmentStart, lastCandidateEnd);
            index = lastCandidateEnd;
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
