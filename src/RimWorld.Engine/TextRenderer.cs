using System.Globalization;
using System.Text;
using OpenTK.Graphics.OpenGL4;
using SkiaSharp;

namespace RimWorld.Engine;

public sealed class TextRenderer : IDisposable
{
    private readonly record struct SpanStyle(bool Bold, bool Italic, float Size, uint? ColorRgba);
    private readonly record struct TextRequestKey(string Text, string FontName, int BaseSize, int WrapWidth, int Alignment,
        bool RichText, int FontStyleFlags, uint BaseStyleRgba, int TextScale);
    private readonly record struct MeasureKey(string Text, string FontName, int BaseSize, float WrapWidth, bool RichText, int FontStyleFlags);
    private readonly record struct MeasureResult(float Width, float Height);

    private readonly struct TextSegment
    {
        public readonly string Text;
        public readonly bool IsSpace;
        public readonly bool HasExplicitColor;
        public readonly bool Bold;
        public readonly bool Italic;
        public readonly float Size;
        public readonly uint Rgba;
        public readonly float Width;
        public readonly SKTypeface Typeface;

        public TextSegment(string text, bool isSpace, bool hasExplicitColor, bool bold, bool italic, float size, uint rgba, float width, SKTypeface typeface)
        {
            Text = text;
            IsSpace = isSpace;
            HasExplicitColor = hasExplicitColor;
            Bold = bold;
            Italic = italic;
            Size = size;
            Rgba = rgba;
            Width = width;
            Typeface = typeface;
        }
    }

    private sealed class TextLine
    {
        public readonly List<TextSegment> Segments = new();
        public float Width;
        public float Ascent;
        public float Descent;
        public float Height;
    }

    private sealed class TextTexture
    {
        public int Texture;
        public int Width;
        public int Height;
        public bool BakedColors;
    }

    private static readonly (string Name, uint Rgba)[] NamedColors =
    {
        ("red", 0xFF0000FFu),
        ("green", 0xFF00FF00u),
        ("blue", 0xFFFF0000u),
        ("white", 0xFFFFFFFFu),
        ("black", 0xFF000000u),
        ("yellow", 0xFF00FFFFu),
        ("cyan", 0xFFFFFF00u),
        ("aqua", 0xFFFFFF00u),
        ("magenta", 0xFFFF00FFu),
        ("fuchsia", 0xFFFF00FFu),
        ("gray", 0xFF808080u),
        ("grey", 0xFF808080u),
        ("clear", 0x00000000u),
        ("orange", 0xFF00A5FFu),
        ("brown", 0xFF004AAAu),
        ("darkblue", 0xFFA00000u),
        ("lightblue", 0xFFE6D8ADu),
        ("lime", 0xFF00FF00u),
        ("maroon", 0xFF000080u),
        ("navy", 0xFF800000u),
        ("olive", 0xFF008080u),
        ("purple", 0xFF800080u),
        ("silver", 0xFFC0C0C0u),
        ("teal", 0xFF808000u)
    };

    private static readonly Dictionary<string, SKTypeface> PrimaryTypefaces = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<SKTypeface> FallbackChain = new();
    private static readonly Dictionary<(string Primary, int Codepoint), SKTypeface> GlyphTypefaceCache = new();
    private static readonly Dictionary<(IntPtr TypefaceHandle, float Size, bool Bold, bool Italic), SKFont> FontCache = new();
    private static readonly object FontLock = new();
    private static bool fallbacksInitialized;

    private static readonly bool FontUseLoggingEnabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_LOG_FONT_USE"), "1", StringComparison.OrdinalIgnoreCase);
    private static readonly HashSet<string> LoggedFontUses = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextTexture> textCache = new(StringComparer.Ordinal);
    private readonly Dictionary<TextRequestKey, TextTexture> textRequestCache = new();
    private readonly Dictionary<MeasureKey, MeasureResult> measureCache = new();
    private readonly float maxAnisotropy;
    private readonly bool textLayoutCacheEnabled;

