namespace UnityStubs.Internal
{
    public unsafe static class KeyboardLayout
    {
        public static global::System.Func<global::UnityEngine.KeyCode, global::System.String> LabelProvider { get; set; }
        public static global::System.String Label(global::UnityEngine.KeyCode key) { return LabelProvider?.Invoke(key); }
    }
}
