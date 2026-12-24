namespace Waylith.Rendering
{
    public unsafe static class GpuTextureService
    {
        public static global::System.Int32 PackTextureHits;
        public static global::System.Int32 PackTextureMisses;
        public static global::System.Boolean TryLoadKeyedTextureCache(global::System.String cacheKey, out global::Waylith.Rendering.LoadedTextureData loadedTexture) { loadedTexture = default; return false; }
        public static global::System.Threading.Tasks.Task BeginWriteKeyedTextureCache(global::System.String cacheKey, global::Waylith.Rendering.Texture2D texture) { return global::System.Threading.Tasks.Task.CompletedTask; }
        public static global::Waylith.Rendering.GpuTextureAllocation CreateEmptyTexture2D(global::System.String label, global::System.Int32 width, global::System.Int32 height, global::System.Int32 mipCount, global::Brutal.VulkanApi.VkFormat format, global::Brutal.VulkanApi.VkImageUsageFlags additionalUsage, global::Waylith.Graphics.GpuMemoryCategory category) { return default; }
        public static global::System.Threading.Tasks.Task BeginWriteKeyedTextureCache(global::System.String cacheKey, global::Waylith.Rendering.LoadedTextureData loaded) { return global::System.Threading.Tasks.Task.CompletedTask; }
        public static void RetireDeferredDisposalsAfterIdle() { }
        public static global::System.Boolean TryOpenKeyedTextureCache(global::System.String cacheKey, out global::Waylith.Graphics.Textures.ITextureCacheSource source) { source = default; return false; }
        public static void FlushTextureCache() { }
    }
}
