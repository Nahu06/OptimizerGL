namespace Waylith.Rendering
{
    public unsafe sealed class Shader
    {
        private string key = "";

        public Shader() { }

        public Shader(global::System.String key, global::System.String shaderPath, global::Waylith.Rendering.ShaderProgramDefinition definition, global::System.Collections.Generic.IEnumerable<global::System.String> keywords, global::Waylith.Rendering.MaterialLayout materialLayout, global::System.Nullable<global::Waylith.Rendering.PipelineState> pipelineState, global::System.String iconShaderKey, global::Waylith.Rendering.ShaderVertexInputLayout vertexInputLayout, global::Waylith.Rendering.PrecompiledShaderStages precompiledStages)
        {
            this.key = key ?? "";
        }

        public global::System.String get_Key() { return key; }
        public global::System.Boolean get_CanReloadFromSource() { return false; }
        public global::System.Collections.Generic.IEnumerable<global::System.String> ConfigErrors() { return global::System.Array.Empty<global::System.String>(); }
    }
}
