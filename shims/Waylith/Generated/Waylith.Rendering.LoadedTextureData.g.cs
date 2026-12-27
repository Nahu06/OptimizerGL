namespace Waylith.Rendering
{
    public unsafe struct LoadedTextureData
    {
        public global::System.Int32 Width;
        public global::System.Int32 Height;
        public global::System.Int32 MipCount;
        public global::Waylith.Rendering.LoadedTextureFormat Format;
        public global::System.Byte[][] Levels;
        public global::System.Boolean Opaque;
        public global::System.Nullable<global::System.ValueTuple<global::System.Int64, global::System.Int64>> SourceStamp;
        public global::Waylith.Rendering.TextureSwizzle Swizzle;

        public LoadedTextureData(global::System.Int32 Width, global::System.Int32 Height, global::System.Int32 MipCount, global::Waylith.Rendering.LoadedTextureFormat Format, global::System.Byte[][] Levels, global::System.Boolean Opaque, global::System.Nullable<global::System.ValueTuple<global::System.Int64, global::System.Int64>> SourceStamp, global::Waylith.Rendering.TextureSwizzle Swizzle) : this()
        {
            this.Width = Width;
            this.Height = Height;
            this.MipCount = MipCount;
            this.Format = Format;
            this.Levels = Levels;
            this.Opaque = Opaque;
            this.SourceStamp = SourceStamp;
            this.Swizzle = Swizzle;
        }
    }
}
