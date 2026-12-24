using System;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static readonly bool UiDrawDisabledForProfile = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_UI_DRAW"), "1", StringComparison.Ordinal);

    private void DrawQuad(int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, float r, float g, float b, float a)
    {
        quad[0] = x; quad[1] = y; quad[2] = u0; quad[3] = v0;
        quad[4] = x + width; quad[5] = y; quad[6] = u1; quad[7] = v0;
        quad[8] = x; quad[9] = y + height; quad[10] = u0; quad[11] = v1;
        quad[12] = x + width; quad[13] = y; quad[14] = u1; quad[15] = v0;
        quad[16] = x + width; quad[17] = y + height; quad[18] = u1; quad[19] = v1;
        quad[20] = x; quad[21] = y + height; quad[22] = u0; quad[23] = v1;

        DrawQuadCore(texture, blackTexture, 0, r, g, b, a, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f);
    }

    private void DrawQuadCore(int texture, int maskTexture, int uiMode, float r, float g, float b, float a, float mr, float mg, float mb, float ma, float c2r, float c2g, float c2b, float c2a)
    {
        if (UiDrawDisabledForProfile)
        {
            return;
        }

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
        bool changed = uiStateCache.SetUniform4(colorLocation, 0, r, g, b, a, cacheEnabled, out bool attempted);
        if (attempted)
        {
            uniformAttempts++;
            if (changed)
            {
                uniformUploads++;
            }
        }
        changed = uiStateCache.SetUniform4(matColorLocation, 1, mr, mg, mb, ma, cacheEnabled, out attempted);
        if (attempted)
        {
            uniformAttempts++;
            if (changed)
            {
                uniformUploads++;
            }
        }
        changed = uiStateCache.SetUniform4(colorTwoLocation, 2, c2r, c2g, c2b, c2a, cacheEnabled, out attempted);
        if (attempted)
        {
            uniformAttempts++;
            if (changed)
            {
                uniformUploads++;
            }
        }
        changed = uiStateCache.SetMode(uiModeLocation, uiMode, cacheEnabled, out attempted);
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
        int uploadOffset = 0;
        int firstVertex = 0;
        if (UiVertexRingActive)
        {
            if (uiBufferNeedsReset || uiQuadCursor >= UiQuadCapacity)
            {
                GL.BufferData(BufferTarget.ArrayBuffer, UiBufferByteCount, IntPtr.Zero, BufferUsageHint.StreamDraw);
                uiQuadCursor = 0;
                uiBufferNeedsReset = false;
            }

            uploadOffset = uiQuadCursor * UiQuadByteCount;
            firstVertex = uiQuadCursor * UiQuadVertexCount;
            uiQuadCursor++;
        }
        long uploadStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        if (!UiVertexRingDisabled && UiVertexBufferDataForced)
        {
            GL.BufferData(BufferTarget.ArrayBuffer, UiQuadByteCount, quad, BufferUsageHint.StreamDraw);
        }
        else
        {
            GL.BufferSubData(BufferTarget.ArrayBuffer, (IntPtr)uploadOffset, UiQuadByteCount, quad);
        }
        long uploadRecordStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        PerformanceDiagnostics.RecordUiBufferUpload(UiQuadByteCount);
        PerformanceDiagnostics.RecordUiRecord(uploadRecordStart);
        PerformanceDiagnostics.RecordUiUploadSubmit(uploadStart);
        long drawStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        GL.DrawArrays(PrimitiveType.Triangles, firstVertex, UiQuadVertexCount);
        long drawRecordStart = detail ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        PerformanceDiagnostics.RecordUiDrawCall();
        PerformanceDiagnostics.RecordUiRecord(drawRecordStart);
        PerformanceDiagnostics.RecordUiDrawSubmit(drawStart);
        PerformanceDiagnostics.RecordUiGlSubmit(submitStart);
    }
}
