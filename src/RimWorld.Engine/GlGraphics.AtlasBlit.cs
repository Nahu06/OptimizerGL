using System;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static readonly bool AtlasBatchDisabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_ATLAS_BATCH"), "off", StringComparison.OrdinalIgnoreCase);
    private static readonly bool AtlasCacheEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_ATLAS_CACHE"), "off", StringComparison.OrdinalIgnoreCase);
    private static readonly byte[] AtlasCacheMagic = { (byte)'R', (byte)'W', (byte)'A', (byte)'T', (byte)'C', (byte)'2', 0, 0 };
    private static readonly object AtlasCacheLogSync = new();
    private static string atlasCacheDir;
    private static int atlasCacheHits;
    private static int atlasCacheMisses;
    private static int atlasCacheFailures;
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

    private int EnsureAtlasSourceTexture(int id)
    {
        if (id < 0)
        {
            return -1;
        }

        Engine.TextureInfo info = Engine.GetTexture(id);
        if (info is null || (info.Rgba is null && info.CompressedData is null && info.AliasId < 0 && info.LazyPath is null) || info.Width <= 0 || info.Height <= 0)
        {
            return -1;
        }

        if (info.AliasId >= 0)
        {
            return EnsureTexture(id, out _);
        }

        if (info.GlId >= 0)
        {
            if (info.Dirty)
            {
                GL.BindTexture(TextureTarget.Texture2D, info.GlId);
                UploadTextureData(info);
                SetAtlasBaseSampling(info);
                info.Dirty = false;
                info.SamplingDirty = false;
                info.AtlasBaseOnly = true;
            }
            return info.GlId;
        }

        int texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);
        UploadTextureData(info);
        SetAtlasBaseSampling(info);
        info.GlId = texture;
        info.Dirty = false;
        info.SamplingDirty = false;
        info.AtlasBaseOnly = true;
        return texture;
    }

    private void SetAtlasBaseSampling(Engine.TextureInfo info)
    {
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        if (info.CompressedData is not null)
        {
            ApplyCompressedSwizzle(info.CompressedSwizzle);
        }
    }

    internal void BlitToRenderTargetBatch(List<RecordingGraphics.RenderCommand> commands, int start, int end)
    {
        if (start >= end)
        {
            return;
        }

        if (AtlasBatchDisabled)
        {
            for (int i = start; i < end; i++)
            {
                RecordingGraphics.RenderCommand command = commands[i];
                BlitToRenderTarget(command.MaskTexture, command.Texture, command.X, command.Y,
                    command.Width, command.Height, command.U0, command.V0, command.U1, command.V1, command.Color);
            }
            return;
        }

        string cacheKey = null;
        int cacheTargetId = -1;
        int cacheWidth = 0;
        int cacheHeight = 0;
        bool cacheable = AtlasCacheEnabled && TryBuildAtlasCacheKey(commands, start, end, out cacheKey, out cacheTargetId, out cacheWidth, out cacheHeight);
        string cachePath = cacheable ? ResolveAtlasCachePath(cacheKey) : null;
        if (cacheable && cachePath is not null && File.Exists(cachePath))
        {
            if (TryApplyAtlasCache(cachePath, cacheTargetId, cacheWidth, cacheHeight))
            {
                lock (AtlasCacheLogSync)
                {
                    atlasCacheHits++;
                }
                if (StartupProfiler.Enabled)
                {
                    Engine.Log.Message($"[gl] atlas-cache hit {cacheWidth}x{cacheHeight} {Path.GetFileName(cachePath)}");
                }
                return;
            }
            Engine.Log.Warning($"[cache] atlas corrupto o incompatible descartado: {Path.GetFileName(cachePath)}");
            try
            {
                File.Delete(cachePath);
            }
            catch
            {
            }
        }

        EnsureAtlasBlitProgram();
        bool scissorWasEnabled = GL.IsEnabled(EnableCap.ScissorTest);
        bool statePrepared = false;
        int currentTarget = -1;
        int targetWidth = 0;
        int targetHeight = 0;
        int boundTexture = -1;
        int drawnCount = 0;
        RenderTargetBuffers lastTarget = null;
        var touchedTargets = new HashSet<int>();
        try
        {
            for (int i = start; i < end; i++)
            {
                RecordingGraphics.RenderCommand command = commands[i];
                if (command.Width <= 0f || command.Height <= 0f)
                {
                    continue;
                }

                if (command.MaskTexture != currentTarget)
                {
                    RenderTargetBuffers target = EnsureRenderTarget(command.MaskTexture, false);
                    if (target is null)
                    {
                        currentTarget = -1;
                        continue;
                    }

                    if (!statePrepared)
                    {
                        GL.ActiveTexture(TextureUnit.Texture0);
                        GL.Disable(EnableCap.DepthTest);
                        GL.Disable(EnableCap.StencilTest);
                        GL.Disable(EnableCap.PolygonOffsetFill);
                        GL.Disable(EnableCap.Blend);
                        if (scissorWasEnabled)
                        {
                            GL.Disable(EnableCap.ScissorTest);
                        }
                        GL.ColorMask(true, true, true, true);
                        GL.UseProgram(atlasBlitProgram);
                        GL.Uniform1(atlasBlitTextureLocation, 0);
                        GL.BindVertexArray(atlasBlitVao);
                        statePrepared = true;
                    }

                    GL.BindFramebuffer(FramebufferTarget.Framebuffer, target.Framebuffer);
                    GL.Viewport(0, 0, target.Width, target.Height);
                    targetWidth = target.Width;
                    targetHeight = target.Height;
                    currentTarget = command.MaskTexture;
                    boundTexture = -1;
                    lastTarget = target;
                    touchedTargets.Add(command.MaskTexture);
                }

                int sourceGl = EnsureAtlasSourceTexture(command.Texture);
                if (sourceGl < 0 || currentTarget < 0)
                {
                    continue;
                }

                if (sourceGl != boundTexture)
                {
                    GL.BindTexture(TextureTarget.Texture2D, sourceGl);
                    boundTexture = sourceGl;
                }

                GL.Uniform4(atlasBlitRectLocation, command.X, command.Y, command.Width, command.Height);
                GL.Uniform2(atlasBlitTargetSizeLocation, targetWidth, targetHeight);
                Decode(command.Color, out float r, out float g, out float b, out float a);
                GL.Uniform4(atlasBlitColorLocation, r, g, b, a);
                GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);
                drawnCount++;
            }

            if (cacheable && cachePath is not null && drawnCount > 0 && lastTarget is not null && lastTarget.Width == cacheWidth && lastTarget.Height == cacheHeight)
            {
                SaveAtlasCache(cachePath, lastTarget, cacheWidth, cacheHeight);
            }
        }
        finally
        {
            if (statePrepared)
            {
                GL.BindVertexArray(0);
                GL.UseProgram(0);
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                GL.Viewport(0, 0, Engine.ScreenWidth, Engine.ScreenHeight);
                GL.Enable(EnableCap.Blend);
                GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                if (scissorWasEnabled)
                {
                    GL.Enable(EnableCap.ScissorTest);
                }
                uiProgramBound = false;
                uiVertexArrayBound = false;
                uiArrayBufferBound = false;
                uiStateCache.InvalidateBindings();
                meshActiveTextureUnit = -1;
            }

            foreach (int targetId in touchedTargets)
            {
                Engine.MarkAliasesSamplingDirty(targetId);
            }
        }
    }

    private static bool TryBuildAtlasCacheKey(List<RecordingGraphics.RenderCommand> commands, int start, int end,
        out string key, out int targetId, out int width, out int height)
    {
        key = null;
        targetId = -1;
        width = 0;
        height = 0;
        if (start >= end)
        {
            return false;
        }

        targetId = commands[start].MaskTexture;
        Engine.TextureInfo targetInfo = Engine.GetTexture(targetId);
        if (targetInfo is null || targetInfo.Width <= 0 || targetInfo.Height <= 0 || targetInfo.RgFloat is not null)
        {
            LogAtlasCacheSkip("target-missing");
            return false;
        }

        width = targetInfo.Width;
        height = targetInfo.Height;
        var builder = new StringBuilder(4096);
        builder.Append("atlas-v1|").Append(width).Append('x').Append(height).Append('|');
        for (int i = start; i < end; i++)
        {
            RecordingGraphics.RenderCommand command = commands[i];
            if (command.MaskTexture != targetId)
            {
                LogAtlasCacheSkip("multiple-targets");
                return false;
            }

            Engine.TextureInfo source = Engine.GetTexture(command.Texture);
            if (source is null || source.AliasId >= 0 || string.IsNullOrEmpty(source.SourceKey))
            {
                LogAtlasCacheSkip(source is null ? "source-missing" : source.AliasId >= 0 ? "source-alias" : "source-key-empty");
                return false;
            }

            builder.Append(source.SourceKey).Append('|')
                .Append(BitConverter.SingleToInt32Bits(command.X)).Append(',')
                .Append(BitConverter.SingleToInt32Bits(command.Y)).Append(',')
                .Append(BitConverter.SingleToInt32Bits(command.Width)).Append(',')
                .Append(BitConverter.SingleToInt32Bits(command.Height)).Append(',')
                .Append(BitConverter.SingleToInt32Bits(command.U0)).Append(',')
                .Append(BitConverter.SingleToInt32Bits(command.V0)).Append(',')
                .Append(BitConverter.SingleToInt32Bits(command.U1)).Append(',')
                .Append(BitConverter.SingleToInt32Bits(command.V1)).Append(',')
                .Append(command.Color.ToString(CultureInfo.InvariantCulture)).Append(';');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        key = Convert.ToHexString(hash).ToLowerInvariant();
        return true;
    }

    private static int atlasCacheSkipLogCount;

    private static void LogAtlasCacheSkip(string reason)
    {
        if (!StartupProfiler.Enabled)
        {
            return;
        }

        int count = Interlocked.Increment(ref atlasCacheSkipLogCount);
        if (count <= 12)
        {
            Engine.Log.Message($"[gl] atlas-cache skip: {reason}");
        }
    }

    private static string ResolveAtlasCachePath(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        if (atlasCacheDir is null)
        {
            try
            {
                string configured = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_ATLAS_CACHE_DIR");
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    atlasCacheDir = Path.GetFullPath(configured);
                }
                else
                {
                    string cacheRoot = Engine.CachePath;
                    if (string.IsNullOrWhiteSpace(cacheRoot) || cacheRoot == ".")
                    {
                        cacheRoot = Engine.PersistentDataPath;
                    }
                    if (string.IsNullOrWhiteSpace(cacheRoot) || cacheRoot == ".")
                    {
                        cacheRoot = Path.Combine(Path.GetTempPath(), "rimworld-opengl");
                    }

                    atlasCacheDir = Path.Combine(cacheRoot, "atlascache");
                }

                Directory.CreateDirectory(atlasCacheDir);
            }
            catch
            {
                atlasCacheDir = "";
            }
        }

        return string.IsNullOrEmpty(atlasCacheDir) ? null : Path.Combine(atlasCacheDir, key + ".bin");
    }

    private bool TryApplyAtlasCache(string path, int targetId, int width, int height)
    {
        try
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] header = new byte[AtlasCacheMagic.Length + 12];
                if (!ReadExact(stream, header, 0, header.Length))
                {
                    return FailAtlasCache();
                }

                for (int i = 0; i < AtlasCacheMagic.Length; i++)
                {
                    if (header[i] != AtlasCacheMagic[i])
                    {
                        return FailAtlasCache();
                    }
                }

                int expected = width * height * 4;
                int fileWidth = BitConverter.ToInt32(header, AtlasCacheMagic.Length);
                int fileHeight = BitConverter.ToInt32(header, AtlasCacheMagic.Length + 4);
                int rawLength = BitConverter.ToInt32(header, AtlasCacheMagic.Length + 8);
                if (fileWidth != width || fileHeight != height || rawLength != expected)
                {
                    return FailAtlasCache();
                }

                RenderTargetBuffers target = EnsureRenderTarget(targetId, false);
                if (target is null)
                {
                    return false;
                }

                byte[] pixels = new byte[expected];
                using (var deflate = new DeflateStream(stream, CompressionMode.Decompress, leaveOpen: true))
                {
                    if (!ReadExact(deflate, pixels, 0, expected))
                    {
                        return FailAtlasCache();
                    }
                }

                GL.ActiveTexture(TextureUnit.Texture0);
                GL.BindTexture(TextureTarget.Texture2D, target.Texture);
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, width, height, 0,
                    PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
                uiProgramBound = false;
                uiVertexArrayBound = false;
                uiArrayBufferBound = false;
                uiStateCache.InvalidateBindings();
                meshActiveTextureUnit = -1;
                Engine.MarkAliasesSamplingDirty(targetId);
                return true;
            }
        }
        catch
        {
            lock (AtlasCacheLogSync)
            {
                atlasCacheFailures++;
            }
            return false;
        }
    }

    private static bool FailAtlasCache()
    {
        lock (AtlasCacheLogSync)
        {
            atlasCacheFailures++;
        }
        return false;
    }

    private static bool ReadExact(Stream stream, byte[] buffer, int offset, int count)
    {
        int total = 0;
        while (total < count)
        {
            int read = stream.Read(buffer, offset + total, count - total);
            if (read <= 0)
            {
                return false;
            }
            total += read;
        }
        return true;
    }

    private static void SaveAtlasCache(string path, RenderTargetBuffers target, int width, int height)
    {
        try
        {
            int byteCount = width * height * 4;
            byte[] pixels = new byte[byteCount];
            System.Runtime.InteropServices.GCHandle pixelsHandle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, target.Framebuffer);
                GL.PixelStore(PixelStoreParameter.PackAlignment, 1);
                GL.ReadPixels(0, 0, width, height, PixelFormat.Rgba, PixelType.UnsignedByte, pixelsHandle.AddrOfPinnedObject());
            }
            finally
            {
                pixelsHandle.Free();
            }

            byte[] file;
            using (var memory = new MemoryStream(byteCount / 4))
            {
                memory.Write(AtlasCacheMagic, 0, AtlasCacheMagic.Length);
                byte[] header = new byte[12];
                BitConverter.GetBytes(width).CopyTo(header, 0);
                BitConverter.GetBytes(height).CopyTo(header, 4);
                BitConverter.GetBytes(byteCount).CopyTo(header, 8);
                memory.Write(header, 0, header.Length);
                using (var deflate = new DeflateStream(memory, CompressionLevel.Fastest, leaveOpen: true))
                {
                    deflate.Write(pixels, 0, byteCount);
                }
                file = memory.ToArray();
            }

            string temp = path + "." + Environment.ProcessId + ".tmp";
            File.WriteAllBytes(temp, file);
            File.Move(temp, path, true);
            lock (AtlasCacheLogSync)
            {
                atlasCacheMisses++;
            }
            if (StartupProfiler.Enabled)
            {
                Engine.Log.Message($"[gl] atlas-cache saved {width}x{height} raw={byteCount / 1048576.0:F1}MB file={file.Length / 1048576.0:F1}MB {Path.GetFileName(path)}");
            }
        }
        catch (Exception exception)
        {
            lock (AtlasCacheLogSync)
            {
                atlasCacheFailures++;
            }
            if (StartupProfiler.Enabled)
            {
                Engine.Log.Message($"[gl] atlas-cache save failed: {exception.Message}");
            }
        }
    }

    public static void LogAtlasCacheSummary()
    {
        if (!StartupProfiler.Enabled || (!AtlasCacheEnabled && AtlasCacheHitsTotal() == 0))
        {
            return;
        }

        lock (AtlasCacheLogSync)
        {
            Engine.Log.Message($"[startup] atlas-cache hits={atlasCacheHits} misses={atlasCacheMisses} failures={atlasCacheFailures}");
        }
    }

    private static int AtlasCacheHitsTotal()
    {
        lock (AtlasCacheLogSync)
        {
            return atlasCacheHits + atlasCacheMisses + atlasCacheFailures;
        }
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
