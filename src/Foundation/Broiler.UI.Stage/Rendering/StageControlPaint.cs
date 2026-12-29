using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;

namespace Broiler.UI.Stage;

/// <summary>
/// Shared painting helpers, focus-halo geometry, text truncation, and session-scoped theme lookup for Stage controls.
/// </summary>
public static class StageControlPaint
{
    private static readonly ConditionalWeakTable<UiSession, StageThemeTokens> SessionThemes = new();
    private static StageThemeTokens _globalTheme = StageThemeTokens.CinemaDark;

    public static StageThemeTokens Theme => _globalTheme;

    public static void ApplyTheme(StageThemeTokens theme) =>
        _globalTheme = theme ?? throw new ArgumentNullException(nameof(theme));

    public static void SetSessionTheme(UiSession session, StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(theme);
        SessionThemes.AddOrUpdate(session, theme);
    }

    public static bool ClearSessionTheme(UiSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return SessionThemes.Remove(session);
    }

    public static StageThemeTokens GetTheme(UiSession? session)
    {
        if (session is not null && SessionThemes.TryGetValue(session, out StageThemeTokens? theme))
            return theme;
        return _globalTheme;
    }

    public static StageThemeTokens GetTheme(UiElement? element) => GetTheme(element?.Session);

    public static BRect Expand(BRect rect, double amount)
    {
        if (rect.IsEmpty)
            return BRect.Empty;

        double width = Math.Max(0, rect.Width + (amount * 2));
        double height = Math.Max(0, rect.Height + (amount * 2));
        return new BRect(rect.Left - amount, rect.Top - amount, width, height);
    }

    public static BRect Inset(BRect rect, double amount) => Expand(rect, -amount);

    public static BRect ScaleAroundCenter(BRect rect, double scale)
    {
        if (rect.IsEmpty || !double.IsFinite(scale) || Math.Abs(scale - 1.0) < 1e-6)
            return rect;

        double width = Math.Max(0, rect.Width * scale);
        double height = Math.Max(0, rect.Height * scale);
        double left = rect.Left + ((rect.Width - width) * 0.5);
        double top = rect.Top + ((rect.Height - height) * 0.5);
        return new BRect(left, top, width, height);
    }

    public static double ResolveRadius(BRect rect, double radius, double pillThreshold = 999)
    {
        double max = Math.Max(0, Math.Min(rect.Width, rect.Height) * 0.5);
        if (radius >= pillThreshold)
            return max;
        return Math.Clamp(radius, 0, max);
    }

    public static void FillRounded(BRenderList renderList, BRect rect, BColor color, double radius)
    {
        ArgumentNullException.ThrowIfNull(renderList);
        if (rect.IsEmpty || color.IsEmpty || color.A == 0)
            return;

        double resolved = ResolveRadius(rect, radius);
        renderList.FillRoundedRect(rect, color, resolved, resolved);
    }

    public static void StrokeRounded(BRenderList renderList, BRect rect, BColor color, double radius, double thickness = 1.5)
    {
        ArgumentNullException.ThrowIfNull(renderList);
        if (rect.IsEmpty || color.IsEmpty || color.A == 0 || thickness <= 0)
            return;

        double resolved = ResolveRadius(rect, radius);
        renderList.StrokeRoundedRect(rect, color, resolved, resolved, thickness);
    }

    /// <summary>
    /// Draws a prominent ten-foot outer focus halo around <paramref name="bounds"/>.
    /// </summary>
    public static void DrawFocusHalo(
        BRenderList renderList,
        BRect bounds,
        double radius,
        StageThemeTokens theme,
        BColor? backdropHint = null)
    {
        ArgumentNullException.ThrowIfNull(renderList);
        ArgumentNullException.ThrowIfNull(theme);
        if (bounds.IsEmpty)
            return;

        double offset = Math.Max(0, theme.FocusHaloOffset);
        double thickness = Math.Max(1, theme.FocusHaloThickness);
        BRect haloRect = Expand(bounds, offset);
        double haloRadius = radius >= theme.PillRadius
            ? theme.PillRadius
            : Math.Max(0, radius + offset);

        BColor haloColor = theme.FocusHalo;
        if (backdropHint is { A: 255 } solidBackdrop &&
            StageContrast.Ratio(haloColor, solidBackdrop) < StageContrast.AaLargeOrUi)
        {
            haloColor = theme.Text;
        }

        StrokeRounded(renderList, haloRect, haloColor, haloRadius, thickness);
    }

    public static BTextRun CreateCenteredRun(string text, BFontStyle font, BColor color)
    {
        BTextVerticalMetrics metrics = BTextMeasurer.GetVerticalMetrics(font);
        double lineHeight = BTextMeasurer.GetLineHeight(font);
        double baseline = ((lineHeight - metrics.Ascent - metrics.Descent) * 0.5) + metrics.Ascent;
        return new BTextRun(text, font, color) { Baseline = baseline };
    }

    public static void DrawText(
        BRenderList renderList,
        string text,
        BFontStyle font,
        BColor color,
        BRect box,
        bool centerHorizontally = false,
        bool ellipsis = true)
    {
        ArgumentNullException.ThrowIfNull(renderList);
        if (string.IsNullOrEmpty(text) || box.IsEmpty || color.A == 0)
            return;

        string fitted = ellipsis ? FitTextWithEllipsis(text, font, box.Width) : text;
        if (fitted.Length == 0)
            return;

        BSize measured = BTextMeasurer.Measure(fitted, font).Size;
        double lineHeight = BTextMeasurer.GetLineHeight(font);
        double x = centerHorizontally
            ? box.Left + Math.Max(0, (box.Width - measured.Width) * 0.5)
            : box.Left;
        double y = box.Top + ((box.Height - lineHeight) * 0.5);

        BTextRun run = CreateCenteredRun(fitted, font, color);
        renderList.DrawText(run, new BPoint(x, y));
    }

    /// <summary>
    /// <paramref name="text"/> when it fits <paramref name="maxWidth"/>, and otherwise its longest beginning that fits
    /// with an ellipsis, without the space it may end in. Whole text elements are kept or dropped, so an emoji or a
    /// letter with its accents is never cut in two. Empty when not even the ellipsis fits.
    /// </summary>
    public static string FitTextWithEllipsis(string text, BFontStyle font, double maxWidth)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;
        if (!double.IsFinite(maxWidth) || maxWidth <= 0)
            return maxWidth <= 0 ? string.Empty : text;

        if (BTextMeasurer.Measure(text, font).Size.Width <= maxWidth)
            return text;

        const string Ellipsis = "…";
        if (BTextMeasurer.Measure(Ellipsis, font).Size.Width > maxWidth)
            return string.Empty;

        // The text itself does not fit, so at least its last element goes.
        int[] elementStarts = StringInfo.ParseCombiningCharacters(text);
        int fits = 0;
        int tooLong = elementStarts.Length;
        while (tooLong - fits > 1)
        {
            int middle = (fits + tooLong) / 2;
            string candidate = string.Concat(text.AsSpan(0, elementStarts[middle]), Ellipsis);
            if (BTextMeasurer.Measure(candidate, font).Size.Width <= maxWidth)
                fits = middle;
            else
                tooLong = middle;
        }

        return string.Concat(text.AsSpan(0, elementStarts[fits]).TrimEnd(), Ellipsis);
    }
}
