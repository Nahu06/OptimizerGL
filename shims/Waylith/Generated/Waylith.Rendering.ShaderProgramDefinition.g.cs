namespace Waylith.Rendering
{
    public unsafe sealed class ShaderProgramDefinition
    {
        public global::System.String vertexShaderFileName;
        public global::System.String fragmentShaderFileName;
        public global::System.Boolean useTexture;
        public global::System.Boolean flipTextureST;
        public global::System.Boolean transparent;
        public global::System.Boolean depthTest;
        public global::System.Boolean depthWrite;
        public global::System.Boolean depthOnlyAlphaTest;
        public global::Waylith.Rendering.FaceCull cullMode;
        public global::System.Boolean stencilEnabled;
        public global::Waylith.Rendering.StencilCompare stencilCompare;
        public global::Waylith.Rendering.StencilOp stencilPassOp;
        public global::Waylith.Rendering.StencilOp stencilFailOp;
        public global::Waylith.Rendering.StencilOp stencilDepthFailOp;
        public global::System.Int32 stencilRef;
        public global::System.Int32 stencilReadMask;
        public global::System.Int32 stencilWriteMask;
        public global::System.Boolean colorWrite;
        public global::System.Single depthBiasConstantFactor;
        public global::System.Single depthBiasSlopeFactor;
        public global::Waylith.Rendering.ShaderBlendMode blendMode;
        public global::Waylith.Rendering.BlendFactor blendSrcFactor;
        public global::Waylith.Rendering.BlendFactor blendDstFactor;
        public global::Waylith.Rendering.BlendOp blendOp;
        public global::Waylith.Rendering.RenderQueueValue renderQueue;
        public global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> passShaderOverrides;
        public global::System.Collections.Generic.Dictionary<global::System.String, global::Waylith.Rendering.TextureWrapMode> textureWrapOverrides;
        public global::Waylith.Rendering.SceneGrabDeclaration sceneGrab;
        public ShaderProgramDefinition()
        {
            vertexShaderFileName = "SceneDefault.vert.glsl";
            fragmentShaderFileName = "SceneDefault.frag.glsl";
            useTexture = true;
            flipTextureST = true;
            depthTest = true;
            depthWrite = true;
            cullMode = global::Waylith.Rendering.FaceCull.Back;
            stencilCompare = global::Waylith.Rendering.StencilCompare.Always;
            stencilReadMask = 255;
            stencilWriteMask = 255;
            colorWrite = true;
            blendSrcFactor = global::Waylith.Rendering.BlendFactor.One;
            renderQueue = new global::Waylith.Rendering.RenderQueueValue(-1);
        }

        public global::Waylith.Rendering.BlendState ResolveBlendState()
        {
            return blendMode switch
            {
                global::Waylith.Rendering.ShaderBlendMode.Opaque => global::Waylith.Rendering.BlendState.Opaque,
                global::Waylith.Rendering.ShaderBlendMode.Alpha => global::Waylith.Rendering.BlendState.Alpha,
                global::Waylith.Rendering.ShaderBlendMode.Additive => global::Waylith.Rendering.BlendState.Additive,
                global::Waylith.Rendering.ShaderBlendMode.MultiplyDestination => global::Waylith.Rendering.BlendState.MultiplyDestination,
                global::Waylith.Rendering.ShaderBlendMode.Custom => new global::Waylith.Rendering.BlendState(true, blendSrcFactor, blendDstFactor, blendOp, blendSrcFactor, blendDstFactor, blendOp),
                _ => transparent ? global::Waylith.Rendering.BlendState.Alpha : global::Waylith.Rendering.BlendState.Opaque
            };
        }

        public global::Waylith.Rendering.StencilState ResolveStencil()
        {
            if (!stencilEnabled)
            {
                return global::Waylith.Rendering.StencilState.Disabled;
            }

            return new global::Waylith.Rendering.StencilState(
                true,
                stencilCompare,
                stencilPassOp,
                stencilFailOp,
                stencilDepthFailOp,
                (global::System.Byte)stencilRef,
                (global::System.Byte)stencilReadMask,
                (global::System.Byte)stencilWriteMask);
        }

        public global::Waylith.Rendering.PipelineState ToPipelineState()
        {
            return new global::Waylith.Rendering.PipelineState(
                ResolveBlendState(),
                new global::Waylith.Rendering.DepthState(depthTest, depthWrite),
                cullMode,
                ResolveStencil(),
                colorWrite,
                new global::Waylith.Rendering.DepthBiasState(depthBiasConstantFactor, depthBiasSlopeFactor));
        }

        public global::System.Collections.Generic.IEnumerable<global::System.String> ConfigErrors()
        {
            if (global::System.String.IsNullOrWhiteSpace(vertexShaderFileName))
            {
                yield return "vertexShaderFileName must be set.";
            }

            if (global::System.String.IsNullOrWhiteSpace(fragmentShaderFileName))
            {
                yield return "fragmentShaderFileName must be set.";
            }

            if (sceneGrab != null && global::System.String.IsNullOrWhiteSpace(sceneGrab.name))
            {
                yield return "sceneGrab must have a name.";
            }
        }
    }
}