    public TextRenderer(float maxAnisotropy)
    {
        this.maxAnisotropy = maxAnisotropy;
        textLayoutCacheEnabled = !string.Equals(
            Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_TEXT_LAYOUT_CACHE"), "off", StringComparison.OrdinalIgnoreCase);
        Engine.Log.Message($"[text] layout cache {(textLayoutCacheEnabled ? "on" : "off")}");
    }

    public static SKTypeface GetPrimaryTypeface(string fontName)
    {
        lock (FontLock)
        {
            EnsureFallbacksLocked();
            string key = string.IsNullOrEmpty(fontName) ? "Arial_small" : fontName;
            if (key.Contains("tiny", StringComparison.OrdinalIgnoreCase))
            {
                key = "Arial_small";
            }
            if (PrimaryTypefaces.TryGetValue(key, out var cached))
            {
                return cached;
            }

            string fontsDir = ResolveFontsDirectory();
            SKTypeface typeface = null;
            string source = "system";
            if (!string.IsNullOrEmpty(fontsDir))
            {
                string fileKey = string.Equals(key, "Arial_small", StringComparison.OrdinalIgnoreCase) ? "LiberationSans" : key;
                typeface = TryLoadFontFile(fontsDir, fileKey, out string matchedPath);
                if (typeface is not null)
                {
                    source = "embedded:" + matchedPath;
                }
            }

            if (typeface is null && !string.Equals(key, "Arial_small", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(fontsDir))
            {
                typeface = TryLoadFontFile(fontsDir, "Arial_small", out string matchedSmall);
                if (typeface is not null)
                {
                    source = "embedded-default:" + matchedSmall;
                }
            }

            if (typeface is null && FallbackChain.Count > 0)
            {
                typeface = FallbackChain[0];
                source = "fallback-chain";
            }

            typeface ??= LoadSystemFallbackTypeface();
            Engine.Log.Message($"[font] '{key}' -> '{typeface?.FamilyName}' ({source}) dir={fontsDir}");
            PrimaryTypefaces[key] = typeface;
            return typeface;
        }
    }

    public static SKTypeface ResolveGlyphTypeface(SKTypeface primary, int codepoint)
    {
        lock (FontLock)
        {
            EnsureFallbacksLocked();
            if (primary.ContainsGlyph(codepoint))
            {
                return primary;
            }

            string primaryKey = primary.FamilyName ?? "";
            var cacheKey = (primaryKey, codepoint);
            if (GlyphTypefaceCache.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }

            SKTypeface resolved = null;
            for (int i = 0; i < FallbackChain.Count; i++)
            {
                SKTypeface candidate = FallbackChain[i];
                if (candidate.ContainsGlyph(codepoint))
                {
                    resolved = candidate;
                    break;
                }
            }

            if (resolved is null)
            {
                resolved = SKFontManager.Default.MatchCharacter(codepoint);
            }

            resolved ??= primary;
            GlyphTypefaceCache[cacheKey] = resolved;
            return resolved;
        }
    }

    public static SKFont CreateConfiguredFont(SKTypeface typeface, float size, bool bold, bool italic)
    {
        return new SKFont(typeface, MathF.Max(1f, size))
        {
            Hinting = SKFontHinting.None,
            Edging = SKFontEdging.Antialias,
            Subpixel = false,
            Embolden = bold,
            SkewX = italic ? -0.22f : 0f
        };
    }

    private static SKFont GetCachedFontLocked(SKTypeface typeface, float size, bool bold, bool italic)
    {
        var key = (typeface.Handle, size, bold, italic);
        if (!FontCache.TryGetValue(key, out var font))
        {
            if (FontCache.Count > 256)
            {
                foreach (var existing in FontCache.Values)
                {
                    existing.Dispose();
                }

                FontCache.Clear();
            }

            font = CreateConfiguredFont(typeface, size, bold, italic);
            FontCache[key] = font;
        }

        return font;
    }

    private static void EnsureFallbacksLocked()
    {
        if (fallbacksInitialized)
        {
            return;
        }

        fallbacksInitialized = true;
        string fontsDir = ResolveFontsDirectory();
        if (!string.IsNullOrEmpty(fontsDir))
        {
            string[] names = { "Pretendard-Regular", "Arial_medium", "LiberationSans" };
            foreach (string name in names)
            {
                var loaded = TryLoadFontFile(fontsDir, name, out _);
                if (loaded is not null)
                {
                    FallbackChain.Add(loaded);
                }
            }
        }

        var sysFallback = LoadSystemFallbackTypeface();
        if (sysFallback is not null)
        {
            FallbackChain.Add(sysFallback);
        }
    }

    private static string ResolveFontsDirectory()
    {
        string fontsDir = Engine.FontsPath;
        if (string.IsNullOrEmpty(fontsDir) || !Directory.Exists(fontsDir))
        {
            string assets = Engine.AssetsPath;
            fontsDir = string.IsNullOrWhiteSpace(assets) || assets == "."
                ? Path.Combine(Environment.CurrentDirectory, "build", "fonts")
                : Path.Combine(assets, "fonts");
        }

        return Directory.Exists(fontsDir) ? fontsDir : string.Empty;
    }

    private static SKTypeface TryLoadFontFile(string fontsDir, string baseName, out string matchedPath)
    {
        string cleanName = Path.GetFileNameWithoutExtension(baseName);
        string[] extensions = { ".ttf", ".TTF", ".otf", ".OTF" };
        foreach (string ext in extensions)
        {
            string candidate = Path.Combine(fontsDir, cleanName + ext);
            if (File.Exists(candidate))
            {
                SKTypeface face = SKTypeface.FromFile(candidate);
                if (face is not null)
                {
                    matchedPath = candidate;
                    return face;
                }
            }
        }

        try
        {
            foreach (string file in Directory.EnumerateFiles(fontsDir))
            {
                string fileBase = Path.GetFileNameWithoutExtension(file);
                if (string.Equals(fileBase, cleanName, StringComparison.OrdinalIgnoreCase))
                {
                    SKTypeface face = SKTypeface.FromFile(file);
                    if (face is not null)
                    {
                        matchedPath = file;
                        return face;
                    }
                }
            }
        }
        catch
        {
        }

        matchedPath = string.Empty;
        return null;
    }

    private static SKTypeface LoadSystemFallbackTypeface()
    {
        string[] candidates =
        {
            "C:/Windows/Fonts/arial.ttf",
            "C:/Windows/Fonts/segoeui.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/truetype/freefont/FreeSans.ttf"
        };

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return SKTypeface.FromFile(candidate);
            }
        }

        return SKTypeface.Default;
    }

