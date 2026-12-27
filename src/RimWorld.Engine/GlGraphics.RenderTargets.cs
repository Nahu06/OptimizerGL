using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static bool IsFloatFormat(EngineTextureFormat format)
    {
        return format is EngineTextureFormat.RFloat
            or EngineTextureFormat.RgFloat
            or EngineTextureFormat.RgbaFloat
            or EngineTextureFormat.RgbaHalf
            or EngineTextureFormat.RgHalf
            or EngineTextureFormat.RHalf;
    }

    private static PixelInternalFormat GetInternalFormat(EngineTextureFormat format)
    {
        return format switch
        {
            EngineTextureFormat.R8 => PixelInternalFormat.R8,
            EngineTextureFormat.Rg8 => PixelInternalFormat.Rg8,
            EngineTextureFormat.Rgba16 => PixelInternalFormat.Rgba16,
            EngineTextureFormat.R16 => PixelInternalFormat.R16,
            EngineTextureFormat.Rg16 => PixelInternalFormat.Rg16,
            EngineTextureFormat.RFloat => PixelInternalFormat.R32f,
            EngineTextureFormat.RgFloat => PixelInternalFormat.Rg32f,
            EngineTextureFormat.RgbaFloat => PixelInternalFormat.Rgba32f,
            EngineTextureFormat.RgbaHalf => PixelInternalFormat.Rgba16f,
            EngineTextureFormat.RgHalf => PixelInternalFormat.Rg16f,
            EngineTextureFormat.RHalf => PixelInternalFormat.R16f,
            _ => PixelInternalFormat.Rgba8
        };
    }

    private static PixelFormat GetExternalFormat(EngineTextureFormat format, bool floatData)
    {
        if (floatData)
        {
            return format switch
            {
                EngineTextureFormat.RFloat or EngineTextureFormat.RHalf => PixelFormat.Red,
                EngineTextureFormat.RgFloat or EngineTextureFormat.RgHalf => PixelFormat.Rg,
                _ => PixelFormat.Rgba
            };
        }

        return format == EngineTextureFormat.Bgra8 ? PixelFormat.Bgra : PixelFormat.Rgba;
    }

    private static int GetChannelCount(EngineTextureFormat format)
    {
        return format switch
        {
            EngineTextureFormat.R8 or EngineTextureFormat.R16 or EngineTextureFormat.RFloat or EngineTextureFormat.RHalf => 1,
            EngineTextureFormat.Rg8 or EngineTextureFormat.Rg16 or EngineTextureFormat.RgFloat or EngineTextureFormat.RgHalf => 2,
            _ => 4
        };
    }

    private static RenderbufferStorage GetDepthStorage(int depthBits)
    {
        if (depthBits <= 16)
        {
            return RenderbufferStorage.DepthComponent16;
        }

        return depthBits <= 24 ? RenderbufferStorage.DepthComponent24 : RenderbufferStorage.DepthComponent32;
    }

    private static byte ToByte(float value)
    {
        if (float.IsNaN(value) || value <= 0f)
        {
            return 0;
        }

        if (value >= 1f)
        {
            return 255;
        }

        return (byte)(value * 255f);
    }

    private static byte[] ConvertFloatPixelsToRgba(float[] values, int channels, int pixelCount)
    {
        var result = new byte[pixelCount * 4];
        for (int i = 0; i < pixelCount; i++)
        {
            int source = i * channels;
            result[i * 4] = ToByte(values[source]);
            result[i * 4 + 1] = channels > 1 ? ToByte(values[source + 1]) : (byte)0;
            result[i * 4 + 2] = channels > 2 ? ToByte(values[source + 2]) : (byte)0;
            result[i * 4 + 3] = channels > 3 ? ToByte(values[source + 3]) : (byte)255;
        }

        return result;
    }

    private bool UploadRenderTargetIfDirty(Engine.TextureInfo info, RenderTargetBuffers target)
    {
        if (!info.Dirty && !info.SamplingDirty)
        {
            return false;
        }

        BindTextureExternal(target.Texture);
        if (info.Dirty)
        {
            UploadTextureData(info, true);
            info.Dirty = false;
        }

        if (info.SamplingDirty)
        {
            ApplyTextureSampling(info);
            info.SamplingDirty = false;
        }

        return true;
    }

    private static byte[] ReadRenderTargetPixels(RenderTargetBuffers target)
    {
        int pixelCount = checked(target.Width * target.Height);
        if (target.IsFloat)
        {
            int channels = GetChannelCount(target.Format);
            var values = new float[pixelCount * channels];
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(values, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                GL.ReadPixels(0, 0, target.Width, target.Height,
                    GetExternalFormat(target.Format, true), PixelType.Float, handle.AddrOfPinnedObject());
            }
            finally
            {
                handle.Free();
            }

            return ConvertFloatPixelsToRgba(values, channels, pixelCount);
        }

        var pixels = new byte[pixelCount * 4];
        var pixelHandle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            GL.ReadPixels(0, 0, target.Width, target.Height, PixelFormat.Rgba, PixelType.UnsignedByte,
                pixelHandle.AddrOfPinnedObject());
        }
        finally
        {
            pixelHandle.Free();
        }

        return pixels;
    }
}
