namespace Waylith.Graphics
{
    public enum GpuMemoryCategory : int
    {
        MeshVertex = 0,
        MeshIndex = 1,
        GameTexture = 2,
        UITexture = 3,
        Atlas = 4,
        Font = 5,
        RenderTarget = 6,
        Staging = 7,
        UniformBuffer = 8,
        ComputeBuffer = 9,
        DynamicDraw = 10,
        Other = 11
    }
}