    public (int Texture, int Width, int Height)? GetOrCreateTextTexture(
        string text,
        string fontName,
        int baseSize,
        float wrapWidth,
        int hAlign,
        bool richText,
        int fontStyleFlags,
        uint baseStyleRgba,
        float textScale,
        out bool bakedColors)
    {
        lock (FontLock)
        {
            return GetOrCreateTextTextureLocked(text, fontName, baseSize, wrapWidth, hAlign, richText, fontStyleFlags, baseStyleRgba, textScale, out bakedColors);
        }
    }

    private (int Texture, int Width, int Height)? GetOrCreateTextTextureLocked(
        string text,
        string fontName,
        int baseSize,
        float wrapWidth,
        int hAlign,
        bool richText,
        int fontStyleFlags,
        uint baseStyleRgba,
        float textScale,
        out bool bakedColors)
    {
        bakedColors = false;
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (FontUseLoggingEnabled)
        {
            string fontKey = (string.IsNullOrEmpty(fontName) ? "<default>" : fontName) + "|" + baseSize;
            lock (LoggedFontUses)
            {
                if (LoggedFontUses.Count < 64 && LoggedFontUses.Add(fontKey))
                {
                    Engine.Log.Message($"[fontuse] font={(string.IsNullOrEmpty(fontName) ? "<default>" : fontName)} size={baseSize}");
                }
            }
        }

        var requestKey = new TextRequestKey(text, fontName ?? string.Empty, baseSize,
            (int)MathF.Ceiling(wrapWidth), hAlign, richText, fontStyleFlags, baseStyleRgba,
            (int)MathF.Round(textScale * 100f));
        if (textLayoutCacheEnabled && textRequestCache.TryGetValue(requestKey, out var requestCached))
        {
            bakedColors = requestCached.BakedColors;
            return (requestCached.Texture, requestCached.Width, requestCached.Height);
        }

        bool baseBold = (fontStyleFlags & 1) != 0;
        bool baseItalic = (fontStyleFlags & 2) != 0;
        List<TextLine> lines;
        float measuredWidth;
        float totalHeight;
        bool hasExplicitColors;
        lock (FontLock)
        {
            lines = BuildLines(text, fontName, baseSize, wrapWidth, richText, baseBold, baseItalic, baseStyleRgba, textScale, out measuredWidth, out totalHeight, out hasExplicitColors);
        }

        bakedColors = hasExplicitColors;
        if (lines.Count == 0)
        {
            return null;
        }

        int layoutAlign = lines.Count > 1 ? hAlign : 0;
        uint colorKey = bakedColors ? baseStyleRgba : 0xFFFFFFFFu;
        string key = string.Concat(
            fontName ?? "", "|", text, "|",
            baseSize.ToString(CultureInfo.InvariantCulture), "|",
            ((int)MathF.Ceiling(wrapWidth)).ToString(CultureInfo.InvariantCulture), "|",
            layoutAlign.ToString(CultureInfo.InvariantCulture), "|",
            richText ? "R1" : "R0", "|",
            fontStyleFlags.ToString(CultureInfo.InvariantCulture), "|",
            ((int)MathF.Round(textScale * 100f)).ToString(CultureInfo.InvariantCulture), "|",
            colorKey.ToString("X8", CultureInfo.InvariantCulture));

        if (textCache.TryGetValue(key, out var cached))
        {
            if (textLayoutCacheEnabled)
            {
                if (textRequestCache.Count > 4096)
                {
                    textRequestCache.Clear();
                }

                textRequestCache[requestKey] = cached;
            }
            return (cached.Texture, cached.Width, cached.Height);
        }

        if (textCache.Count > 2000)
        {
            foreach (var pair in textCache.Values)
            {
                GL.DeleteTexture(pair.Texture);
            }

            textCache.Clear();
            textRequestCache.Clear();
            measureCache.Clear();
        }

        float leftPad = 2f;
        float maxRight = MathF.Max(1f, measuredWidth);
        int bitmapWidth = Math.Max(1, (int)MathF.Ceiling(leftPad + maxRight + 3f));
        int bitmapHeight = Math.Max(1, (int)MathF.Ceiling(totalHeight + 2f));

        int supersample = 4;
        while (supersample > 1 && (long)bitmapWidth * supersample * bitmapHeight * supersample > 4_000_000)
        {
            supersample /= 2;
        }

        int bigWidth = bitmapWidth * supersample;
        int bigHeight = bitmapHeight * supersample;
        var bigInfo = new SKImageInfo(bigWidth, bigHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bigBitmap = new SKBitmap(bigInfo);
        using (var canvas = new SKCanvas(bigBitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { IsAntialias = true };
            float lineTop = 0f;
            for (int li = 0; li < lines.Count; li++)
            {
                TextLine line = lines[li];
                float lineOffsetX = layoutAlign switch
                {
                    1 => MathF.Max(0f, (measuredWidth - line.Width) * 0.5f),
                    2 => MathF.Max(0f, measuredWidth - line.Width),
                    _ => 0f
                };
                float cursorX = leftPad + lineOffsetX;
                float baseline = lineTop + line.Ascent;
                for (int si = 0; si < line.Segments.Count; si++)
                {
                    TextSegment seg = line.Segments[si];
                    if (!seg.IsSpace && !string.IsNullOrEmpty(seg.Text))
                    {
                        uint col = bakedColors ? seg.Rgba : 0xFFFFFFFFu;
                        byte r = (byte)(col & 0xFF);
                        byte g = (byte)((col >> 8) & 0xFF);
                        byte b = (byte)((col >> 16) & 0xFF);
                        byte a = (byte)((col >> 24) & 0xFF);
                        paint.Color = new SKColor(r, g, b, a);
                        using var drawFont = CreateConfiguredFont(seg.Typeface, seg.Size * supersample, seg.Bold, seg.Italic);
                        canvas.DrawText(seg.Text, cursorX * supersample, baseline * supersample, drawFont, paint);
                    }

                    cursorX += seg.Width;
                }

                lineTop += line.Height;
            }
        }

        byte[] textPixels = new byte[bigWidth * bigHeight * 4];
        IntPtr bigPixels = bigBitmap.GetPixels();
        if (bigPixels != IntPtr.Zero)
        {
            byte[] premul = new byte[textPixels.Length];
            System.Runtime.InteropServices.Marshal.Copy(bigPixels, premul, 0, Math.Min(premul.Length, bigBitmap.BytesPerPixel * bigWidth * bigHeight));
            if (!bakedColors)
            {
                for (int i = 0; i + 3 < premul.Length; i += 4)
                {
                    textPixels[i] = 255;
                    textPixels[i + 1] = 255;
                    textPixels[i + 2] = 255;
                    textPixels[i + 3] = premul[i + 3];
                }
            }
            else
            {
                for (int i = 0; i + 3 < premul.Length; i += 4)
                {
                    byte a = premul[i + 3];
                    if (a == 0)
                    {
                        continue;
                    }

                    if (a == 255)
                    {
                        textPixels[i] = premul[i];
                        textPixels[i + 1] = premul[i + 1];
                        textPixels[i + 2] = premul[i + 2];
                        textPixels[i + 3] = 255;
                    }
                    else
                    {
                        textPixels[i] = (byte)Math.Min(255, (premul[i] * 255 + (a >> 1)) / a);
                        textPixels[i + 1] = (byte)Math.Min(255, (premul[i + 1] * 255 + (a >> 1)) / a);
                        textPixels[i + 2] = (byte)Math.Min(255, (premul[i + 2] * 255 + (a >> 1)) / a);
                        textPixels[i + 3] = a;
                    }
                }
            }
        }

        int texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, bigWidth, bigHeight, 0, PixelFormat.Rgba, PixelType.UnsignedByte, textPixels);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        if (maxAnisotropy >= 2f)
        {
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, maxAnisotropy);
        }

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        var entry = new TextTexture { Texture = texture, Width = bitmapWidth, Height = bitmapHeight, BakedColors = bakedColors };
        textCache[key] = entry;
        if (textLayoutCacheEnabled)
        {
            if (textRequestCache.Count > 4096)
            {
                textRequestCache.Clear();
            }

            textRequestCache[requestKey] = entry;
        }

        return (entry.Texture, entry.Width, entry.Height);
    }

