using System.Runtime.InteropServices;
using SkiaSharp;

namespace RimWorld.Engine;

public struct TmpFontMetricsData
{
    public bool Found;
    public float BakedPixelSize;
    public float Ascent;
    public float Descent;
    public float LineHeight;
}

public struct TmpGlyphMetricsData
{
    public bool Found;
    public bool Visible;
    public float AdvanceX;
    public float X0;
    public float Y0;
    public float X1;
    public float Y1;
    public float U0;
    public float V0;
    public float U1;
    public float V1;
}

public static class TmpFontAtlas
{
    private const float BakePixelSize = 48f;
    private const int Padding = 2;

    private static readonly object Gate = new();
    private static readonly string[] FontNames = { "Calibri_tiny", "Arial_small", "Arial_medium" };
    private static readonly Dictionary<int, TmpFontMetricsData> MetricsByFont = new();
    private static readonly Dictionary<(int FontIndex, char Ch), TmpGlyphMetricsData> Glyphs = new();

    private static SKBitmap atlasBitmap;
    private static byte[] atlasRgba;
    private static int atlasWidth;
    private static int atlasHeight;
    private static int atlasVersion = 1;
    private static int packX = Padding;
    private static int packY = Padding;
    private static int packRowHeight;

    public static int AtlasVersion
    {
        get
        {
            lock (Gate)
            {
                return atlasVersion;
            }
        }
    }

    public static float PixelSize => BakePixelSize;

    public static bool TryGetFontMetrics(int fontIndex, out TmpFontMetricsData metrics)
    {
        lock (Gate)
        {
            EnsureAtlasInitializedLocked();
            int idx = ClampFontIndex(fontIndex);
            if (!MetricsByFont.TryGetValue(idx, out metrics))
            {
                SKTypeface primary = TextRenderer.GetPrimaryTypeface(FontNames[idx]);
                using SKFont font = TextRenderer.CreateConfiguredFont(primary, BakePixelSize, false, false);
                font.GetFontMetrics(out SKFontMetrics fm);
                float ascent = MathF.Ceiling(-fm.Ascent);
                float descent = -MathF.Ceiling(fm.Descent);
                metrics = new TmpFontMetricsData
                {
                    Found = true,
                    BakedPixelSize = BakePixelSize,
                    Ascent = ascent,
                    Descent = descent,
                    LineHeight = ascent - descent
                };
                MetricsByFont[idx] = metrics;
            }

            return metrics.Found;
        }
    }

    public static bool TryGetGlyph(int fontIndex, char ch, out TmpGlyphMetricsData glyph)
    {
        lock (Gate)
        {
            EnsureAtlasInitializedLocked();
            int idx = ClampFontIndex(fontIndex);
            if (Glyphs.TryGetValue((idx, ch), out glyph))
            {
                return glyph.Found;
            }

            glyph = BakeGlyphLocked(idx, ch);
            return glyph.Found;
        }
    }

    public static bool TryGetAtlasRgba(out byte[] rgba, out int width, out int height, out int version)
    {
        lock (Gate)
        {
            EnsureAtlasInitializedLocked();
            if (atlasRgba is null)
            {
                CopyAtlasPixelsLocked();
            }

            rgba = atlasRgba;
            width = atlasWidth;
            height = atlasHeight;
            version = atlasVersion;
            return rgba is not null && width > 0 && height > 0;
        }
    }

    private static int ClampFontIndex(int fontIndex)
    {
        return fontIndex < 0 || fontIndex >= FontNames.Length ? 2 : fontIndex;
    }

