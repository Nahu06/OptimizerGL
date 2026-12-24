using System;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private int atlasBlitProgram;
    private int atlasBlitVao;
    private int atlasBlitVbo;
    private int atlasBlitRectLocation;
    private int atlasBlitTargetSizeLocation;
    private int atlasBlitColorLocation;
    private int atlasBlitTextureLocation;

    private void EnsureAtlasBlitProgram()
    {
        if (atlasBlitProgram != 0)
        {
            return;
        }

        const string vertex = """
            #version 330 core
            layout(location = 0) in vec2 aPos;
            layout(location = 1) in vec2 aUv;
            uniform vec4 uRect;
            uniform vec2 uTargetSize;
            out vec2 vUv;
            void main()
            {
                vec2 p = uRect.xy + aPos * uRect.zw;
                vec2 ndc = vec2(p.x / uTargetSize.x * 2.0 - 1.0, p.y / uTargetSize.y * 2.0 - 1.0);
                gl_Position = vec4(ndc, 0.0, 1.0);
                vUv = aUv;
            }
            """;
        const string fragment = """
            #version 330 core
            in vec2 vUv;
            uniform sampler2D uTex;
            uniform vec4 uColor;
            out vec4 FragColor;
            void main()
            {
                FragColor = texture(uTex, vUv) * uColor;
            }
            """;
        atlasBlitProgram = BuildMeshProgram(vertex, fragment);
        atlasBlitRectLocation = GL.GetUniformLocation(atlasBlitProgram, "uRect");
        atlasBlitTargetSizeLocation = GL.GetUniformLocation(atlasBlitProgram, "uTargetSize");
        atlasBlitColorLocation = GL.GetUniformLocation(atlasBlitProgram, "uColor");
        atlasBlitTextureLocation = GL.GetUniformLocation(atlasBlitProgram, "uTex");
        atlasBlitVao = GL.GenVertexArray();
        atlasBlitVbo = GL.GenBuffer();
        GL.BindVertexArray(atlasBlitVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, atlasBlitVbo);
        float[] data = { 0f, 0f, 0f, 0f, 1f, 0f, 1f, 0f, 1f, 1f, 1f, 1f, 0f, 1f, 0f, 1f };
        GL.BufferData(BufferTarget.ArrayBuffer, data.Length * sizeof(float), data, BufferUsageHint.StaticDraw);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
        GL.EnableVertexAttribArray(1);
        GL.BindVertexArray(0);
        GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
    }

    public void BlitToRenderTarget(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        if (width <= 0f || height <= 0f)
        {
            return;
        }

        RenderTargetBuffers target = EnsureRenderTarget(targetTextureId, false);
        if (target is null)
        {
            return;
        }

        EnsureAtlasBlitProgram();
        GL.ActiveTexture(TextureUnit.Texture0);
        int sourceGl = EnsureTexture(texture, out _);
        if (sourceGl < 0)
        {
            return;
        }

        bool scissorWasEnabled = GL.IsEnabled(EnableCap.ScissorTest);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, target.Framebuffer);
        GL.Viewport(0, 0, target.Width, target.Height);
        if (scissorWasEnabled)
        {
            GL.Disable(EnableCap.ScissorTest);
        }

        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.StencilTest);
        GL.Disable(EnableCap.PolygonOffsetFill);
        GL.Disable(EnableCap.Blend);
        GL.ColorMask(true, true, true, true);
        GL.UseProgram(atlasBlitProgram);
        GL.Uniform4(atlasBlitRectLocation, x, y, width, height);
        GL.Uniform2(atlasBlitTargetSizeLocation, (float)target.Width, (float)target.Height);
        Decode(rgba, out float r, out float g, out float b, out float a);
        GL.Uniform4(atlasBlitColorLocation, r, g, b, a);
        GL.Uniform1(atlasBlitTextureLocation, 0);
        GL.BindTexture(TextureTarget.Texture2D, sourceGl);
        GL.BindVertexArray(atlasBlitVao);
        GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);
        GL.BindVertexArray(0);
        GL.UseProgram(0);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        GL.Viewport(0, 0, Engine.ScreenWidth, Engine.ScreenHeight);
        if (scissorWasEnabled)
        {
            GL.Enable(EnableCap.ScissorTest);
        }

        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        uiProgramBound = false;
        uiVertexArrayBound = false;
        uiArrayBufferBound = false;
        uiStateCache.InvalidateBindings();
        meshActiveTextureUnit = -1;
        Engine.MarkAliasesSamplingDirty(targetTextureId);
    }

    private void DisposeAtlasBlit()
    {
        if (atlasBlitProgram != 0)
        {
            GL.DeleteProgram(atlasBlitProgram);
            atlasBlitProgram = 0;
        }

        if (atlasBlitVao != 0)
        {
            GL.DeleteVertexArray(atlasBlitVao);
            atlasBlitVao = 0;
        }

        if (atlasBlitVbo != 0)
        {
            GL.DeleteBuffer(atlasBlitVbo);
            atlasBlitVbo = 0;
        }
    }
}
