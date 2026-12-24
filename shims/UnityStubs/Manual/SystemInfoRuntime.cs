namespace UnityEngine
{
    public sealed class SystemInfo
    {
        public static int graphicsDeviceVendorID => 32902;
        public static string graphicsDeviceName => "Intel HD Graphics 4600 (OpenGL)";
        public static int maxTextureSize => 16384;
        public static bool supportsInstancing => true;
        public static bool supports3DTextures => false;
        public static bool supportsComputeShaders => false;
        public static int graphicsShaderLevel => 50;
        public static int graphicsMemorySize => 2048;
        public static string graphicsDeviceVersion => "OpenGL 4.6";
        public static int graphicsPixelShaderCount => 0;
        public static int graphicsVertexShaderCount => 0;

        public static bool SupportsRenderTextureFormat(RenderTextureFormat format)
        {
            return true;
        }
    }

    public sealed class GL
    {
        private static readonly Stack<Matrix4x4> MatrixStack = new();

        public static void PushMatrix()
        {
            MatrixStack.Push(Matrix4x4.identity);
        }

        public static void PopMatrix()
        {
            if (MatrixStack.Count > 0)
            {
                MatrixStack.Pop();
            }
        }

        public static void MultMatrix(Matrix4x4 m)
        {
        }

        public static Matrix4x4 GetGPUProjectionMatrix(Matrix4x4 proj, bool renderIntoTexture)
        {
            return proj;
        }

        public static void Clear(bool clearDepth, bool clearColor, Color backgroundColor)
        {
            if (clearColor)
            {
                uint rgba = ((uint)(Mathf.Clamp01(backgroundColor.a) * 255f) << 24) |
                            ((uint)(Mathf.Clamp01(backgroundColor.b) * 255f) << 16) |
                            ((uint)(Mathf.Clamp01(backgroundColor.g) * 255f) << 8) |
                            (uint)(Mathf.Clamp01(backgroundColor.r) * 255f);
                RimWorld.Engine.Engine.Graphics.Clear(rgba);
            }
        }

        public static void ClearWithSkybox(bool clearDepth, Camera camera)
        {
        }

        public static void LoadPixelMatrix(float left, float right, float bottom, float top)
        {
        }

        public static void LoadIdentity()
        {
        }

        public static void LoadOrtho()
        {
        }

        public static void LoadProjectionMatrix(Matrix4x4 mat)
        {
        }

        public static void Begin(int mode)
        {
        }

        public static void End()
        {
        }

        public static void Vertex3(float x, float y, float z)
        {
        }

        public static void TexCoord2(float x, float y)
        {
        }

        public static void MultiTexCoord2(int unit, float x, float y)
        {
        }
    }
}
