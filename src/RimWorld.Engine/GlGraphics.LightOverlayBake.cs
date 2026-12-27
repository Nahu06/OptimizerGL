using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private const int LightOverlayBakeTargetId = 0x4C4F5631;
    private const int LightOverlayBakedQuadMode = 62;
    private const int LightOverlayRawBakeMode = 63;
    private static readonly bool LightOverlayBakeEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BAKE_LIGHTOVERLAY"), "off", StringComparison.OrdinalIgnoreCase);
    private readonly List<MeshDrawItem> lightBakeReturnScratch = new();
    private bool lightBakeRegistered;
    private bool lightBakeHasBake;
    private bool lightBakeMipmapPending;
    private long lightBakeSignature;
    private int lightBakeRevision;
    private int lightBakeLogCount;
    private int lightBakeSize;
    private bool lightBakeDiagLogged;

    private static bool IsLightOverlayBakeItem(MeshDrawItem item)
    {
        return item.TerrainMode == 27
            && item.CameraPass == 2
            && item.RenderTargetTextureId < 0
            && item.Glow == 0
            && item.InstanceCount == 0
            && item.Additive == 0
            && item.Indices is not null && item.Indices.Length >= 6
            && item.Vertices is not null && item.Vertices.Length >= 9
            && IsIdentityModel(item);
    }

    private void ApplyLightOverlayBake(List<MeshDrawItem> items)
    {
        if (!LightOverlayBakeEnabled)
        {
            return;
        }

        if (!lightBakeDiagLogged)
        {
            int logged = 0;
            for (int i = 0; i < items.Count && logged < 4; i++)
            {
                MeshDrawItem d = items[i];
                if (d.TerrainMode == 27)
                {
                    logged++;
                    string prev = i > 0 ? items[i - 1].TerrainMode + "/" + items[i - 1].RenderQueue : "none";
                    string next = i + 1 < items.Count ? items[i + 1].TerrainMode + "/" + items[i + 1].RenderQueue : "none";
                    Engine.Log.Message($"[gl] lodiag i={i} q={d.RenderQueue} pass={d.CameraPass} depthT={d.DepthTest} depthW={d.DepthWrite} add={d.Additive} glow={d.Glow} inst={d.InstanceCount} rt={d.RenderTargetTextureId} ident={IsIdentityModel(d)} v={d.Vertices?.Length} idx={d.Indices?.Length} col=({d.R},{d.G},{d.B},{d.A}) prev={prev} next={next}");
                }
            }

            lightBakeDiagLogged = true;
        }

        int first = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].TextureId == LightOverlayBakeTargetId && items[i].TerrainMode == LightOverlayBakedQuadMode)
            {
                items.RemoveAt(i);
                i--;
                continue;
            }

            if (first < 0 && IsLightOverlayBakeItem(items[i]))
            {
                first = i;
            }
        }

        if (first < 0)
        {
            return;
        }

        MeshDrawItem baseItem = items[first];
        bool baseDepthTest = baseItem.DepthTest;
        bool baseDepthWrite = baseItem.DepthWrite;
        MeshMatrix4 baseViewProj = baseItem.ViewProjValue;
        MeshMatrix4 baseWorldToCamera = baseItem.WorldToCameraValue;
        float colorR = baseItem.R;
        float colorG = baseItem.G;
        float colorB = baseItem.B;
        float colorA = baseItem.A;
        int last = first;
        while (last + 1 < items.Count)
        {
            MeshDrawItem next = items[last + 1];
            if (!IsLightOverlayBakeItem(next)
                || next.CameraPass != 2
                || next.DepthTest != baseDepthTest
                || next.DepthWrite != baseDepthWrite)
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

        if (lightBakeSize <= 0)
        {
            lightBakeSize = 2048;
        }

        bool needsBake = !lightBakeHasBake || signature != lightBakeSignature;
        if (needsBake)
        {
            if (!lightBakeRegistered)
            {
                Engine.RegisterTexture(LightOverlayBakeTargetId, lightBakeSize, lightBakeSize, Array.Empty<byte>(), false, true);
                lightBakeRegistered = true;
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
            for (int i = first; i <= last; i++)
            {
                MeshDrawItem item = items[i];
                item.RenderTargetTextureId = LightOverlayBakeTargetId;
                item.RenderTargetIsFloat = false;
                item.DepthTest = false;
                item.DepthWrite = false;
                item.TerrainMode = LightOverlayRawBakeMode;
                item.ViewProjValue = ortho;
            }

            lightBakeRevision++;
            MeshDrawItem quad = CreateLightOverlayQuad(lightBakeRevision, baseItem, minX, minY, minZ, maxX, maxZ,
                baseViewProj, baseWorldToCamera, baseDepthTest, baseDepthWrite, colorR, colorG, colorB, colorA);
            items.Insert(last + 1, quad);
            lightBakeHasBake = true;
            lightBakeSignature = signature;
            lightBakeMipmapPending = true;
            if (lightBakeLogCount++ < 6)
            {
                Engine.Log.Message($"[gl] light overlay bake rev {lightBakeRevision}: run={runLength} queue={baseItem.RenderQueue} bounds=({minX:F1},{minZ:F1})-({maxX:F1},{maxZ:F1}) solid=({colorR:F2},{colorG:F2},{colorB:F2},{colorA:F2})");
            }

            return;
        }

        MeshDrawItem cachedQuad = CreateLightOverlayQuad(lightBakeRevision, baseItem, minX, minY, minZ, maxX, maxZ,
            baseViewProj, baseWorldToCamera, baseDepthTest, baseDepthWrite, colorR, colorG, colorB, colorA);
        lightBakeReturnScratch.Clear();
        for (int i = first; i <= last; i++)
        {
            lightBakeReturnScratch.Add(items[i]);
        }

        items.RemoveRange(first, runLength);
        items.Insert(first, cachedQuad);
        EngineMeshQueue.Return(lightBakeReturnScratch);
    }

    private MeshDrawItem CreateLightOverlayQuad(int revision, MeshDrawItem baseItem, float minX, float minY, float minZ, float maxX, float maxZ,
        MeshMatrix4 viewProj, MeshMatrix4 worldToCamera, bool depthTest, bool depthWrite, float r, float g, float b, float a)
    {
        MeshDrawItem quad = EngineMeshQueue.Rent();
        quad.MeshId = LightOverlayBakeTargetId ^ 0x51;
        quad.MeshVersion = revision;
        quad.Vertices = new[] { minX, minY, minZ, maxX, minY, minZ, maxX, minY, maxZ, minX, minY, maxZ };
        quad.Uvs = new[] { 0f, 0f, 0f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, 1f, 0f };
        quad.Indices = new[] { 0, 1, 2, 0, 2, 3 };
        quad.Colors = Array.Empty<float>();
        quad.Normals = Array.Empty<float>();
        quad.Uvs2 = Array.Empty<float>();
        quad.TextureId = LightOverlayBakeTargetId;
        quad.TerrainMode = LightOverlayBakedQuadMode;
        quad.CullMode = MeshDrawItem.CullNone;
        quad.CameraPass = 2;
        quad.RenderQueue = baseItem.RenderQueue;
        quad.DepthTest = depthTest;
        quad.DepthWrite = depthWrite;
        quad.ViewProjValue = viewProj;
        quad.WorldToCameraValue = worldToCamera;
        quad.CameraPositionX = baseItem.CameraPositionX;
        quad.CameraPositionY = baseItem.CameraPositionY;
        quad.CameraPositionZ = baseItem.CameraPositionZ;
        quad.SunDirectionX = baseItem.SunDirectionX;
        quad.SunDirectionY = baseItem.SunDirectionY;
        quad.SunDirectionZ = baseItem.SunDirectionZ;
        quad.CameraScreenWidth = baseItem.CameraScreenWidth;
        quad.CameraScreenHeight = baseItem.CameraScreenHeight;
        quad.R = r;
        quad.G = g;
        quad.B = b;
        quad.A = a;
        quad.RenderTargetTextureId = -1;
        return quad;
    }

    internal void LightOverlayBakeEndOfFlush()
    {
        if (!lightBakeMipmapPending)
        {
            return;
        }

        lightBakeMipmapPending = false;
        RenderTargetBuffers target = EnsureRenderTarget(LightOverlayBakeTargetId, false);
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
        meshActiveTextureUnit = -1;
        uiStateCache.InvalidateBindings();
    }
}
