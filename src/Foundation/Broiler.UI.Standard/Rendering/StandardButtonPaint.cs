using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;

namespace Broiler.UI.Standard;

/// <summary>What the button and the toggle button draw alike on the fill each of them chooses.</summary>
public static class StandardButtonPaint
{
    /// <summary>
    /// Draws what is in the button, in the <paramref name="foreground"/> of its current state: the icon when it has
    /// one, and otherwise its caption, centered.
    /// </summary>
    public static void DrawContent(
        UiRenderContext context,
        BRect bounds,
        string caption,
        BFontStyle font,
        Action<BRenderList, BRect, BColor>? iconPainter,
        double iconExtent,
        BColor foreground)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (iconPainter is not null)
        {
            // The icon replaces the caption rather than joining it: a bar of icon buttons that
            // also drew their text would be neither.
            BRect box = IconBox(bounds, iconExtent);
            if (!box.IsEmpty)
                iconPainter(context.RenderList, box, foreground);
            return;
        }

        if (string.IsNullOrEmpty(caption))
            return;

        BSize textSize = BTextMeasurer.Measure(caption, font).Size;
        double x = bounds.Left + Math.Max(0, (bounds.Width - textSize.Width) / 2);
        double y = bounds.Top + Math.Max(0, (bounds.Height - textSize.Height) / 2);

        // A label wider than the button it names is cut off at the button's own edge rather
        // than painted out across its neighbours: a button in a resizable dialog can end up
        // narrower than the caption it was sized for.
        context.RenderList.PushClip(bounds);
        StandardControlPaint.DrawText(context.RenderList, caption, font, foreground, new BPoint(x, y), context.Host.Scale);
        context.RenderList.PopClip();
    }

    /// <summary>
    /// Draws the ring inside the button's fill while <paramref name="button"/> has the focus, and only under keyboard
    /// navigation: a bar whose buttons ring themselves on click reads as a page of boxes, and the user already knows
    /// which one they clicked. It takes the label's color where its own would not show on the fill (ADR 0032).
    /// </summary>
    public static void DrawFocusRing(
        UiRenderContext context, UiElement button, BColor ring, BColor background, BColor foreground, double cornerRadius)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(button);
        if (!button.IsFocused || !context.Session.IsFocusVisible)
            return;

        StandardControlPaint.StrokeRounded(
            context.RenderList,
            StandardControlPaint.Inset(button.Bounds, 2),
            StandardControlPaint.FocusRingColor(ring, background, foreground),
            Math.Max(0, cornerRadius - 2),
            1);
    }

    /// <summary>The square the icon is drawn in: centered, and never larger than the control it sits in.</summary>
    private static BRect IconBox(BRect bounds, double iconExtent)
    {
        double extent = Math.Min(iconExtent, Math.Min(bounds.Width, bounds.Height));
        if (!(extent > 0))
            return BRect.Empty;

        return new BRect(
            bounds.Left + ((bounds.Width - extent) / 2),
            bounds.Top + ((bounds.Height - extent) / 2),
            extent,
            extent);
    }
}
