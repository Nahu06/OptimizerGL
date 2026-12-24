namespace Waylith.Rendering
{
    public unsafe sealed class ShaderHotReloader
    {
        private static global::Waylith.Rendering.ShaderHotReloader current;
        public ShaderHotReloader() { }
        public static global::Waylith.Rendering.ShaderHotReloader get_Current() { return current; }
        public static void set_Current(global::Waylith.Rendering.ShaderHotReloader value) { current = value; }
        public void Redefine(global::Waylith.Rendering.Shader shader, global::Waylith.Rendering.ShaderProgramDefinition definition, global::System.Collections.Generic.IEnumerable<global::System.String> keywords, global::System.Nullable<global::Waylith.Rendering.PipelineState> pipelineState, global::System.String iconShaderKey) { global::RimWorld.Engine.Missing.Method("Waylith.Rendering.ShaderHotReloader.Redefine"); }
        public void RequestReload() { global::RimWorld.Engine.Missing.Method("Waylith.Rendering.ShaderHotReloader.RequestReload"); }
        public global::System.Boolean get_WatchContentShaders() { global::RimWorld.Engine.Missing.Method("Waylith.Rendering.ShaderHotReloader.get_WatchContentShaders"); return default; }
        public void Watch(global::System.String sourceDirectory, global::System.String mirrorDirectory) { global::RimWorld.Engine.Missing.Method("Waylith.Rendering.ShaderHotReloader.Watch"); }
    }
}
