using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    public void CaptureScreenshot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("La ruta de screenshot es vacía", nameof(path));
        }

        FlushUiBatch();
        int width = Width;
        int height = Height;
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("No hay un framebuffer válido para capturar");
        }

        byte[] pixels = new byte[width * height * 4];
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        GL.ReadBuffer(ReadBufferMode.Back);
        GL.PixelStore(PixelStoreParameter.PackAlignment, 1);
        GL.ReadPixels(0, 0, width, height, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
        int stride = width * 4;
        byte[] topDown = new byte[pixels.Length];
        for (int y = 0; y < height; y++)
        {
            System.Buffer.BlockCopy(pixels, (height - 1 - y) * stride, topDown, y * stride, stride);
        }

        byte[] png = TextureLibrary.EncodePng(width, height, topDown);
        if (png is null)
        {
            throw new InvalidOperationException("No se pudo codificar el screenshot PNG");
        }

        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(fullPath, png);
        Engine.Log.Message($"[bench] screenshot {width}x{height} -> {fullPath}");
    }
}
