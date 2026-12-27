namespace UnityStubs.Internal
{
    // rev1065 uses this type from Verse.Steam.SteamDeck.  The headless
    // implementation only needs the device rectangle and read-only state; the
    // actual on-screen keyboard remains a platform integration concern.
    public static class TextFocus
    {
        public static int FocusClickCount { get; set; }

        public static UnityEngine.Rect GetDeviceRect(UnityEngine.TextEditor editor)
        {
            return editor is null ? UnityEngine.Rect.zero : editor.devicePosition;
        }

        public static bool IsReadOnly(UnityEngine.TextEditor editor)
        {
            return editor is not null && editor.readOnly;
        }
    }
}
