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
        public int mipmapCount => 1;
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
        private bool mipmapped = true;
        private string lazyFilePath;
        private string lazyResourcePath;
        private bool lazyCompressed;
        private bool lazyLoaded;
        private string sourceKey;
        private static Texture2D white;
        private static Texture2D red;

        public static Texture2D LoadFromTextureCache(string key)
        {
            return null;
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

        public Texture2D()
        {
            SetSize(0, 0);
        }

        public Texture2D(int width, int height)
        {
            SetSize(width, height);
            pixels = new Color[width * height];
        }

        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain)
            : this(width, height)
        {
            formatValue = textureFormat;
            mipmapped = mipChain;
        }

        public Texture2D(int width, int height, TextureFormat textureFormat, int mipCount, bool linear)
            : this(width, height)
        {
            formatValue = textureFormat;
            mipmapped = mipCount > 1;
        }

        public Texture2D(int width, int height, TextureFormat textureFormat, int mipCount, bool linear, bool createUninitialized)
            : this(width, height)
        {
            formatValue = textureFormat;
            mipmapped = mipCount > 1;
        }

        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain, bool linear)
            : this(width, height)
        {
            formatValue = textureFormat;
            mipmapped = mipChain;
        }

        public Texture2D(int width, int height, Experimental.Rendering.GraphicsFormat format, int mipCount, Experimental.Rendering.TextureCreationFlags flags)
        {
            SetSize(width, height);
            mipmapped = mipCount > 1;
        }

        public TextureFormat format => formatValue;
        private Waylith.Rendering.Texture2D coreTexture;
        public Waylith.Rendering.Texture2D CoreTexture => coreTexture ??= new Waylith.Rendering.Texture2D();
        public Waylith.Rendering.GpuTextureAllocation GpuTexture => null;

        public void EvictGpuResource()
        {
            RimWorld.Engine.Engine.QueueTextureEviction(GetHashCode());
        }

        public void PersistToTextureCache(string key)
        {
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
            if (x < 0 || y < 0 || x >= width || y >= height)
            {
                return;
            }

            pixels[y * width + x] = color;
        }

        public Color GetPixel(int x, int y)
        {
            EnsurePixels();
            if (x < 0 || y < 0 || x >= width || y >= height || pixels.Length == 0)
            {
                return new Color(0f, 0f, 0f, 0f);
            }

            return pixels[y * width + x];
        }

        public void SetPixels(Color[] colors)
        {
            if (colors is null)
            {
                return;
            }

            EnsurePixels();
            Array.Copy(colors, pixels, Math.Min(colors.Length, pixels.Length));
        }

        public Color[] GetPixels()
        {
            EnsurePixels();
            return (Color[])pixels.Clone();
        }

        public Color32[] GetPixels32()
        {
            byte[] data = GetRgbaData();
            if (data is null)
            {
                return Array.Empty<Color32>();
            }

            int count = Math.Min(width * height, data.Length / 4);
            var result = new Color32[count];
            for (int i = 0; i < count; i++)
            {
                result[i] = new Color32(data[i * 4], data[i * 4 + 1], data[i * 4 + 2], data[i * 4 + 3]);
            }

            return result;
        }

        public void SetPixels32(Color32[] colors)
        {
            if (colors is null || colors.Length == 0)
            {
                return;
            }

            byte[] data = new byte[colors.Length * 4];
            for (int i = 0; i < colors.Length; i++)
            {
                data[i * 4] = colors[i].r;
                data[i * 4 + 1] = colors[i].g;
                data[i * 4 + 2] = colors[i].b;
                data[i * 4 + 3] = colors[i].a;
            }

            SetRgbaData(data, width, height, formatValue);
        }

        public void SetRgbaData(byte[] data, int width, int height, TextureFormat format)
        {
            SetSize(width, height);
            formatValue = format;
            rawData = data;
            compressedData = null;
            cpuFallbackPath = null;
            aliasSourceId = -1;
            lazyFilePath = null;
            lazyLoaded = false;
            pixels = null;
        }

        public void SetCompressedData(byte[] data, int format, int mipLevels, int swizzle, string resourcePath)
        {
            compressedData = data;
            compressedFormat = format;
            compressedMipLevels = mipLevels;
            compressedSwizzle = swizzle;
            cpuFallbackPath = resourcePath;
            rawData = null;
            aliasSourceId = -1;
            lazyFilePath = null;
            lazyLoaded = false;
            pixels = null;
        }

        internal void SetMipmapped(bool value)
        {
            mipmapped = value;
        }

        internal void SetSourceKey(string value)
        {
            sourceKey = value;
        }

        internal void SetLazyCompressed(string filePath, string resourcePath, int format, int mipLevels, int swizzle)
        {
            lazyFilePath = filePath;
            lazyResourcePath = resourcePath;
            lazyCompressed = true;
            lazyLoaded = false;
            compressedFormat = format;
            compressedMipLevels = mipLevels;
            compressedSwizzle = swizzle;
            cpuFallbackPath = resourcePath;
            compressedData = null;
            rawData = null;
            pixels = null;
            aliasSourceId = -1;
        }

        internal void SetLazyRgba(string filePath, string resourcePath)
        {
            lazyFilePath = filePath;
            lazyResourcePath = resourcePath;
            lazyCompressed = false;
            lazyLoaded = false;
            compressedData = null;
            rawData = null;
            pixels = null;
            aliasSourceId = -1;
            formatValue = TextureFormat.RGBA32;
        }

        private void EnsureLazyLoaded()
        {
            if (lazyFilePath is null || lazyLoaded)
            {
                return;
            }

            lazyLoaded = true;
            if (lazyCompressed)
            {
                if (RimWorld.Engine.TextureLibrary.TryLoadCompressedPayload(lazyFilePath, out int w, out int h, out byte[] data,
                    out int format, out int mipLevels, out int swizzle) && w == width && h == height)
                {
                    compressedData = data;
                    compressedFormat = format;
                    compressedMipLevels = mipLevels;
                    compressedSwizzle = swizzle;
                    cpuFallbackPath = lazyResourcePath;
                }
            }
            else if (RimWorld.Engine.TextureLibrary.TryLoadRgbaFile(lazyFilePath, out int w, out int h, out byte[] rgba) && w == width && h == height)
            {
                rawData = rgba;
            }
        }

        public void SetAliasData(int width, int height, int sourceId)
        {
            SetSize(width, height);
            aliasSourceId = sourceId;
            compressedData = null;
            rawData = null;
            cpuFallbackPath = null;
            lazyFilePath = null;
            lazyLoaded = false;
            pixels = null;
        }

        public byte[] GetRgbaData()
        {
            EnsureLazyLoaded();
            if (rawData is not null && pixels is null)
            {
                return rawData;
            }

            EnsurePixels();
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

            if (aliasSourceId >= 0)
            {
                RimWorld.Engine.Engine.RegisterTextureAlias(GetHashCode(), width, height, aliasSourceId,
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped);
                MarkSourceKey();
                return;
            }

            if (lazyFilePath is not null && !lazyLoaded)
            {
                RimWorld.Engine.Engine.RegisterLazyTexture(GetHashCode(), width, height, lazyFilePath, lazyCompressed,
                    compressedFormat, compressedMipLevels, compressedSwizzle,
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped);
                MarkSourceKey();
                return;
            }

            if (compressedData is not null && rawData is null && pixels is null)
            {
                RimWorld.Engine.Engine.RegisterTextureCompressed(GetHashCode(), width, height, compressedData, compressedFormat, compressedMipLevels, compressedSwizzle,
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped);
                MarkSourceKey();
                return;
            }

            byte[] rgba = GetRgbaData();
            if (formatValue == TextureFormat.RGFloat)
            {
                RimWorld.Engine.Engine.RegisterRgFloatTexture(GetHashCode(), width, height, rgba, GetRgFloatData(),
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped);
            }
            else
            {
                RimWorld.Engine.Engine.RegisterTexture(GetHashCode(), width, height, rgba,
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point, mipmapped);
            }

            MarkSourceKey();
        }

        private void MarkSourceKey()
        {
            string key = sourceKey;
            if (string.IsNullOrEmpty(key))
            {
                key = "n:" + (name ?? "") + ":" + width + "x" + height + ":" + formatValue;
            }
            RimWorld.Engine.Engine.SetTextureSourceKey(GetHashCode(), key);
        }

        private float[] GetRgFloatData()
        {
            EnsurePixels();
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
            compressedData = null;
            cpuFallbackPath = null;
            aliasSourceId = -1;
            lazyFilePath = null;
            lazyLoaded = false;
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
            compressedData = null;
            cpuFallbackPath = null;
            aliasSourceId = -1;
            lazyFilePath = null;
            lazyLoaded = false;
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
            EnsureLazyLoaded();
            if (pixels is null && compressedData is not null && rawData is null && !string.IsNullOrEmpty(cpuFallbackPath)
                && RimWorld.Engine.TextureLibrary.TryLoad(cpuFallbackPath, out int fallbackWidth, out int fallbackHeight, out byte[] fallbackRgba)
                && fallbackWidth == width && fallbackHeight == height)
            {
                rawData = fallbackRgba;
            }

            if (pixels is null)
            {
                int count = Math.Max(0, width * height);
                pixels = new Color[count];
                if (rawData is not null && rawData.Length >= count * 4)
                {
                    for (int i = 0; i < count; i++)
                    {
                        pixels[i] = new Color(rawData[i * 4] / 255f, rawData[i * 4 + 1] / 255f, rawData[i * 4 + 2] / 255f, rawData[i * 4 + 3] / 255f);
                    }
                }
            }
        }
    }
}
