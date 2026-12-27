using EngineTextureFormat = RimWorld.Engine.EngineTextureFormat;

namespace UnityEngine
{
    public class RenderTexture : Texture
    {
        private static RenderTexture activeValue;
        private readonly int depthValue;
        private RenderTextureFormat formatValue;
        private Experimental.Rendering.GraphicsFormat graphicsFormatValue;
        private bool createdValue;

        internal byte[] CpuPixels = Array.Empty<byte>();
        internal bool GpuBaked;

        private static readonly object PoolSync = new();
        private static readonly Dictionary<(int, int, int, RenderTextureFormat), Stack<RenderTexture>> TemporaryPool = new();

        internal void ReleaseCpuMemory()
        {
            CpuPixels = Array.Empty<byte>();
            RimWorld.Engine.Engine.ReleaseTextureCpuData(GetHashCode());
        }

        public RenderTexture()
        {
            SetSize(0, 0);
            wrapMode = TextureWrapMode.Clamp;
            filterMode = FilterMode.Bilinear;
        }

        public RenderTexture(int width, int height, int depth)
        {
            SetSize(width, height);
            depthValue = depth;
            wrapMode = TextureWrapMode.Clamp;
            filterMode = FilterMode.Bilinear;
            Allocate();
        }

        public RenderTexture(int width, int height, int depth, RenderTextureFormat format)
            : this(width, height, depth)
        {
            formatValue = format;
        }

        public RenderTexture(int width, int height, int depth, RenderTextureFormat format, int mipCount)
            : this(width, height, depth, format)
        {
        }

        public RenderTexture(int width, int height, int depth, RenderTextureFormat format, RenderTextureReadWrite readWrite)
            : this(width, height, depth, format)
        {
        }

        public static RenderTexture active
        {
            get => activeValue;
            set => activeValue = value;
        }

        public RenderTextureFormat format => formatValue;
        public int depth => depthValue;
        public bool enableRandomWrite { get; set; }
        public bool useMipMap { get; set; }

        public Experimental.Rendering.GraphicsFormat graphicsFormat
        {
            get => graphicsFormatValue;
            set
            {
                if (graphicsFormatValue != value)
                {
                    graphicsFormatValue = value;
                    Register();
                }
            }
        }

        public RenderBuffer colorBuffer => new RenderBuffer { Owner = this };
        public RenderBuffer depthBuffer => new RenderBuffer { Owner = this };

        internal void MarkUpdated()
        {
            Register();
        }

        public bool IsCreated() => createdValue;
        public bool Create()
        {
            Allocate();
            createdValue = width > 0 && height > 0;
            Register();
            return createdValue;
        }

        public void Release()
        {
            createdValue = false;
        }

        public void DiscardContents()
        {
            Array.Clear(CpuPixels);
            Register();
        }

        public static RenderTexture GetTemporary(int width, int height)
        {
            return RentTemporary(width, height, 0, RenderTextureFormat.Default);
        }

        public static RenderTexture GetTemporary(int width, int height, int depthBuffer)
        {
            return RentTemporary(width, height, depthBuffer, RenderTextureFormat.Default);
        }

        public static RenderTexture GetTemporary(int width, int height, int depthBuffer, RenderTextureFormat format)
        {
            return RentTemporary(width, height, depthBuffer, format);
        }

        public static RenderTexture GetTemporary(int width, int height, int depthBuffer, RenderTextureFormat format, RenderTextureReadWrite readWrite)
        {
            return RentTemporary(width, height, depthBuffer, format);
        }

        public static RenderTexture GetTemporary(int width, int height, int depthBuffer, RenderTextureFormat format, RenderTextureReadWrite readWrite, int antiAliasing)
        {
            return RentTemporary(width, height, depthBuffer, format);
        }

        private static RenderTexture RentTemporary(int width, int height, int depth, RenderTextureFormat format)
        {
            var key = (width, height, depth, format);
            lock (PoolSync)
            {
                if (TemporaryPool.TryGetValue(key, out Stack<RenderTexture> stack))
                {
                    while (stack.Count > 0)
                    {
                        var pooled = stack.Pop();
                        if (pooled.IsDestroyedFlag)
                        {
                            continue;
                        }

                        pooled.GpuBaked = false;
                        pooled.createdValue = true;
                        pooled.graphicsFormatValue = Experimental.Rendering.GraphicsFormat.None;
                        pooled.Allocate();
                        if (pooled.CpuPixels.Length > 0)
                        {
                            Array.Clear(pooled.CpuPixels);
                        }

                        pooled.Register();
                        return pooled;
                    }
                }
            }

            var created = new RenderTexture(width, height, depth, format);
            created.Create();
            return created;
        }

