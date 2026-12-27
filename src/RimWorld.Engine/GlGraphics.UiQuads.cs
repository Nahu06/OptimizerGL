using System;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static readonly bool UiDrawDisabledForProfile = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_UI_DRAW"), "1", StringComparison.Ordinal);

    private const int UiBatchMaxQuads = 512;
    private readonly float[] uiBatchVertices = new float[UiBatchMaxQuads * UiQuadFloatCount];
    private int uiBatchCount;
    private int uiBatchTexture;
    private int uiBatchMaskTexture;
    private int uiBatchUiMode;
    private int uiBatchTextureId = -1;
    private int uiBatchMaskTextureId = -1;

    private void DrawQuad(int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, float r, float g, float b, float a, int textureId = -1, int maskTextureId = -1)
    {
        quad[0] = x; quad[1] = y; quad[2] = u0; quad[3] = v0;
        quad[4] = x + width; quad[5] = y; quad[6] = u1; quad[7] = v0;
        quad[8] = x; quad[9] = y + height; quad[10] = u0; quad[11] = v1;
        quad[12] = x + width; quad[13] = y; quad[14] = u1; quad[15] = v0;
        quad[16] = x + width; quad[17] = y + height; quad[18] = u1; quad[19] = v1;
        quad[20] = x; quad[21] = y + height; quad[22] = u0; quad[23] = v1;

        DrawQuadCore(texture, blackTexture, 0, r, g, b, a, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, textureId, maskTextureId);
    }

    private void DrawQuadCore(int texture, int maskTexture, int uiMode, float r, float g, float b, float a, float mr, float mg, float mb, float ma, float c2r, float c2g, float c2b, float c2a, int textureId = -1, int maskTextureId = -1)
    {
        if (UiDrawDisabledForProfile)
        {
            return;
        }

        FlushUiBatchIfBatchTextureDirty();

        if (uiBatchCount > 0
            && (texture != uiBatchTexture || maskTexture != uiBatchMaskTexture || uiMode != uiBatchUiMode))
        {
            FlushUiBatch();
        }

        if (uiBatchCount == 0)
        {
            uiBatchTexture = texture;
            uiBatchMaskTexture = maskTexture;
            uiBatchUiMode = uiMode;
            uiBatchTextureId = textureId;
            uiBatchMaskTextureId = maskTextureId;
        }

        int offset = uiBatchCount * UiQuadFloatCount;
        for (int v = 0; v < UiQuadVertexCount; v++)
        {
            int src = v * 4;
            int dst = offset + v * UiVertexFloatCount;
            uiBatchVertices[dst] = quad[src];
            uiBatchVertices[dst + 1] = quad[src + 1];
            uiBatchVertices[dst + 2] = quad[src + 2];
            uiBatchVertices[dst + 3] = quad[src + 3];
            uiBatchVertices[dst + 4] = r;
            uiBatchVertices[dst + 5] = g;
            uiBatchVertices[dst + 6] = b;
            uiBatchVertices[dst + 7] = a;
            uiBatchVertices[dst + 8] = mr;
            uiBatchVertices[dst + 9] = mg;
            uiBatchVertices[dst + 10] = mb;
            uiBatchVertices[dst + 11] = ma;
            uiBatchVertices[dst + 12] = c2r;
            uiBatchVertices[dst + 13] = c2g;
            uiBatchVertices[dst + 14] = c2b;
            uiBatchVertices[dst + 15] = c2a;
        }

        uiBatchCount++;
        if (uiBatchCount >= UiBatchMaxQuads)
        {
            FlushUiBatch();
        }
    }

    private void FlushUiBatchIfBatchTextureDirty()
    {
        if (uiBatchCount <= 0)
        {
            return;
        }

        Engine.TextureInfo texture = uiBatchTextureId >= 0 ? Engine.GetTexture(uiBatchTextureId) : null;
        Engine.TextureInfo mask = uiBatchMaskTextureId >= 0 ? Engine.GetTexture(uiBatchMaskTextureId) : null;
        if (IsUiTextureDirty(texture) || IsUiTextureDirty(mask))
        {
            // Los verts ya en el lote pueden usar el GL id viejo. No mezclar
            // esos quads con el contenido o sampling recien actualizado.
            FlushUiBatch();
        }
    }

    private static bool IsUiTextureDirty(Engine.TextureInfo info)
    {
        if (info is null)
        {
            return false;
        }

        if (info.Dirty || info.SamplingDirty)
        {
            return true;
        }

        if (info.AliasId >= 0)
        {
            return IsUiTextureDirty(Engine.GetTexture(info.AliasId));
        }

        return false;
    }

    internal unsafe void FlushUiBatch()
    {
        FlushAtlasBlits();

        if (uiBatchCount == 0)
        {
            uiBatchTextureId = -1;
            uiBatchMaskTextureId = -1;
            return;
        }

        // Los samplers del mesh no deben contaminar el sampling de la UI.
        ResetMeshSamplers();

        // La UI se dibuja en el framebuffer y viewport de pantalla. Atlas
        // restaura su estado previo; este caller fija nuevamente el contrato UI.
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        GL.Viewport(0, 0, Width, Height);

        int count = uiBatchCount;
        int texture = uiBatchTexture;
        int maskTexture = uiBatchMaskTexture;
        int uiMode = uiBatchUiMode;
        uiBatchCount = 0;
        uiBatchTextureId = -1;
        uiBatchMaskTextureId = -1;

        bool detail = PerformanceDiagnostics.UiDiagnosticsEnabled;
        long submitStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        long stateStart = submitStart;
        long programStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        if (!uiProgramBound)
        {
            GL.UseProgram(program);
            uiProgramBound = true;
        }
        PerformanceDiagnostics.RecordUiProgramSubmit(programStart);

        long uniformStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        int width = uiFrameWidth;
        int height = uiFrameHeight;
        if (width < 0)
        {
            width = Width;
            height = Height;
            uiFrameWidth = width;
            uiFrameHeight = height;
        }
        if (screenLocation >= 0 && (uiScreenWidth != width || uiScreenHeight != height))
        {
            long screenUniformUploadStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
            GL.Uniform2(screenLocation, (float)width, (float)height);
            PerformanceDiagnostics.RecordUiUniformApiSubmit(screenUniformUploadStart);
            uiScreenWidth = width;
            uiScreenHeight = height;
            PerformanceDiagnostics.RecordUiUniform(true);
        }
        bool cacheEnabled = !UiStateCacheDisabled;
        int uniformAttempts = 0;
        int uniformUploads = 0;
        bool changed = uiStateCache.SetMode(uiModeLocation, uiMode, cacheEnabled, out bool attempted);
        if (attempted)
        {
            uniformAttempts++;
            if (changed)
            {
                uniformUploads++;
            }
        }
        long uniformsRecordStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        PerformanceDiagnostics.RecordUiUniforms(uniformAttempts, uniformUploads);
        PerformanceDiagnostics.RecordUiRecord(uniformsRecordStart);
        PerformanceDiagnostics.RecordUiUniformSubmit(uniformStart);

        long bindStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        uiStateCache.BindTexture(1, maskTexture, cacheEnabled);
        uiStateCache.BindTexture(0, texture, cacheEnabled);
        if (!uiVertexArrayBound)
        {
            GL.BindVertexArray(vao);
            uiVertexArrayBound = true;
            uiArrayBufferBound = false;
        }
        if (!uiArrayBufferBound)
        {
            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            uiArrayBufferBound = true;
        }
        PerformanceDiagnostics.RecordUiBindSubmit(bindStart);
        PerformanceDiagnostics.RecordUiStateSubmit(stateStart);

        if (UiVertexRingActive)
        {
            int srcQuad = 0;
            int remaining = count;
            while (remaining > 0)
            {
                if (uiBufferNeedsReset || uiQuadCursor >= UiQuadCapacity)
                {
                    GL.BufferData(BufferTarget.ArrayBuffer, UiBufferByteCount, IntPtr.Zero, BufferUsageHint.StreamDraw);
                    uiQuadCursor = 0;
                    uiBufferNeedsReset = false;
                }

                int chunk = Math.Min(remaining, UiQuadCapacity - uiQuadCursor);
                long uploadStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
                fixed (float* src = &uiBatchVertices[srcQuad * UiQuadFloatCount])
                {
                    GL.BufferSubData(BufferTarget.ArrayBuffer, (IntPtr)(uiQuadCursor * UiQuadByteCount), chunk * UiQuadByteCount, (IntPtr)src);
                }
                long uploadRecordStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
                PerformanceDiagnostics.RecordUiBufferUpload(chunk * UiQuadByteCount);
                PerformanceDiagnostics.RecordUiRecord(uploadRecordStart);
                PerformanceDiagnostics.RecordUiUploadSubmit(uploadStart);

                long drawStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
                GL.DrawArrays(PrimitiveType.Triangles, uiQuadCursor * UiQuadVertexCount, chunk * UiQuadVertexCount);
                long drawRecordStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
                PerformanceDiagnostics.RecordUiDrawCall();
                PerformanceDiagnostics.RecordUiRecord(drawRecordStart);
                PerformanceDiagnostics.RecordUiDrawSubmit(drawStart);

                uiQuadCursor += chunk;
                srcQuad += chunk;
                remaining -= chunk;
            }
        }
        else
        {
            long uploadStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
            fixed (float* src = uiBatchVertices)
            {
                GL.BufferData(BufferTarget.ArrayBuffer, count * UiQuadByteCount, (IntPtr)src, BufferUsageHint.StreamDraw);
            }
            long uploadRecordStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
            PerformanceDiagnostics.RecordUiBufferUpload(count * UiQuadByteCount);
            PerformanceDiagnostics.RecordUiRecord(uploadRecordStart);
            PerformanceDiagnostics.RecordUiUploadSubmit(uploadStart);

            long drawStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
            GL.DrawArrays(PrimitiveType.Triangles, 0, count * UiQuadVertexCount);
            long drawRecordStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
            PerformanceDiagnostics.RecordUiDrawCall();
            PerformanceDiagnostics.RecordUiRecord(drawRecordStart);
            PerformanceDiagnostics.RecordUiDrawSubmit(drawStart);
        }

        PerformanceDiagnostics.RecordUiGlSubmit(submitStart);
    }
}
