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
        public bool enableRandomWrite { get; set; }
        public bool useMipMap { get; set; }

        public Experimental.Rendering.GraphicsFormat graphicsFormat
        {
            get => graphicsFormatValue;
            set => graphicsFormatValue = value;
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
            var texture = new RenderTexture(width, height, 0, RenderTextureFormat.Default);
            texture.Create();
            return texture;
        }

        public static RenderTexture GetTemporary(int width, int height, int depthBuffer)
        {
            var texture = new RenderTexture(width, height, depthBuffer, RenderTextureFormat.Default);
            texture.Create();
            return texture;
        }

        public static RenderTexture GetTemporary(int width, int height, int depthBuffer, RenderTextureFormat format)
        {
            var texture = new RenderTexture(width, height, depthBuffer, format);
            texture.Create();
            return texture;
        }

        public static RenderTexture GetTemporary(int width, int height, int depthBuffer, RenderTextureFormat format, RenderTextureReadWrite readWrite)
        {
            var texture = new RenderTexture(width, height, depthBuffer, format, readWrite);
            texture.Create();
            return texture;
        }

        public static RenderTexture GetTemporary(int width, int height, int depthBuffer, RenderTextureFormat format, RenderTextureReadWrite readWrite, int antiAliasing)
        {
            var texture = new RenderTexture(width, height, depthBuffer, format, readWrite);
            texture.Create();
            return texture;
        }

        public static void ReleaseTemporary(RenderTexture temp)
        {
        }

        internal void BlitFrom(Texture source)
        {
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

            if (sourcePixels is null || sourceWidth <= 0 || sourceHeight <= 0 || width <= 0 || height <= 0)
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

        private void Register()
        {
            if (width > 0 && height > 0 && CpuPixels.Length > 0)
            {
                RimWorld.Engine.Engine.RegisterTexture(GetHashCode(), width, height, CpuPixels, wrapMode == TextureWrapMode.Repeat, filterMode != FilterMode.Point);
            }
        }
    }
}
