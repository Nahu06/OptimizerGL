namespace Waylith.Rendering
{
    public readonly record struct PipelineState(
        global::Waylith.Rendering.BlendState Blend,
        global::Waylith.Rendering.DepthState Depth,
        global::Waylith.Rendering.FaceCull Cull,
        global::Waylith.Rendering.StencilState Stencil = default,
        global::System.Boolean ColorWrite = true,
        global::Waylith.Rendering.DepthBiasState DepthBias = default)
    {
        public static readonly PipelineState Opaque = new(BlendState.Opaque, DepthState.Default, FaceCull.None);
    }
}