    public void MeasureText(string text, string fontName, int baseSize, float wrapWidth, out float width, out float height, bool richText = false, int fontStyleFlags = 0)
    {
        int clampedBase = Math.Max(8, baseSize);
        if (string.IsNullOrEmpty(text))
        {
            width = 0f;
            height = clampedBase * 1.25f;
            return;
        }

        var measureKey = new MeasureKey(text, fontName ?? string.Empty, clampedBase, wrapWidth, richText, fontStyleFlags);
        if (textLayoutCacheEnabled && measureCache.TryGetValue(measureKey, out var measured))
        {
            width = measured.Width;
            height = measured.Height;
            return;
        }

        bool baseBold = (fontStyleFlags & 1) != 0;
        bool baseItalic = (fontStyleFlags & 2) != 0;
        lock (FontLock)
        {
            BuildLines(text, fontName, clampedBase, wrapWidth, richText, baseBold, baseItalic, 0xFFFFFFFFu, 1f, out float measuredWidth, out float totalHeight, out _);
            width = MathF.Ceiling(measuredWidth) + 2f;
            height = MathF.Ceiling(totalHeight);
        }

        if (textLayoutCacheEnabled)
        {
            if (measureCache.Count > 4096)
            {
                measureCache.Clear();
            }

            measureCache[measureKey] = new MeasureResult(width, height);
        }
    }

