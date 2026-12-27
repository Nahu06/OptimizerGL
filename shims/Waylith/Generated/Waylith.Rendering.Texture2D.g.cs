namespace Waylith.Rendering
{
    public unsafe class Texture2D : global::Waylith.Rendering.Texture
    {
        public string SourcePathValue;
        public int OwnerTextureId;
        public int MipCountValue = 1;
        public string CacheKey { get; set; }

        private static readonly string AtlasEncodeMode = ResolveAtlasEncodeMode();
        private static bool bc3UnsupportedLogged;

        private static string ResolveAtlasEncodeMode()
        {
            string value = global::System.Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_BC7_ATLAS_ENCODE");
            if (string.Equals(value, "bc7", global::System.StringComparison.OrdinalIgnoreCase))
            {
                return "bc7";
            }

            if (string.Equals(value, "on", global::System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "1", global::System.StringComparison.Ordinal)
                || string.Equals(value, "true", global::System.StringComparison.OrdinalIgnoreCase))
            {
                return "bc3";
            }

            return "off";
        }

        public Texture2D() { }
        public static void BeginDeferredLoading() { }
        public static void EndDeferredLoading(global::System.Func<global::Waylith.Rendering.Texture2D, global::System.Boolean> stayEvicted) { }

        public global::Waylith.Graphics.Textures.TexturePixelData get_CpuData()
        {
            return OwnerTextureId == 0
                ? null
                : new global::Waylith.Graphics.Textures.TexturePixelData { OwnerTextureId = OwnerTextureId };
        }

        public global::System.Boolean TryAdoptCompressed(in global::Waylith.Rendering.LoadedTextureData cached)
        {
            return AdoptLoaded(cached);
        }

        private bool AdoptLoaded(in global::Waylith.Rendering.LoadedTextureData cached)
        {
            if (OwnerTextureId == 0
                || cached.Width <= 0
                || cached.Height <= 0
                || cached.Levels is null
                || cached.Levels.Length == 0)
            {
                return false;
            }

            try
            {
                if (cached.Format == global::Waylith.Rendering.LoadedTextureFormat.Rgba32)
                {
                    if (cached.Levels[0] is null)
                    {
                        return false;
                    }

                    global::RimWorld.Engine.Engine.RegisterTexture(
                        OwnerTextureId,
                        cached.Width,
                        cached.Height,
                        cached.Levels[0],
                        false,
                        true,
                        cached.MipCount > 1,
                        Math.Max(1, cached.MipCount));
                    MipCountValue = Math.Max(1, cached.MipCount);
                    return true;
                }

                if (cached.Format == global::Waylith.Rendering.LoadedTextureFormat.Bc7)
                {
                    if (!global::RimWorld.Engine.TextureCompression.AreBc7LevelsValid(cached.Levels, cached.Width, cached.Height))
                    {
                        return false;
                    }

                    byte[] compressed = global::RimWorld.Engine.TextureCompression.JoinLevels(cached.Levels);
                    if (compressed is null)
                    {
                        return false;
                    }

                    global::RimWorld.Engine.Engine.RegisterTextureCompressed(
                        OwnerTextureId,
                        cached.Width,
                        cached.Height,
                        compressed,
                        global::RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm,
                        cached.Levels.Length,
                        0,
                        false,
                        true,
                        cached.Levels.Length > 1);
                    MipCountValue = cached.Levels.Length;
                    return true;
                }

                if (cached.Format == global::Waylith.Rendering.LoadedTextureFormat.Dxt5)
                {
                    if (!global::RimWorld.Engine.TextureCompression.AreBc7LevelsValid(cached.Levels, cached.Width, cached.Height))
                    {
                        return false;
                    }

                    byte[] bc3Compressed = global::RimWorld.Engine.TextureCompression.JoinLevels(cached.Levels);
                    if (bc3Compressed is null)
                    {
                        return false;
                    }

                    global::RimWorld.Engine.Engine.RegisterTextureCompressed(
                        OwnerTextureId,
                        cached.Width,
                        cached.Height,
                        bc3Compressed,
                        global::RimWorld.Engine.TextureLibrary.CompressedFormatBc3Unorm,
                        cached.Levels.Length,
                        0,
                        false,
                        true,
                        cached.Levels.Length > 1);
                    MipCountValue = cached.Levels.Length;
                    return true;
                }

                return false;
            }
            catch (global::System.Exception exception)
            {
                global::RimWorld.Engine.Engine.Log.Warning($"[keyedcache] adopcion LoadedTextureData fallo: {exception.Message}");
                return false;
            }
        }

        public global::System.Boolean CompressInPlace(
            global::Waylith.Graphics.Textures.BcEncodeTarget target,
            global::System.Single quality,
            global::Waylith.Rendering.TextureSwizzle swizzle)
        {
            if (OwnerTextureId == 0 || target != global::Waylith.Graphics.Textures.BcEncodeTarget.Bc7)
            {
                return false;
            }

            var info = global::RimWorld.Engine.Engine.GetTexture(OwnerTextureId);
            if (info is null || info.Width <= 0 || info.Height <= 0)
            {
                return false;
            }

            if (info.CompressedData is not null
                && info.CompressedFormat == global::RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm)
            {
                return global::RimWorld.Engine.TextureCompression.SplitBc7Levels(
                    info.CompressedData,
                    info.Width,
                    info.Height,
                    Math.Max(1, info.MipLevels)) is not null;
            }

            if (info.CompressedData is not null
                && info.CompressedFormat == global::RimWorld.Engine.TextureLibrary.CompressedFormatBc3Unorm)
            {
                return global::RimWorld.Engine.TextureCompression.SplitBc3Levels(
                    info.CompressedData,
                    info.Width,
                    info.Height,
                    Math.Max(1, info.MipLevels)) is not null;
            }

            if (AtlasEncodeMode == "off")
            {
                return true;
            }

            byte[] rgba = info.Rgba;
            if (rgba is null && !global::RimWorld.Engine.Engine.Headless && global::RimWorld.Engine.Engine.Graphics is not null)
            {
                try
                {
                    rgba = global::RimWorld.Engine.Engine.Graphics.ReadTexturePixelsAsync(OwnerTextureId)
                        .GetAwaiter()
                        .GetResult();
                }
                catch (global::System.Exception exception)
                {
                    global::RimWorld.Engine.Engine.Log.Warning($"[bc7] lectura de atlas falló: {exception.Message}");
                }
            }

            if (rgba is null && info.AliasId >= 0)
            {
                rgba = global::RimWorld.Engine.Engine.GetTexture(info.AliasId)?.Rgba;
            }

            if (AtlasEncodeMode == "bc3")
            {
                if (!global::RimWorld.Engine.GlGraphics.S3tcSupported)
                {
                    if (!bc3UnsupportedLogged)
                    {
                        bc3UnsupportedLogged = true;
                        global::RimWorld.Engine.Engine.Log.Warning("[bc3] S3TC no soportado en este contexto GL; se conserva RGBA");
                    }

                    return true;
                }

                if (!global::RimWorld.Engine.TextureCompression.TryEncodeBc3(
                        rgba,
                        info.Width,
                        info.Height,
                        1,
                        quality,
                        out byte[] bc3Data,
                        out int bc3Levels))
                {
                    return false;
                }

                global::RimWorld.Engine.Engine.RegisterTextureCompressed(
                    OwnerTextureId,
                    info.Width,
                    info.Height,
                    bc3Data,
                    global::RimWorld.Engine.TextureLibrary.CompressedFormatBc3Unorm,
                    bc3Levels,
                    0,
                    info.Repeat,
                    info.Linear,
                    info.Mipmapped || bc3Levels > 1);
                MipCountValue = bc3Levels;
                return true;
            }

            int mipCount = MipCountValue > 1
                ? MipCountValue
                : info.MipCount > 0
                    ? info.MipCount
                    : info.Mipmapped
                        ? global::RimWorld.Engine.TextureCompression.GetFullMipCount(info.Width, info.Height)
                        : 1;

            if (!global::RimWorld.Engine.TextureCompression.TryEncodeBc7(
                    rgba,
                    info.Width,
                    info.Height,
                    mipCount,
                    quality,
                    out byte[] compressed,
                    out int mipLevels))
            {
                return false;
            }

            global::RimWorld.Engine.Engine.RegisterTextureCompressed(
                OwnerTextureId,
                info.Width,
                info.Height,
                compressed,
                global::RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm,
                mipLevels,
                0,
                info.Repeat,
                info.Linear,
                info.Mipmapped || mipLevels > 1);
            MipCountValue = mipLevels;
            return true;
        }

        public void AdoptEncodedImage(global::Waylith.Rendering.GpuTextureAllocation image, global::Waylith.Rendering.LoadedTextureFormat format, global::System.Int32 mipCount)
        {
            AdoptEncodedImage(image, format, mipCount, null);
        }

        public void AdoptEncodedImage(global::Waylith.Rendering.GpuTextureAllocation image, global::Waylith.Rendering.LoadedTextureFormat format, global::System.Int32 mipCount, string cacheKey)
        {
            // GpuTextureAllocation currently carries CPU data only in the
            // headless compatibility layer.  Prefer that data when present;
            // otherwise use the keyed disk cache as a real fallback.  A GPU
            // allocation path will be connected in phase 5.
            if (image?.LoadedData is { } loaded)
            {
                loaded.Format = format;
                loaded.MipCount = mipCount;
                if (TryAdoptCompressed(loaded))
                {
                    CacheKey = cacheKey;
                    return;
                }
            }

            if (!string.IsNullOrEmpty(cacheKey)
                && global::Waylith.Rendering.GpuTextureService.TryLoadKeyedTextureCache(cacheKey, out loaded))
            {
                if (TryAdoptCompressed(loaded))
                {
                    CacheKey = cacheKey;
                }
            }
        }

        public global::System.Boolean TryAdoptCompressed(global::Waylith.Graphics.Textures.ITextureCacheSource cached)
        {
            if (OwnerTextureId == 0 || cached is not global::Waylith.Rendering.KeyedCacheFileSource source)
            {
                return false;
            }

            try
            {
                if (global::Waylith.Rendering.KeyedCacheIO.TryReadBc7(
                        source.FilePath,
                        out int bc7Width,
                        out int bc7Height,
                        out int bc7Mips,
                        out byte[][] bc7Levels,
                        out int bc7Swizzle))
                {
                    return AdoptLoaded(new global::Waylith.Rendering.LoadedTextureData(
                        bc7Width,
                        bc7Height,
                        bc7Mips,
                        global::Waylith.Rendering.LoadedTextureFormat.Bc7,
                        bc7Levels,
                        true,
                        null,
                        default));
                }

                if (global::Waylith.Rendering.KeyedCacheIO.TryReadBc3(
                        source.FilePath,
                        out int bc3Width,
                        out int bc3Height,
                        out int bc3Mips,
                        out byte[][] bc3Levels,
                        out int bc3Swizzle))
                {
                    return AdoptLoaded(new global::Waylith.Rendering.LoadedTextureData(
                        bc3Width,
                        bc3Height,
                        bc3Mips,
                        global::Waylith.Rendering.LoadedTextureFormat.Dxt5,
                        bc3Levels,
                        true,
                        null,
                        default));
                }

                string rgbaPath = source.FilePath.EndsWith(".bc7", global::System.StringComparison.OrdinalIgnoreCase)
                    || source.FilePath.EndsWith(".bc3", global::System.StringComparison.OrdinalIgnoreCase)
                    ? global::System.IO.Path.ChangeExtension(source.FilePath, ".bin")
                    : source.FilePath;
                if (!global::Waylith.Rendering.KeyedCacheIO.TryRead(
                        rgbaPath,
                        out int width,
                        out int height,
                        out int mips,
                        out byte[] rgba))
                {
                    return false;
                }

                return AdoptLoaded(new global::Waylith.Rendering.LoadedTextureData(
                    width,
                    height,
                    mips,
                    global::Waylith.Rendering.LoadedTextureFormat.Rgba32,
                    new[] { rgba },
                    true,
                    null,
                    default));
            }
            catch (global::System.Exception exception)
            {
                global::RimWorld.Engine.Engine.Log.Warning($"[keyedcache] adopcion desde archivo fallo: {exception.Message}");
                return false;
            }
        }

        public global::System.Boolean TryAdoptCompressed(global::Waylith.Graphics.Textures.ITextureCacheSource cached, string cacheKey)
        {
            if (cached is null && !string.IsNullOrEmpty(cacheKey)
                && global::Waylith.Rendering.GpuTextureService.TryOpenKeyedTextureCache(cacheKey, out var opened))
            {
                cached = opened;
            }

            if (!TryAdoptCompressed(cached))
            {
                return false;
            }

            CacheKey = cacheKey;
            return true;
        }

        public global::System.String get_SourcePath() { return SourcePathValue; }
    }
}