    private static void EnsureAtlasInitializedLocked()
    {
        if (atlasBitmap is not null)
        {
            return;
        }

        atlasWidth = 1024;
        atlasHeight = 1024;
        atlasBitmap = new SKBitmap(new SKImageInfo(atlasWidth, atlasHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(atlasBitmap))
        {
            canvas.Clear(SKColors.Transparent);
        }

        for (int c = 32; c <= 126; c++)
        {
            BakeGlyphLocked(2, (char)c);
        }

        for (int c = 160; c <= 255; c++)
        {
            BakeGlyphLocked(2, (char)c);
        }
    }

    private static TmpGlyphMetricsData BakeGlyphLocked(int fontIndex, char ch)
    {
        if (!MetricsByFont.TryGetValue(fontIndex, out var fontMetrics))
        {
            SKTypeface mTf = TextRenderer.GetPrimaryTypeface(FontNames[fontIndex]);
            using SKFont mf = TextRenderer.CreateConfiguredFont(mTf, BakePixelSize, false, false);
            mf.GetFontMetrics(out SKFontMetrics fm);
            float asc = MathF.Ceiling(-fm.Ascent);
            float desc = -MathF.Ceiling(fm.Descent);
            fontMetrics = new TmpFontMetricsData
            {
                Found = true,
                BakedPixelSize = BakePixelSize,
                Ascent = asc,
                Descent = desc,
                LineHeight = asc - desc
            };
            MetricsByFont[fontIndex] = fontMetrics;
        }

        SKTypeface primary = TextRenderer.GetPrimaryTypeface(FontNames[fontIndex]);
        SKTypeface resolved = TextRenderer.ResolveGlyphTypeface(primary, ch);
        using SKFont font = TextRenderer.CreateConfiguredFont(resolved, BakePixelSize, false, false);
        string single = ch.ToString();
        Span<ushort> gid = stackalloc ushort[1];
        font.GetGlyphs(single, gid);
        float advance = font.MeasureText(gid, out SKRect bounds);
        if (gid[0] == 0 && !char.IsWhiteSpace(ch))
        {
            var missing = default(TmpGlyphMetricsData);
            Glyphs[(fontIndex, ch)] = missing;
            return missing;
        }

        if (char.IsWhiteSpace(ch) || bounds.Width <= 0f || bounds.Height <= 0f)
        {
            var spaceGlyph = new TmpGlyphMetricsData
            {
                Found = true,
                Visible = false,
                AdvanceX = advance
            };
            Glyphs[(fontIndex, ch)] = spaceGlyph;
            return spaceGlyph;
        }

        int gx0 = (int)MathF.Floor(bounds.Left) - 1;
        int gy0 = (int)MathF.Floor(bounds.Top) - 1;
        int gx1 = (int)MathF.Ceiling(bounds.Right) + 1;
        int gy1 = (int)MathF.Ceiling(bounds.Bottom) + 1;
        int gw = Math.Max(1, gx1 - gx0);
        int gh = Math.Max(1, gy1 - gy0);

        if (packX + gw + Padding > atlasWidth)
        {
            packX = Padding;
            packY += packRowHeight + Padding;
            packRowHeight = 0;
        }

        if (packY + gh + Padding > atlasHeight)
        {
            if (atlasWidth >= 4096)
            {
                var overflow = new TmpGlyphMetricsData
                {
                    Found = true,
                    Visible = false,
                    AdvanceX = advance
                };
                Glyphs[(fontIndex, ch)] = overflow;
                return overflow;
            }

            GrowAtlasLocked();
            if (packX + gw + Padding > atlasWidth)
            {
                packX = Padding;
                packY += packRowHeight + Padding;
                packRowHeight = 0;
            }
        }

        int px = packX;
        int py = packY;
        packX += gw + Padding;
        if (gh > packRowHeight)
        {
            packRowHeight = gh;
        }

        using (var canvas = new SKCanvas(atlasBitmap))
        using (var paint = new SKPaint { Color = SKColors.White, IsAntialias = true })
        {
            canvas.Save();
            canvas.ClipRect(new SKRect(px, py, px + gw, py + gh));
            canvas.DrawText(single, px - gx0, py - gy0, font, paint);
            canvas.Restore();
        }

        float invW = 1f / atlasWidth;
        float invH = 1f / atlasHeight;
        var baked = new TmpGlyphMetricsData
        {
            Found = true,
            Visible = true,
            AdvanceX = advance,
            X0 = gx0,
            Y0 = fontMetrics.Ascent + gy0,
            X1 = gx1,
            Y1 = fontMetrics.Ascent + gy1,
            U0 = px * invW,
            V0 = py * invH,
            U1 = (px + gw) * invW,
            V1 = (py + gh) * invH
        };
        Glyphs[(fontIndex, ch)] = baked;
        atlasRgba = null;
        atlasVersion++;
        return baked;
    }

    private static void GrowAtlasLocked()
    {
        int newWidth = atlasWidth * 2;
        int newHeight = atlasHeight * 2;
        var nextBitmap = new SKBitmap(new SKImageInfo(newWidth, newHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(nextBitmap))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawBitmap(atlasBitmap, 0f, 0f);
        }

        float scaleX = (float)atlasWidth / newWidth;
        float scaleY = (float)atlasHeight / newHeight;
        var updated = new Dictionary<(int, char), TmpGlyphMetricsData>(Glyphs.Count);
        foreach (var kv in Glyphs)
        {
            TmpGlyphMetricsData g = kv.Value;
            if (g.Visible)
            {
                g.U0 *= scaleX;
                g.U1 *= scaleX;
                g.V0 *= scaleY;
                g.V1 *= scaleY;
            }

            updated[kv.Key] = g;
        }

        Glyphs.Clear();
        foreach (var kv in updated)
        {
            Glyphs[kv.Key] = kv.Value;
        }

        atlasBitmap.Dispose();
        atlasBitmap = nextBitmap;
        atlasWidth = newWidth;
        atlasHeight = newHeight;
        atlasRgba = null;
        atlasVersion++;
    }

    private static void CopyAtlasPixelsLocked()
    {
        int total = atlasWidth * atlasHeight * 4;
        byte[] result = new byte[total];
        IntPtr ptr = atlasBitmap.GetPixels();
        if (ptr != IntPtr.Zero)
        {
            byte[] premul = new byte[total];
            Marshal.Copy(ptr, premul, 0, Math.Min(total, atlasBitmap.BytesPerPixel * atlasWidth * atlasHeight));
            for (int i = 0; i + 3 < premul.Length; i += 4)
            {
                result[i] = 255;
                result[i + 1] = 255;
                result[i + 2] = 255;
                result[i + 3] = premul[i + 3];
            }
        }

        atlasRgba = result;
    }
}