    public void Dispose()
    {
        foreach (var entry in textCache.Values)
        {
            GL.DeleteTexture(entry.Texture);
        }

        textCache.Clear();
        textRequestCache.Clear();
        measureCache.Clear();
    }

    private static List<TextLine> BuildLines(
        string source,
        string fontName,
        int baseSize,
        float wrapWidth,
        bool richText,
        bool baseBold,
        bool baseItalic,
        uint baseRgba,
        float textScale,
        out float maxLineWidth,
        out float totalHeight,
        out bool hasExplicitColors)
    {
        SKTypeface primary = GetPrimaryTypeface(fontName);
        var lines = new List<TextLine>();
        var currentLine = CreateLine(primary, baseSize);
        lines.Add(currentLine);

        var colorStack = new Stack<(bool HasColor, uint Rgba)>();
        var sizeStack = new Stack<float>();
        int boldDepth = 0;
        int italicDepth = 0;
        float currentSize = baseSize;
        bool hasCurrentColor = false;
        uint currentRgba = baseRgba;
        hasExplicitColors = false;

        int wordStartIndex = -1;
        bool afterWrap = false;
        bool wrap = wrapWidth > 0f;
        float limit = wrap ? wrapWidth + 0.01f : float.MaxValue;

        int i = 0;
        int len = source.Length;
        while (i < len)
        {
            char c = source[i];
            if (c == '<' && richText)
            {
                TagKind tag = ParseRichTag(source, i, out int end, out uint tagRgba, out float tagSize);
                if (tag != TagKind.None)
                {
                    switch (tag)
                    {
                        case TagKind.ColorOpen:
                            colorStack.Push((hasCurrentColor, currentRgba));
                            hasCurrentColor = true;
                            currentRgba = tagRgba;
                            hasExplicitColors = true;
                            break;
                        case TagKind.ColorOpenInvalid:
                            colorStack.Push((hasCurrentColor, currentRgba));
                            break;
                        case TagKind.ColorClose:
                            if (colorStack.Count > 0)
                            {
                                var popped = colorStack.Pop();
                                hasCurrentColor = popped.HasColor;
                                currentRgba = popped.Rgba;
                            }
                            else
                            {
                                hasCurrentColor = false;
                                currentRgba = baseRgba;
                            }
                            break;
                        case TagKind.BoldOpen:
                            boldDepth++;
                            break;
                        case TagKind.BoldClose:
                            boldDepth = Math.Max(0, boldDepth - 1);
                            break;
                        case TagKind.ItalicOpen:
                            italicDepth++;
                            break;
                        case TagKind.ItalicClose:
                            italicDepth = Math.Max(0, italicDepth - 1);
                            break;
                        case TagKind.SizeOpen:
                            sizeStack.Push(currentSize);
                            currentSize = Math.Clamp(tagSize * MathF.Max(0.25f, textScale), 6f, 256f);
                            break;
                        case TagKind.SizeOpenInvalid:
                            sizeStack.Push(currentSize);
                            break;
                        case TagKind.SizeClose:
                            currentSize = sizeStack.Count > 0 ? sizeStack.Pop() : baseSize;
                            break;
                    }

                    i = end;
                    continue;
                }
            }

            if (c == '\r')
            {
                i++;
                continue;
            }

            if (c == '\n')
            {
                currentLine = CreateLine(primary, baseSize);
                lines.Add(currentLine);
                wordStartIndex = -1;
                afterWrap = false;
                i++;
                continue;
            }

            bool curBold = baseBold || boldDepth > 0;
            bool curItalic = baseItalic || italicDepth > 0;

            if (c == ' ')
            {
                int spaceEnd = i + 1;
                while (spaceEnd < len && source[spaceEnd] == ' ')
                {
                    spaceEnd++;
                }

                if (!afterWrap || currentLine.Segments.Count > 0)
                {
                    string spaceStr = source.Substring(i, spaceEnd - i);
                    AppendTypefaceRuns(primary, spaceStr, true, hasCurrentColor, curBold, curItalic, currentSize, currentRgba, currentLine);
                }

                wordStartIndex = -1;
                afterWrap = false;
                i = spaceEnd;
                continue;
            }

            int tokenEnd = i + 1;
            while (tokenEnd < len)
            {
                char next = source[tokenEnd];
                if (next == '\n' || next == '\r' || next == ' ')
                {
                    break;
                }

                if (next == '<' && richText && ParseRichTag(source, tokenEnd, out _, out _, out _) != TagKind.None)
                {
                    break;
                }

                tokenEnd++;
            }

            string wordPiece = source.Substring(i, tokenEnd - i);
            var pieceSegments = MeasureTypefaceRuns(primary, wordPiece, hasCurrentColor, curBold, curItalic, currentSize, currentRgba);
            float pieceWidth = 0f;
            for (int ps = 0; ps < pieceSegments.Count; ps++)
            {
                pieceWidth += pieceSegments[ps].Width;
            }

            if (wrap && currentLine.Width + pieceWidth > limit && currentLine.Segments.Count > 0)
            {
                if (wordStartIndex > 0)
                {
                    var movedSegments = new List<TextSegment>();
                    for (int m = wordStartIndex; m < currentLine.Segments.Count; m++)
                    {
                        movedSegments.Add(currentLine.Segments[m]);
                    }

                    currentLine.Segments.RemoveRange(wordStartIndex, currentLine.Segments.Count - wordStartIndex);
                    RecalcLineMetrics(primary, baseSize, currentLine);

                    currentLine = CreateLine(primary, baseSize);
                    lines.Add(currentLine);
                    wordStartIndex = 0;
                    for (int m = 0; m < movedSegments.Count; m++)
                    {
                        AddSegmentToLine(movedSegments[m], currentLine);
                    }
                }
                else
                {
                    currentLine = CreateLine(primary, baseSize);
                    lines.Add(currentLine);
                    wordStartIndex = -1;
                }
            }

            if (wrap && currentLine.Width + pieceWidth > limit && currentLine.Segments.Count == 0 && wordPiece.Length > 1)
            {
                int cpIndex = 0;
                while (cpIndex < wordPiece.Length)
                {
                    int cpLen = char.IsHighSurrogate(wordPiece[cpIndex]) && cpIndex + 1 < wordPiece.Length && char.IsLowSurrogate(wordPiece[cpIndex + 1]) ? 2 : 1;
                    string chStr = wordPiece.Substring(cpIndex, cpLen);
                    int codepoint = cpLen == 2 ? char.ConvertToUtf32(wordPiece[cpIndex], wordPiece[cpIndex + 1]) : wordPiece[cpIndex];
                    SKTypeface tf = ResolveGlyphTypeface(primary, codepoint);
                    float chW = MeasureRunWidth(tf, chStr, currentSize, curBold, curItalic);
                    if (currentLine.Segments.Count > 0 && currentLine.Width + chW > limit)
                    {
                        currentLine = CreateLine(primary, baseSize);
                        lines.Add(currentLine);
                    }

                    AddSegmentToLine(new TextSegment(chStr, false, hasCurrentColor, curBold, curItalic, currentSize, currentRgba, chW, tf), currentLine);
                    if (wordStartIndex < 0)
                    {
                        wordStartIndex = currentLine.Segments.Count - 1;
                    }

                    cpIndex += cpLen;
                }
            }
            else
            {
                if (wordStartIndex < 0)
                {
                    wordStartIndex = currentLine.Segments.Count;
                }

                for (int ps = 0; ps < pieceSegments.Count; ps++)
                {
                    AddSegmentToLine(pieceSegments[ps], currentLine);
                }
            }

            afterWrap = false;
            i = tokenEnd;
        }

        maxLineWidth = 0f;
        totalHeight = 0f;
        for (int li = 0; li < lines.Count; li++)
        {
            if (lines[li].Width > maxLineWidth)
            {
                maxLineWidth = lines[li].Width;
            }

            totalHeight += lines[li].Height;
        }

        return lines;
    }

