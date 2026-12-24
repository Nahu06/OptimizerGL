using System.Buffers.Binary;
using BCnEncoder.Decoder;
using BCnEncoder.Shared;
using RimWorld.Engine;
using SkiaSharp;

namespace OptimizerGL.AssetExtractor;

public sealed class DecodedImage
{
    public int Width;
    public int Height;
    public byte[] Rgba;
}

public static class DdsDecoder
{
    private static readonly BcDecoder Decoder = new();

    public static bool TryDecodeDds(byte[] data, out DecodedImage image, out string error)
    {
        image = null;
        error = null;
        if (data is null || data.Length < 148)
        {
            error = "DDS demasiado corto";
            return false;
        }
        if (data[0] != (byte)'D' || data[1] != (byte)'D' || data[2] != (byte)'S' || data[3] != (byte)' ')
        {
            error = "firma DDS inválida";
            return false;
        }
        int headerSize = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(4));
        int height = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(12));
        int width = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(16));
        int declaredMips = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(28));
        if (headerSize != 124 || width <= 0 || height <= 0)
        {
            error = "cabecera DDS inválida";
            return false;
        }
        if (data[84] != (byte)'D' || data[85] != (byte)'X' || data[86] != (byte)'1' || data[87] != (byte)'0')
        {
            error = "DDS sin cabecera DX10";
            return false;
        }
        int dxgiFormat = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(128));
        int maxMips = 1;
        for (int w = width, h = height; w > 1 || h > 1; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
        {
            maxMips++;
        }
        int mipLevels = declaredMips < 1 ? 1 : Math.Min(declaredMips, maxMips);
        try
        {
            if (dxgiFormat == 98 || dxgiFormat == 80)
            {
                int blockBytes = dxgiFormat == 98 ? 16 : 8;
                int totalBlocks = 0;
                for (int level = 0; level < mipLevels; level++)
                {
                    int mipWidth = Math.Max(1, width >> level);
                    int mipHeight = Math.Max(1, height >> level);
                    totalBlocks += Math.Max(1, (mipWidth + 3) / 4) * Math.Max(1, (mipHeight + 3) / 4);
                }
                int baseBlocks = Math.Max(1, (width + 3) / 4) * Math.Max(1, (height + 3) / 4);
                byte[] joined = new byte[totalBlocks * blockBytes];
                ReadOnlySpan<byte> payload = data.AsSpan(148);
                bool joinedOk = dxgiFormat == 98
                    ? DdsJoin.TryJoinBc7(payload, joined)
                    : DdsJoin.TryJoinBc4(payload, joined);
                if (!joinedOk)
                {
                    error = "payload DDS split inválido";
                    return false;
                }
                byte[] baseData = new byte[baseBlocks * blockBytes];
                Buffer.BlockCopy(joined, 0, baseData, 0, baseData.Length);
                if (dxgiFormat == 98)
                {
                    ColorRgba32[] pixels = Decoder.DecodeRaw(baseData, width, height, CompressionFormat.Bc7);
                    image = new DecodedImage { Width = width, Height = height, Rgba = ToRgba(pixels) };
                }
                else
                {
                    ColorRgba32[] pixels = Decoder.DecodeRaw(baseData, width, height, CompressionFormat.Bc4);
                    image = new DecodedImage { Width = width, Height = height, Rgba = ToBc4Rgba(pixels) };
                }
                return true;
            }
            if (dxgiFormat == 28)
            {
                int baseSize = checked(width * height * 4);
                if (data.Length - 148 < baseSize)
                {
                    error = "payload RGBA8 incompleto";
                    return false;
                }
                byte[] rgba = new byte[baseSize];
                Buffer.BlockCopy(data, 148, rgba, 0, baseSize);
                image = new DecodedImage { Width = width, Height = height, Rgba = rgba };
                return true;
            }
            error = $"formato DXGI no soportado: {dxgiFormat}";
            return false;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    public static byte[] ToRgba(ColorRgba32[] pixels)
    {
        byte[] rgba = new byte[pixels.Length * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            ColorRgba32 color = pixels[i];
            int offset = i * 4;
            rgba[offset] = color.r;
            rgba[offset + 1] = color.g;
            rgba[offset + 2] = color.b;
            rgba[offset + 3] = color.a;
        }
        return rgba;
    }

    public static byte[] ToBc4Rgba(ColorRgba32[] pixels)
    {
        byte[] rgba = new byte[pixels.Length * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            byte value = pixels[i].r;
            int offset = i * 4;
            rgba[offset] = value;
            rgba[offset + 1] = value;
            rgba[offset + 2] = value;
            rgba[offset + 3] = 255;
        }
        return rgba;
    }

    public static byte[] EncodePng(byte[] rgba, int width, int height)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        IntPtr pixels = bitmap.GetPixels();
        if (pixels == IntPtr.Zero)
        {
            throw new InvalidDataException("no se pudo reservar memoria para PNG");
        }
        int expected = width * height * 4;
        if (rgba.Length < expected)
        {
            throw new InvalidDataException("búfer RGBA incompleto para PNG");
        }
        System.Runtime.InteropServices.Marshal.Copy(rgba, 0, pixels, expected);
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        if (encoded is null)
        {
            throw new InvalidDataException("no se pudo codificar PNG");
        }
        return encoded.ToArray();
    }
}
