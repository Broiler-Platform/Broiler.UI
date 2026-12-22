using System;
using System.Collections.Concurrent;
using System.Text;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.Text;

namespace Broiler.UI.Standard;

/// <summary>Visible vertical bounds for captions; editing and multiline text retain line metrics.</summary>
internal static class StandardCaptionMetrics
{
    private const double SampleSize = 64;
    private const int Baseline = 128;
    private const int Extent = 256;

    // Far more than one window shows; the limits only keep the caches from growing forever.
    private const int MaxFonts = 64;
    private const int MaxGlyphsPerFont = 4096;
    private const int MaxOutlines = 1024;

    // Glyphs are cached rather than captions, so a page of captions that all differ, or a counter that changes in
    // every frame, draws each glyph once and then only combines what is known. Every size shares the one sample.
    private static readonly ConcurrentDictionary<(string Family, BFontWeight Weight, BFontSlant Slant, BFontFace? Face), ConcurrentDictionary<int, GlyphInk>> Fonts = new();

    // A carried font is measured from its shaped outlines, which belong to the text as a whole.
    private static readonly ConcurrentDictionary<(string Text, BFontStyle Font), BTextVerticalMetrics> Outlines = new();

    /// <summary>
    /// What a glyph covers at <see cref="SampleSize"/>: how far it reaches above and below the baseline, and the
    /// amount of ink and its moment about the baseline. A glyph without ink reaches nowhere.
    /// </summary>
    private readonly record struct GlyphInk(int Ascent, int Descent, double Area, double Moment)
    {
        public static readonly GlyphInk None = new(int.MinValue, int.MinValue, 0, 0);
    }

    public static double MeasureOpticalCenter(string text, BFontStyle font)
    {
        // The outermost descender pixels have little visual weight. Center a list
        // caption by its ink coverage so those pixels cannot pull the entire row upward.
        double area = 0, moment = 0;
        ConcurrentDictionary<int, GlyphInk> glyphs = GetGlyphs(font);
        foreach (Rune rune in text.EnumerateRunes())
        {
            GlyphInk ink = GetInk(glyphs, rune, font);
            area += ink.Area;
            moment += ink.Moment;
        }
        if (area > 0)
            return moment / area * font.Size / SampleSize;
        BTextVerticalMetrics metrics = BTextMeasurer.GetVerticalMetrics(font);
        return (metrics.Descent - metrics.Ascent) / 2;
    }

    public static BTextVerticalMetrics Measure(string text, BFontStyle font)
    {
        if (string.IsNullOrWhiteSpace(text) || !(font.Size > 0))
            return BTextMeasurer.GetVerticalMetrics(font);

        BTextVerticalMetrics metrics = font.Face is null ? MeasureGlyphs(text, font) : MeasureOutline(text, font);
        double scale = font.Size / SampleSize;
        return new(metrics.Ascent * scale, metrics.Descent * scale);
    }

    private static BTextVerticalMetrics MeasureGlyphs(string text, BFontStyle font)
    {
        int ascent = int.MinValue, descent = int.MinValue;
        ConcurrentDictionary<int, GlyphInk> glyphs = GetGlyphs(font);
        foreach (Rune rune in text.EnumerateRunes())
        {
            GlyphInk ink = GetInk(glyphs, rune, font);
            ascent = Math.Max(ascent, ink.Ascent);
            descent = Math.Max(descent, ink.Descent);
        }
        return ascent > int.MinValue ? new(ascent, descent) : BTextMeasurer.GetVerticalMetrics(font with { Size = SampleSize });
    }

    private static BTextVerticalMetrics MeasureOutline(string text, BFontStyle font)
    {
        var key = (text, font with { Size = SampleSize });
        if (Outlines.TryGetValue(key, out BTextVerticalMetrics metrics))
            return metrics;
        if (Outlines.Count >= MaxOutlines)
            Outlines.Clear();
        return Outlines.GetOrAdd(key, static key =>
        {
            // A carried font exposes its outlines directly, including shaped and combining glyphs.
            double top = double.PositiveInfinity, bottom = double.NegativeInfinity;
            foreach (var contour in key.Font.Face!.GetRunOutline(key.Text, SampleSize, BPoint.Zero, 0))
                foreach (var point in contour)
                {
                    top = Math.Min(top, point.Y);
                    bottom = Math.Max(bottom, point.Y);
                }
            return top < bottom ? new(-top, bottom) : BTextMeasurer.GetVerticalMetrics(key.Font);
        });
    }

    private static ConcurrentDictionary<int, GlyphInk> GetGlyphs(BFontStyle font)
    {
        var key = (font.FamilyName, font.Weight, font.Slant, font.Face);
        if (Fonts.TryGetValue(key, out ConcurrentDictionary<int, GlyphInk>? glyphs))
            return glyphs;
        if (Fonts.Count >= MaxFonts)
            Fonts.Clear();
        return Fonts.GetOrAdd(key, static _ => new());
    }

    private static GlyphInk GetInk(ConcurrentDictionary<int, GlyphInk> glyphs, Rune rune, BFontStyle font)
    {
        if (Rune.IsWhiteSpace(rune))
            return GlyphInk.None;
        if (glyphs.TryGetValue(rune.Value, out GlyphInk ink))
            return ink;
        if (glyphs.Count >= MaxGlyphsPerFont)
            glyphs.Clear();
        return glyphs.GetOrAdd(rune.Value, SampleGlyph(rune, font with { Size = SampleSize }));
    }

    private static GlyphInk SampleGlyph(Rune rune, BFontStyle font)
    {
        // Graphics exposes only fixed "Hg" metrics for installed fonts. Its software
        // renderer resolves the same host font files as the native backend. Sample the
        // glyph at a 64-unit font size, rather than guessing which letters have descenders.
        var list = new BRenderList();
        list.DrawText(new BTextRun(rune.ToString(), font, BColor.Black) { Baseline = Baseline }, new BPoint(64, 0));
        using var renderer = new BImageRenderer();
        using var bitmap = renderer.RenderToImage(list, BSurfaceDescriptor.Default(new BSize(Extent, Extent)), new BFrameContext(BColor.Transparent));
        ReadOnlySpan<byte> rgba = bitmap.Rgba;
        int first = Extent, last = -1;
        double area = 0, moment = 0;
        for (int y = 0; y < Extent; y++)
            for (int x = 0; x < Extent; x++)
            {
                byte alpha = rgba[((y * Extent) + x) * 4 + 3];
                if (alpha == 0)
                    continue;
                first = Math.Min(first, y);
                last = y;
                double coverage = alpha / 255.0;
                area += coverage;
                moment += coverage * (y + 0.5 - Baseline);
            }
        return first <= last ? new(Baseline - first, last + 1 - Baseline, area, moment) : GlyphInk.None;
    }
}
