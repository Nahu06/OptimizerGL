using System;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private int atlasBlitProgram;
    private int atlasBlitVao;
    private int atlasBlitVbo;
    private int atlasBlitTargetSizeLocation;
    private int atlasBlitTextureLocation;

    private const int AtlasBlitBatchMaxQuads = 256;
    private const int AtlasBlitVertexFloatCount = 12;
    private const int AtlasBlitQuadVertexCount = 6;
    private const int AtlasBlitQuadFloatCount = AtlasBlitQuadVertexCount * AtlasBlitVertexFloatCount;
    private const int AtlasBlitBufferByteCount = AtlasBlitBatchMaxQuads * AtlasBlitQuadFloatCount * sizeof(float);
    private readonly float[] atlasBlitVertices = new float[AtlasBlitBatchMaxQuads * AtlasBlitQuadFloatCount];
    private int atlasBlitCount;
    private int atlasBlitTargetTextureId;
    private int atlasBlitSourceTextureId;
    private int atlasBlitSourceGlTexture;
    private RenderTargetBuffers atlasBlitTarget;
    private bool atlasBlitScissorWasEnabled;
    private AtlasGlState atlasGlState;

    private sealed class AtlasGlState
    {
        public int ReadFramebuffer;
        public int DrawFramebuffer;
        public readonly int[] Viewport = new int[4];
        public readonly int[] ScissorBox = new int[4];
        public bool ScissorEnabled;
        public bool DepthEnabled;
        public bool StencilEnabled;
        public bool PolygonOffsetEnabled;
        public bool BlendEnabled;
        public int BlendSrcRgb;
        public int BlendDstRgb;
        public int BlendSrcAlpha;
        public int BlendDstAlpha;
        public int BlendEquationRgb;
        public int BlendEquationAlpha;
        public readonly bool[] ColorMask = new bool[4];
        public int Program;
        public int VertexArray;
        public int ArrayBuffer;
        public int ActiveTexture;
        public int Texture0;
        public int ActiveTextureBinding;

        public static AtlasGlState Capture()
        {
            var state = new AtlasGlState
            {
                ReadFramebuffer = GL.GetInteger(GetPName.ReadFramebufferBinding),
                DrawFramebuffer = GL.GetInteger(GetPName.DrawFramebufferBinding),
                ScissorEnabled = GL.IsEnabled(EnableCap.ScissorTest),
                DepthEnabled = GL.IsEnabled(EnableCap.DepthTest),
                StencilEnabled = GL.IsEnabled(EnableCap.StencilTest),
                PolygonOffsetEnabled = GL.IsEnabled(EnableCap.PolygonOffsetFill),
                BlendEnabled = GL.IsEnabled(EnableCap.Blend),
                BlendSrcRgb = GL.GetInteger(GetPName.BlendSrcRgb),
                BlendDstRgb = GL.GetInteger(GetPName.BlendDstRgb),
                BlendSrcAlpha = GL.GetInteger(GetPName.BlendSrcAlpha),
                BlendDstAlpha = GL.GetInteger(GetPName.BlendDstAlpha),
                BlendEquationRgb = GL.GetInteger(GetPName.BlendEquationRgb),
                BlendEquationAlpha = GL.GetInteger(GetPName.BlendEquationAlpha),
                Program = GL.GetInteger(GetPName.CurrentProgram),
                VertexArray = GL.GetInteger(GetPName.VertexArrayBinding),
                ArrayBuffer = GL.GetInteger(GetPName.ArrayBufferBinding),
                ActiveTexture = GL.GetInteger(GetPName.ActiveTexture)
            };
            GL.GetInteger(GetPName.Viewport, state.Viewport);
            GL.GetInteger(GetPName.ScissorBox, state.ScissorBox);
            GL.GetBoolean(GetPName.ColorWritemask, state.ColorMask);
            state.ActiveTextureBinding = GL.GetInteger(GetPName.TextureBinding2D);
            GL.ActiveTexture(TextureUnit.Texture0);
            state.Texture0 = GL.GetInteger(GetPName.TextureBinding2D);
            GL.ActiveTexture((TextureUnit)state.ActiveTexture);
            return state;
        }

        public static bool TryCapture(out AtlasGlState state)
        {
            try
            {
                state = Capture();
                return true;
            }
            catch (InvalidOperationException)
            {
                // Los harness headless no inicializan las bindings de OpenTK.
                // En un contexto real, un fallo de captura se trata como un
                // blit no_confirmado y permite el fallback CPU existente.
                state = null;
                return false;
            }
        }

        public void Restore()
        {
            GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, ReadFramebuffer);
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, DrawFramebuffer);
            GL.Viewport(Viewport[0], Viewport[1], Viewport[2], Viewport[3]);
            GL.Scissor(ScissorBox[0], ScissorBox[1], ScissorBox[2], ScissorBox[3]);
            SetEnabled(EnableCap.ScissorTest, ScissorEnabled);
            SetEnabled(EnableCap.DepthTest, DepthEnabled);
            SetEnabled(EnableCap.StencilTest, StencilEnabled);
            SetEnabled(EnableCap.PolygonOffsetFill, PolygonOffsetEnabled);
            SetEnabled(EnableCap.Blend, BlendEnabled);
            GL.BlendFuncSeparate(
                (BlendingFactorSrc)BlendSrcRgb,
                (BlendingFactorDest)BlendDstRgb,
                (BlendingFactorSrc)BlendSrcAlpha,
                (BlendingFactorDest)BlendDstAlpha);
            GL.BlendEquationSeparate((BlendEquationMode)BlendEquationRgb, (BlendEquationMode)BlendEquationAlpha);
            GL.ColorMask(ColorMask[0], ColorMask[1], ColorMask[2], ColorMask[3]);
            GL.UseProgram(Program);
            GL.BindVertexArray(VertexArray);
            GL.BindBuffer(BufferTarget.ArrayBuffer, ArrayBuffer);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, Texture0);
            if (ActiveTexture != (int)TextureUnit.Texture0)
            {
                GL.ActiveTexture((TextureUnit)ActiveTexture);
                GL.BindTexture(TextureTarget.Texture2D, ActiveTextureBinding);
            }

            GL.ActiveTexture((TextureUnit)ActiveTexture);
        }

        private static void SetEnabled(EnableCap cap, bool enabled)
        {
            if (enabled)
            {
                GL.Enable(cap);
            }
            else
            {
                GL.Disable(cap);
            }
        }
    }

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
            layout(location = 2) in vec4 aRect;
            layout(location = 3) in vec4 aColor;
            uniform vec2 uTargetSize;
            out vec2 vUv;
            out vec4 vColor;
            void main()
            {
                vec2 p = aRect.xy + aPos * aRect.zw;
                vec2 ndc = vec2(p.x / uTargetSize.x * 2.0 - 1.0, p.y / uTargetSize.y * 2.0 - 1.0);
                gl_Position = vec4(ndc, 0.0, 1.0);
                vUv = aUv;
                vColor = aColor;
            }
            """;
        const string fragment = """
            #version 330 core
            in vec2 vUv;
            in vec4 vColor;
            uniform sampler2D uTex;
            out vec4 FragColor;
            void main()
            {
                FragColor = texture(uTex, vUv) * vColor;
            }
            """;
        atlasBlitProgram = BuildMeshProgram(vertex, fragment);
        atlasBlitTargetSizeLocation = GL.GetUniformLocation(atlasBlitProgram, "uTargetSize");
        atlasBlitTextureLocation = GL.GetUniformLocation(atlasBlitProgram, "uTex");
        atlasBlitVao = GL.GenVertexArray();
        atlasBlitVbo = GL.GenBuffer();
        GL.BindVertexArray(atlasBlitVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, atlasBlitVbo);
        GL.BufferData(BufferTarget.ArrayBuffer, AtlasBlitBufferByteCount, IntPtr.Zero, BufferUsageHint.StreamDraw);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, AtlasBlitVertexFloatCount * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, AtlasBlitVertexFloatCount * sizeof(float), 2 * sizeof(float));
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, AtlasBlitVertexFloatCount * sizeof(float), 4 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(3, 4, VertexAttribPointerType.Float, false, AtlasBlitVertexFloatCount * sizeof(float), 8 * sizeof(float));
        GL.EnableVertexAttribArray(3);
        GL.BindVertexArray(0);
        GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
    }

    public void BlitToRenderTarget(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        BlitToRenderTargetCore(targetTextureId, texture, x, y, width, height, u0, v0, u1, v1, rgba);
    }

    public bool BlitToRenderTargetAndWait(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        bool result = BlitToRenderTargetCore(targetTextureId, texture, x, y, width, height, u0, v0, u1, v1, rgba);
        if (result)
        {
            FlushAtlasBlits();
        }

        return result;
    }

    private bool BlitToRenderTargetCore(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        if (width <= 0f || height <= 0f)
        {
            return false;
        }

        // La UI debe dibujarse antes de que los ensures del atlas cambien
        // texturas, FBO, VAO o sampling.
        if (uiBatchCount > 0)
        {
            FlushUiBatch();
        }

        if (atlasBlitCount > 0 && atlasBlitTargetTextureId == targetTextureId)
        {
            Engine.TextureInfo targetInfo = Engine.GetTexture(targetTextureId);
            bool stable = targetInfo is not null
                && !targetInfo.Dirty
                && !targetInfo.SamplingDirty
                && renderTargetBuffers.TryGetValue(targetTextureId, out RenderTargetBuffers existing)
                && existing.Width == targetInfo.Width
                && existing.Height == targetInfo.Height
                && existing.Format == targetInfo.Format
                && existing.DepthBits == targetInfo.DepthBits
                && !existing.IsFloat
                && existing.Texture == targetInfo.GlId
                && atlasBlitTarget == existing;
            if (!stable)
            {
                FlushAtlasBlits();
            }
        }

        if (atlasBlitCount > 0)
        {
            Engine.TextureInfo sourceInfo = Engine.GetTexture(texture);
            if (targetTextureId != atlasBlitTargetTextureId
                || texture != atlasBlitSourceTextureId
                || sourceInfo is null
                || sourceInfo.Dirty
                || sourceInfo.SamplingDirty)
            {
                FlushAtlasBlits();
            }
        }

        // Los ensures pueden bindar texturas, crear programs y cambiar FBO/VAO.
        // Guardamos el estado anterior a ellos; si ya habia un lote atlas, este
        // estado es el del propio lote y se restaura antes de cerrarlo.
        bool hadAtlasBatch = atlasBlitCount > 0;
        if (!AtlasGlState.TryCapture(out AtlasGlState ensureState))
        {
            return false;
        }

        AtlasGlState batchState = null;
        bool ensureStateRestored = false;
        bool invalidateBindings = false;
        try
        {
            RenderTargetBuffers target = EnsureRenderTarget(targetTextureId, false);
            if (target is null)
            {
                return false;
            }

            EnsureAtlasBlitProgram();
            GL.ActiveTexture(TextureUnit.Texture0);
            int sourceGl = EnsureTexture(texture, out _);
            if (sourceGl < 0)
            {
                return false;
            }

            // Deshacer los binds de los ensures antes de decidir si hay que
            // cerrar el lote anterior. Asi el draw usa un estado atlas valido.
            ensureState.Restore();
            ensureStateRestored = true;
            invalidateBindings = true;

            if (atlasBlitCount > 0
                && (targetTextureId != atlasBlitTargetTextureId || sourceGl != atlasBlitSourceGlTexture))
            {
                FlushAtlasBlits();
            }

            if (atlasBlitCount == 0)
            {
                // Si se cerro un lote, ensureState pertencia a ese lote; el
                // estado nuevo debe capturarse despues de su restauracion.
                if (hadAtlasBatch && !AtlasGlState.TryCapture(out batchState))
                {
                    return false;
                }

                if (!hadAtlasBatch)
                {
                    batchState = ensureState;
                }

                StartAtlasBlitBatch(targetTextureId, target, texture, sourceGl, batchState);
                batchState = null; // El lote ahora es dueño del estado.
            }

            Decode(rgba, out float r, out float g, out float b, out float a);
            WriteAtlasBlitVertex(0, 0f, 0f, u0, v0, x, y, width, height, r, g, b, a);
            WriteAtlasBlitVertex(1, 1f, 0f, u1, v0, x, y, width, height, r, g, b, a);
            WriteAtlasBlitVertex(2, 1f, 1f, u1, v1, x, y, width, height, r, g, b, a);
            WriteAtlasBlitVertex(3, 0f, 0f, u0, v0, x, y, width, height, r, g, b, a);
            WriteAtlasBlitVertex(4, 1f, 1f, u1, v1, x, y, width, height, r, g, b, a);
            WriteAtlasBlitVertex(5, 0f, 1f, u0, v1, x, y, width, height, r, g, b, a);
            atlasBlitCount++;

            if (atlasBlitCount >= AtlasBlitBatchMaxQuads)
            {
                FlushAtlasBlits();
            }

            return true;
        }
        finally
        {
            if (batchState is not null)
            {
                // StartAtlasBlitBatch fallo antes de transferir la propiedad.
                batchState.Restore();
            }
            else if (!ensureStateRestored)
            {
                // Tambien cubre target/source invalidos y excepciones de ensures.
                ensureState.Restore();
            }

            if (invalidateBindings || batchState is not null || !ensureStateRestored)
            {
                InvalidateAtlasBindings();
            }
        }
    }

    private void WriteAtlasBlitVertex(int vertexInQuad, float px, float py, float u, float v, float x, float y, float width, float height, float r, float g, float b, float a)
    {
        int dst = atlasBlitCount * AtlasBlitQuadFloatCount + vertexInQuad * AtlasBlitVertexFloatCount;
        atlasBlitVertices[dst] = px;
        atlasBlitVertices[dst + 1] = py;
        atlasBlitVertices[dst + 2] = u;
        atlasBlitVertices[dst + 3] = v;
        atlasBlitVertices[dst + 4] = x;
        atlasBlitVertices[dst + 5] = y;
        atlasBlitVertices[dst + 6] = width;
        atlasBlitVertices[dst + 7] = height;
        atlasBlitVertices[dst + 8] = r;
        atlasBlitVertices[dst + 9] = g;
        atlasBlitVertices[dst + 10] = b;
        atlasBlitVertices[dst + 11] = a;
    }

    private void StartAtlasBlitBatch(int targetTextureId, RenderTargetBuffers target, int sourceTextureId, int sourceGl, AtlasGlState state)
    {
        atlasGlState = state;
        atlasBlitScissorWasEnabled = state.ScissorEnabled;
        ResetMeshSamplers();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, target.Framebuffer);
        GL.Viewport(0, 0, target.Width, target.Height);
        if (atlasBlitScissorWasEnabled)
        {
            GL.Disable(EnableCap.ScissorTest);
        }

        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.StencilTest);
        GL.Disable(EnableCap.PolygonOffsetFill);
        GL.Disable(EnableCap.Blend);
        GL.ColorMask(true, true, true, true);
        GL.UseProgram(atlasBlitProgram);
        GL.Uniform2(atlasBlitTargetSizeLocation, (float)target.Width, (float)target.Height);
        GL.Uniform1(atlasBlitTextureLocation, 0);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, sourceGl);
        GL.BindVertexArray(atlasBlitVao);
        atlasBlitTargetTextureId = targetTextureId;
        atlasBlitSourceTextureId = sourceTextureId;
        atlasBlitSourceGlTexture = sourceGl;
        atlasBlitTarget = target;
    }

    internal unsafe void FlushAtlasBlits()
    {
        if (atlasBlitCount == 0)
        {
            return;
        }

        int count = atlasBlitCount;
        int sourceGl = atlasBlitSourceGlTexture;
        int targetTextureId = atlasBlitTargetTextureId;
        atlasBlitCount = 0;
        atlasBlitTarget = null;
        bool succeeded = false;
        try
        {
            GL.BindBuffer(BufferTarget.ArrayBuffer, atlasBlitVbo);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, sourceGl);
            fixed (float* src = atlasBlitVertices)
            {
                GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, count * AtlasBlitQuadFloatCount * sizeof(float), (IntPtr)src);
            }

            GL.DrawArrays(PrimitiveType.Triangles, 0, count * AtlasBlitQuadVertexCount);
            succeeded = true;
        }
        finally
        {
            AtlasGlState state = atlasGlState;
            atlasGlState = null;
            try
            {
                if (state is not null)
                {
                    state.Restore();
                }
                else
                {
                    GL.BindVertexArray(0);
                    GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
                    GL.UseProgram(0);
                    GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                    GL.Viewport(0, 0, Engine.ScreenWidth, Engine.ScreenHeight);
                    GL.Enable(EnableCap.Blend);
                    GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                }
            }
            finally
            {
                InvalidateAtlasBindings();
                if (!succeeded)
                {
                    uiBufferNeedsReset = true;
                    uiQuadCursor = 0;
                }

                Engine.MarkAliasesSamplingDirty(targetTextureId);
            }
        }
    }

    private void InvalidateAtlasBindings()
    {
        uiProgramBound = false;
        uiVertexArrayBound = false;
        uiArrayBufferBound = false;
        uiStateCache.InvalidateBindings();
        meshActiveTextureUnit = -1;
        Array.Fill(meshBoundTextures, -1);
    }

    private void DisposeAtlasBlit()
    {
        FlushAtlasBlits();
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