    private static TextLine CreateLine(SKTypeface primary, float baseSize)
    {
        GetFontVerticalMetrics(primary, baseSize, false, false, out float ascent, out float descent, out float lineHeight);
        return new TextLine
        {
            Ascent = ascent,
            Descent = descent,
            Height = lineHeight
        };
    }

    private static void RecalcLineMetrics(SKTypeface primary, float baseSize, TextLine line)
    {
        GetFontVerticalMetrics(primary, baseSize, false, false, out float ascent, out float descent, out float height);
        float width = 0f;
        for (int i = 0; i < line.Segments.Count; i++)
        {
            var seg = line.Segments[i];
            width += seg.Width;
            GetFontVerticalMetrics(seg.Typeface, seg.Size, seg.Bold, seg.Italic, out float sa, out float sd, out float sh);
            if (sa > ascent) ascent = sa;
            if (sd > descent) descent = sd;
            if (sh > height) height = sh;
        }

        line.Width = width;
        line.Ascent = ascent;
        line.Descent = descent;
        line.Height = MathF.Max(height, ascent + descent);
    }

    private static void AppendTypefaceRuns(SKTypeface primary, string text, bool isSpace, bool hasColor, bool bold, bool italic, float size, uint rgba, TextLine line)
    {
        if (isSpace)
        {
            float w = MeasureRunWidth(primary, text, size, bold, italic);
            AddSegmentToLine(new TextSegment(text, true, hasColor, bold, italic, size, rgba, w, primary), line);
            return;
        }

        var runs = MeasureTypefaceRuns(primary, text, hasColor, bold, italic, size, rgba);
        for (int i = 0; i < runs.Count; i++)
        {
            AddSegmentToLine(runs[i], line);
        }
    }

