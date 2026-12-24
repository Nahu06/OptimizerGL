namespace UnityStubs
{
    public unsafe static class ModLoadingHooks
    {
        public static global::System.Action<global::System.Collections.Generic.IReadOnlyList<global::System.Reflection.Assembly>> AfterAssembliesLoaded;
        public static void RunAfterAssembliesLoaded(global::System.Collections.Generic.IReadOnlyList<global::System.Reflection.Assembly> assemblies) { AfterAssembliesLoaded?.Invoke(assemblies); }
    }
}
