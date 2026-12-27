using RimWorld.Engine;

namespace UnityEngine
{
    public sealed class GUIStyleState
    {
        public Texture2D background { get; set; }
        public Color textColor { get; set; } = Color.white;
    }

    public class GUIContent
    {
        public static readonly GUIContent none = new GUIContent();
        public string text { get; set; }
        public Texture image { get; set; }
        public string tooltip { get; set; }

        public GUIContent()
        {
        }

        public GUIContent(string text)
        {
            this.text = text;
        }

        public GUIContent(string text, Texture image)
        {
            this.text = text;
            this.image = image;
        }

        public GUIContent(Texture image)
        {
            this.image = image;
        }
    }

    public sealed class GUIStyle
    {
        private static readonly GUIStyle noneStyle = new GUIStyle();

        public string name { get; set; } = "";
        public GUIStyleState normal { get; set; } = new GUIStyleState();
        public GUIStyleState hover { get; set; } = new GUIStyleState();
        public GUIStyleState active { get; set; } = new GUIStyleState();
        public GUIStyleState focused { get; set; } = new GUIStyleState();
        public GUIStyleState onNormal { get; set; } = new GUIStyleState();
        public GUIStyleState onHover { get; set; } = new GUIStyleState();
        public GUIStyleState onActive { get; set; } = new GUIStyleState();
        public GUIStyleState onFocused { get; set; } = new GUIStyleState();
        public TextAnchor alignment { get; set; } = TextAnchor.UpperLeft;
        public bool wordWrap { get; set; }

        private Font fontValue;

        public Font font
        {
            get => fontValue;
            set
            {
                fontValue = value;
                string fontName = value?.name ?? "";
                if (fontName.Contains("medium"))
                {
                    fontSize = 21;
                }
                else if (fontName.Contains("tiny"))
                {
                    fontSize = 14;
                }
                else if (fontName.Contains("small"))
                {
                    fontSize = 14;
                }
            }
        }
        public int fontSize { get; set; } = 14;
        public FontStyle fontStyle { get; set; } = FontStyle.Normal;
        public int FontIndex => font?.GameFontIndex ?? 1;
        public RectOffset padding { get; set; } = new RectOffset();
        public RectOffset margin { get; set; } = new RectOffset();
        public RectOffset border { get; set; } = new RectOffset();
        public RectOffset overflow { get; set; } = new RectOffset();
        public Vector2 contentOffset { get; set; }
        public bool richText { get; set; }
        public bool stretchWidth { get; set; } = true;
        public bool stretchHeight { get; set; }
        public float fixedWidth { get; set; }
        public float fixedHeight { get; set; }

        public GUIStyle()
        {
        }

        public GUIStyle(GUIStyle other)
        {
            if (other is null)
            {
                return;
            }

            name = other.name;
            normal = other.normal;
            hover = other.hover;
            active = other.active;
            focused = other.focused;
            onNormal = other.onNormal;
            onHover = other.onHover;
            onActive = other.onActive;
            onFocused = other.onFocused;
            alignment = other.alignment;
            wordWrap = other.wordWrap;
            font = other.font;
            fontSize = other.fontSize;
            fontStyle = other.fontStyle;
            padding = other.padding;
            margin = other.margin;
            border = other.border;
            overflow = other.overflow;
            contentOffset = other.contentOffset;
            richText = other.richText;
            stretchWidth = other.stretchWidth;
            stretchHeight = other.stretchHeight;
            fixedWidth = other.fixedWidth;
            fixedHeight = other.fixedHeight;
        }

        public static GUIStyle none => noneStyle;

        internal int EffectiveFontSize() => fontSize <= 0 ? 14 : fontSize;

        public Vector2 CalcSize(GUIContent content)
        {
            string text = content?.text ?? "";
            int size = EffectiveFontSize();
            if (text.Length == 0)
            {
                return new Vector2(0f, size * 1.25f);
            }

            Engine.Graphics.MeasureText(text, font?.name ?? "", size, 0f, out float width, out float height, richText, (int)fontStyle);
            return new Vector2(width, height);
        }

        public float CalcHeight(GUIContent content, float width)
        {
            int size = EffectiveFontSize();
            if (content is null || string.IsNullOrEmpty(content.text))
            {
                return size * 1.25f;
            }

            float wrap = wordWrap && width > 0f ? width : 0f;
            Engine.Graphics.MeasureText(content.text, font?.name ?? "", size, wrap, out _, out float height, richText, (int)fontStyle);
            return height;
        }
    }

    public sealed class GUISkin : ScriptableObject
    {
        public GUIStyle label { get; set; } = DefaultRichStyle();
        public GUIStyle box { get; set; } = DefaultRichStyle();
        public GUIStyle button { get; set; } = DefaultRichStyle();
        public GUIStyle toggle { get; set; } = DefaultRichStyle();
        public GUIStyle textField { get; set; } = DefaultStyle();
        public GUIStyle textArea { get; set; } = DefaultStyle();
        public GUIStyle window { get; set; } = DefaultRichStyle();
        public GUIStyle horizontalScrollbar { get; set; } = new GUIStyle();
        public GUIStyle verticalScrollbar { get; set; } = new GUIStyle();
        public GUIStyle horizontalSlider { get; set; } = new GUIStyle();
        public GUIStyle verticalSlider { get; set; } = new GUIStyle();
        public GUISettings settings { get; set; } = new GUISettings();

        private static GUIStyle DefaultStyle()
        {
            var style = new GUIStyle { fontSize = 14 };
            style.normal.textColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            return style;
        }

        private static GUIStyle DefaultRichStyle()
        {
            var style = DefaultStyle();
            style.richText = true;
            return style;
        }
    }

    public sealed class Event
    {
        private static Event currentEvent;

        public static Event current
        {
            get => currentEvent ??= new Event();
            set => currentEvent = value;
        }

        private EventType typeValue = EventType.Layout;

