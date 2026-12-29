using System;
using System.Globalization;
using Broiler.Graphics.Text;

namespace Broiler.UI.Standard;

/// <summary>Shortens single-line text that is wider than the room it has.</summary>
public static class StandardTextTrimming
{
    /// <summary>
    /// <paramref name="text"/> when it fits <paramref name="maxWidth"/>, and otherwise its longest beginning that fits
    /// together with <paramref name="ellipsis"/>. Whole text elements are kept or dropped, so an emoji or a letter with
    /// its accents is never cut in two. Empty when not even the ellipsis fits.
    /// </summary>
    public static string TruncateWithEllipsis(string text, BFontStyle font, double maxWidth, string ellipsis = "...")
    {
        ArgumentNullException.ThrowIfNull(ellipsis);
        if (string.IsNullOrEmpty(text) || maxWidth <= 0)
            return string.Empty;

        if (BTextMeasurer.MeasureAdvance(text, font) <= maxWidth)
            return text;

        double ellipsisWidth = BTextMeasurer.MeasureAdvance(ellipsis, font);
        if (ellipsisWidth > maxWidth)
            return string.Empty;

        // The longest beginning that fits, in whole text elements. The text itself does not fit, so
        // at least its last element goes.
        int[] elementStarts = StringInfo.ParseCombiningCharacters(text);
        int fits = 0;
        int tooLong = elementStarts.Length;
        while (tooLong - fits > 1)
        {
            int middle = (fits + tooLong) / 2;
            if (BTextMeasurer.MeasureAdvance(text[..elementStarts[middle]], font) + ellipsisWidth <= maxWidth)
                fits = middle;
            else
                tooLong = middle;
        }

        return text[..elementStarts[fits]] + ellipsis;
    }
}
