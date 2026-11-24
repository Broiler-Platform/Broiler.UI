using System;
using Broiler.Graphics.Geometry;

namespace Broiler.UI;

/// <summary>
/// Safe-area insets inside a host viewport (such as TV overscan action-safe margins, display cutouts, or system bars).
/// </summary>
public readonly record struct UiViewportInsets(double Left, double Top, double Right, double Bottom)
{
    public static UiViewportInsets Empty => default;

    public static UiViewportInsets Uniform(double inset) => new(
        Math.Max(0, inset),
        Math.Max(0, inset),
        Math.Max(0, inset),
        Math.Max(0, inset));

    public double Horizontal => Math.Max(0, Left) + Math.Max(0, Right);

    public double Vertical => Math.Max(0, Top) + Math.Max(0, Bottom);

    public bool IsEmpty => Left <= 0 && Top <= 0 && Right <= 0 && Bottom <= 0;

    public BRect Deflate(BRect bounds)
    {
        if (bounds.IsEmpty)
            return BRect.Empty;

        double left = bounds.Left + Math.Max(0, Left);
        double top = bounds.Top + Math.Max(0, Top);
        double width = Math.Max(0, bounds.Width - Horizontal);
        double height = Math.Max(0, bounds.Height - Vertical);
        return new BRect(left, top, width, height);
    }
}

/// <summary>
/// Optional host capability publishing safe-area or overscan insets for the viewport.
/// </summary>
public interface IUiViewportInsetsHost
{
    UiViewportInsets ViewportInsets { get; }

    event EventHandler? ViewportInsetsChanged
    {
        add { }
        remove { }
    }
}
