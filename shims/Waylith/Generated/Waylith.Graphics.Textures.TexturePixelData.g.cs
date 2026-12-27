namespace Waylith.Graphics.Textures
{
    public unsafe sealed class TexturePixelData
    {
        public int OwnerTextureId;

        public TexturePixelData() { }

        public global::Waylith.Rendering.LoadedTextureFormat get_Format()
        {
            var info = OwnerTextureId == 0 ? null : global::RimWorld.Engine.Engine.GetTexture(OwnerTextureId);
            if (info is null)
            {
                return global::Waylith.Rendering.LoadedTextureFormat.Rgba32;
            }

            if (info.AliasId >= 0)
            {
                return global::Waylith.Rendering.LoadedTextureFormat.Rgba32;
            }

            if (info.CompressedData is not null)
            {
                if (info.CompressedFormat == global::RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm)
                {
                    return global::Waylith.Rendering.LoadedTextureFormat.Bc7;
                }

                if (info.CompressedFormat == global::RimWorld.Engine.TextureLibrary.CompressedFormatBc4Unorm)
                {
                    return global::Waylith.Rendering.LoadedTextureFormat.Bc4;
                }

                if (info.CompressedFormat == global::RimWorld.Engine.TextureLibrary.CompressedFormatBc3Unorm)
                {
                    return global::Waylith.Rendering.LoadedTextureFormat.Dxt5;
                }

                return global::Waylith.Rendering.LoadedTextureFormat.Rgba32;
            }

            return global::Waylith.Rendering.LoadedTextureFormat.Rgba32;
        }

        public static bool IsBlockCompressed(global::Waylith.Rendering.LoadedTextureFormat format)
        {
            return format == global::Waylith.Rendering.LoadedTextureFormat.Bc7
                || format == global::Waylith.Rendering.LoadedTextureFormat.Bc4
                || format == global::Waylith.Rendering.LoadedTextureFormat.Bc5
                || format == global::Waylith.Rendering.LoadedTextureFormat.Dxt1
                || format == global::Waylith.Rendering.LoadedTextureFormat.Dxt5;
        }

        public bool get_HasData()
        {
            var info = OwnerTextureId == 0 ? null : global::RimWorld.Engine.Engine.GetTexture(OwnerTextureId);
            return info is not null && (info.Rgba is not null || info.CompressedData is not null);
        }

        public static global::Brutal.VulkanApi.VkFormat ToVkFormat(global::Waylith.Rendering.LoadedTextureFormat format)
        {
            // Mapeo de metadatos; no implica que el backend Vulkan esté activo.
            return format switch
            {
                global::Waylith.Rendering.LoadedTextureFormat.Alpha8 or global::Waylith.Rendering.LoadedTextureFormat.R8 => global::Brutal.VulkanApi.VkFormat.R8UNorm,
                global::Waylith.Rendering.LoadedTextureFormat.Rgb24 => global::Brutal.VulkanApi.VkFormat.R8G8B8UNorm,
                global::Waylith.Rendering.LoadedTextureFormat.Dxt1 => global::Brutal.VulkanApi.VkFormat.Bc1RGBAUNormBlock,
                global::Waylith.Rendering.LoadedTextureFormat.Dxt5 => global::Brutal.VulkanApi.VkFormat.Bc3UNormBlock,
                global::Waylith.Rendering.LoadedTextureFormat.RgbaHalf => global::Brutal.VulkanApi.VkFormat.R16G16B16A16SFloat,
                global::Waylith.Rendering.LoadedTextureFormat.RFloat => global::Brutal.VulkanApi.VkFormat.R32SFloat,
                global::Waylith.Rendering.LoadedTextureFormat.RGFloat => global::Brutal.VulkanApi.VkFormat.R32G32SFloat,
                global::Waylith.Rendering.LoadedTextureFormat.RgbaFloat => global::Brutal.VulkanApi.VkFormat.R32G32B32A32SFloat,
                global::Waylith.Rendering.LoadedTextureFormat.Rgba64 => global::Brutal.VulkanApi.VkFormat.R16G16B16A16UNorm,
                global::Waylith.Rendering.LoadedTextureFormat.Bc7 => global::Brutal.VulkanApi.VkFormat.Bc7UNormBlock,
                global::Waylith.Rendering.LoadedTextureFormat.Bc4 => global::Brutal.VulkanApi.VkFormat.Bc4UNormBlock,
                global::Waylith.Rendering.LoadedTextureFormat.Bc5 => global::Brutal.VulkanApi.VkFormat.Bc5UNormBlock,
                _ => global::Brutal.VulkanApi.VkFormat.R8G8B8A8UNorm
            };
        }

        public void ReleaseTracked()
        {
            ReleaseCpu();
        }

        public void Release()
        {
            ReleaseCpu();
        }

        private void ReleaseCpu()
        {
            if (OwnerTextureId != 0)
            {
                global::RimWorld.Engine.Engine.ReleaseTextureCpuData(OwnerTextureId);
            }
        }
    }
}
