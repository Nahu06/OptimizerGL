namespace Waylith.Rendering
{
    public unsafe sealed class GpuTextureAllocation
    {
        // CPU-backed data used by the headless compatibility path.  The real
        // GPU allocation will replace/augment this in phase 5.
        public LoadedTextureData? LoadedData;

        public GpuTextureAllocation() { }
        public void Dispose() { LoadedData = null; }
    }
}
