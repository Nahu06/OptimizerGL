namespace UnityEngine
{
    public sealed class TextEditor
    {
        public int controlID { get; set; }
        public int cursorIndex { get; set; }
        public int selectIndex { get; set; }
        public Rect position { get; set; }
        public string text { get; set; } = "";
        public bool multiline { get; set; }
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