    private static List<TextSegment> MeasureTypefaceRuns(SKTypeface primary, string text, bool hasColor, bool bold, bool italic, float size, uint rgba)
    {
        var result = new List<TextSegment>(1);
        int start = 0;
        int idx = 0;
        SKTypeface currentTf = null;
        while (idx < text.Length)
        {
            int cpLen = char.IsHighSurrogate(text[idx]) && idx + 1 < text.Length && char.IsLowSurrogate(text[idx + 1]) ? 2 : 1;
            int codepoint = cpLen == 2 ? char.ConvertToUtf32(text[idx], text[idx + 1]) : text[idx];
            SKTypeface tf = ResolveGlyphTypeface(primary, codepoint);
            if (currentTf is null)
            {
                currentTf = tf;
            }
            else if (!ReferenceEquals(tf, currentTf) && tf.Handle != currentTf.Handle)
            {
                string sub = text.Substring(start, idx - start);
                float w = MeasureRunWidth(currentTf, sub, size, bold, italic);
                result.Add(new TextSegment(sub, false, hasColor, bold, italic, size, rgba, w, currentTf));
                start = idx;
                currentTf = tf;
            }

            idx += cpLen;
        }

        if (start < text.Length && currentTf is not null)
        {
            string sub = text.Substring(start, text.Length - start);
            float w = MeasureRunWidth(currentTf, sub, size, bold, italic);
            result.Add(new TextSegment(sub, false, hasColor, bold, italic, size, rgba, w, currentTf));
        }

        return result;
    }

    private static void AddSegmentToLine(TextSegment seg, TextLine line)
    {
        line.Segments.Add(seg);
        line.Width += seg.Width;
        GetFontVerticalMetrics(seg.Typeface, seg.Size, seg.Bold, seg.Italic, out float sa, out float sd, out float sh);
        if (sa > line.Ascent) line.Ascent = sa;
        if (sd > line.Descent) line.Descent = sd;
        if (sh > line.Height) line.Height = sh;
        if (line.Ascent + line.Descent > line.Height) line.Height = line.Ascent + line.Descent;
    }