        public EventType type
        {
            get
            {
                if (!GUI.enabled && typeValue != EventType.Repaint && typeValue != EventType.Layout && typeValue != EventType.Used)
                {
                    return EventType.Ignore;
                }

                if (GUIUtility.hotControl == 0 &&
                    typeValue is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.ScrollWheel &&
                    GUI.IsMouseOutsideClip(rawMousePosition))
                {
                    return EventType.Ignore;
                }

                return typeValue;
            }
            set => typeValue = value;
        }

        public EventType rawType { get; set; } = EventType.Layout;

        private Vector2 rawMousePosition;

        public Vector2 mousePosition
        {
            get => GUIUtility.ScreenToGUIPoint(rawMousePosition);
            set => rawMousePosition = value;
        }
        public Vector2 delta { get; set; }
        public int button { get; set; }
        public int clickCount { get; set; } = 1;
        public KeyCode keyCode { get; set; }
        public char character { get; set; }
        public bool shift { get; set; }
        public bool control { get; set; }
        public bool alt { get; set; }
        public bool command { get; set; }
        public bool capsLock { get; set; }
        public bool functionKey { get; set; }
        public bool numeric { get; set; }
        public float pressure { get; set; }
        public string commandName { get; set; }
        public EventModifiers modifiers { get; set; }
        private bool used;

        public bool isKey => type is EventType.KeyDown or EventType.KeyUp;
        public bool isMouse => type is EventType.MouseDown or EventType.MouseUp or EventType.MouseMove or EventType.MouseDrag;

        public void Use()
        {
            used = true;
            typeValue = EventType.Used;
        }

        public bool Used => used;
        internal Vector2 RawMousePosition => rawMousePosition;
        internal EventType InternalType
        {
            get => typeValue;
            set => typeValue = value;
        }
    }

    public class GUIUtility
    {
        private const int FirstControlId = 1000;
        private static int nextControlId = FirstControlId;
        private static readonly Dictionary<(Type, int), object> states = new();
        private static readonly Dictionary<int, string> controlNames = new();
        private static readonly Dictionary<string, int> nameControls = new(StringComparer.Ordinal);
        private static string pendingControlName = "";
        private static string focusedNameOverride = "";
        private static string pendingFocusName = "";
        private static string copyBuffer = "";
        public static int keyboardControl { get; set; }
        public static int hotControl { get; set; }

        internal static int NextControlId
        {
            get => nextControlId;
            set => nextControlId = value;
        }

        internal static void SetNextControlName(string name)
        {
            pendingControlName = name ?? "";
        }

        internal static void ClearNextControlName()
        {
            pendingControlName = "";
        }

        internal static void ConsumeNextControlName(int controlId)
        {
            if (string.IsNullOrEmpty(pendingControlName))
            {
                return;
            }

            string name = pendingControlName;
            pendingControlName = "";
            controlNames[controlId] = name;
            nameControls[name] = controlId;
            if (string.Equals(pendingFocusName, name, StringComparison.Ordinal))
            {
                keyboardControl = controlId;
                pendingFocusName = "";
                focusedNameOverride = "";
            }
        }

        internal static void SetFocus(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                keyboardControl = 0;
                pendingFocusName = "";
                focusedNameOverride = "";
                return;
            }

            pendingFocusName = name;
            focusedNameOverride = "";
            if (nameControls.TryGetValue(name, out int controlId))
            {
                keyboardControl = controlId;
                pendingFocusName = "";
            }
            else
            {
                keyboardControl = 0;
                focusedNameOverride = name;
            }
        }

        internal static void FocusControlId(int controlId)
        {
            keyboardControl = controlId;
            pendingFocusName = "";
            focusedNameOverride = "";
        }

        internal static string GetFocusedControlName()
        {
            if (keyboardControl != 0 && controlNames.TryGetValue(keyboardControl, out string name))
            {
                return name;
            }

            return focusedNameOverride ?? "";
        }

        public static void ResetControlIds()
        {
            nextControlId = FirstControlId;
        }

        public static void ResetControlIds(int firstControlId)
        {
            nextControlId = firstControlId;
        }

        public static string systemCopyBuffer
        {
            get => copyBuffer;
            set => copyBuffer = value;
        }

        public static Vector2 GUIToScreenPoint(Vector2 guiPoint)
        {
            Vector2 offset = GUI.CurrentOffsetValue;
            Matrix4x4 m = GUI.matrix;
            float x = guiPoint.x + offset.x;
            float y = guiPoint.y + offset.y;
            return new Vector2(x * m.m00 + y * m.m01 + m.m03, x * m.m10 + y * m.m11 + m.m13);
        }

        public static Vector2 ScreenToGUIPoint(Vector2 screenPoint)
        {
            Vector2 offset = GUI.CurrentOffsetValue;
            Matrix4x4 m = GUI.matrix;
            float dx = screenPoint.x - m.m03;
            float dy = screenPoint.y - m.m13;
            float det = m.m00 * m.m11 - m.m01 * m.m10;
            if (MathF.Abs(det) < 1e-6f)
            {
                return new Vector2(dx - offset.x, dy - offset.y);
            }

            return new Vector2((m.m11 * dx - m.m01 * dy) / det - offset.x, (-m.m10 * dx + m.m00 * dy) / det - offset.y);
        }

