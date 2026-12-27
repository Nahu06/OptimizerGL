namespace UnityStubs.Gui
{
    public interface IGuiBackend
    {
        void DrawText(UnityEngine.Rect rect, string text, int fontSize, float scale, UnityEngine.FontStyle fontStyle, UnityEngine.TextAnchor textAnchor, bool richText, UnityEngine.Color color, UnityEngine.Rect clipRect, bool wordWrap);
        void DrawTextureQuad(UnityEngine.Vector2 p1, UnityEngine.Vector2 p2, UnityEngine.Vector2 p3, UnityEngine.Vector2 p4, UnityEngine.Texture texture, UnityEngine.Color color);
        void FillRect(UnityEngine.Rect rect, UnityEngine.Color color);
        UnityEngine.Vector2 MeasureText(int fontSize, float scale, UnityEngine.FontStyle fontStyle, string text, bool wordWrap, bool multiline);
        UnityEngine.Vector2 MeasureText(int fontIndex, float fontSize, UnityEngine.FontStyle fontStyle, string text, float wrapWidth, bool richText);
        void PopClipRect();
        void PushClipRect(UnityEngine.Rect rect);
        void SetTextLanguage(string language);
    }

    public static class GuiBackend
    {
        private static IGuiBackend current;

        public static IGuiBackend Current
        {
            get => current ??= new EngineGuiBackend();
            set => current = value;
        }
    }

    internal sealed class EngineGuiBackend : IGuiBackend
    {
        public void DrawText(UnityEngine.Rect rect, string text, int fontSize, float scale, UnityEngine.FontStyle fontStyle, UnityEngine.TextAnchor textAnchor, bool richText, UnityEngine.Color color, UnityEngine.Rect clipRect, bool wordWrap)
        {
            var style = new UnityEngine.GUIStyle
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                richText = richText,
                alignment = textAnchor,
                wordWrap = wordWrap
            };
            style.normal.textColor = color;
            UnityEngine.GUI.Label(rect, text, style);
        }

        public void DrawTextureQuad(UnityEngine.Vector2 p1, UnityEngine.Vector2 p2, UnityEngine.Vector2 p3, UnityEngine.Vector2 p4, UnityEngine.Texture texture, UnityEngine.Color color)
        {
            float minX = System.Math.Min(System.Math.Min(p1.x, p2.x), System.Math.Min(p3.x, p4.x));
            float maxX = System.Math.Max(System.Math.Max(p1.x, p2.x), System.Math.Max(p3.x, p4.x));
            float minY = System.Math.Min(System.Math.Min(p1.y, p2.y), System.Math.Min(p3.y, p4.y));
            float maxY = System.Math.Max(System.Math.Max(p1.y, p2.y), System.Math.Max(p3.y, p4.y));
            UnityEngine.Color previous = UnityEngine.GUI.color;
            UnityEngine.GUI.color = color;
            RimWorld.Engine.Engine.Graphics.DrawTexture(texture?.GetHashCode() ?? -1, minX, minY, maxX - minX, maxY - minY, 0f, 0f, 1f, 1f, 0xFFFFFFFF);
            UnityEngine.GUI.color = previous;
        }

        public void FillRect(UnityEngine.Rect rect, UnityEngine.Color color)
        {
            UnityEngine.Color32 c32 = color;
            uint rgba = ((uint)c32.a << 24) | ((uint)c32.r << 16) | ((uint)c32.g << 8) | c32.b;
            RimWorld.Engine.Engine.Graphics.DrawTexture(-1, rect.x, rect.y, rect.width, rect.height, 0f, 0f, 1f, 1f, rgba);
        }

        public UnityEngine.Vector2 MeasureText(int fontSize, float scale, UnityEngine.FontStyle fontStyle, string text, bool wordWrap, bool multiline)
        {
            var style = new UnityEngine.GUIStyle
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                wordWrap = wordWrap
            };
            return style.CalcSize(new UnityEngine.GUIContent(text));
        }

        public UnityEngine.Vector2 MeasureText(int fontIndex, float fontSize, UnityEngine.FontStyle fontStyle, string text, float wrapWidth, bool richText)
        {
            // Verse.Text loads these three fonts in index order: tiny, small,
            // medium.  Keep that order instead of treating index 1 as medium.
            string fontName = fontIndex == 0 ? "Calibri_tiny" : fontIndex == 1 ? "Arial_small" : "Arial_medium";
            int size = fontSize > 0f ? System.Math.Max(8, (int)System.MathF.Round(fontSize)) : 14;
            float wrap = wrapWidth >= 0f ? wrapWidth : 0f;
            RimWorld.Engine.Engine.Graphics.MeasureText(
                text ?? "", fontName, size, wrap, out float width, out float height, richText, (int)fontStyle);
            return new UnityEngine.Vector2(width, height);
        }

        public void PopClipRect()
        {
            UnityEngine.GUI.EndGroup();
        }

        public void PushClipRect(UnityEngine.Rect rect)
        {
            UnityEngine.GUI.BeginGroup(rect);
        }

        public void SetTextLanguage(string language)
        {
        }
    }
}
