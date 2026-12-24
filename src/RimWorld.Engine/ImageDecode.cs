using SkiaSharp;

namespace RimWorld.Engine;

public static class ImageDecode
{
    public static bool TryDecodeFile(string path, out int width, out int height, out byte[] rgba)
    {
        width = 0;
        height = 0;
        rgba = null;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return false;
        }

        using var decoded = SKBitmap.Decode(path);
        if (decoded is null)
        {
            return false;
        }

        using var bitmap = decoded.Copy(SKColorType.Rgba8888);
        if (bitmap is null)
        {
            return false;
        }

        width = bitmap.Width;
        height = bitmap.Height;
        rgba = new byte[bitmap.BytesPerPixel * width * height];
        IntPtr pixels = bitmap.GetPixels();
        if (pixels != IntPtr.Zero)
        {
            System.Runtime.InteropServices.Marshal.Copy(pixels, rgba, 0, rgba.Length);
        }

        return rgba.Length > 0;
    }

    public static bool TryDecodeBytes(byte[] data, out int width, out int height, out byte[] rgba)
    {
        width = 0;
        height = 0;
        rgba = null;
        if (data is null || data.Length == 0)
        {
            return false;
        }

        using var decoded = SKBitmap.Decode(data);
        if (decoded is null)
        {
            return false;
        }

        using var bitmap = decoded.Copy(SKColorType.Rgba8888);
        if (bitmap is null)
        {
            return false;
        }

        width = bitmap.Width;
        height = bitmap.Height;
        rgba = new byte[bitmap.BytesPerPixel * width * height];
        IntPtr pixels = bitmap.GetPixels();
        if (pixels != IntPtr.Zero)
        {
            System.Runtime.InteropServices.Marshal.Copy(pixels, rgba, 0, rgba.Length);
        }

        return rgba.Length > 0;
    }
}
