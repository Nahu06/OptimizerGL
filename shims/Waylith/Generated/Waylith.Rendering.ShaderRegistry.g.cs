namespace Waylith.Rendering
{
    public unsafe static class ShaderRegistry
    {
        public static global::Waylith.Rendering.Shader Default;
        public static global::System.Boolean TryResolve(global::System.String keyOrPath, out global::Waylith.Rendering.Shader shader) { shader = default; return false; }
        public static void Clear() { }
        public static global::Waylith.Rendering.Shader Register(global::Waylith.Rendering.Shader shader) { return shader; }
    }
}