    private static float MeasureRunWidth(SKTypeface typeface, string text, float size, bool bold, bool italic)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0f;
        }

        SKFont font = GetCachedFontLocked(typeface, size, bold, italic);
        int count = font.CountGlyphs(text);
        if (count <= 0)
        {
            return 0f;
        }

        Span<ushort> glyphs = count <= 256 ? stackalloc ushort[count] : new ushort[count];
        font.GetGlyphs(text, glyphs);
        return font.MeasureText(glyphs);
    }

    private static void GetFontVerticalMetrics(SKTypeface typeface, float size, bool bold, bool italic, out float ascent, out float descent, out float lineHeight)
    {
        SKFont font = GetCachedFontLocked(typeface, size, bold, italic);
        font.GetFontMetrics(out SKFontMetrics metrics);
        ascent = MathF.Ceiling(MathF.Max(size * 0.9f, -metrics.Ascent + 1f));
        descent = MathF.Ceiling(MathF.Max(size * 0.25f, metrics.Descent + 1f));
        lineHeight = MathF.Max(size * 1.25f, MathF.Ceiling(metrics.Descent - metrics.Ascent) + 2f);
    }

    private enum TagKind
    {
        None,
        ColorOpen,
        ColorOpenInvalid,
        ColorClose,
        BoldOpen,
        BoldClose,
        ItalicOpen,
        ItalicClose,
        SizeOpen,
        SizeOpenInvalid,
        SizeClose
    }

    private static TagKind ParseRichTag(string s, int index, out int end, out uint rgba, out float size)
    {
        end = index;
        rgba = 0xFFFFFFFFu;
        size = 0f;
        int close = s.IndexOf('>', index + 1);
        if (close < 0)
        {
            return TagKind.None;
        }

        ReadOnlySpan<char> span = s.AsSpan(index + 1, close - index - 1);
        TagKind kind;
        if (span.StartsWith("color=".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            kind = TryParseColor(span.Slice(6), out rgba) ? TagKind.ColorOpen : TagKind.ColorOpenInvalid;
        }
        else if (span.Equals("/color".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            kind = TagKind.ColorClose;
        }
        else if (span.Equals("b".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            kind = TagKind.BoldOpen;
        }
        else if (span.Equals("/b".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            kind = TagKind.BoldClose;
        }
        else if (span.Equals("i".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            kind = TagKind.ItalicOpen;
        }
        else if (span.Equals("/i".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            kind = TagKind.ItalicClose;
        }
        else if (span.StartsWith("size=".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            kind = TryParseSize(span.Slice(5), out size) ? TagKind.SizeOpen : TagKind.SizeOpenInvalid;
        }
        else if (span.Equals("/size".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            kind = TagKind.SizeClose;
        }
        else
        {
            return TagKind.None;
        }

        end = close + 1;
        return kind;
    }

    private static bool TryParseSize(ReadOnlySpan<char> spec, out float size)
    {
        spec = spec.Trim().Trim("\"'".AsSpan());
        if (spec.EndsWith("px".AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            spec = spec.Slice(0, spec.Length - 2);
        }

        if (!float.TryParse(spec, NumberStyles.Float, CultureInfo.InvariantCulture, out size) || size <= 0f)
        {
            return false;
        }

        size = MathF.Min(size, 256f);
        return true;
    }

    private static bool TryParseColor(ReadOnlySpan<char> spec, out uint rgba)
    {
        rgba = 0xFFFFFFFFu;
        spec = spec.Trim().Trim("\"'".AsSpan());
        if (spec.Length == 0)
        {
            return false;
        }

        if (spec[0] == '#')
        {
            return TryParseHex(spec.Slice(1), out rgba);
        }

        for (int i = 0; i < NamedColors.Length; i++)
        {
            if (spec.Equals(NamedColors[i].Name.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                rgba = NamedColors[i].Rgba;
                return true;
            }
        }

        return false;
    }

    private static bool TryParseHex(ReadOnlySpan<char> hex, out uint rgba)
    {
        rgba = 0xFFFFFFFFu;
        byte r;
        byte g;
        byte b;
        byte a = 255;
        switch (hex.Length)
        {
            case 3:
                if (!TryNibble(hex[0], out r) || !TryNibble(hex[1], out g) || !TryNibble(hex[2], out b)) return false;
                break;
            case 4:
                if (!TryNibble(hex[0], out r) || !TryNibble(hex[1], out g) || !TryNibble(hex[2], out b) || !TryNibble(hex[3], out a)) return false;
                break;
            case 6:
                if (!TryByte(hex[0], hex[1], out r) || !TryByte(hex[2], hex[3], out g) || !TryByte(hex[4], hex[5], out b)) return false;
                break;
            case 8:
                if (!TryByte(hex[0], hex[1], out r) || !TryByte(hex[2], hex[3], out g) || !TryByte(hex[4], hex[5], out b) || !TryByte(hex[6], hex[7], out a)) return false;
                break;
            default:
                return false;
        }

        rgba = ((uint)a << 24) | ((uint)b << 16) | ((uint)g << 8) | r;
        return true;
    }

    private static bool TryNibble(char c, out byte value)
    {
        int n = HexDigit(c);
        value = n < 0 ? (byte)0 : (byte)(n * 17);
        return n >= 0;
    }

    private static bool TryByte(char hi, char lo, out byte value)
    {
        int h = HexDigit(hi);
        int l = HexDigit(lo);
        if (h < 0 || l < 0)
        {
            value = 0;
            return false;
        }

        value = (byte)((h << 4) | l);
        return true;
    }

    private static int HexDigit(char c)
    {
        if (c is >= '0' and <= '9') return c - '0';
        if (c is >= 'a' and <= 'f') return c - 'a' + 10;
        if (c is >= 'A' and <= 'F') return c - 'A' + 10;
        return -1;
    }
}
