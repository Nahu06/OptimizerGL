using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private const int FogBakeTargetId = 0x464F4731;
    private const int FogBakeTileSize = 1024;
    private const int FogBakeMaxLayers = 16;
    private static readonly bool FogBakeEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BAKE_FOG"), "on", StringComparison.OrdinalIgnoreCase);
    private static readonly bool BakeTileLegacyBlend = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BAKE_TILE_BLEND"), "legacy", StringComparison.OrdinalIgnoreCase);
    private static readonly bool AdditiveAlphaEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_ADDITIVE_ALPHA"), "off", StringComparison.OrdinalIgnoreCase);
    private readonly List<MeshDrawItem> fogBakeReturnScratch = new();
    private bool fogBakeRegistered;
    private bool fogBakeHasBake;
    private long fogBakeSignature;
    private int fogBakeRevision;
    private int fogBakeGrid;
    private int fogBakeLogCount;
    private bool fogBakeMipmapPending;

    internal void FogBakeEndOfFlush()
    {
        if (!fogBakeMipmapPending)
        {
            return;
        }

        fogBakeMipmapPending = false;
        RenderTargetBuffers target = EnsureRenderTarget(FogBakeTargetId, false);
        if (target is null)
        {
            return;
        }

        GL.BindTexture(TextureTarget.Texture2D, target.Texture);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        if (maxAnisotropy >= 2f)
        {
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, maxAnisotropy);
        }

        meshActiveTextureUnit = -1;
        uiStateCache.InvalidateBindings();
    }

    private static int ResolveBlendMode(MeshDrawItem item)
    {
        if (item.RenderTargetTextureId == FogBakeTargetId || item.RenderTargetTextureId == LightOverlayBakeTargetId)
        {
            return 5;
        }

        if (IsTerrainBakeTileTexture(item.RenderTargetTextureId))
        {
            return BakeTileLegacyBlend ? 0 : 6;
        }

        if (IsLightOverlayBakeTileTexture(item.RenderTargetTextureId))
        {
            return 5;
        }

        return item.Additive == 1 ? 1
            : item.Additive == 2 ? 2
            : item.TerrainMode is 27 or 62 ? 3
            : item.TerrainMode is 28 or 29 or 30 ? 4
            : item.TerrainMode == 6 && item.RenderTargetTextureId < 0 && IsTerrainBakeTileTexture(item.TextureId)
                ? (BakeTileLegacyBlend ? 0 : 7)
            : 0;
    }

    private static void ApplyBlendMode(MeshDrawItem item, ref int lastBlendMode)
    {
        int blendMode = ResolveBlendMode(item);
        if (blendMode == lastBlendMode)
        {
            return;
        }

        if (blendMode == 5)
        {
            GL.Disable(EnableCap.Blend);
        }
        else
        {
            GL.Enable(EnableCap.Blend);
            if (blendMode == 1)
            {
                GL.BlendFunc(AdditiveAlphaEnabled ? BlendingFactor.SrcAlpha : BlendingFactor.One, BlendingFactor.One);
            }
            else if (blendMode == 2)
            {
                GL.BlendFuncSeparate(
                    BlendingFactorSrc.SrcAlpha,
                    BlendingFactorDest.One,
                    BlendingFactorSrc.One,
                    BlendingFactorDest.One);
            }
            else if (blendMode == 3)
            {
                GL.BlendFunc(BlendingFactor.DstColor, BlendingFactor.SrcColor);
            }
            else if (blendMode == 4)
            {
                GL.BlendFunc(BlendingFactor.DstColor, BlendingFactor.Zero);
            }
            else if (blendMode == 6)
            {
                GL.BlendFuncSeparate(BlendingFactorSrc.SrcAlpha, BlendingFactorDest.OneMinusSrcAlpha,
                    BlendingFactorSrc.One, BlendingFactorDest.OneMinusSrcAlpha);
            }
            else if (blendMode == 7)
            {
                GL.BlendFunc(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
            }
            else
            {
                GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            }
        }

        lastBlendMode = blendMode;
    }

    private static bool IsFogBakeItem(MeshDrawItem item)
    {
        return item.TerrainMode == 31
            && item.CameraPass == 2
            && item.RenderTargetTextureId < 0
            && item.Glow == 0
            && item.InstanceCount == 0
            && item.Additive == 0
            && item.Indices is not null && item.Indices.Length >= 6
            && item.Vertices is not null && item.Vertices.Length >= 9
            && IsIdentityModel(item);
    }

    private void ApplyFogBake(List<MeshDrawItem> items)
    {
        if (!FogBakeEnabled)
        {
            return;
        }

        List<int> layerIndices = null;
        for (int i = 0; i < items.Count; i++)
        {
            if (IsFogBakeItem(items[i]))
            {
                layerIndices ??= new List<int>();
                layerIndices.Add(i);
            }
        }

        if (layerIndices is null || layerIndices.Count == 0 || layerIndices.Count > FogBakeMaxLayers)
        {
            return;
        }

        int layerCount = layerIndices.Count;
        int grid = layerCount <= 1 ? 1 : layerCount <= 4 ? 2 : 4;
        int targetSize = grid * FogBakeTileSize;
        float minX = float.MaxValue;
        float minZ = float.MaxValue;
        float maxX = float.MinValue;
        float maxZ = float.MinValue;
        float minY = float.MaxValue;
        long signature = 1469598103934665603L;
        for (int k = 0; k < layerCount; k++)
        {
            MeshDrawItem item = items[layerIndices[k]];
            float[] vertices = item.Vertices;
            for (int v = 0; v + 2 < vertices.Length; v += 3)
            {
                float x = vertices[v];
                float y = vertices[v + 1];
                float z = vertices[v + 2];
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
            }

            signature = (signature ^ item.MeshId) * 1099511628211L;
            signature = (signature ^ item.MeshVersion) * 1099511628211L;
            signature = (signature ^ item.Vertices.Length) * 1099511628211L;
            signature = (signature ^ item.Indices.Length) * 1099511628211L;
            signature = (signature ^ k) * 1099511628211L;
            if (item.Colors is not null && item.Colors.Length >= 4)
            {
                signature = (signature ^ BitConverter.SingleToInt32Bits(item.Colors[0])) * 1099511628211L;
                signature = (signature ^ BitConverter.SingleToInt32Bits(item.Colors[3])) * 1099511628211L;
                int mid = item.Colors.Length / 2;
                signature = (signature ^ BitConverter.SingleToInt32Bits(item.Colors[mid])) * 1099511628211L;
            }

            signature = (signature ^ BitConverter.SingleToInt32Bits(item.R)) * 1099511628211L;
            signature = (signature ^ BitConverter.SingleToInt32Bits(item.G)) * 1099511628211L;
            signature = (signature ^ BitConverter.SingleToInt32Bits(item.B)) * 1099511628211L;
            signature = (signature ^ BitConverter.SingleToInt32Bits(item.A)) * 1099511628211L;
            signature = (signature ^ item.TextureId) * 1099511628211L;
        }

        if (maxX - minX < 1f || maxZ - minZ < 1f)
        {
            return;
        }

        signature = (signature ^ BitConverter.SingleToInt32Bits(minX)) * 1099511628211L;
        signature = (signature ^ BitConverter.SingleToInt32Bits(maxX)) * 1099511628211L;
        signature = (signature ^ BitConverter.SingleToInt32Bits(minZ)) * 1099511628211L;
        signature = (signature ^ BitConverter.SingleToInt32Bits(maxZ)) * 1099511628211L;
        signature = (signature ^ layerCount) * 1099511628211L;

        bool needsBake = !fogBakeHasBake || signature != fogBakeSignature || fogBakeGrid != grid;
        if (needsBake)
        {
            if (!fogBakeRegistered || fogBakeGrid != grid)
            {
                fogBakeGrid = grid;
                Engine.RegisterTexture(FogBakeTargetId, targetSize, targetSize, Array.Empty<byte>(), false, true);
                fogBakeRegistered = true;
            }

            fogBakeRevision++;
        }

        float baseSx = 2f / (maxX - minX);
        float baseTx = -(maxX + minX) / (maxX - minX);
        float baseSz = 2f / (maxZ - minZ);
        float baseTz = -(maxZ + minZ) / (maxZ - minZ);
        List<MeshDrawItem> fboCopies = needsBake ? new List<MeshDrawItem>(layerCount) : null;
        fogBakeReturnScratch.Clear();
        for (int k = 0; k < layerCount; k++)
        {
            int index = layerIndices[k];
            MeshDrawItem original = items[index];
            float tileX = k % grid;
            float tileY = k / grid;
            if (needsBake)
            {
                var tileOrtho = new MeshMatrix4(
                    baseSx / grid, 0f, 0f, baseTx / grid + tileX * 2f / grid - (1f - 1f / grid),
                    0f, 0f, baseSz / grid, baseTz / grid + tileY * 2f / grid - (1f - 1f / grid),
                    0f, 0f, 0f, 0f,
                    0f, 0f, 0f, 1f);
                MeshDrawItem copy = EngineMeshQueue.Rent();
                copy.MeshId = original.MeshId;
                copy.MeshVersion = original.MeshVersion;
                copy.Vertices = original.Vertices;
                copy.Uvs = original.Uvs;
                copy.Uvs2 = original.Uvs2;
                copy.Colors = original.Colors;
                copy.Normals = Array.Empty<float>();
                copy.Indices = original.Indices;
                copy.TextureId = original.TextureId;
                copy.DetailTexId = original.DetailTexId;
                copy.TerrainMode = 31;
                copy.R = original.R;
                copy.G = original.G;
                copy.B = original.B;
                copy.A = original.A;
                copy.CameraPass = 2;
                copy.RenderQueue = original.RenderQueue;
                copy.DepthTest = false;
                copy.DepthWrite = false;
                copy.ViewProjValue = tileOrtho;
                copy.RenderTargetTextureId = FogBakeTargetId;
                copy.RenderTargetIsFloat = false;
                fboCopies.Add(copy);
            }

            MeshDrawItem quad = CreateFogQuad(fogBakeRevision, original, minX, minY, minZ, maxX, maxZ, tileX / grid, tileY / grid, (tileX + 1f) / grid, (tileY + 1f) / grid);
            items[index] = quad;
            fogBakeReturnScratch.Add(original);
        }

        EngineMeshQueue.Return(fogBakeReturnScratch);
        if (needsBake)
        {
            items.InsertRange(layerIndices[0], fboCopies);
            fogBakeMipmapPending = true;
            fogBakeHasBake = true;
            fogBakeSignature = signature;
            if (fogBakeLogCount++ < 6)
            {
                Engine.Log.Message($"[gl] fog bake rev {fogBakeRevision}: layers={layerCount} grid={grid} bounds=({minX:F1},{minZ:F1})-({maxX:F1},{maxZ:F1}) size={targetSize}");
            }
        }
    }

    private MeshDrawItem CreateFogQuad(int revision, MeshDrawItem original, float minX, float minY, float minZ, float maxX, float maxZ, float u0, float v0, float u1, float v1)
    {
        MeshDrawItem quad = EngineMeshQueue.Rent();
        quad.MeshId = FogBakeTargetId ^ 0x51;
        quad.MeshVersion = revision;
        quad.Vertices = new[] { minX, minY, minZ, maxX, minY, minZ, maxX, minY, maxZ, minX, minY, maxZ };
        quad.Uvs = new[] { u0, v0, 0f, u1, v0, 0f, u1, v1, 0f, u0, v1, 0f };
        quad.Indices = new[] { 0, 1, 2, 0, 2, 3 };
        quad.Colors = Array.Empty<float>();
        quad.Normals = Array.Empty<float>();
        quad.Uvs2 = Array.Empty<float>();
        quad.TextureId = FogBakeTargetId;
        quad.TerrainMode = 6;
        quad.CameraPass = 2;
        quad.RenderQueue = original.RenderQueue;
        quad.DepthTest = original.DepthTest;
        quad.DepthWrite = original.DepthWrite;
        quad.ViewProjValue = original.ViewProjValue;
        quad.WorldToCameraValue = original.WorldToCameraValue;
        quad.CameraPositionX = original.CameraPositionX;
        quad.CameraPositionY = original.CameraPositionY;
        quad.CameraPositionZ = original.CameraPositionZ;
        quad.SunDirectionX = original.SunDirectionX;
        quad.SunDirectionY = original.SunDirectionY;
        quad.SunDirectionZ = original.SunDirectionZ;
        quad.CameraScreenWidth = original.CameraScreenWidth;
        quad.CameraScreenHeight = original.CameraScreenHeight;
        quad.R = 1f;
        quad.G = 1f;
        quad.B = 1f;
        quad.A = 1f;
        quad.RenderTargetTextureId = -1;
        return quad;
    }
}