        public static void ReleaseTemporary(RenderTexture temp)
        {
            if (temp is null || temp.IsDestroyedFlag)
            {
                return;
            }

            temp.createdValue = false;
            temp.GpuBaked = false;
            var key = (temp.width, temp.height, temp.depthValue, temp.formatValue);
            temp.graphicsFormatValue = Experimental.Rendering.GraphicsFormat.None;
            lock (PoolSync)
            {
                if (!TemporaryPool.TryGetValue(key, out Stack<RenderTexture> stack))
                {
                    stack = new Stack<RenderTexture>();
                    TemporaryPool[key] = stack;
                }

                if (stack.Count < 4 && !stack.Contains(temp))
                {
                    stack.Push(temp);
                }
            }
        }

        internal void BlitFrom(Texture source)
        {
            var graphics = RimWorld.Engine.Engine.Graphics;
            bool sourceGpuBaked = source is RenderTexture sourceRenderTexture && sourceRenderTexture.GpuBaked;
            if (source is not null && width > 0 && height > 0
                && graphics is not null
                && !RimWorld.Engine.Engine.Headless)
            {
                try
                {
                    bool blitted = false;
                    if (source is RenderTexture srcRt && srcRt.width == width && srcRt.height == height)
                    {
                        blitted = graphics.BlitFramebuffer(srcRt.GetHashCode(), GetHashCode());
                    }

                    if (!blitted)
                    {
                        blitted = graphics.BlitToRenderTargetAndWait(GetHashCode(), source.GetHashCode(), 0, 0, width, height, 0, 0, 1, 1, 0xFFFFFFFFu);
                    }

                    if (blitted)
                    {
                        GpuBaked = true;
                        createdValue = true;
                        return;
                    }
                }
                catch (Exception exception)
                {
                    RimWorld.Engine.Engine.Log.Exception(exception);
                }
            }

            // Un fallback CPU no debe heredar el estado de un bake GPU fallido.
            GpuBaked = false;

            byte[] sourcePixels = null;
            int sourceWidth = 0;
            int sourceHeight = 0;
            if (source is Texture2D texture2D)
            {
                sourcePixels = texture2D.GetRgbaData();
                sourceWidth = texture2D.width;
                sourceHeight = texture2D.height;
            }
            else if (source is RenderTexture renderTexture)
            {
                sourcePixels = renderTexture.CpuPixels;
                sourceWidth = renderTexture.width;
                sourceHeight = renderTexture.height;
            }

            long requiredSourceBytes = sourceWidth > 0 && sourceHeight > 0
                ? (long)sourceWidth * sourceHeight * 4
                : 0;
            if (sourceWidth > 0 && sourceHeight > 0 && graphics is not null
                && !RimWorld.Engine.Engine.Headless
                && (sourceGpuBaked || sourcePixels is null || sourcePixels.LongLength < requiredSourceBytes))
            {
                try
                {
                    // Si el source sólo existe en GPU, recuperar sus píxeles antes
                    // de decidir si el fallback CPU puede copia-los con seguridad.
                    byte[] gpuPixels = graphics.ReadTexturePixelsAsync(source.GetHashCode()).GetAwaiter().GetResult();
                    sourcePixels = gpuPixels is not null && gpuPixels.LongLength >= requiredSourceBytes
                        ? gpuPixels
                        : null;
                }
                catch (Exception exception)
                {
                    RimWorld.Engine.Engine.Log.Exception(exception);
                    sourcePixels = null;
                }
            }
            else if (sourceGpuBaked)
            {
                // No copiar datos CPU viejos de una fuente que se liberó en GPU.
                sourcePixels = null;
            }

            if (sourcePixels is null || sourceWidth <= 0 || sourceHeight <= 0 || width <= 0 || height <= 0
                || sourcePixels.LongLength < requiredSourceBytes)
            {
                return;
            }

            Allocate();
            for (int y = 0; y < height; y++)
            {
                int sourceY = Math.Min(sourceHeight - 1, y * sourceHeight / height);
                for (int x = 0; x < width; x++)
                {
                    int sourceX = Math.Min(sourceWidth - 1, x * sourceWidth / width);
                    int src = (sourceY * sourceWidth + sourceX) * 4;
                    int dst = (y * width + x) * 4;
                    if (src + 3 < sourcePixels.Length && dst + 3 < CpuPixels.Length)
                    {
                        CpuPixels[dst] = sourcePixels[src];
                        CpuPixels[dst + 1] = sourcePixels[src + 1];
                        CpuPixels[dst + 2] = sourcePixels[src + 2];
                        CpuPixels[dst + 3] = sourcePixels[src + 3];
                    }
                }
            }

            createdValue = true;
            Register();
        }

