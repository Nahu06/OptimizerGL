namespace Waylith.Rendering
{
    public readonly record struct BlendState(
        global::System.Boolean Enabled,
        global::Waylith.Rendering.BlendFactor SrcColor,
        global::Waylith.Rendering.BlendFactor DstColor,
        global::Waylith.Rendering.BlendOp ColorOp,
        global::Waylith.Rendering.BlendFactor SrcAlpha,
        global::Waylith.Rendering.BlendFactor DstAlpha,
        global::Waylith.Rendering.BlendOp AlphaOp)
    {
        public static readonly BlendState Opaque = new(false, BlendFactor.One, BlendFactor.Zero, BlendOp.Add, BlendFactor.One, BlendFactor.Zero, BlendOp.Add);
        public static readonly BlendState Alpha = new(true, BlendFactor.SrcAlpha, BlendFactor.OneMinusSrcAlpha, BlendOp.Add, BlendFactor.One, BlendFactor.OneMinusSrcAlpha, BlendOp.Add);
        public static readonly BlendState MultiplyDestination = new(true, BlendFactor.Zero, BlendFactor.SrcColor, BlendOp.Add, BlendFactor.Zero, BlendFactor.SrcColor, BlendOp.Add);
        public static readonly BlendState Additive = new(true, BlendFactor.SrcAlpha, BlendFactor.One, BlendOp.Add, BlendFactor.One, BlendFactor.One, BlendOp.Add);
    }

    public readonly record struct DepthState(global::System.Boolean Test, global::System.Boolean Write)
    {
        public static readonly DepthState Default = new(true, true);
    }

    public readonly record struct StencilState(
        global::System.Boolean Enabled,
        global::Waylith.Rendering.StencilCompare Compare,
        global::Waylith.Rendering.StencilOp PassOp,
        global::Waylith.Rendering.StencilOp FailOp,
        global::Waylith.Rendering.StencilOp DepthFailOp,
        global::System.Byte Reference,
        global::System.Byte CompareMask,
        global::System.Byte WriteMask)
    {
        public static readonly StencilState Disabled = default;

        public static StencilState WriteOnce(global::System.Byte reference)
        {
            return new StencilState(true, StencilCompare.NotEqual, StencilOp.Replace, StencilOp.Keep, StencilOp.Keep, reference, byte.MaxValue, byte.MaxValue);
        }
    }

    public readonly record struct DepthBiasState(global::System.Single ConstantFactor, global::System.Single SlopeFactor)
    {
        public global::System.Boolean Enabled => ConstantFactor != 0f || SlopeFactor != 0f;
    }
}
