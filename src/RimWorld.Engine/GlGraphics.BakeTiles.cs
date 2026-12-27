using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private const int TerrainTileTextureBaseId = 0x54470000;
    private const int LightOverlayTileTextureBaseId = 0x4C470000;
    private const int BakeTileQuadMeshXor = 0x51;
    private static readonly int[] BakeTileQuadIndices = { 0, 1, 2, 0, 2, 3 };

    private static readonly bool BakeTilesEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BAKE_TILES"), "off", StringComparison.OrdinalIgnoreCase);
    private static readonly bool BakeTileStatsEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BAKE_TILE_STATS"), "1", StringComparison.Ordinal);
    private static readonly int BakeTileSize = ReadBakeTileInt("RIMWORLD_OPENGL_BAKE_TILE_SIZE", 512, 128, 2048);
    private static readonly float BakeTileWorldSize = ReadBakeTileFloat("RIMWORLD_OPENGL_BAKE_TILE_WORLD", 51f, 8f, 256f);
    private static readonly int BakeTileMaxSlots = ReadBakeTileInt("RIMWORLD_OPENGL_BAKE_TILE_SLOTS", 32, 4, 64);
    private static readonly int BakeTileStatsInterval = ReadBakeTileInt("RIMWORLD_OPENGL_BAKE_TILE_STATS_INTERVAL", 120, 1, 100000);
    private static readonly int BakeTileBudget = ReadBakeTileInt("RIMWORLD_OPENGL_BAKE_TILE_BUDGET", 2, 0, 64);
    private static readonly int BakeTileMipMode = ReadBakeTileMipMode();

    private sealed class BakeTileSlot
    {
        public int SlotIndex;
        public int TextureId;
        public bool Registered;
        public bool Assigned;
        public bool Valid;
        public int TileX;
        public int TileZ;
        public long Key;
        public int Version;
        public int LastUsedEpoch;
        public int BakeCount;
        public float BoundMinX;
        public float BoundMaxX;
        public float BoundMinZ;
        public float BoundMaxZ;
        public float BoundMinY;
        public float[] QuadVertices;
        public float[] QuadUvs;
        public readonly HashSet<long> BakedItemHashes = new();
        public readonly Dictionary<int, int> BakedMeshVersions = new();
    }

    private sealed class BakeTileLayer
    {
        public string Name;
        public int TextureBaseId;
        public int QuadMode;
        public int RemapRawMode;
        public bool LightLayer;
        public bool Initialized;
        public BakeTileSlot[] Slots;
        public readonly Dictionary<long, BakeTileSlot> Map = new();
        public int LogCount;
        public int UpdateLogCount;
        public int BakesSinceStat;
        public int UpdatesSinceStat;
        public int HitsSinceStat;
        public int RawDrawsSinceStat;
        public int DeferredSinceStat;
        public int EvictionsSinceStat;
    }

    private struct BakeTileEntry
    {
        public MeshDrawItem Item;
        public long Hash;
        public int MeshId;
        public int MeshVersion;
    }

    private sealed class BakeTileGroup
    {
        public int TileX;
        public int TileZ;
        public long Key;
        public float MinX;
        public float MaxX;
        public float MinZ;
        public float MaxZ;
        public float MinY;
        public BakeTileSlot Slot;
        public bool Skipped;
        public readonly List<BakeTileEntry> Entries = new();
    }

    private readonly BakeTileLayer terrainTileLayer = new()
    {
        Name = "terrain",
        TextureBaseId = TerrainTileTextureBaseId,
        QuadMode = 6,
        RemapRawMode = -1
    };

    private readonly BakeTileLayer lightOverlayTileLayer = new()
    {
        Name = "lightoverlay",
        TextureBaseId = LightOverlayTileTextureBaseId,
        QuadMode = 62,
        RemapRawMode = 63,
        LightLayer = true
    };

    private readonly Dictionary<long, BakeTileGroup> bakeTileGroupMap = new();
    private readonly List<BakeTileGroup> bakeTileGroupsScratch = new();
    private readonly List<BakeTileGroup> bakeTileGroupPool = new();
    private readonly List<MeshDrawItem> bakeTileEligibleScratch = new();
    private readonly List<MeshDrawItem> bakeTileReplacementScratch = new();
    private readonly List<MeshDrawItem> bakeTileConsumedScratch = new();
    private readonly HashSet<MeshDrawItem> bakeTileKeepRawScratch = new();
    private readonly HashSet<MeshDrawItem> bakeTileConsumedSetScratch = new();
    private readonly HashSet<int> pendingBakeTileMipmaps = new();
    private int bakeTileEpoch;
    private int bakeTileStatFrames;

    private static int ReadBakeTileInt(string name, int defaultValue, int minimum, int maximum)
    {
        string value = Environment.GetEnvironmentVariable(name);
        return int.TryParse(value, out int parsed) ? Math.Clamp(parsed, minimum, maximum) : defaultValue;
    }

    private static float ReadBakeTileFloat(string name, float defaultValue, float minimum, float maximum)
    {
        string value = Environment.GetEnvironmentVariable(name);
        if (!float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed))
        {
            return defaultValue;
        }

        return Math.Clamp(parsed, minimum, maximum);
    }

    private static int ReadBakeTileMipMode()
    {
        string value = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BAKE_TILE_MIPS");
        if (string.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (string.Equals(value, "after", StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        return 0;
    }

    private static string BakeTileMipModeName()
    {
        return BakeTileMipMode == 1 ? "off" : BakeTileMipMode == 2 ? "after" : "before";
    }

    private static bool IsTerrainBakeTileTexture(int id)
    {
        return id >= TerrainTileTextureBaseId && id < TerrainTileTextureBaseId + BakeTileMaxSlots;
    }

    private static bool IsLightOverlayBakeTileTexture(int id)
    {
        return id >= LightOverlayTileTextureBaseId && id < LightOverlayTileTextureBaseId + BakeTileMaxSlots;
    }

    private static long BakeTileKey(int tileX, int tileZ)
    {
        return ((long)tileX << 32) ^ (uint)tileZ;
    }

    private void EnsureBakeTileLayer(BakeTileLayer layer)
    {
        if (layer.Initialized)
        {
            return;
        }

        layer.Slots = new BakeTileSlot[BakeTileMaxSlots];
        for (int i = 0; i < layer.Slots.Length; i++)
        {
            layer.Slots[i] = new BakeTileSlot
            {
                SlotIndex = i,
                TextureId = layer.TextureBaseId + i
            };
        }

        layer.Initialized = true;
        if (BakeTileStatsEnabled)
        {
            Engine.Log.Message($"[gl] bake tiles on: layer={layer.Name} tile={BakeTileSize} world={BakeTileWorldSize:F2} slots={BakeTileMaxSlots} budget={BakeTileBudget} mips={BakeTileMipModeName()} base=0x{layer.TextureBaseId:X}");
        }
    }

    private void ApplyTerrainTileBake(List<MeshDrawItem> items)
    {
        ApplyBakeTileLayer(items, terrainTileLayer);
    }

    private void ApplyLightOverlayTileBake(List<MeshDrawItem> items)
    {
        ApplyBakeTileLayer(items, lightOverlayTileLayer);
    }

    private bool IsBakeLayerItem(BakeTileLayer layer, MeshDrawItem item)
    {
        bool modeMatches = layer.LightLayer
            ? item.TerrainMode == 27
            : item.TerrainMode == 20 || item.TerrainMode == 26;
        return modeMatches
            && item.CameraPass == 2
            && item.RenderTargetTextureId < 0
            && item.Glow == 0
            && item.InstanceCount == 0
            && item.Additive == 0
            && item.Indices is not null && item.Indices.Length > 0
            && item.Vertices is not null && item.Vertices.Length >= 9
            && IsIdentityModel(item);
    }

    private bool IsBakeLayerQuad(BakeTileLayer layer, MeshDrawItem item)
    {
        if (item.TerrainMode != layer.QuadMode || item.RenderTargetTextureId >= 0)
        {
            return false;
        }

        return layer.LightLayer
            ? IsLightOverlayBakeTileTexture(item.TextureId)
            : IsTerrainBakeTileTexture(item.TextureId);
    }

    private long ComputeBakeItemInfo(BakeTileLayer layer, MeshDrawItem item, out float minX, out float maxX, out float minZ, out float maxZ, out float minY)
    {
        float[] vertices = item.Vertices;
        minX = float.MaxValue;
        maxX = float.MinValue;
        minZ = float.MaxValue;
        maxZ = float.MinValue;
        minY = float.MaxValue;
        long hash = 1469598103934665603L;
        hash = (hash ^ item.MeshId) * 1099511628211L;
        hash = (hash ^ item.MeshVersion) * 1099511628211L;
        hash = (hash ^ vertices.Length) * 1099511628211L;
        hash = (hash ^ item.Indices.Length) * 1099511628211L;
        hash = (hash ^ item.TextureId) * 1099511628211L;
        hash = (hash ^ item.AlphaAddTexId) * 1099511628211L;
        if (!layer.LightLayer)
        {
            hash = (hash ^ item.TerrainMode) * 1099511628211L;
            hash = (hash ^ BitConverter.SingleToInt32Bits(item.R)) * 1099511628211L;
            hash = (hash ^ BitConverter.SingleToInt32Bits(item.G)) * 1099511628211L;
            hash = (hash ^ BitConverter.SingleToInt32Bits(item.B)) * 1099511628211L;
            hash = (hash ^ BitConverter.SingleToInt32Bits(item.A)) * 1099511628211L;
        }
        hash = (hash ^ BitConverter.SingleToInt32Bits(item.UvOffsetX)) * 1099511628211L;
        hash = (hash ^ BitConverter.SingleToInt32Bits(item.UvOffsetY)) * 1099511628211L;
        hash = (hash ^ BitConverter.SingleToInt32Bits(item.UvScaleX)) * 1099511628211L;
        hash = (hash ^ BitConverter.SingleToInt32Bits(item.UvScaleY)) * 1099511628211L;
        hash = (hash ^ BitConverter.SingleToInt32Bits(item.AlphaCutoff)) * 1099511628211L;
        for (int i = 0; i + 2 < vertices.Length; i += 3)
        {
            float x = vertices[i];
            float y = vertices[i + 1];
            float z = vertices[i + 2];
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (z < minZ) minZ = z;
            if (z > maxZ) maxZ = z;
            if (y < minY) minY = y;
            hash = (hash ^ BitConverter.SingleToInt32Bits(x)) * 1099511628211L;
            hash = (hash ^ BitConverter.SingleToInt32Bits(y)) * 1099511628211L;
            hash = (hash ^ BitConverter.SingleToInt32Bits(z)) * 1099511628211L;
        }

        float[] colors = item.Colors;
        if (colors is not null)
        {
            hash = (hash ^ colors.Length) * 1099511628211L;
            for (int i = 0; i < colors.Length; i++)
            {
                hash = (hash ^ BitConverter.SingleToInt32Bits(colors[i])) * 1099511628211L;
            }
        }
        else
        {
            hash = (hash ^ -1) * 1099511628211L;
        }

        return hash;
    }

    private BakeTileGroup AcquireBakeTileGroup(int tileX, int tileZ, long key)
    {
        if (bakeTileGroupMap.TryGetValue(key, out BakeTileGroup existing))
        {
            return existing;
        }

        BakeTileGroup group;
        if (bakeTileGroupPool.Count > 0)
        {
            int last = bakeTileGroupPool.Count - 1;
            group = bakeTileGroupPool[last];
            bakeTileGroupPool.RemoveAt(last);
            group.Entries.Clear();
        }
        else
        {
            group = new BakeTileGroup();
        }

        group.TileX = tileX;
        group.TileZ = tileZ;
        group.Key = key;
        group.MinX = float.MaxValue;
        group.MaxX = float.MinValue;
        group.MinZ = float.MaxValue;
        group.MaxZ = float.MinValue;
        group.MinY = float.MaxValue;
        group.Slot = null;
        group.Skipped = false;
        bakeTileGroupMap[key] = group;
        bakeTileGroupsScratch.Add(group);
        return group;
    }

    private BakeTileSlot AcquireBakeTileSlot(BakeTileLayer layer, BakeTileGroup group, int epoch)
    {
        if (layer.Map.TryGetValue(group.Key, out BakeTileSlot cached))
        {
            cached.LastUsedEpoch = epoch;
            return cached;
        }

        BakeTileSlot chosen = null;
        for (int i = 0; i < layer.Slots.Length; i++)
        {
            BakeTileSlot candidate = layer.Slots[i];
            if (!candidate.Assigned)
            {
                chosen = candidate;
                break;
            }
        }

        if (chosen is null)
        {
            int oldestEpoch = int.MaxValue;
            for (int i = 0; i < layer.Slots.Length; i++)
            {
                BakeTileSlot candidate = layer.Slots[i];
                if (candidate.LastUsedEpoch != epoch && candidate.LastUsedEpoch < oldestEpoch)
                {
                    oldestEpoch = candidate.LastUsedEpoch;
                    chosen = candidate;
                }
            }
        }

        if (chosen is null)
        {
            return null;
        }

        if (chosen.Assigned)
        {
            layer.Map.Remove(chosen.Key);
            layer.EvictionsSinceStat++;
        }

        chosen.Assigned = true;
        chosen.Valid = false;
        chosen.TileX = group.TileX;
        chosen.TileZ = group.TileZ;
        chosen.Key = group.Key;
        chosen.LastUsedEpoch = epoch;
        chosen.BoundMinX = 0f;
        chosen.BoundMaxX = 0f;
        chosen.BoundMinZ = 0f;
        chosen.BoundMaxZ = 0f;
        chosen.BoundMinY = 0f;
        chosen.QuadVertices = null;
        chosen.QuadUvs = null;
        chosen.BakedItemHashes.Clear();
        chosen.BakedMeshVersions.Clear();
        layer.Map[group.Key] = chosen;
        return chosen;
    }

    private void EnsureBakeTileTexture(BakeTileSlot slot)
    {
        if (slot.Registered)
        {
            return;
        }

        Engine.RegisterTexture(slot.TextureId, BakeTileSize, BakeTileSize, Array.Empty<byte>(), false, true);
        slot.Registered = true;
    }

    private static MeshMatrix4 BuildBakeTileOrtho(int tileX, int tileZ, float worldSize)
    {
        float minX = tileX * worldSize;
        float minZ = tileZ * worldSize;
        float maxX = minX + worldSize;
        float maxZ = minZ + worldSize;
        float sx = 2f / (maxX - minX);
        float tx = -(maxX + minX) / (maxX - minX);
        float sz = 2f / (maxZ - minZ);
        float tz = -(maxZ + minZ) / (maxZ - minZ);
        return new MeshMatrix4(
            sx, 0f, 0f, tx,
            0f, 0f, sz, tz,
            0f, 0f, 0f, 0f,
            0f, 0f, 0f, 1f);
    }

    private static void BuildBakeTileQuadArrays(BakeTileSlot slot, float tileMinX, float tileMinZ, float tileWorld)
    {
        float y = slot.BoundMinY;
        float u0 = (slot.BoundMinX - tileMinX) / tileWorld;
        float u1 = (slot.BoundMaxX - tileMinX) / tileWorld;
        float v0 = (slot.BoundMinZ - tileMinZ) / tileWorld;
        float v1 = (slot.BoundMaxZ - tileMinZ) / tileWorld;
        slot.QuadVertices = new[]
        {
            slot.BoundMinX, y, slot.BoundMinZ,
            slot.BoundMaxX, y, slot.BoundMinZ,
            slot.BoundMaxX, y, slot.BoundMaxZ,
            slot.BoundMinX, y, slot.BoundMaxZ
        };
        slot.QuadUvs = new[] { u0, v0, 0f, u1, v0, 0f, u1, v1, 0f, u0, v1, 0f };
    }

    private MeshDrawItem CreateBakeTileQuad(BakeTileLayer layer, BakeTileSlot slot, MeshDrawItem template)
    {
        MeshDrawItem quad = EngineMeshQueue.Rent();
        quad.MeshId = slot.TextureId ^ BakeTileQuadMeshXor;
        quad.MeshVersion = slot.Version;
        quad.Vertices = slot.QuadVertices;
        quad.Uvs = slot.QuadUvs;
        quad.Indices = BakeTileQuadIndices;
        quad.Colors = Array.Empty<float>();
        quad.Normals = Array.Empty<float>();
        quad.Uvs2 = Array.Empty<float>();
        quad.TextureId = slot.TextureId;
        quad.TerrainMode = layer.QuadMode;
        quad.CullMode = MeshDrawItem.CullNone;
        quad.CameraPass = template.CameraPass;
        quad.RenderQueue = template.RenderQueue;
        quad.DepthTest = template.DepthTest;
        quad.DepthWrite = template.DepthWrite;
        quad.ViewProjValue = template.ViewProjValue;
        quad.WorldToCameraValue = template.WorldToCameraValue;
        quad.CameraPositionX = template.CameraPositionX;
        quad.CameraPositionY = template.CameraPositionY;
        quad.CameraPositionZ = template.CameraPositionZ;
        quad.SunDirectionX = template.SunDirectionX;
        quad.SunDirectionY = template.SunDirectionY;
        quad.SunDirectionZ = template.SunDirectionZ;
        quad.CameraScreenWidth = template.CameraScreenWidth;
        quad.CameraScreenHeight = template.CameraScreenHeight;
        quad.R = layer.LightLayer ? template.R : 1f;
        quad.G = layer.LightLayer ? template.G : 1f;
        quad.B = layer.LightLayer ? template.B : 1f;
        quad.A = layer.LightLayer ? template.A : 1f;
        quad.RenderTargetTextureId = -1;
        return quad;
    }

    private void EmitBakeTileRaw(BakeTileLayer layer, BakeTileSlot slot, MeshDrawItem source, MeshMatrix4 tileOrtho, bool preserve, ref int rawDraws)
    {
        MeshDrawItem raw = source.Clone();
        raw.RenderTargetTextureId = slot.TextureId;
        raw.RenderTargetIsFloat = false;
        raw.RenderTargetNoClear = preserve;
        raw.DepthTest = false;
        raw.DepthWrite = false;
        raw.ViewProjValue = tileOrtho;
        if (layer.RemapRawMode >= 0)
        {
            raw.TerrainMode = layer.RemapRawMode;
        }

        bakeTileReplacementScratch.Add(raw);
        layer.RawDrawsSinceStat++;
        rawDraws++;
    }

    private int AddPendingBakeTileMipmaps(int textureId)
    {
        if (BakeTileMipMode == 1)
        {
            return 0;
        }

        pendingBakeTileMipmaps.Add(textureId);
        return 1;
    }

    private void ApplyBakeTileLayer(List<MeshDrawItem> items, BakeTileLayer layer)
    {
        EnsureBakeTileLayer(layer);
        for (int i = 0; i < items.Count;)
        {
            if (IsBakeLayerQuad(layer, items[i]))
            {
                items.RemoveAt(i);
            }
            else
            {
                i++;
            }
        }

        bakeTileEligibleScratch.Clear();
        int firstIndex = -1;
        bool baseDepthTest = false;
        bool baseDepthWrite = false;
        for (int i = 0; i < items.Count; i++)
        {
            MeshDrawItem item = items[i];
            if (!IsBakeLayerItem(layer, item))
            {
                continue;
            }

            if (firstIndex < 0)
            {
                firstIndex = i;
                baseDepthTest = item.DepthTest;
                baseDepthWrite = item.DepthWrite;
            }

            if (item.CameraPass != 2 || item.DepthTest != baseDepthTest || item.DepthWrite != baseDepthWrite)
            {
                continue;
            }

            bakeTileEligibleScratch.Add(item);
        }

        if (bakeTileEligibleScratch.Count == 0)
        {
            return;
        }

        MeshDrawItem template = bakeTileEligibleScratch[0];
        float tileWorld = BakeTileWorldSize;
        for (int i = 0; i < bakeTileEligibleScratch.Count; i++)
        {
            MeshDrawItem item = bakeTileEligibleScratch[i];
            long itemHash = ComputeBakeItemInfo(layer, item, out float minX, out float maxX, out float minZ, out float maxZ, out float minY);
            int tx0 = (int)MathF.Floor(minX / tileWorld);
            int tx1 = (int)MathF.Floor((maxX - 0.0001f) / tileWorld);
            int tz0 = (int)MathF.Floor(minZ / tileWorld);
            int tz1 = (int)MathF.Floor((maxZ - 0.0001f) / tileWorld);
            if (tx1 < tx0)
            {
                tx1 = tx0;
            }

            if (tz1 < tz0)
            {
                tz1 = tz0;
            }

            for (int tz = tz0; tz <= tz1; tz++)
            {
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    BakeTileGroup group = AcquireBakeTileGroup(tx, tz, BakeTileKey(tx, tz));
                    group.Entries.Add(new BakeTileEntry
                    {
                        Item = item,
                        Hash = itemHash,
                        MeshId = item.MeshId,
                        MeshVersion = item.MeshVersion
                    });
                    if (minX < group.MinX) group.MinX = minX;
                    if (maxX > group.MaxX) group.MaxX = maxX;
                    if (minZ < group.MinZ) group.MinZ = minZ;
                    if (maxZ > group.MaxZ) group.MaxZ = maxZ;
                    if (minY < group.MinY) group.MinY = minY;
                }
            }
        }

        bakeTileGroupsScratch.Sort((left, right) =>
        {
            int compareZ = left.TileZ.CompareTo(right.TileZ);
            return compareZ != 0 ? compareZ : left.TileX.CompareTo(right.TileX);
        });

        bakeTileEpoch++;
        int epoch = bakeTileEpoch;
        bakeTileReplacementScratch.Clear();
        bakeTileConsumedScratch.Clear();
        bakeTileConsumedSetScratch.Clear();
        bakeTileKeepRawScratch.Clear();
        int fullBakes = 0;
        int updates = 0;
        int rawDraws = 0;
        int deferred = 0;
        int mipmaps = 0;
        int fullBudget = BakeTileBudget <= 0 ? int.MaxValue : BakeTileBudget;
        for (int i = 0; i < bakeTileGroupsScratch.Count; i++)
        {
            BakeTileGroup group = bakeTileGroupsScratch[i];
            BakeTileSlot slot = AcquireBakeTileSlot(layer, group, epoch);
            if (slot is null)
            {
                group.Skipped = true;
                deferred++;
                for (int j = 0; j < group.Entries.Count; j++)
                {
                    bakeTileKeepRawScratch.Add(group.Entries[j].Item);
                }

                continue;
            }

            group.Slot = slot;
            bool meshChanged = false;
            int newItems = 0;
            if (slot.Valid)
            {
                for (int j = 0; j < group.Entries.Count; j++)
                {
                    BakeTileEntry entry = group.Entries[j];
                    if (slot.BakedMeshVersions.TryGetValue(entry.MeshId, out int bakedVersion)
                        && (bakedVersion != entry.MeshVersion || !slot.BakedItemHashes.Contains(entry.Hash)))
                    {
                        meshChanged = true;
                        break;
                    }
                }

                if (!meshChanged)
                {
                    for (int j = 0; j < group.Entries.Count; j++)
                    {
                        if (!slot.BakedItemHashes.Contains(group.Entries[j].Hash))
                        {
                            newItems++;
                        }
                    }
                }
            }

            bool needFullBake = !slot.Valid || meshChanged;
            if (needFullBake)
            {
                if (fullBudget <= 0)
                {
                    group.Skipped = true;
                    deferred++;
                    for (int j = 0; j < group.Entries.Count; j++)
                    {
                        bakeTileKeepRawScratch.Add(group.Entries[j].Item);
                    }

                    continue;
                }

                fullBudget--;
                EnsureBakeTileTexture(slot);
                float tileMinX = group.TileX * tileWorld;
                float tileMinZ = group.TileZ * tileWorld;
                float tileMaxX = tileMinX + tileWorld;
                float tileMaxZ = tileMinZ + tileWorld;
                float boundMinX = Math.Clamp(group.MinX, tileMinX, tileMaxX);
                float boundMaxX = Math.Clamp(group.MaxX, tileMinX, tileMaxX);
                float boundMinZ = Math.Clamp(group.MinZ, tileMinZ, tileMaxZ);
                float boundMaxZ = Math.Clamp(group.MaxZ, tileMinZ, tileMaxZ);
                slot.Valid = true;
                slot.BoundMinX = boundMinX;
                slot.BoundMaxX = boundMaxX;
                slot.BoundMinZ = boundMinZ;
                slot.BoundMaxZ = boundMaxZ;
                slot.BoundMinY = group.MinY;
                slot.BakedItemHashes.Clear();
                slot.BakedMeshVersions.Clear();
                for (int j = 0; j < group.Entries.Count; j++)
                {
                    BakeTileEntry entry = group.Entries[j];
                    slot.BakedItemHashes.Add(entry.Hash);
                    slot.BakedMeshVersions[entry.MeshId] = entry.MeshVersion;
                }

                BuildBakeTileQuadArrays(slot, tileMinX, tileMinZ, tileWorld);
                slot.Version++;
                slot.BakeCount++;
                MeshMatrix4 tileOrtho = BuildBakeTileOrtho(group.TileX, group.TileZ, tileWorld);
                for (int j = 0; j < group.Entries.Count; j++)
                {
                    EmitBakeTileRaw(layer, slot, group.Entries[j].Item, tileOrtho, false, ref rawDraws);
                }

                mipmaps += AddPendingBakeTileMipmaps(slot.TextureId);
                layer.BakesSinceStat++;
                fullBakes++;
                if (layer.LogCount < 8)
                {
                    Engine.Log.Message($"[gl] {layer.Name} tile bake rev {slot.Version}: tile=({group.TileX},{group.TileZ}) items={group.Entries.Count} bounds=({slot.BoundMinX:F1},{slot.BoundMinZ:F1})-({slot.BoundMaxX:F1},{slot.BoundMaxZ:F1}) size={BakeTileSize} tex=0x{slot.TextureId:X}");
                    layer.LogCount++;
                }

                continue;
            }

            if (newItems > 0)
            {
                float tileMinX = group.TileX * tileWorld;
                float tileMinZ = group.TileZ * tileWorld;
                float tileMaxX = tileMinX + tileWorld;
                float tileMaxZ = tileMinZ + tileWorld;
                float oldMinX = slot.BoundMinX;
                float oldMaxX = slot.BoundMaxX;
                float oldMinZ = slot.BoundMinZ;
                float oldMaxZ = slot.BoundMaxZ;
                float oldMinY = slot.BoundMinY;
                slot.BoundMinX = Math.Min(slot.BoundMinX, Math.Clamp(group.MinX, tileMinX, tileMaxX));
                slot.BoundMaxX = Math.Max(slot.BoundMaxX, Math.Clamp(group.MaxX, tileMinX, tileMaxX));
                slot.BoundMinZ = Math.Min(slot.BoundMinZ, Math.Clamp(group.MinZ, tileMinZ, tileMaxZ));
                slot.BoundMaxZ = Math.Max(slot.BoundMaxZ, Math.Clamp(group.MaxZ, tileMinZ, tileMaxZ));
                slot.BoundMinY = Math.Min(slot.BoundMinY, group.MinY);
                bool boundsChanged = oldMinX != slot.BoundMinX || oldMaxX != slot.BoundMaxX
                    || oldMinZ != slot.BoundMinZ || oldMaxZ != slot.BoundMaxZ || oldMinY != slot.BoundMinY;
                MeshMatrix4 tileOrtho = BuildBakeTileOrtho(group.TileX, group.TileZ, tileWorld);
                for (int j = 0; j < group.Entries.Count; j++)
                {
                    BakeTileEntry entry = group.Entries[j];
                    if (!slot.BakedItemHashes.Add(entry.Hash))
                    {
                        continue;
                    }

                    slot.BakedMeshVersions[entry.MeshId] = entry.MeshVersion;
                    EmitBakeTileRaw(layer, slot, entry.Item, tileOrtho, true, ref rawDraws);
                }

                if (boundsChanged)
                {
                    BuildBakeTileQuadArrays(slot, tileMinX, tileMinZ, tileWorld);
                    slot.Version++;
                }

                mipmaps += AddPendingBakeTileMipmaps(slot.TextureId);
                layer.UpdatesSinceStat++;
                updates++;
                if (layer.UpdateLogCount < 8)
                {
                    Engine.Log.Message($"[gl] {layer.Name} tile update rev {slot.Version}: tile=({group.TileX},{group.TileZ}) added={newItems} bounds=({slot.BoundMinX:F1},{slot.BoundMinZ:F1})-({slot.BoundMaxX:F1},{slot.BoundMaxZ:F1}) tex=0x{slot.TextureId:X}");
                    layer.UpdateLogCount++;
                }

                continue;
            }

            layer.HitsSinceStat++;
        }

        for (int i = 0; i < bakeTileGroupsScratch.Count; i++)
        {
            BakeTileGroup group = bakeTileGroupsScratch[i];
            if (group.Skipped)
            {
                continue;
            }

            MeshDrawItem quad = CreateBakeTileQuad(layer, group.Slot, template);
            bakeTileReplacementScratch.Add(quad);
        }

        for (int i = 0; i < bakeTileGroupsScratch.Count; i++)
        {
            BakeTileGroup group = bakeTileGroupsScratch[i];
            if (group.Skipped)
            {
                continue;
            }

            for (int j = 0; j < group.Entries.Count; j++)
            {
                MeshDrawItem item = group.Entries[j].Item;
                if (!bakeTileKeepRawScratch.Contains(item))
                {
                    bakeTileConsumedSetScratch.Add(item);
                }
            }
        }

        bakeTileKeepRawScratch.Clear();
        foreach (MeshDrawItem item in bakeTileConsumedSetScratch)
        {
            bakeTileKeepRawScratch.Add(item);
            bakeTileConsumedScratch.Add(item);
        }

        if (bakeTileConsumedSetScratch.Count > 0)
        {
            int write = 0;
            for (int read = 0; read < items.Count; read++)
            {
                MeshDrawItem item = items[read];
                if (!bakeTileKeepRawScratch.Contains(item))
                {
                    items[write++] = item;
                }
            }

            while (items.Count > write)
            {
                items.RemoveAt(items.Count - 1);
            }

            items.InsertRange(firstIndex, bakeTileReplacementScratch);
            EngineMeshQueue.Return(bakeTileConsumedScratch);
            bakeTileConsumedSetScratch.Clear();
        }

        for (int i = 0; i < bakeTileGroupsScratch.Count; i++)
        {
            BakeTileGroup group = bakeTileGroupsScratch[i];
            group.Entries.Clear();
            group.Slot = null;
            bakeTileGroupPool.Add(group);
        }

        bakeTileGroupMap.Clear();
        bakeTileGroupsScratch.Clear();
        bakeTileKeepRawScratch.Clear();
        layer.DeferredSinceStat += deferred;
        PerformanceDiagnostics.RecordBakeTiles(fullBakes, updates, rawDraws, deferred, mipmaps);
        if (BakeTileStatsEnabled)
        {
            bakeTileStatFrames++;
            if (bakeTileStatFrames >= BakeTileStatsInterval)
            {
                LogBakeTileStats();
                bakeTileStatFrames = 0;
            }
        }
    }

    private void LogBakeTileStats()
    {
        BakeTileLayer[] layers = { terrainTileLayer, lightOverlayTileLayer };
        for (int i = 0; i < layers.Length; i++)
        {
            BakeTileLayer layer = layers[i];
            if (layer.BakesSinceStat == 0
                && layer.UpdatesSinceStat == 0
                && layer.HitsSinceStat == 0
                && layer.RawDrawsSinceStat == 0
                && layer.DeferredSinceStat == 0)
            {
                continue;
            }

            Engine.Log.Message($"[gl] bake tiles stats {layer.Name}: bakes={layer.BakesSinceStat} updates={layer.UpdatesSinceStat} hits={layer.HitsSinceStat} raw={layer.RawDrawsSinceStat} deferred={layer.DeferredSinceStat} evictions={layer.EvictionsSinceStat}");
            layer.BakesSinceStat = 0;
            layer.UpdatesSinceStat = 0;
            layer.HitsSinceStat = 0;
            layer.RawDrawsSinceStat = 0;
            layer.DeferredSinceStat = 0;
            layer.EvictionsSinceStat = 0;
        }
    }

    private void GenerateBakeTileMipmaps(int textureId)
    {
        RenderTargetBuffers target = EnsureRenderTarget(textureId, false);
        if (target is null)
        {
            return;
        }

        SetMeshActiveTextureUnit(0);
        GL.BindTexture(TextureTarget.Texture2D, target.Texture);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        meshBoundTextures[0] = target.Texture;
    }

    private void PrepareBakeTileMipmaps(MeshDrawItem item)
    {
        if (BakeTileMipMode != 0 || pendingBakeTileMipmaps.Count == 0)
        {
            return;
        }

        if (item.RenderTargetTextureId >= 0 || item.TerrainMode != 6 && item.TerrainMode != 62)
        {
            return;
        }

        int textureId = item.TextureId;
        bool known = IsTerrainBakeTileTexture(textureId) || IsLightOverlayBakeTileTexture(textureId);
        if (!known || !pendingBakeTileMipmaps.Remove(textureId))
        {
            return;
        }

        GenerateBakeTileMipmaps(textureId);
    }

    internal void BakeTileEndOfFlush()
    {
        if (BakeTileMipMode != 2 || pendingBakeTileMipmaps.Count == 0)
        {
            return;
        }

        foreach (int textureId in pendingBakeTileMipmaps)
        {
            GenerateBakeTileMipmaps(textureId);
        }

        pendingBakeTileMipmaps.Clear();
        uiStateCache.InvalidateBindings();
    }
}
