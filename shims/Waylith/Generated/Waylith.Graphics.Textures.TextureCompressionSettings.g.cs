namespace Waylith.Graphics.Textures
{
    public unsafe static class TextureCompressionSettings
    {
        public static global::System.Boolean get_Enabled() { return true; }
        public static global::Waylith.Graphics.Textures.BcEncodeTarget get_Target() { return global::Waylith.Graphics.Textures.BcEncodeTarget.Bc7; }
        public static global::System.Single get_Quality() { return 0.5f; }
        public static global::System.String get_CacheTag() { return "opengl17-bc7-cpu-v1"; }
    }
}
