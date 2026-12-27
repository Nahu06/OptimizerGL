namespace UnityEngine
{
    public class Texture : Object
    {
        public static int GenerateAllMips;

        public static bool operator ==(Texture a, Texture b)
        {
            return (Object)a == (Object)b;
        }

        public static bool operator !=(Texture a, Texture b)
        {
            return !(a == b);
        }

        private int widthValue;
        private int heightValue;
        private int mipCountValue = 1;

        public int width
        {
            get => widthValue;
            set => widthValue = value;
        }

        public int height
        {
            get => heightValue;
            set => heightValue = value;
        }

        private TextureWrapMode wrapModeValue = TextureWrapMode.Repeat;
        private FilterMode filterModeValue = FilterMode.Bilinear;

        public TextureWrapMode wrapMode
        {
            get => wrapModeValue;
            set
            {
                if (wrapModeValue != value)
                {
                    wrapModeValue = value;
                    RimWorld.Engine.Engine.UpdateTextureSampling(GetHashCode(), wrapModeValue == TextureWrapMode.Repeat, filterModeValue != FilterMode.Point);
                }
            }
        }

        public TextureWrapMode wrapModeU
        {
            get => wrapModeValue;
            set => wrapMode = value;
        }

        public TextureWrapMode wrapModeV
        {
            get => wrapModeValue;
            set => wrapMode = value;
        }

        public FilterMode filterMode
        {
            get => filterModeValue;
            set
            {
                if (filterModeValue != value)
                {
                    filterModeValue = value;
                    RimWorld.Engine.Engine.UpdateTextureSampling(GetHashCode(), wrapModeValue == TextureWrapMode.Repeat, filterModeValue != FilterMode.Point);
                }
            }
        }
        public int anisoLevel { get; set; }
        public float mipMapBias { get; set; }
        public bool isReadable => true;
        public int mipmapCount => mipCountValue;
        protected void SetMipCount(int value) => mipCountValue = Math.Max(1, value);
        public bool isDataSRGB => true;
        public Vector2 texelSize => new Vector2(widthValue == 0 ? 0f : 1f / widthValue, heightValue == 0 ? 0f : 1f / heightValue);
        public static ulong currentTextureMemory => 0;

        internal void SetSize(int width, int height)
        {
            widthValue = width;
            heightValue = height;
        }
    }

    public sealed class Texture2D : Texture
    {
        private Color[] pixels;
        private byte[] rawData;
        private byte[] compressedData;
        private int compressedFormat;
        private int compressedMipLevels;
        private int compressedSwizzle;
        private string cpuFallbackPath;
        private int aliasSourceId = -1;
        private TextureFormat formatValue = TextureFormat.RGBA32;
        private bool graphicsFormatUnsupported;
        private bool mipmapped = true;
        private static Texture2D white;
        private static Texture2D red;
        private static readonly Dictionary<int, WeakReference<Texture2D>> LiveById = new();

        static Texture2D()
        {
            RimWorld.Engine.Engine.TextureCpuDataReleasedCallback = ReleaseCpuDataById;
            RimWorld.Engine.Engine.TextureCompressedDataAdoptedCallback = AdoptCompressedDataById;
        }

        internal static void ReleaseCpuDataById(int id)
        {
            if (LiveById.TryGetValue(id, out WeakReference<Texture2D> reference) && reference.TryGetTarget(out Texture2D texture))
            {
                texture.rawData = null;
                texture.pixels = null;
                // compressedData es la fuente BC7 persistente; no se descarta
                // antes de que el renderer tenga una copia GPU válida.
            }
        }

        internal static void AdoptCompressedDataById(int id)
        {
            if (!LiveById.TryGetValue(id, out WeakReference<Texture2D> reference)
                || !reference.TryGetTarget(out Texture2D texture))
            {
                return;
            }

            var info = RimWorld.Engine.Engine.GetTexture(id);
            if (info is null)
            {
                return;
            }

            texture.compressedData = info.CompressedData;
            texture.compressedFormat = info.CompressedFormat;
            texture.compressedMipLevels = info.MipLevels;
            texture.compressedSwizzle = info.CompressedSwizzle;
            texture.rawData = null;
            texture.pixels = null;
            texture.aliasSourceId = -1;
            texture.mipmapped = info.Mipmapped;
            int adoptedMipCount = info.MipCount > 0 ? info.MipCount : info.MipLevels;
            if (adoptedMipCount > 0)
            {
                texture.SetMipCount(adoptedMipCount);
            }

            if (!string.IsNullOrEmpty(info.ReloadPath))
            {
                texture.cpuFallbackPath = info.ReloadPath;
            }
        }

        public static Texture2D LoadFromTextureCache(string key)
        {
            if (string.IsNullOrEmpty(key)
                || !Waylith.Rendering.GpuTextureService.TryLoadKeyedTextureCache(key, out Waylith.Rendering.LoadedTextureData loaded)
                || loaded.Levels is null || loaded.Levels.Length == 0
                || loaded.Width <= 0 || loaded.Height <= 0)
            {
                return null;
            }

            var texture = new Texture2D(loaded.Width, loaded.Height);
            if (loaded.Format == Waylith.Rendering.LoadedTextureFormat.Rgba32)
            {
                if (loaded.Levels[0] is null)
                {
                    return null;
                }

                texture.SetMipmapped(loaded.MipCount > 1);
                texture.SetMipCount(Math.Max(1, loaded.MipCount));
                texture.SetRgbaData(loaded.Levels[0], loaded.Width, loaded.Height, TextureFormat.RGBA32);
            }
            else if (loaded.Format == Waylith.Rendering.LoadedTextureFormat.Bc7)
            {
                if (!RimWorld.Engine.TextureCompression.AreBc7LevelsValid(loaded.Levels, loaded.Width, loaded.Height))
                {
                    return null;
                }

                byte[] compressed = RimWorld.Engine.TextureCompression.JoinLevels(loaded.Levels);
                if (compressed is null)
                {
                    return null;
                }

                texture.SetCompressedData(
                    compressed,
                    RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm,
                    loaded.Levels.Length,
                    0,
                    null);
            }
            else
            {
                return null;
            }

            texture.Apply();
            return texture;
        }

        public static Texture2D LoadFromFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            string realPath = UnityStubs.ContentPacks.MapVirtual(path);
            if (!RimWorld.Engine.ImageDecode.TryDecodeFile(realPath, out int w, out int h, out byte[] rgba))
            {
                return null;
            }

            var texture = new Texture2D(w, h);
            texture.name = Path.GetFileNameWithoutExtension(realPath);
            texture.SetRgbaData(rgba, w, h, TextureFormat.RGBA32);
            texture.SetCpuFallbackPath(realPath);
            texture.Apply();
            return texture;
        }

        public bool LoadImage(byte[] data)
        {
            if (data is null || data.Length == 0)
            {
                return false;
            }

            if (!RimWorld.Engine.ImageDecode.TryDecodeBytes(data, out int w, out int h, out byte[] rgba))
            {
                return false;
            }

            SetRgbaData(rgba, w, h, TextureFormat.RGBA32);
            Apply();
            return true;
        }

        private Texture2D(int width, int height, bool initializePixels)
        {
            SetSize(width, height);
            SetMipCount(RimWorld.Engine.TextureCompression.GetFullMipCount(width, height));
            if (initializePixels)
            {
                pixels = new Color[width * height];
            }

            LiveById[GetHashCode()] = new WeakReference<Texture2D>(this);
        }

        public Texture2D()
            : this(0, 0, false)
        {
        }

        public Texture2D(int width, int height)
            : this(width, height, true)
        {
        }

        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain)
            : this(width, height)
        {
            formatValue = textureFormat;
            mipmapped = mipChain;
            SetMipCount(mipChain ? RimWorld.Engine.TextureCompression.GetFullMipCount(width, height) : 1);
        }

        public Texture2D(int width, int height, TextureFormat textureFormat, int mipCount, bool linear)
            : this(width, height)
        {
            formatValue = textureFormat;
            mipmapped = mipCount > 1;
            SetMipCount(mipCount);
        }

        public Texture2D(int width, int height, TextureFormat textureFormat, int mipCount, bool linear, bool createUninitialized)
            : this(width, height, !createUninitialized)
        {
            formatValue = textureFormat;
            mipmapped = mipCount > 1;
            SetMipCount(mipCount);
        }

        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain, bool linear)
            : this(width, height)
        {
            formatValue = textureFormat;
            mipmapped = mipChain;
            SetMipCount(mipChain ? RimWorld.Engine.TextureCompression.GetFullMipCount(width, height) : 1);
        }

        private static bool TryMapGraphicsFormat(
            Experimental.Rendering.GraphicsFormat format,
            out TextureFormat textureFormat,
            out bool engineSupported)
        {
            textureFormat = TextureFormat.RGBA32;
            engineSupported = false;
            switch (format)
            {
                case Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB:
                case Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm:
                    textureFormat = TextureFormat.RGBA32;
                    engineSupported = true;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R32G32_SFloat:
                    textureFormat = TextureFormat.RGFloat;
                    engineSupported = true;
                    return true;
                case Experimental.Rendering.GraphicsFormat.B8G8R8A8_SRGB:
                case Experimental.Rendering.GraphicsFormat.B8G8R8A8_UNorm:
                    textureFormat = TextureFormat.BGRA32;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB:
                case Experimental.Rendering.GraphicsFormat.R8G8B8_UNorm:
                    textureFormat = TextureFormat.RGB24;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R32G32B32A32_SFloat:
                    textureFormat = TextureFormat.RGBAFloat;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat:
                    textureFormat = TextureFormat.RGBAHalf;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R16G16B16A16_UNorm:
                    textureFormat = TextureFormat.RGBA64;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R16G16_SFloat:
                    textureFormat = TextureFormat.RGHalf;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R16G16_UNorm:
                    textureFormat = TextureFormat.RG16;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R16_SFloat:
                    textureFormat = TextureFormat.RHalf;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R16_UNorm:
                    textureFormat = TextureFormat.R16;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R32_SFloat:
                    textureFormat = TextureFormat.RFloat;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R8_UNorm:
                    textureFormat = TextureFormat.R8;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R8G8_UNorm:
                    textureFormat = TextureFormat.RG16;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R5G6B5_UNormPack16:
                    textureFormat = TextureFormat.RGB565;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R4G4B4A4_UNormPack16:
                    textureFormat = TextureFormat.RGBA4444;
                    return true;
                case Experimental.Rendering.GraphicsFormat.B4G4R4A4_UNormPack16:
                    textureFormat = TextureFormat.ARGB4444;
                    return true;
                case Experimental.Rendering.GraphicsFormat.R_BC4_UNorm:
                    textureFormat = TextureFormat.BC4;
                    return true;
                case Experimental.Rendering.GraphicsFormat.RG_BC5_UNorm:
                    textureFormat = TextureFormat.BC5;
                    return true;
                case Experimental.Rendering.GraphicsFormat.RGBA_BC7_SRGB:
                case Experimental.Rendering.GraphicsFormat.RGBA_BC7_UNorm:
                    textureFormat = TextureFormat.BC7;
                    return true;
                case Experimental.Rendering.GraphicsFormat.RGB_DXT1_SRGB:
                case Experimental.Rendering.GraphicsFormat.RGB_DXT1_UNorm:
                    textureFormat = TextureFormat.DXT1;
                    return true;
                case Experimental.Rendering.GraphicsFormat.RGBA_DXT5_SRGB:
                case Experimental.Rendering.GraphicsFormat.RGBA_DXT5_UNorm:
                    textureFormat = TextureFormat.DXT5;
                    return true;
                case Experimental.Rendering.GraphicsFormat.RGB_ETC2_SRGB:
                case Experimental.Rendering.GraphicsFormat.RGB_ETC2_UNorm:
                    textureFormat = TextureFormat.ETC2_RGB;
                    return true;
                case Experimental.Rendering.GraphicsFormat.RGBA_ETC2_SRGB:
                case Experimental.Rendering.GraphicsFormat.RGBA_ETC2_UNorm:
                    textureFormat = TextureFormat.ETC2_RGBA8;
                    return true;
                default:
                    return false;
            }
        }

        public Texture2D(int width, int height, Experimental.Rendering.GraphicsFormat format, int mipCount, Experimental.Rendering.TextureCreationFlags flags)
            : this(width, height, (flags & Experimental.Rendering.TextureCreationFlags.DontInitializePixels) == 0)
        {
            SetMipCount(mipCount);
            bool mapped = TryMapGraphicsFormat(format, out TextureFormat mappedFormat, out bool engineSupported);
            formatValue = mapped ? mappedFormat : TextureFormat.RGBA32;
            graphicsFormatUnsupported = !mapped || !engineSupported;
            mipmapped = mipCount > 1;
        }

        public TextureFormat format => formatValue;
        private Waylith.Rendering.Texture2D coreTexture;
        public Waylith.Rendering.Texture2D CoreTexture
        {
            get
            {
                if (coreTexture is null)
                {
                    coreTexture = new Waylith.Rendering.Texture2D
                    {
                        OwnerTextureId = GetHashCode(),
                        SourcePathValue = ResolveCoreSourcePath()
                    };
                }

                coreTexture.MipCountValue = mipmapCount;
                return coreTexture;
            }
        }
        public Waylith.Rendering.GpuTextureAllocation GpuTexture => null;

        public void EvictGpuResource()
        {
            RimWorld.Engine.Engine.QueueTextureEviction(GetHashCode());
        }

        public void PersistToTextureCache(string key)
        {
            if (string.IsNullOrEmpty(key) || aliasSourceId >= 0)
            {
                return;
            }

            try
            {
                if (compressedData is not null
                    && compressedFormat == RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm)
                {
                    byte[][] levels = RimWorld.Engine.TextureCompression.SplitBc7Levels(
                        compressedData,
                        width,
                        height,
                        Math.Max(1, compressedMipLevels));
                    if (levels is null)
                    {
                        return;
                    }

                    var compressedLoaded = new Waylith.Rendering.LoadedTextureData(
                        width,
                        height,
                        levels.Length,
                        Waylith.Rendering.LoadedTextureFormat.Bc7,
                        levels,
                        true,
                        null,
                        default);
                    _ = Waylith.Rendering.GpuTextureService.BeginWriteKeyedTextureCache(key, compressedLoaded);
                    return;
                }

                byte[] rgba = GetRgbaData();
                if (rgba is null || width <= 0 || height <= 0)
                {
                    return;
                }

                var loaded = new Waylith.Rendering.LoadedTextureData(width, height, mipmapCount, Waylith.Rendering.LoadedTextureFormat.Rgba32, new[] { rgba }, true, null, default);
                _ = Waylith.Rendering.GpuTextureService.BeginWriteKeyedTextureCache(key, loaded);
            }
            catch (Exception exception)
            {
                RimWorld.Engine.Engine.Log.Warning($"[keyedcache] PersistToTextureCache fallo: {exception.Message}");
            }
        }
        public int requestedMipmapLevel { get; set; }
        public bool ignoreMipmapLimit { get; set; }
        public int minimumMipmapLevel { get; set; }

        public static Texture2D whiteTexture => white ??= CreateSolid(1f, 1f, 1f, 1f);
        public static Texture2D redTexture => red ??= CreateSolid(1f, 0f, 0f, 1f);

        private static Texture2D CreateSolid(float r, float g, float b, float a)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, new Color(r, g, b, a));
            texture.Apply();
            return texture;
        }

        public void SetPixel(int x, int y, Color color)
        {
            EnsurePixels();
            if (x < 0 || y < 0 || x >= width || y >= height || pixels is null)
            {
                return;
            }

            ClearCompressedData();
            int internalY = height - 1 - y;
            pixels[internalY * width + x] = color;
        }

        public Color GetPixel(int x, int y)
        {
            if (width <= 0 || height <= 0)
            {
                return Color.clear;
            }

            int wrappedX = WrapCoord(x, width);
            int wrappedY = WrapCoord(y, height);
            byte[] data = GetRgbaLevelTopDown(0, out int levelWidth, out int levelHeight);
            if (data is null)
            {
                return Color.clear;
            }

            int sourceY = levelHeight - 1 - wrappedY;
            int offset = (sourceY * levelWidth + wrappedX) * 4;
            return offset >= 0 && offset + 3 < data.Length ? ReadColor(data, offset) : Color.clear;
        }

        public void SetPixels(Color[] colors)
        {
            if (colors is null)
            {
                return;
            }

            EnsurePixels();
            if (pixels is null || width <= 0 || height <= 0)
            {
                return;
            }

            ClearCompressedData();
            int count = Math.Min(colors.Length, pixels.Length);
            for (int i = 0; i < count; i++)
            {
                int x = i % width;
                int unityY = i / width;
                int internalY = height - 1 - unityY;
                pixels[internalY * width + x] = colors[i];
            }
        }

        public Color[] GetPixels() => GetPixels(0);

        public Color[] GetPixels(int miplevel)
        {
            Color32[] colors = GetPixels32(miplevel);
            var result = new Color[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                result[i] = colors[i];
            }

            return result;
        }

        public Color[] GetPixels(int x, int y, int blockWidth, int blockHeight) =>
            GetPixels(x, y, blockWidth, blockHeight, 0);

        public Color[] GetPixels(int x, int y, int blockWidth, int blockHeight, int miplevel)
        {
            byte[] data = GetRgbaLevelTopDown(miplevel, out int levelWidth, out int levelHeight);
            int resultWidth = Math.Max(0, blockWidth);
            int resultHeight = Math.Max(0, blockHeight);
            long resultLength = (long)resultWidth * resultHeight;
            if (resultLength > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(blockWidth), "La región de píxeles es demasiado grande.");
            }

            var result = new Color[(int)resultLength];
            if (data is null)
            {
                return result;
            }

            for (int row = 0; row < resultHeight; row++)
            {
                int sourceY = levelHeight - 1 - (y + row);
                if ((uint)sourceY >= (uint)levelHeight)
                {
                    continue;
                }

                for (int column = 0; column < resultWidth; column++)
                {
                    int sourceX = x + column;
                    if ((uint)sourceX >= (uint)levelWidth)
                    {
                        continue;
                    }

                    int offset = (sourceY * levelWidth + sourceX) * 4;
                    if (offset >= 0 && offset + 3 < data.Length)
                    {
                        result[row * resultWidth + column] = ReadColor(data, offset);
                    }
                }
            }

            return result;
        }

        public Color32[] GetPixels32() => GetPixels32(0);

        public Color32[] GetPixels32(int miplevel)
        {
            byte[] data = GetRgbaLevelTopDown(miplevel, out int levelWidth, out int levelHeight);
            long count = (long)levelWidth * levelHeight;
            if (data is null || count > int.MaxValue)
            {
                return Array.Empty<Color32>();
            }

            var result = new Color32[(int)count];
            for (int y = 0; y < levelHeight; y++)
            {
                int sourceY = levelHeight - 1 - y;
                for (int x = 0; x < levelWidth; x++)
                {
                    int source = (sourceY * levelWidth + x) * 4;
                    if (source < 0 || source + 3 >= data.Length)
                    {
                        continue;
                    }

                    result[y * levelWidth + x] = new Color32(data[source], data[source + 1], data[source + 2], data[source + 3]);
                }
            }

            return result;
        }

        public void SetPixels32(Color32[] colors)
        {
            if (colors is null || colors.Length == 0 || width <= 0 || height <= 0)
            {
                return;
            }

            int texturePixels = width * height;
            byte[] data = new byte[texturePixels * 4];
            int count = Math.Min(colors.Length, texturePixels);
            for (int i = 0; i < count; i++)
            {
                int x = i % width;
                int unityY = i / width;
                int internalY = height - 1 - unityY;
                int destination = (internalY * width + x) * 4;
                data[destination] = colors[i].r;
                data[destination + 1] = colors[i].g;
                data[destination + 2] = colors[i].b;
                data[destination + 3] = colors[i].a;
            }

            SetRgbaData(data, width, height, formatValue);
        }

        private byte[] GetRgbaLevelTopDown(int miplevel, out int levelWidth, out int levelHeight)
        {
            levelWidth = Math.Max(1, width);
            levelHeight = Math.Max(1, height);
            byte[] data = GetRgbaData();
            if (data is null || width <= 0 || height <= 0)
            {
                return null;
            }

            int maximumLevel = Math.Max(0, mipmapCount - 1);
            miplevel = Math.Clamp(miplevel, 0, maximumLevel);
            for (int level = 0; level < miplevel; level++)
            {
                int nextWidth = Math.Max(1, levelWidth / 2);
                int nextHeight = Math.Max(1, levelHeight / 2);
                data = DownsampleRgba2x(data, levelWidth, levelHeight, nextWidth, nextHeight);
                levelWidth = nextWidth;
                levelHeight = nextHeight;
            }

            return data;
        }

        private static byte[] DownsampleRgba2x(byte[] source, int sourceWidth, int sourceHeight, int destinationWidth, int destinationHeight)
        {
            var destination = new byte[destinationWidth * destinationHeight * 4];
            for (int y = 0; y < destinationHeight; y++)
            {
                int y0 = Math.Min(y * 2, sourceHeight - 1);
                int y1 = Math.Min(y * 2 + 1, sourceHeight - 1);
                for (int x = 0; x < destinationWidth; x++)
                {
                    int x0 = Math.Min(x * 2, sourceWidth - 1);
                    int x1 = Math.Min(x * 2 + 1, sourceWidth - 1);
                    int p00 = (y0 * sourceWidth + x0) * 4;
                    int p10 = (y0 * sourceWidth + x1) * 4;
                    int p01 = (y1 * sourceWidth + x0) * 4;
                    int p11 = (y1 * sourceWidth + x1) * 4;
                    int destinationOffset = (y * destinationWidth + x) * 4;
                    for (int channel = 0; channel < 4; channel++)
                    {
                        int sum = source[p00 + channel] + source[p10 + channel] + source[p01 + channel] + source[p11 + channel];
                        destination[destinationOffset + channel] = (byte)((sum + 2) / 4);
                    }
                }
            }

            return destination;
        }

        private int WrapCoord(int value, int size)
        {
            if (size <= 0)
            {
                return 0;
            }

            if ((uint)value < (uint)size)
            {
                return value;
            }

            if (wrapMode == TextureWrapMode.Repeat)
            {
                return ((value % size) + size) % size;
            }

            return value >= 0 ? size - 1 : 0;
        }

        private static Color ReadColor(byte[] data, int offset) =>
            new Color(data[offset] / 255f, data[offset + 1] / 255f, data[offset + 2] / 255f, data[offset + 3] / 255f);

        public void SetRgbaData(byte[] data, int width, int height, TextureFormat format)
        {
            SetSize(width, height);
            formatValue = format;
            graphicsFormatUnsupported = false;
            rawData = data;
            ClearCompressedData();
            cpuFallbackPath = null;
            aliasSourceId = -1;
            pixels = null;
        }

        public void SetCompressedData(byte[] data, int format, int mipLevels, int swizzle, string resourcePath)
        {
            compressedData = data;
            compressedFormat = format;
            compressedMipLevels = mipLevels;
            compressedSwizzle = swizzle;
            mipmapped = mipLevels > 1;
            SetMipCount(mipLevels);
            cpuFallbackPath = resourcePath;
            rawData = null;
            aliasSourceId = -1;
            pixels = null;
        }

        public void SetAliasData(int width, int height, int sourceId)
        {
            SetSize(width, height);
            aliasSourceId = sourceId;
            ClearCompressedData();
            rawData = null;
            cpuFallbackPath = null;
            pixels = null;
        }

        private bool HasValidRgbaLength(byte[] data)
        {
            return data is not null
                && width >= 0
                && height >= 0
                && data.Length >= (long)width * height * 4;
        }

        private bool IsCompressedDataValid(int mipLevels)
        {
            if (compressedData is null || width <= 0 || height <= 0)
            {
                return false;
            }

            mipLevels = Math.Max(1, mipLevels);
            if (mipLevels > 32)
            {
                return false;
            }

            if (compressedFormat == RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm)
            {
                return RimWorld.Engine.TextureCompression.SplitBc7Levels(compressedData, width, height, mipLevels) is not null;
            }

            long expectedBytes = 0;
            int levelWidth = width;
            int levelHeight = height;
            for (int level = 0; level < mipLevels; level++)
            {
                if (compressedFormat == RimWorld.Engine.TextureLibrary.CompressedFormatBc4Unorm)
                {
                    expectedBytes += Math.Max(1L, (levelWidth + 3L) / 4) * Math.Max(1L, (levelHeight + 3L) / 4) * 8;
                }
                else if (compressedFormat == RimWorld.Engine.TextureLibrary.CompressedFormatRgba8Unorm)
                {
                    expectedBytes += (long)levelWidth * levelHeight * 4;
                }
                else
                {
                    return false;
                }

                levelWidth = Math.Max(1, levelWidth / 2);
                levelHeight = Math.Max(1, levelHeight / 2);
            }

            return expectedBytes == compressedData.Length;
        }

        private void ClearCompressedData()
        {
            compressedData = null;
            compressedFormat = 0;
            compressedMipLevels = 0;
            compressedSwizzle = 0;
        }

        public byte[] GetRgbaData()
        {
            if (rawData is not null && pixels is null && HasValidRgbaLength(rawData))
            {
                return rawData;
            }

            EnsurePixels();
            if (pixels is null)
            {
                return null;
            }

            var data = new byte[pixels.Length * 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color color = pixels[i];
                data[i * 4] = (byte)(Mathf.Clamp01(color.r) * 255f);
                data[i * 4 + 1] = (byte)(Mathf.Clamp01(color.g) * 255f);
                data[i * 4 + 2] = (byte)(Mathf.Clamp01(color.b) * 255f);
                data[i * 4 + 3] = (byte)(Mathf.Clamp01(color.a) * 255f);
            }

            rawData = data;
            return data;
        }

        internal void SetCpuFallbackPath(string value)
        {
            cpuFallbackPath = value;
        }

        internal void SetMipmapped(bool value)
        {
            mipmapped = value;
            if (!value)
            {
                SetMipCount(1);
            }
            else if (mipmapCount <= 1)
            {
                SetMipCount(RimWorld.Engine.TextureCompression.GetFullMipCount(width, height));
            }
        }

        private string ResolveCoreSourcePath()
        {
            if (string.IsNullOrEmpty(cpuFallbackPath))
            {
                return null;
            }

            if (Path.IsPathRooted(cpuFallbackPath))
            {
                return cpuFallbackPath;
            }

            return RimWorld.Engine.TextureLibrary.ResolveTextureFilePath(cpuFallbackPath) ?? cpuFallbackPath;
        }

        public void Apply()
        {
            Apply(false, false);
        }

        public void Apply(bool updateMipmaps)
        {
            Apply(updateMipmaps, false);
        }

        public void Apply(bool updateMipmaps, bool makeNoLongerReadable)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            if (coreTexture is not null)
            {
                coreTexture.SourcePathValue = ResolveCoreSourcePath();
            }

            if (aliasSourceId >= 0)
            {
                RimWorld.Engine.Engine.RegisterTextureAlias(GetHashCode(), width, height, aliasSourceId,
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped, mipmapCount);
                return;
            }

            if (compressedData is not null)
            {
                int mipLevels = compressedMipLevels > 0 ? compressedMipLevels : mipmapCount;
                bool compressedValid = IsCompressedDataValid(mipLevels);
                if (compressedValid)
                {
                    // No dejar que una recarga de píxeles parcial reemplace los
                    // bloques comprimidos antes de que exista un upload GPU.
                    RimWorld.Engine.Engine.RegisterTextureCompressed(GetHashCode(), width, height, compressedData, compressedFormat, mipLevels, compressedSwizzle,
                        wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped);
                    if (!string.IsNullOrEmpty(cpuFallbackPath))
                    {
                        RimWorld.Engine.Engine.SetTextureReloadPath(GetHashCode(), cpuFallbackPath);
                    }

                    return;
                }
            }

            byte[] rgba = GetRgbaData();
            if (!HasValidRgbaLength(rgba) || graphicsFormatUnsupported)
            {
                // No reemplazar una textura GPU válida por datos ausentes,
                // por ceros sintetizados o por un formato no representable.
                return;
            }

            if (formatValue == TextureFormat.RGFloat)
            {
                float[] rgFloat = GetRgFloatData();
                if (rgFloat is null)
                {
                    return;
                }

                RimWorld.Engine.Engine.RegisterRgFloatTexture(GetHashCode(), width, height, rgba, rgFloat,
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped, mipmapCount);
            }
            else
            {
                RimWorld.Engine.Engine.RegisterTexture(GetHashCode(), width, height, rgba,
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped, mipmapCount);
            }

            if (!string.IsNullOrEmpty(cpuFallbackPath))
            {
                RimWorld.Engine.Engine.SetTextureReloadPath(GetHashCode(), cpuFallbackPath);
            }
        }

        private float[] GetRgFloatData()
        {
            EnsurePixels();
            if (pixels is null)
            {
                return null;
            }

            var data = new float[pixels.Length * 2];
            for (int i = 0; i < pixels.Length; i++)
            {
                data[i * 2] = pixels[i].r;
                data[i * 2 + 1] = pixels[i].g;
            }

            return data;
        }

        public void Compress(bool highQuality)
        {
        }

        public void LoadRawTextureData(byte[] data)
        {
            rawData = data;
            ClearCompressedData();
            cpuFallbackPath = null;
            aliasSourceId = -1;
            pixels = null;
        }

        public void LoadRawTextureData(IntPtr data, int size)
        {
            if (data == IntPtr.Zero || size <= 0)
            {
                return;
            }

            rawData = new byte[size];
            System.Runtime.InteropServices.Marshal.Copy(data, rawData, 0, size);
            ClearCompressedData();
            cpuFallbackPath = null;
            aliasSourceId = -1;
            pixels = null;
        }

        public byte[] GetRawTextureData()
        {
            return GetRgbaData();
        }

        public void ReadPixels(Rect source, int destX, int destY)
        {
        }

        public void ReadPixels(Rect source, int destX, int destY, bool recalculateMipMaps)
        {
        }

        public Rect[] PackTextures(Texture2D[] textures, int padding, int maximumAtlasSize, bool makeNoLongerReadable)
        {
            if (textures is null || textures.Length == 0)
            {
                return Array.Empty<Rect>();
            }

            int atlasWidth = width > 0 ? width : (maximumAtlasSize > 0 ? maximumAtlasSize : 4096);
            var placements = new (int X, int Y, int W, int H)[textures.Length];
            int cursorX = padding;
            int cursorY = padding;
            int rowHeight = 0;
            int usedHeight = padding;
            for (int i = 0; i < textures.Length; i++)
            {
                int w = Math.Max(1, textures[i].width);
                int h = Math.Max(1, textures[i].height);
                if (cursorX + w > atlasWidth && cursorX > padding)
                {
                    cursorX = padding;
                    cursorY += rowHeight + padding;
                    rowHeight = 0;
                }

                placements[i] = (cursorX, cursorY, w, h);
                cursorX += w + padding;
                rowHeight = Math.Max(rowHeight, h);
                usedHeight = Math.Max(usedHeight, cursorY + h + padding);
            }

            int atlasHeight = height > 0 ? height : NextPowerOfTwo(Math.Max(1, usedHeight));
            atlasWidth = width > 0 ? width : atlasWidth;

            var atlas = new byte[atlasWidth * atlasHeight * 4];
            var rects = new Rect[textures.Length];
            for (int i = 0; i < textures.Length; i++)
            {
                var (x, y, w, h) = placements[i];
                rects[i] = new Rect((float)x / atlasWidth, (float)y / atlasHeight, (float)w / atlasWidth, (float)h / atlasHeight);
                byte[] source = textures[i].GetRgbaData();
                if (source is null)
                {
                    continue;
                }

                for (int row = 0; row < h; row++)
                {
                    int destY = y + row;
                    if (destY < 0 || destY >= atlasHeight)
                    {
                        continue;
                    }

                    int srcOffset = row * w * 4;
                    int dstOffset = (destY * atlasWidth + x) * 4;
                    int copy = Math.Min(w * 4, atlasWidth * 4 - x * 4);
                    if (srcOffset + copy <= source.Length && dstOffset + copy <= atlas.Length && copy > 0)
                    {
                        Array.Copy(source, srcOffset, atlas, dstOffset, copy);
                    }
                }
            }

            SetSize(atlasWidth, atlasHeight);
            rawData = atlas;
            ClearCompressedData();
            pixels = null;
            formatValue = TextureFormat.RGBA32;
            Apply();
            return rects;
        }

        private static int NextPowerOfTwo(int value)
        {
            int result = 1;
            while (result < value)
            {
                result <<= 1;
            }

            return result;
        }

        private void EnsurePixels()
        {
            if (pixels is not null)
            {
                return;
            }

            long pixelCount = (long)width * height;
            if (pixelCount < 0 || pixelCount > int.MaxValue)
            {
                return;
            }

            if (pixelCount == 0)
            {
                pixels = Array.Empty<Color>();
                return;
            }

            long requiredBytes = pixelCount * 4;
            if (rawData is not null && rawData.Length < requiredBytes)
            {
                rawData = null;
            }

            if (rawData is null)
            {
                if (compressedData is not null
                    && compressedFormat == RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm
                    && RimWorld.Engine.TextureCompression.TryDecodeBc7(
                        compressedData,
                        width,
                        height,
                        compressedMipLevels,
                        out byte[] decoded)
                    && decoded is not null
                    && decoded.Length >= requiredBytes)
                {
                    rawData = decoded;
                }

                if (rawData is null
                    && TryLoadFallbackRgba(out int fallbackWidth, out int fallbackHeight, out byte[] fallbackRgba)
                    && fallbackWidth == width
                    && fallbackHeight == height
                    && fallbackRgba is not null
                    && fallbackRgba.Length >= requiredBytes)
                {
                    rawData = fallbackRgba;
                    if (compressedData is not null
                        && !IsCompressedDataValid(compressedMipLevels > 0 ? compressedMipLevels : mipmapCount))
                    {
                        // Si los bloques no son válidos, el fallback RGBA
                        // pasa a ser la fuente CPU y GPU válida.
                        ClearCompressedData();
                        graphicsFormatUnsupported = false;
                    }
                }

                // Datos ausentes no son una textura negra válida.
                if (rawData is null)
                {
                    return;
                }
            }

            if (rawData.Length < requiredBytes)
            {
                return;
            }

            int count = (int)pixelCount;
            pixels = new Color[count];
            for (int i = 0; i < count; i++)
            {
                pixels[i] = new Color(rawData[i * 4] / 255f, rawData[i * 4 + 1] / 255f, rawData[i * 4 + 2] / 255f, rawData[i * 4 + 3] / 255f);
            }
        }

        private bool TryLoadFallbackRgba(out int fallbackWidth, out int fallbackHeight, out byte[] fallbackRgba)
        {
            fallbackWidth = 0;
            fallbackHeight = 0;
            fallbackRgba = null;
            try
            {
                if (!string.IsNullOrEmpty(cpuFallbackPath)
                    && !Path.IsPathRooted(cpuFallbackPath)
                    && RimWorld.Engine.TextureLibrary.TryLoad(cpuFallbackPath, out fallbackWidth, out fallbackHeight, out fallbackRgba))
                {
                    return true;
                }

                string path = ResolveCoreSourcePath();
                if (string.IsNullOrEmpty(path))
                {
                    return false;
                }

                if (RimWorld.Engine.ImageDecode.TryDecodeFile(path, out fallbackWidth, out fallbackHeight, out fallbackRgba))
                {
                    return true;
                }

                if (RimWorld.Engine.TextureLibrary.TryLoadCompressedFile(
                        path,
                        out fallbackWidth,
                        out fallbackHeight,
                        out byte[] compressed,
                        out int format,
                        out int mipLevels,
                        out _))
                {
                    if (format == RimWorld.Engine.TextureLibrary.CompressedFormatBc7Unorm
                        && RimWorld.Engine.TextureCompression.TryDecodeBc7(
                            compressed,
                            fallbackWidth,
                            fallbackHeight,
                            mipLevels,
                            out fallbackRgba))
                    {
                        return true;
                    }

                    long fallbackBytes = (long)fallbackWidth * fallbackHeight * 4;
                    if (format == RimWorld.Engine.TextureLibrary.CompressedFormatRgba8Unorm
                        && compressed is not null
                        && fallbackBytes > 0
                        && fallbackBytes <= int.MaxValue
                        && compressed.Length >= fallbackBytes)
                    {
                        fallbackRgba = new byte[(int)fallbackBytes];
                        Buffer.BlockCopy(compressed, 0, fallbackRgba, 0, fallbackRgba.Length);
                        return true;
                    }
                }

                return !Path.IsPathRooted(path)
                    && RimWorld.Engine.TextureLibrary.TryLoad(path, out fallbackWidth, out fallbackHeight, out fallbackRgba);
            }
            catch
            {
                fallbackWidth = 0;
                fallbackHeight = 0;
                fallbackRgba = null;
                return false;
            }
        }
    }
}
