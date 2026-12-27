namespace UnityEngine
{
    public sealed class TextEditor
    {
        public int controlID { get; set; }
        public int cursorIndex { get; set; }
        public int selectIndex { get; set; }
        public Rect position { get; set; }
        public GUIStyle style { get; set; }
        public string text { get; set; } = "";
        public bool multiline { get; set; }
        // rev1065 exposes these fields to the game assembly for SteamDeck text
        // focus.  They are fields (not properties) in the reference assembly.
        public Rect devicePosition;
        public bool readOnly;
        internal string lastReturnedText = "";
        internal bool hasLastReturned;
        internal float scrollX;

        public void SelectAll()
        {
            selectIndex = 0;
            cursorIndex = text?.Length ?? 0;
        }
    }
}
