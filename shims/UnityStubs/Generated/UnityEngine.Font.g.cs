namespace UnityEngine
{
    public unsafe class Font : global::UnityEngine.Object
    {
        private int gameFontIndex = -1;

        public Font() { }
        public Font(string name) { this.name = name; }

        // The reference engine defaults to the medium font (index 1).  Keep an
        // explicit value when the game assigns GameFontIndex; the name-based
        // fallback is useful for the dummy fonts created by CoreRuntime.
        public int GameFontIndex
        {
            get
            {
                if (gameFontIndex >= 0)
                {
                    return gameFontIndex;
                }

                string fontName = name ?? "";
                if (fontName.Contains("tiny"))
                {
                    return 0;
                }
                if (fontName.Contains("small"))
                {
                    return 1;
                }
                if (fontName.Contains("medium") || fontName.Contains("large"))
                {
                    return 2;
                }
                return 1;
            }
            set => gameFontIndex = value;
        }
    }
}
