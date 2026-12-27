namespace Waylith.Rendering
{
    public unsafe abstract class Texture
    {
        public static global::System.Int32 GlobalResidencyEpoch;
        public Texture() { }
        public global::Waylith.Rendering.GpuTextureAllocation get_GpuResource() { return default; }
        public global::System.Int32 get_MipCount()
        {
            return this is Texture2D texture2D ? global::System.Math.Max(1, texture2D.MipCountValue) : 1;
        }
        public void set_MemoryCategory(global::Waylith.Graphics.GpuMemoryCategory value) { }
    }
}
