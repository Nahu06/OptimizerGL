namespace Waylith.Rendering
{
    public unsafe static class TextureBlockEncoder
    {
        // No hay un compute shader OpenGL validado todavía.  Decir false evita
        // que el juego intente el path Vulkan y mantiene el fallback BC7 CPU.
        public static bool get_CanEncodeBc7Fast() => false;

        public static byte[][] TryEncodeBc7Fast(
            GpuTextureAllocation source,
            GpuTextureAllocation destination,
            int width,
            int height,
            int mipCount,
            float quality)
        {
            // Si un caller ya proporcionó datos CPU, se puede hacer el fallback
            // sin simular una adopción GPU.  Sin datos no hay nada válido que
            // encoder y se devuelve null para que el caller recree la página.
            if (source?.LoadedData is not { } loaded
                || loaded.Levels is null
                || loaded.Levels.Length == 0
                || loaded.Levels[0] is null
                || loaded.Format != LoadedTextureFormat.Rgba32)
            {
                return null;
            }

            return global::RimWorld.Engine.TextureCompression.TryEncodeBc7(
                loaded.Levels[0],
                width,
                height,
                mipCount,
                quality,
                out byte[] compressed,
                out int levels)
                ? global::RimWorld.Engine.TextureCompression.SplitBc7Levels(compressed, width, height, levels)
                : null;
        }
    }
}
