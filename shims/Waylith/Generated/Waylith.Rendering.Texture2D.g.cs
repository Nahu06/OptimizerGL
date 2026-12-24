namespace Waylith.Rendering
{
    public unsafe class Texture2D : global::Waylith.Rendering.Texture
    {
        public string SourcePathValue;
        public Texture2D() { }
        public static void BeginDeferredLoading() { }
        public static void EndDeferredLoading(global::System.Func<global::Waylith.Rendering.Texture2D, global::System.Boolean> stayEvicted) { }
        public global::Waylith.Graphics.Textures.TexturePixelData get_CpuData() { return default; }
        public global::System.Boolean TryAdoptCompressed(in global::Waylith.Rendering.LoadedTextureData cached) { return false; }
        public global::System.Boolean CompressInPlace(global::Waylith.Graphics.Textures.BcEncodeTarget target, global::System.Single quality, global::Waylith.Rendering.TextureSwizzle swizzle) { return false; }
        public void AdoptEncodedImage(global::Waylith.Rendering.GpuTextureAllocation image, global::Waylith.Rendering.LoadedTextureFormat format, global::System.Int32 mipCount) { }
        public global::System.Boolean TryAdoptCompressed(global::Waylith.Graphics.Textures.ITextureCacheSource cached) { return false; }
        public global::System.String get_SourcePath() { return SourcePathValue; }
    }
}