        internal void Allocate()
        {
            int count = Math.Max(0, width) * Math.Max(0, height) * 4;
            if (CpuPixels.Length != count)
            {
                CpuPixels = new byte[count];
            }
        }

        private EngineTextureFormat ResolveEngineFormat()
        {
            if (graphicsFormatValue != Experimental.Rendering.GraphicsFormat.None)
            {
                switch (graphicsFormatValue)
                {
                    case Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB:
                    case Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm:
                        return EngineTextureFormat.Rgba8;
                    case Experimental.Rendering.GraphicsFormat.B8G8R8A8_SRGB:
                    case Experimental.Rendering.GraphicsFormat.B8G8R8A8_UNorm:
                        return EngineTextureFormat.Bgra8;
                    case Experimental.Rendering.GraphicsFormat.R32_SFloat:
                        return EngineTextureFormat.RFloat;
                    case Experimental.Rendering.GraphicsFormat.R32G32_SFloat:
                        return EngineTextureFormat.RgFloat;
                    case Experimental.Rendering.GraphicsFormat.R32G32B32A32_SFloat:
                        return EngineTextureFormat.RgbaFloat;
                    case Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat:
                        return EngineTextureFormat.RgbaHalf;
                    case Experimental.Rendering.GraphicsFormat.R16G16_SFloat:
                        return EngineTextureFormat.RgHalf;
                    case Experimental.Rendering.GraphicsFormat.R16_SFloat:
                        return EngineTextureFormat.RHalf;
                    case Experimental.Rendering.GraphicsFormat.R16G16B16A16_UNorm:
                        return EngineTextureFormat.Rgba16;
                    case Experimental.Rendering.GraphicsFormat.R16G16_UNorm:
                        return EngineTextureFormat.Rg16;
                    case Experimental.Rendering.GraphicsFormat.R16_UNorm:
                        return EngineTextureFormat.R16;
                    case Experimental.Rendering.GraphicsFormat.R8_UNorm:
                        return EngineTextureFormat.R8;
                    case Experimental.Rendering.GraphicsFormat.R8G8_UNorm:
                        return EngineTextureFormat.Rg8;
                    default:
                        return EngineTextureFormat.Unknown;
                }
            }

            switch (formatValue)
            {
                case RenderTextureFormat.ARGB32:
                case RenderTextureFormat.Default:
                    return EngineTextureFormat.Rgba8;
                case RenderTextureFormat.BGRA32:
                    return EngineTextureFormat.Bgra8;
                case RenderTextureFormat.ARGBHalf:
                case RenderTextureFormat.DefaultHDR:
                    return EngineTextureFormat.RgbaHalf;
                case RenderTextureFormat.ARGBFloat:
                    return EngineTextureFormat.RgbaFloat;
                case RenderTextureFormat.RGFloat:
                    return EngineTextureFormat.RgFloat;
                case RenderTextureFormat.RFloat:
                    return EngineTextureFormat.RFloat;
                case RenderTextureFormat.RGHalf:
                    return EngineTextureFormat.RgHalf;
                case RenderTextureFormat.RHalf:
                    return EngineTextureFormat.RHalf;
                case RenderTextureFormat.R8:
                    return EngineTextureFormat.R8;
                case RenderTextureFormat.RG16:
                    return EngineTextureFormat.Rg8;
                case RenderTextureFormat.RG32:
                    return EngineTextureFormat.Rg16;
                case RenderTextureFormat.R16:
                    return EngineTextureFormat.R16;
                case RenderTextureFormat.ARGB64:
                    return EngineTextureFormat.Rgba16;
                default:
                    return EngineTextureFormat.Unknown;
            }
        }

        private void Register()
        {
            if (width > 0 && height > 0 && CpuPixels.Length > 0)
            {
                RimWorld.Engine.Engine.RegisterTexture(GetHashCode(), width, height, CpuPixels,
                    wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point,
                    format: ResolveEngineFormat(), depthBits: depthValue);
            }
        }
    }
}
