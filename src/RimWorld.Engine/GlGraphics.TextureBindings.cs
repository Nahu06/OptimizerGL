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

    private void BindMeshTexture(int unit, int id, int fallback, ref long bindCalls, ref long bindSkips)
    {
        if (!MeshTextureBindFastSkipDisabled && TryGetKnownMeshTexture(id, fallback, out int knownTexture) &&
            meshBoundTextures[unit] == knownTexture)
        {
            bindSkips++;
            return;
        }

        SetMeshActiveTextureUnit(unit);
        int texture = EnsureTexture(id, out bool textureBound);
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
            GL.BindTexture(TextureTarget.Texture2D, texture);
            meshBoundTextures[unit] = texture;
            bindCalls++;
        }
        else
        {
            bindSkips++;
        }
    }

    private bool TryGetKnownMeshTexture(int id, int fallback, out int texture)
    {
        texture = fallback;
        if (id < 0)
        {
            return true;
        }

        var info = Engine.GetTexture(id);
        if (info is null || (info.Rgba is null && info.CompressedData is null && info.AliasId < 0) || info.Width <= 0 || info.Height <= 0)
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