        public static Rect GUIToScreenRect(Rect guiRect)
        {
            Vector2 min = GUIToScreenPoint(new Vector2(guiRect.x, guiRect.y));
            Vector2 max = GUIToScreenPoint(new Vector2(guiRect.xMax, guiRect.yMax));
            return new Rect(min.x, min.y, max.x - min.x, max.y - min.y);
        }
        public static void RotateAroundPivot(float angle, Vector2 pivotPoint)
        {
            Vector2 offset = GUI.CurrentOffsetValue;
            Vector3 pivot = new Vector3(pivotPoint.x + offset.x, pivotPoint.y + offset.y, 0f);
            GUI.matrix = GUI.matrix * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, angle)) * Matrix4x4.Translate(-pivot);
        }

        public static int GetControlID(FocusType focus, Rect position)
        {
            return nextControlId++;
        }

        public static int GetControlID(int hint, FocusType focus)
        {
            return nextControlId++;
        }

        public static object GetStateObject(Type type, int controlID)
        {
            var key = (type, controlID);
            if (states.TryGetValue(key, out object value) && type.IsInstanceOfType(value))
            {
                return value;
            }

            value = Activator.CreateInstance(type);
            states[key] = value;
            return value;
        }

        public static object QueryStateObject(Type type, int controlID)
        {
            return states.TryGetValue((type, controlID), out object value) ? value : null;
        }
    }

    public class GUI
    {
        public delegate void WindowFunction(int id);

        private struct PendingWindow
        {
            public int Id;
            public Rect Rect;
            public WindowFunction Func;
            public Matrix4x4 Matrix;
            public GUIStyle Style;
            public string Text;
        }

        private struct ScrollViewEntry
        {
            public int Id;
            public Rect Position;
            public Vector2 ScrollPosition;
            public float MaxX;
            public float MaxY;
        }

        private const int NoWindowId = int.MinValue;
        private const int WindowControlIdBase = 2000100000;
        private const int ControlIdsPerWindow = 100000;
        private const int WindowControlIdSlots = 1400;

        private static GUISkin skinValue;
        private static readonly Stack<Rect> clips = new();
        private static readonly Stack<Vector2> offsets = new();
        private static readonly List<PendingWindow> pendingWindows = new();
        private static readonly List<PendingWindow> lastWindows = new();
        private static readonly Dictionary<int, Rect> movedWindowRects = new();
        private static readonly Stack<ScrollViewEntry> scrollViews = new();
        private static readonly Dictionary<int, Vector2> pendingScroll = new();
        private static string nextControlName = "";
        private static int currentWindowId = NoWindowId;
        private static Rect currentWindowRect;
        private static bool currentWindowDragged;
        private static Vector2 draggedWindowPos;
        private static int draggingWindowId = NoWindowId;
        private static Vector2 dragStartMouseGui;
        private static Vector2 dragStartWindowPos;
        private static int focusedWindowId = NoWindowId;

        public static int depth { get; set; }
        public static Color color { get; set; } = Color.white;
        public static Color backgroundColor { get; set; } = Color.white;
        public static Matrix4x4 matrix { get; set; } = Matrix4x4.identity;
        public static bool enabled { get; set; } = true;

        public static GUISkin skin
        {
            get => skinValue ??= new GUISkin();
            set => skinValue = value;
        }

        private static float Scale => MathF.Max(0.01f, MathF.Abs(matrix.m00));

        private static Vector2 CurrentOffset => offsets.Count > 0 ? offsets.Peek() : Vector2.zero;

        internal static Vector2 CurrentOffsetValue => CurrentOffset;

        public static void ResetGroupState()
        {
            offsets.Clear();
            clips.Clear();
            scrollViews.Clear();
            matrix = Matrix4x4.identity;
            color = Color.white;
            backgroundColor = Color.white;
            enabled = true;
            GUIUtility.ResetControlIds();
        }

        public static void ReleaseMouseControl()
        {
            GUIUtility.hotControl = 0;
        }

        internal static bool IsMouseOutsideClip(Vector2 screenMouse)
        {
            if (clips.Count == 0)
            {
                return false;
            }

            Rect clip = clips.Peek();
            return screenMouse.x < clip.xMin || screenMouse.y < clip.yMin || screenMouse.x >= clip.xMax || screenMouse.y >= clip.yMax;
        }

        private static bool CanDraw => Event.current is null || Event.current.type == EventType.Repaint;

        private static void DrawTextureNow(int texture, Rect position, float u0, float v0, float u1, float v1, uint rgba)
        {
            if (!CanDraw || position.width <= 0f || position.height <= 0f)
            {
                return;
            }

            if (matrix.m01 != 0f || matrix.m10 != 0f)
            {
                Vector2 p0 = GUIUtility.GUIToScreenPoint(new Vector2(position.x, position.y));
                Vector2 p1 = GUIUtility.GUIToScreenPoint(new Vector2(position.xMax, position.y));
                Vector2 p2 = GUIUtility.GUIToScreenPoint(new Vector2(position.xMax, position.yMax));
                Vector2 p3 = GUIUtility.GUIToScreenPoint(new Vector2(position.x, position.yMax));
                Engine.Graphics.DrawUiQuad(texture, -1, 0, p0.x, p0.y, p1.x, p1.y, p2.x, p2.y, p3.x, p3.y, u0, v0, u1, v1, rgba, 0xFFFFFFFFu, 0xFFFFFFFFu);
                return;
            }

            Rect applied = Apply(position);
            Engine.Graphics.DrawTexture(texture, applied.x, applied.y, applied.width, applied.height, u0, v0, u1, v1, rgba);
        }

        private static Rect hotRect;

        private static bool IsClick(Rect r)
        {
            var current = Event.current;
            if (current is null || !enabled)
            {
                return false;
            }

            Rect screenRect = Apply(r);
            if (current.type == EventType.MouseDown && current.button == 0 && (GUIUtility.hotControl == 0 || !hotRect.Contains(current.RawMousePosition)) && r.Contains(current.mousePosition))
            {
                GUIUtility.keyboardControl = 0;
                GUIUtility.hotControl = 1;
                hotRect = screenRect;
                current.Use();
                return false;
            }

            if (current.type == EventType.MouseUp && current.button == 0 && GUIUtility.hotControl == 1 &&
                MathF.Abs(screenRect.x - hotRect.x) < 0.5f &&
                MathF.Abs(screenRect.y - hotRect.y) < 0.5f &&
                MathF.Abs(screenRect.width - hotRect.width) < 0.5f &&
                MathF.Abs(screenRect.height - hotRect.height) < 0.5f)
            {
                GUIUtility.hotControl = 0;
                bool clicked = r.Contains(current.mousePosition);
                current.Use();
                return clicked;
            }

            return false;
        }

        private static void DrawStyleBackground(Rect position, GUIStyle style, Color fallback)
        {
            var background = style?.normal?.background;
            if (background is not null)
            {
                DrawTexture(position, background);
            }
        }

        private static Rect Apply(Rect r)
        {
            Vector2 offset = CurrentOffset;
            return new Rect((r.x + offset.x) * matrix.m00 + matrix.m03, (r.y + offset.y) * matrix.m11 + matrix.m13, r.width * matrix.m00, r.height * matrix.m11);
        }

        private static Rect IntersectRect(Rect a, Rect b)
        {
            float xMin = MathF.Max(a.xMin, b.xMin);
            float yMin = MathF.Max(a.yMin, b.yMin);
            float xMax = MathF.Max(xMin, MathF.Min(a.xMax, b.xMax));
            float yMax = MathF.Max(yMin, MathF.Min(a.yMax, b.yMax));
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        public static void BeginGroup(Rect position)
        {
            Vector2 offset = CurrentOffset;
            Rect screenRect = Apply(position);
            if (clips.Count > 0)
            {
                screenRect = IntersectRect(clips.Peek(), screenRect);
            }

            clips.Push(screenRect);
            offsets.Push(new Vector2(offset.x + position.x, offset.y + position.y));
            Engine.Graphics.SetClip(screenRect.x, screenRect.y, screenRect.width, screenRect.height);
        }

        public static void EndGroup()
        {
            if (clips.Count > 0)
            {
                clips.Pop();
            }

            if (offsets.Count > 0)
            {
                offsets.Pop();
            }

            if (clips.Count > 0)
            {
                Rect parent = clips.Peek();
                Engine.Graphics.SetClip(parent.x, parent.y, parent.width, parent.height);
            }
            else
            {
                Engine.Graphics.ResetClip();
            }
        }

        public static void Label(Rect position, string text)
        {
            Label(position, text, skin.label);
        }

        public static void Label(Rect position, string text, GUIStyle style)
        {
            GUIUtility.ClearNextControlName();
            DrawText(position, text, style);
        }

        public static void Label(Rect position, GUIContent content, GUIStyle style)
        {
            GUIUtility.ClearNextControlName();
            DrawText(position, content?.text, style);
        }

        public static void Label(Rect position, Texture image, GUIStyle style)
        {
            GUIUtility.ClearNextControlName();
            DrawTexture(position, image);
        }

        public static void Box(Rect position, GUIContent content, GUIStyle style)
        {
            GUIUtility.ClearNextControlName();
            Color previousColor = color;
            try
            {
                color *= backgroundColor;
                DrawStyleBackground(position, style ?? skin.box, backgroundColor);
            }
            finally
            {
                color = previousColor;
            }

            DrawText(position, content?.text, style ?? skin.box);
        }

        public static bool Button(Rect position, string text, GUIStyle style)
        {
            GUIUtility.ClearNextControlName();
            DrawStyleBackground(position, style ?? skin.button, new Color(0.35f, 0.35f, 0.35f, 1f));
            DrawText(position, text, style ?? skin.button);
            return IsClick(position);
        }

        public static bool Button(Rect position, Texture image)
        {
            GUIUtility.ClearNextControlName();
            DrawTexture(position, image);
            return IsClick(position);
        }

        public static string TextField(Rect position, string text)
        {
            return TextField(position, text, skin.textField);
        }

        public static string TextField(Rect position, string text, GUIStyle style)
        {
            return DoTextField(position, text, style, false);
        }

        public static string TextArea(Rect position, string text, GUIStyle style)
        {
            return DoTextField(position, text, style, true);
        }

        private static string DoTextField(Rect position, string text, GUIStyle style, bool multiline)
        {
            text ??= "";
            style ??= multiline ? skin.textArea : skin.textField;
            int controlId = GUIUtility.GetControlID(FocusType.Keyboard, position);
            GUIUtility.ConsumeNextControlName(controlId);
            var editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), controlId);
            editor.controlID = controlId;
            editor.position = position;
            editor.multiline = multiline;
            editor.text ??= "";
            bool focused = GUIUtility.keyboardControl == controlId;
            if (!focused)
            {
                if (!string.Equals(editor.text, text, StringComparison.Ordinal))
                {
                    editor.text = text;
                    editor.cursorIndex = text.Length;
                    editor.selectIndex = text.Length;
                }

                editor.lastReturnedText = text;
                editor.hasLastReturned = true;
            }
            else
            {
                if (!editor.hasLastReturned || !string.Equals(editor.lastReturnedText, text, StringComparison.Ordinal))
                {
                    editor.text = text;
                    editor.scrollX = 0f;
                }

                editor.cursorIndex = Math.Clamp(editor.cursorIndex, 0, editor.text.Length);
                editor.selectIndex = Math.Clamp(editor.selectIndex, 0, editor.text.Length);
            }

            Event current = Event.current;
            if (current is not null)
            {
                EventType eventType = current.type;
                if (eventType == EventType.MouseDown && current.button == 0 && position.Contains(current.mousePosition))
                {
                    GUIUtility.FocusControlId(controlId);
                    GUIUtility.hotControl = controlId;
                    focused = true;
                    int clickIndex = CursorIndexAt(position, editor.text, style, current.mousePosition.x);
                    editor.cursorIndex = clickIndex;
                    if (!current.shift)
                    {
                        editor.selectIndex = clickIndex;
                    }

                    current.Use();
                }
                else if (eventType == EventType.MouseDrag && current.button == 0 && GUIUtility.keyboardControl == controlId && GUIUtility.hotControl == controlId)
                {
                    editor.cursorIndex = CursorIndexAt(position, editor.text, style, current.mousePosition.x);
                    current.Use();
                }
                else if (eventType == EventType.KeyDown && GUIUtility.keyboardControl == controlId)
                {
                    HandleTextFieldKey(editor, current, multiline);
                }
            }

            if (CanDraw)
            {
                DrawTextFieldBackground(position, style, new Color(0.1f, 0.1f, 0.1f, 1f), focused);
                DrawTextFieldContent(position, editor, style, focused);
            }

            editor.lastReturnedText = editor.text;
            editor.hasLastReturned = true;
            return editor.text;
        }

        private static void DrawTextFieldBackground(Rect position, GUIStyle style, Color fallback, bool focused)
        {
            GUIStyleState state = focused ? style.focused ?? style.normal : style.normal ?? style.focused;
            Texture background = state?.background;
            if (background is not null)
            {
                DrawTexture(position, background);
                return;
            }

            Color fill = color * backgroundColor;
            fill = new Color(fill.r * fallback.r, fill.g * fallback.g, fill.b * fallback.b, fill.a * fallback.a);
            DrawTextureNow(-1, position, 0f, 0f, 1f, 1f, Pack(fill));
            Color border = focused ? new Color(0.7f, 0.7f, 0.7f, 0.9f) : new Color(0.35f, 0.35f, 0.35f, 0.9f);
            DrawTextureNow(-1, new Rect(position.x, position.y, position.width, 1f), 0f, 0f, 1f, 1f, Pack(border));
            DrawTextureNow(-1, new Rect(position.x, position.yMax - 1f, position.width, 1f), 0f, 0f, 1f, 1f, Pack(border));
            DrawTextureNow(-1, new Rect(position.x, position.y, 1f, position.height), 0f, 0f, 1f, 1f, Pack(border));
            DrawTextureNow(-1, new Rect(position.xMax - 1f, position.y, 1f, position.height), 0f, 0f, 1f, 1f, Pack(border));
        }

        private static void DrawTextFieldContent(Rect position, TextEditor editor, GUIStyle style, bool focused)
        {
            float pad = 3f;
            Rect textRect = new Rect(position.x + pad, position.y, MathF.Max(1f, position.width - pad * 2f), position.height);
            int size = (int)MathF.Max(10f, MathF.Round(style.EffectiveFontSize() * Scale));
            int cursor = Math.Clamp(editor.cursorIndex, 0, editor.text.Length);
            int select = Math.Clamp(editor.selectIndex, 0, editor.text.Length);
            int selectionMin = Math.Min(cursor, select);
            int selectionMax = Math.Max(cursor, select);
            if (focused && selectionMax > selectionMin)
            {
                float startX = MeasureFieldPrefix(editor.text, style, selectionMin);
                float endX = MeasureFieldPrefix(editor.text, style, selectionMax);
                float maxWidth = MathF.Max(0f, position.width - pad * 2f);
                startX = Math.Clamp(startX, 0f, maxWidth);
                endX = Math.Clamp(endX, startX, maxWidth);
                if (endX > startX)
                {
                    DrawTextureNow(-1, new Rect(textRect.x + startX, position.y + 2f, endX - startX, MathF.Max(1f, position.height - 4f)),
                        0f, 0f, 1f, 1f, Pack(new Color(0.25f, 0.45f, 0.8f, 0.45f)));
                }
            }

            DrawText(textRect, editor.text, style);
            if (!focused)
            {
                return;
            }

            float cursorX = MeasureFieldPrefix(editor.text, style, cursor);
            float maxCursorX = MathF.Max(0f, position.width - pad * 2f);
            cursorX = Math.Clamp(cursorX, 0f, maxCursorX);
            float caretHeight = Math.Clamp(size * 1.15f, 6f, MathF.Max(6f, position.height - 6f));
            float caretY = style.alignment is TextAnchor.MiddleLeft or TextAnchor.MiddleCenter or TextAnchor.MiddleRight
                ? position.y + (position.height - caretHeight) * 0.5f
                : position.y + 3f;
            DrawTextureNow(-1, new Rect(textRect.x + cursorX, caretY, 1.5f, caretHeight), 0f, 0f, 1f, 1f, Pack(new Color(1f, 1f, 1f, 0.9f)));
        }

        private static float MeasureFieldPrefix(string text, GUIStyle style, int count)
        {
            if (string.IsNullOrEmpty(text) || count <= 0)
            {
                return 0f;
            }

            int size = (int)MathF.Max(10f, MathF.Round(style.EffectiveFontSize() * Scale));
            string prefix = count >= text.Length ? text : text.Substring(0, count);
            Engine.Graphics.MeasureText(prefix, style.font?.name ?? "", size, 0f, out float width, out _, style.richText, (int)style.fontStyle);
            return MathF.Max(0f, width - 2f);
        }

        private static int CursorIndexAt(Rect position, string text, GUIStyle style, float mouseX)
        {
            float localX = mouseX - (position.x + 3f);
            if (localX <= 0f || string.IsNullOrEmpty(text))
            {
                return 0;
            }

            int best = text.Length;
            float bestDistance = float.MaxValue;
            for (int i = 0; i <= text.Length; i++)
            {
                float width = MeasureFieldPrefix(text, style, i);
                float distance = MathF.Abs(width - localX);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        private static void ReplaceSelection(TextEditor editor, string replacement)
        {
            int cursor = Math.Clamp(editor.cursorIndex, 0, editor.text.Length);
            int select = Math.Clamp(editor.selectIndex, 0, editor.text.Length);
            int start = Math.Min(cursor, select);
            int end = Math.Max(cursor, select);
            editor.text = editor.text.Remove(start, end - start).Insert(start, replacement);
            editor.cursorIndex = start + replacement.Length;
            editor.selectIndex = editor.cursorIndex;
        }

        private static void HandleTextFieldKey(TextEditor editor, Event current, bool multiline)
        {
            bool ctrl = current.control || current.command;
            int length = editor.text.Length;
            int cursor = Math.Clamp(editor.cursorIndex, 0, length);
            int select = Math.Clamp(editor.selectIndex, 0, length);
            int selectionMin = Math.Min(cursor, select);
            int selectionMax = Math.Max(cursor, select);
            if (ctrl)
            {
                switch (current.keyCode)
                {
                    case KeyCode.A:
                        editor.selectIndex = 0;
                        editor.cursorIndex = length;
                        current.Use();
                        return;
                    case KeyCode.C:
                        if (selectionMax > selectionMin)
                        {
                            GUIUtility.systemCopyBuffer = editor.text.Substring(selectionMin, selectionMax - selectionMin);
                        }

                        current.Use();
                        return;
                    case KeyCode.X:
                        if (selectionMax > selectionMin)
                        {
                            GUIUtility.systemCopyBuffer = editor.text.Substring(selectionMin, selectionMax - selectionMin);
                            ReplaceSelection(editor, "");
                        }

                        current.Use();
                        return;
                    case KeyCode.V:
                        string clip = GUIUtility.systemCopyBuffer ?? "";
                        if (clip.Length > 0)
                        {
                            ReplaceSelection(editor, clip);
                        }

                        current.Use();
                        return;
                }
            }

            switch (current.keyCode)
            {
                case KeyCode.Backspace:
                    if (selectionMax > selectionMin)
                    {
                        ReplaceSelection(editor, "");
                    }
                    else if (cursor > 0)
                    {
                        editor.text = editor.text.Remove(cursor - 1, 1);
                        editor.cursorIndex = cursor - 1;
                        editor.selectIndex = cursor - 1;
                    }

                    current.Use();
                    return;
                case KeyCode.Delete:
                    if (selectionMax > selectionMin)
                    {
                        ReplaceSelection(editor, "");
                    }
                    else if (cursor < length)
                    {
                        editor.text = editor.text.Remove(cursor, 1);
                    }

                    current.Use();
                    return;
                case KeyCode.LeftArrow:
                    if (!current.shift && selectionMax > selectionMin)
                    {
                        editor.cursorIndex = selectionMin;
                        editor.selectIndex = selectionMin;
                    }
                    else
                    {
                        if (current.shift && cursor == select)
                        {
                            editor.selectIndex = cursor;
                        }

                        editor.cursorIndex = Math.Max(0, cursor - 1);
                        if (!current.shift)
                        {
                            editor.selectIndex = editor.cursorIndex;
                        }
                    }

                    current.Use();
                    return;
                case KeyCode.RightArrow:
                    if (!current.shift && selectionMax > selectionMin)
                    {
                        editor.cursorIndex = selectionMax;
                        editor.selectIndex = selectionMax;
                    }
                    else
                    {
                        if (current.shift && cursor == select)
                        {
                            editor.selectIndex = cursor;
                        }

                        editor.cursorIndex = Math.Min(length, cursor + 1);
                        if (!current.shift)
                        {
                            editor.selectIndex = editor.cursorIndex;
                        }
                    }

                    current.Use();
                    return;
                case KeyCode.Home:
                    if (current.shift && cursor == select)
                    {
                        editor.selectIndex = cursor;
                    }

                    editor.cursorIndex = 0;
                    if (!current.shift)
                    {
                        editor.selectIndex = 0;
                    }

                    current.Use();
                    return;
                case KeyCode.End:
                    if (current.shift && cursor == select)
                    {
                        editor.selectIndex = cursor;
                    }

                    editor.cursorIndex = length;
                    if (!current.shift)
                    {
                        editor.selectIndex = length;
                    }

                    current.Use();
                    return;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    if (!multiline)
                    {
                        return;
                    }

                    ReplaceSelection(editor, "\n");
                    current.Use();
                    return;
                case KeyCode.Escape:
                case KeyCode.Tab:
                    return;
            }

            char ch = current.character;
            if (ctrl || ch == '\0' || ch == '\b' || ch == '\t' || ch == '\u007f')
            {
                return;
            }

            if ((ch == '\n' || ch == '\r') && !multiline)
            {
                return;
            }

            if (ch == '\n' || ch == '\r')
            {
                ch = '\n';
            }

            ReplaceSelection(editor, ch.ToString());
            current.Use();
        }

        public static float HorizontalSlider(Rect position, float value, float leftValue, float rightValue)
        {
            return value;
        }

        public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, Rect viewRect)
        {
            return BeginScrollView(position, scrollPosition, viewRect, skin.horizontalScrollbar, skin.verticalScrollbar);
        }

        public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, Rect viewRect, GUIStyle horizontalScrollbar, GUIStyle verticalScrollbar)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive, position);
            if (pendingScroll.Remove(id, out Vector2 nextScroll))
            {
                scrollPosition = nextScroll;
            }

            float maxX = MathF.Max(0f, viewRect.width - position.width);
            float maxY = MathF.Max(0f, viewRect.height - position.height);
            Event current = Event.current;
            if (current is null || current.type != EventType.Layout)
            {
                scrollPosition.x = Math.Clamp(scrollPosition.x, 0f, maxX);
                scrollPosition.y = Math.Clamp(scrollPosition.y, 0f, maxY);
            }

            scrollViews.Push(new ScrollViewEntry
            {
                Id = id,
                Position = position,
                ScrollPosition = scrollPosition,
                MaxX = maxX,
                MaxY = maxY
            });

            Vector2 offset = CurrentOffset;
            Rect screenRect = Apply(position);
            if (clips.Count > 0)
            {
                screenRect = IntersectRect(clips.Peek(), screenRect);
            }

            clips.Push(screenRect);
            offsets.Push(new Vector2(offset.x + position.x - scrollPosition.x - viewRect.x, offset.y + position.y - scrollPosition.y - viewRect.y));
            Engine.Graphics.SetClip(screenRect.x, screenRect.y, screenRect.width, screenRect.height);
            return scrollPosition;
        }

        public static void EndScrollView()
        {
            EndGroup();
            if (scrollViews.Count == 0)
            {
                return;
            }

            ScrollViewEntry entry = scrollViews.Pop();
            Event current = Event.current;
            if (current is not null && current.type == EventType.ScrollWheel)
            {
                bool canX = entry.MaxX > 0f && MathF.Abs(current.delta.x) > 0.001f;
                bool canY = entry.MaxY > 0f && MathF.Abs(current.delta.y) > 0.001f;
                if ((canX || canY) && entry.Position.Contains(current.mousePosition))
                {
                    Vector2 updated = entry.ScrollPosition;
                    updated.x = Math.Clamp(updated.x + current.delta.x * 40f, 0f, entry.MaxX);
                    updated.y = Math.Clamp(updated.y + current.delta.y * 40f, 0f, entry.MaxY);
                    pendingScroll[entry.Id] = updated;
                    current.Use();
                }
            }
        }

        public static Rect Window(int id, Rect clientRect, WindowFunction func, string text, GUIStyle style)
        {
            if (movedWindowRects.Remove(id, out Rect moved))
            {
                clientRect = new Rect(moved.x, moved.y, clientRect.width, clientRect.height);
            }

            pendingWindows.Add(new PendingWindow
            {
                Id = id,
                Rect = clientRect,
                Func = func,
                Matrix = matrix,
                Style = style,
                Text = text
            });
            return clientRect;
        }

        public static void DragWindow()
        {
            DragWindow(new Rect(0f, 0f, currentWindowRect.width, currentWindowRect.height));
        }

        public static void DragWindow(Rect position)
        {
            Event current = Event.current;
            if (current is null || currentWindowId == NoWindowId)
            {
                return;
            }

            Vector2 mouseGui = new Vector2(current.mousePosition.x + currentWindowRect.x, current.mousePosition.y + currentWindowRect.y);
            if (current.type == EventType.MouseDown && current.button == 0 && position.Contains(current.mousePosition))
            {
                draggingWindowId = currentWindowId;
                dragStartMouseGui = mouseGui;
                dragStartWindowPos = new Vector2(currentWindowRect.x, currentWindowRect.y);
                current.Use();
            }

            if (draggingWindowId == currentWindowId)
            {
                draggedWindowPos = new Vector2(dragStartWindowPos.x + (mouseGui.x - dragStartMouseGui.x), dragStartWindowPos.y + (mouseGui.y - dragStartMouseGui.y));
                currentWindowDragged = true;
                if (current.type == EventType.MouseUp || !Input.GetMouseButton(0))
                {
                    draggingWindowId = NoWindowId;
                }
            }
        }

        public static void BringWindowToFront(int windowID)
        {
        }

        public static void FocusWindow(int windowID)
        {
            focusedWindowId = windowID;
        }

        private static bool IsWindowRoutedEvent(EventType type)
        {
            return type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.KeyDown or EventType.KeyUp or EventType.ScrollWheel;
        }

        private static Vector2 ScreenToMatrixLocal(Vector2 screenPoint, Matrix4x4 m)
        {
            float sx = MathF.Abs(m.m00) < 0.0001f ? 1f : m.m00;
            float sy = MathF.Abs(m.m11) < 0.0001f ? 1f : m.m11;
            return new Vector2((screenPoint.x - m.m03) / sx, (screenPoint.y - m.m13) / sy);
        }

        private static int IndexOfWindow(List<PendingWindow> windows, int id)
        {
            if (id == NoWindowId)
            {
                return -1;
            }

            for (int i = 0; i < windows.Count; i++)
            {
                if (windows[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int WindowFirstControlId(int windowId)
        {
            return (int)(WindowControlIdBase + (uint)windowId % WindowControlIdSlots * ControlIdsPerWindow);
        }

        public static bool IsMouseOverAnyLastWindow(Vector2 screenMouse)
        {
            for (int i = lastWindows.Count - 1; i >= 0; i--)
            {
                PendingWindow w = lastWindows[i];
                if (w.Rect.Contains(ScreenToMatrixLocal(screenMouse, w.Matrix)))
                {
                    return true;
                }
            }

            return false;
        }

        public static void DispatchInputToWindows()
        {
            Event current = Event.current;
            if (current is null || lastWindows.Count == 0 || !IsWindowRoutedEvent(current.rawType))
            {
                return;
            }

            Matrix4x4 previousMatrix = matrix;
            try
            {
                int targetIndex = -1;
                if (current.rawType is EventType.KeyDown or EventType.KeyUp)
                {
                    targetIndex = IndexOfWindow(lastWindows, focusedWindowId);
                }
                else
                {
                    if (draggingWindowId != NoWindowId)
                    {
                        targetIndex = IndexOfWindow(lastWindows, draggingWindowId);
                    }

                    if (targetIndex < 0)
                    {
                        Vector2 screenMouse = current.RawMousePosition;
                        for (int i = lastWindows.Count - 1; i >= 0; i--)
                        {
                            PendingWindow candidate = lastWindows[i];
                            if (candidate.Rect.Contains(ScreenToMatrixLocal(screenMouse, candidate.Matrix)))
                            {
                                targetIndex = i;
                                break;
                            }
                        }
                    }
                }

                if (targetIndex >= 0)
                {
                    PendingWindow target = lastWindows[targetIndex];
                    if (current.rawType == EventType.MouseDown)
                    {
                        focusedWindowId = target.Id;
                    }

                    matrix = target.Matrix;
                    RunPendingWindow(target, drawBackground: false);
                }
            }
            finally
            {
                matrix = previousMatrix;
            }
        }

        public static void ProcessPendingWindows()
        {
            Event current = Event.current;
            if (current is null || pendingWindows.Count == 0)
            {
                if (current is not null && current.rawType == EventType.Repaint)
                {
                    lastWindows.Clear();
                }

                pendingWindows.Clear();
                return;
            }

            Matrix4x4 previousMatrix = matrix;
            try
            {
                if (!IsWindowRoutedEvent(current.rawType))
                {
                    bool drawBackground = current.rawType == EventType.Repaint;
                    for (int i = 0; i < pendingWindows.Count; i++)
                    {
                        matrix = pendingWindows[i].Matrix;
                        RunPendingWindow(pendingWindows[i], drawBackground);
                    }
                }

                if (current.rawType == EventType.Repaint || (current.rawType == EventType.Layout && lastWindows.Count == 0))
                {
                    lastWindows.Clear();
                    lastWindows.AddRange(pendingWindows);
                }
            }
            finally
            {
                matrix = previousMatrix;
                pendingWindows.Clear();
            }
        }

        private static void RunPendingWindow(PendingWindow w, bool drawBackground)
        {
            int previousWindowId = currentWindowId;
            Rect previousWindowRect = currentWindowRect;
            bool previousWindowDragged = currentWindowDragged;
            int previousNextControlId = GUIUtility.NextControlId;
            Color previousColor = color;
            Color previousBgColor = backgroundColor;
            bool previousEnabled = enabled;

            currentWindowId = w.Id;
            currentWindowRect = w.Rect;
            currentWindowDragged = false;
            GUIUtility.NextControlId = WindowFirstControlId(w.Id);
            color = Color.white;
            backgroundColor = Color.white;
            enabled = true;

            if (drawBackground)
            {
                DrawStyleBackground(w.Rect, w.Style ?? skin.window, new Color(0.15f, 0.15f, 0.15f, 0.95f));
                DrawText(new Rect(w.Rect.x, w.Rect.y, w.Rect.width, 24f), w.Text, w.Style ?? skin.window);
            }

            BeginGroup(w.Rect);
            try
            {
                w.Func?.Invoke(w.Id);
            }
            finally
            {
                EndGroup();
                color = previousColor;
                backgroundColor = previousBgColor;
                enabled = previousEnabled;
                GUIUtility.NextControlId = previousNextControlId;
                if (currentWindowDragged)
                {
                    movedWindowRects[w.Id] = new Rect(draggedWindowPos.x, draggedWindowPos.y, w.Rect.width, w.Rect.height);
                }

                currentWindowId = previousWindowId;
                currentWindowRect = previousWindowRect;
                currentWindowDragged = previousWindowDragged;
            }
        }

        public static void SetNextControlName(string name)
        {
            nextControlName = name ?? "";
            GUIUtility.SetNextControlName(nextControlName);
        }

        public static void FocusControl(string name)
        {
            GUIUtility.SetFocus(name);
        }

        public static string GetNameOfFocusedControl()
        {
            return GUIUtility.GetFocusedControlName();
        }

        public static void DrawTexture(Rect position, Texture image)
        {
            DrawTexture(position, image, ScaleMode.StretchToFill, true);
        }

        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode)
        {
            DrawTexture(position, image, scaleMode, true);
        }

        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode, bool alphaBlend)
        {
            DrawTextureNow(Hash(image), position, 0f, 0f, 1f, 1f, Pack(color));
        }

        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode, bool alphaBlend, float imageAspect, Color color, float borderWidth, float borderRadius)
        {
            DrawTextureNow(Hash(image), position, 0f, 0f, 1f, 1f, Pack(color));
        }

        public static void DrawTextureWithTexCoords(Rect position, Texture image, Rect texCoords)
        {
            DrawTextureWithTexCoords(position, image, texCoords, true);
        }


        public static void DrawTextureWithTexCoords(Rect position, Texture image, Rect texCoords, bool alphaBlend)
        {
            float vTop = 1f - (texCoords.y + texCoords.height);
            float vBottom = 1f - texCoords.y;
            DrawTextureNow(Hash(image), position, texCoords.x, vTop, texCoords.x + texCoords.width, vBottom, Pack(color));
        }

        private static void DrawText(Rect position, string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            style ??= skin.label;
            int size = (int)MathF.Max(10f, MathF.Round(style.EffectiveFontSize() * Scale));
            Rect applied = Apply(position);
            int alignment = style.alignment switch
            {
                TextAnchor.UpperCenter => 1,
                TextAnchor.UpperRight => 2,
                TextAnchor.MiddleLeft => 3,
                TextAnchor.MiddleCenter => 4,
                TextAnchor.MiddleRight => 5,
                TextAnchor.LowerLeft => 6,
                TextAnchor.LowerCenter => 7,
                TextAnchor.LowerRight => 8,
                _ => 0
            };
            if (!CanDraw)
            {
                return;
            }

            Color styleColor = style.normal?.textColor ?? Color.white;
            Engine.Graphics.DrawText(text, applied.x, applied.y, applied.width, applied.height, style.font?.name ?? "", size, Pack(color), alignment, style.wordWrap, style.richText, (int)style.fontStyle, Pack(styleColor), Scale);
        }

        internal static string StripRichTextTags(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0)
            {
                return text;
            }

            var sb = new System.Text.StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == '<')
                {
                    int close = text.IndexOf('>', i + 1);
                    if (close > i + 1)
                    {
                        string inner = text[(i + 1)..close];
                        if (inner.StartsWith("color=", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(inner, "/color", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(inner, "b", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(inner, "/b", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(inner, "i", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(inner, "/i", StringComparison.OrdinalIgnoreCase) ||
                            inner.StartsWith("size=", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(inner, "/size", StringComparison.OrdinalIgnoreCase))
                        {
                            i = close + 1;
                            continue;
                        }
                    }
                }

                sb.Append(text[i]);
                i++;
            }

            return sb.ToString();
        }

        internal static int Hash(Texture texture)
        {
            return texture is null ? -1 : texture.GetHashCode();
        }

        internal static uint Pack(Color color)
        {
            return ((uint)(Mathf.Clamp01(color.a) * 255f) << 24) |
                   ((uint)(Mathf.Clamp01(color.b) * 255f) << 16) |
                   ((uint)(Mathf.Clamp01(color.g) * 255f) << 8) |
                   (uint)(Mathf.Clamp01(color.r) * 255f);
        }
    }
}
