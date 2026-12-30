using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static int ExpectedMipLevels(int width, int height)
    {
        int levels = 1;
        for (int w = width, h = height; w > 1 || h > 1; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
        {
            levels++;
        }

        return levels;
    }

    private static void ApplyCompressedSwizzle(int swizzle)
    {
        const int SwizzleR = 0x8E42;
        const int SwizzleG = 0x8E43;
        const int SwizzleB = 0x8E44;
        const int SwizzleA = 0x8E45;
        if (swizzle == 0x02030303)
        {
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)SwizzleR, (int)All.Red);
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)SwizzleG, (int)All.Red);
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)SwizzleB, (int)All.Red);
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)SwizzleA, (int)All.One);
        }
        else
        {
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)SwizzleR, (int)All.Red);
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)SwizzleG, (int)All.Green);
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)SwizzleB, (int)All.Blue);
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)SwizzleA, (int)All.Alpha);
        }
    }

    private void SetMeshActiveTextureUnit(int unit)
    {
        if (meshActiveTextureUnit == unit)
        {
            return;
        }

        GL.ActiveTexture((TextureUnit)((int)TextureUnit.Texture0 + unit));
        meshActiveTextureUnit = unit;
        PerformanceDiagnostics.RecordMeshActiveTextureSwitch();
    }

    private static readonly string[] MeshTexturePropertyNames =
    {
        "_MainTex", "_MacroTex", "_SecondaryTex", "_MaskTex",
        "_CloudTex", "_NoiseTex", "_SunsetColorRamp", "_AlphaAddTex",
        "_DetailTex", "_WaterOutputTex", "_WaterReflectionTex", "_PollutedTex",
        "_BurnTex", "_FallColorDestination", "_RippleTex", "_WaterOffsetTex"
    };

    private static byte GetMeshTextureWrap(MeshDrawItem item, int unit)
    {
        if (item is null || item.TextureWrapOverrides is null || unit < 0 || unit >= MeshTexturePropertyNames.Length)
        {
            return 0;
        }

        var overrides = item.TextureWrapOverrides;
        byte wrap;
        if (overrides.TryGetValue(MeshTexturePropertyNames[unit], out wrap))
        {
            return wrap;
        }

        string alias = unit switch
        {
            2 => "_MainTex2",
            5 => "_Noise",
            6 => "_SunsetTex",
            13 => "_FallColorDestinationTex",
            14 => "_WaterRippleTex",
            _ => null
        };
        return alias is not null && overrides.TryGetValue(alias, out wrap) ? wrap : (byte)0;
    }

    private bool MeshSamplerNeedsUpdate(int unit, int texture, byte wrap, bool samplingChanged)
    {
        if (wrap == 0)
        {
            return meshSamplerActive[unit];
        }

        return !meshSamplerActive[unit]
            || meshSamplerTextures[unit] != texture
            || meshSamplerWrap[unit] != wrap
            || samplingChanged;
    }

    private void ApplyMeshSampler(int unit, int texture, Engine.TextureInfo info, byte wrap, bool samplingChanged)
    {
        if (unit < 0 || unit >= meshSamplers.Length)
        {
            return;
        }

        if (wrap == 0)
        {
            if (meshSamplerActive[unit])
            {
                GL.BindSampler(unit, 0);
                meshSamplerActive[unit] = false;
            }

            meshSamplerTextures[unit] = -1;
            meshSamplerWrap[unit] = 0;
            return;
        }

        if (!MeshSamplerNeedsUpdate(unit, texture, wrap, samplingChanged))
        {
            return;
        }

        if (meshSamplers[unit] == 0)
        {
            meshSamplers[unit] = GL.GenSampler();
        }

        bool mipmapped = info is not null && info.Mipmapped && info.Linear && (info.Width > 1 || info.Height > 1);
        TextureMinFilter minFilter = mipmapped
            ? TextureMinFilter.LinearMipmapLinear
            : info is not null && !info.Linear ? TextureMinFilter.Nearest : TextureMinFilter.Linear;
        TextureMagFilter magFilter = info is not null && !info.Linear ? TextureMagFilter.Nearest : TextureMagFilter.Linear;
        int wrapMode = wrap switch
        {
            1 => (int)TextureWrapMode.Repeat,
            2 => (int)TextureWrapMode.ClampToEdge,
            3 => (int)TextureWrapMode.MirroredRepeat,
            4 => 0x8742, // GL_MIRROR_CLAMP_TO_EDGE (MirrorOnce)
            _ => (int)TextureWrapMode.ClampToEdge
        };
        int sampler = meshSamplers[unit];
        GL.SamplerParameter(sampler, SamplerParameterName.TextureMinFilter, (int)minFilter);
        GL.SamplerParameter(sampler, SamplerParameterName.TextureMagFilter, (int)magFilter);
        GL.SamplerParameter(sampler, SamplerParameterName.TextureWrapS, wrapMode);
        GL.SamplerParameter(sampler, SamplerParameterName.TextureWrapT, wrapMode);
        if (mipmapped && maxAnisotropy >= 2f)
        {
            GL.SamplerParameter(sampler, (SamplerParameterName)0x84FE, maxAnisotropy);
        }

        GL.BindSampler(unit, sampler);
        meshSamplerActive[unit] = true;
        meshSamplerTextures[unit] = texture;
        meshSamplerWrap[unit] = wrap;
    }

    private void ResetMeshSamplers()
    {
        for (int unit = 0; unit < meshSamplerActive.Length; unit++)
        {
            if (meshSamplerActive[unit])
            {
                GL.BindSampler(unit, 0);
            }
        }

        Array.Fill(meshSamplerActive, false);
        Array.Fill(meshSamplerTextures, -1);
        Array.Fill(meshSamplerWrap, (byte)0);
    }

    private void BindMeshTexture(int unit, int id, int fallback, ref long bindCalls, ref long bindSkips)
    {
        Engine.TextureInfo info = id >= 0 ? Engine.GetTexture(id) : null;
        bool samplingChanged = info is not null && (info.Dirty || info.SamplingDirty);
        byte wrap = GetMeshTextureWrap(activeMeshItem, unit);
        bool staleGeneration = unit == 0 && activeMeshItem is not null && activeMeshItem.TextureGeneration >= 0
            && id >= 0 && activeMeshItem.TextureGeneration != Engine.GetTextureGeneration(id);
        if (!staleGeneration
            && !MeshTextureBindFastSkipDisabled
            && TryGetKnownMeshTexture(id, fallback, out int knownTexture)
            && meshBoundTextures[unit] == knownTexture
            && !MeshSamplerNeedsUpdate(unit, knownTexture, wrap, samplingChanged))
        {
            bindSkips++;
            return;
        }

        SetMeshActiveTextureUnit(unit);
        bool textureBound;
        int texture = unit == 0 && activeMeshItem is not null
            ? EnsureTexture(id, activeMeshItem.TextureGeneration, out textureBound)
            : EnsureTexture(id, out textureBound);
        if (texture < 0)
        {
            texture = fallback;
        }

        if (textureBound)
        {
            meshBoundTextures[unit] = texture;
            bindCalls++;
        }
        else if (meshBoundTextures[unit] != texture)
        {
            BindTextureExternal(texture);
            meshBoundTextures[unit] = texture;
            bindCalls++;
        }
        else
        {
            bindSkips++;
        }

        ApplyMeshSampler(unit, texture, info, wrap, samplingChanged);
    }

    private bool TryGetKnownMeshTexture(int id, int fallback, out int texture)
    {
        texture = fallback;
        if (id < 0)
        {
            return true;
        }

        var info = Engine.GetTexture(id);
        if (info is null || (info.Rgba is null && info.CompressedData is null && info.RgFloat is null && info.AliasId < 0) || info.Width <= 0 || info.Height <= 0)
        {
            return true;
        }

        if (info.AliasId >= 0)
        {
            return false;
        }

        if (renderTargetBuffers.TryGetValue(id, out var renderTarget) && renderTarget.Texture == info.GlId &&
            renderTarget.Width == info.Width && renderTarget.Height == info.Height)
        {
            texture = renderTarget.Texture;
            return true;
        }

        if (info.GlId >= 0 && !info.Dirty && !info.SamplingDirty)
        {
            texture = info.GlId;
            return true;
        }

        return false;
    }
}
