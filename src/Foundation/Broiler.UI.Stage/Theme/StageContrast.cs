using System;
using Broiler.Graphics.Color;

namespace Broiler.UI.Stage;

/// <summary>
/// WCAG 2.x relative-luminance and contrast-ratio calculations for Stage palettes.
/// </summary>
public static class StageContrast
{
    public const double AaNormalText = 4.5;
    public const double AaLargeOrUi = 3.0;
    public const double AaaNormalText = 7.0;

    public static double RelativeLuminance(BColor color)
    {
        double r = LinearChannel(color.R / 255.0);
        double g = LinearChannel(color.G / 255.0);
        double b = LinearChannel(color.B / 255.0);
        return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
    }

    public static double Ratio(BColor a, BColor b)
    {
        double la = RelativeLuminance(a);
        double lb = RelativeLuminance(b);
        double lighter = Math.Max(la, lb);
        double darker = Math.Min(la, lb);
        return (lighter + 0.05) / (darker + 0.05);
    }

    public static bool Meets(BColor foreground, BColor background, double target = AaNormalText) =>
        Ratio(foreground, background) >= target;

    private static double LinearChannel(double channel) =>
        channel <= 0.04045
            ? channel / 12.92
            : Math.Pow((channel + 0.055) / 1.055, 2.4);
}
