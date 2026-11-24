using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;

namespace Broiler.UI.Stage;

/// <summary>
/// Platform-neutral vector glyph painters for ten-foot media transport, navigation, and placeholder cards.
/// </summary>
public static class StageGlyphs
{
    public static void DrawPlay(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        double padX = box.Width * 0.20;
        double padY = box.Height * 0.14;
        renderList.FillTriangle(
            new BPoint(box.Left + padX, box.Top + padY),
            new BPoint(box.Right - (padX * 0.65), box.Top + (box.Height * 0.5)),
            new BPoint(box.Left + padX, box.Bottom - padY),
            color);
    }

    public static void DrawPause(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        double barW = box.Width * 0.24;
        double padY = box.Height * 0.16;
        double h = box.Height - (padY * 2);
        StageControlPaint.FillRounded(renderList, new BRect(box.Left + (box.Width * 0.18), box.Top + padY, barW, h), color, 2);
        StageControlPaint.FillRounded(renderList, new BRect(box.Right - (box.Width * 0.18) - barW, box.Top + padY, barW, h), color, 2);
    }

    public static void DrawStop(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        BRect inner = StageControlPaint.Inset(box, box.Width * 0.20);
        StageControlPaint.FillRounded(renderList, inner, color, 3);
    }

    public static void DrawPrevious(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        double padY = box.Height * 0.18;
        double barW = box.Width * 0.14;
        renderList.FillRect(new BRect(box.Left + (box.Width * 0.16), box.Top + padY, barW, box.Height - (padY * 2)), color);
        renderList.FillTriangle(
            new BPoint(box.Right - (box.Width * 0.14), box.Top + padY),
            new BPoint(box.Left + (box.Width * 0.34), box.Top + (box.Height * 0.5)),
            new BPoint(box.Right - (box.Width * 0.14), box.Bottom - padY),
            color);
    }

    public static void DrawNext(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        double padY = box.Height * 0.18;
        double barW = box.Width * 0.14;
        renderList.FillTriangle(
            new BPoint(box.Left + (box.Width * 0.14), box.Top + padY),
            new BPoint(box.Right - (box.Width * 0.34), box.Top + (box.Height * 0.5)),
            new BPoint(box.Left + (box.Width * 0.14), box.Bottom - padY),
            color);
        renderList.FillRect(new BRect(box.Right - (box.Width * 0.16) - barW, box.Top + padY, barW, box.Height - (padY * 2)), color);
    }

    public static void DrawVolume(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        double cy = box.Top + (box.Height * 0.5);
        renderList.FillRect(new BRect(box.Left + (box.Width * 0.14), cy - (box.Height * 0.16), box.Width * 0.20, box.Height * 0.32), color);
        renderList.FillTriangle(
            new BPoint(box.Left + (box.Width * 0.28), cy),
            new BPoint(box.Left + (box.Width * 0.58), box.Top + (box.Height * 0.16)),
            new BPoint(box.Left + (box.Width * 0.58), box.Bottom - (box.Height * 0.16)),
            color);
        renderList.FillRect(new BRect(box.Left + (box.Width * 0.68), cy - (box.Height * 0.18), 2.2, box.Height * 0.36), color);
        renderList.FillRect(new BRect(box.Left + (box.Width * 0.80), cy - (box.Height * 0.30), 2.2, box.Height * 0.60), color);
    }

    public static void DrawMuted(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        double cy = box.Top + (box.Height * 0.5);
        renderList.FillRect(new BRect(box.Left + (box.Width * 0.14), cy - (box.Height * 0.16), box.Width * 0.20, box.Height * 0.32), color);
        renderList.FillTriangle(
            new BPoint(box.Left + (box.Width * 0.28), cy),
            new BPoint(box.Left + (box.Width * 0.58), box.Top + (box.Height * 0.16)),
            new BPoint(box.Left + (box.Width * 0.58), box.Bottom - (box.Height * 0.16)),
            color);
        renderList.FillRect(new BRect(box.Left + (box.Width * 0.68), cy - 1.5, box.Width * 0.20, 3.0), color);
    }

    public static void DrawFullscreen(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        BRect inner = StageControlPaint.Inset(box, box.Width * 0.16);
        double arm = inner.Width * 0.32;
        double t = 2.2;
        // Four corner brackets
        renderList.FillRect(new BRect(inner.Left, inner.Top, arm, t), color);
        renderList.FillRect(new BRect(inner.Left, inner.Top, t, arm), color);
        renderList.FillRect(new BRect(inner.Right - arm, inner.Top, arm, t), color);
        renderList.FillRect(new BRect(inner.Right - t, inner.Top, t, arm), color);
        renderList.FillRect(new BRect(inner.Left, inner.Bottom - t, arm, t), color);
        renderList.FillRect(new BRect(inner.Left, inner.Bottom - arm, t, arm), color);
        renderList.FillRect(new BRect(inner.Right - arm, inner.Bottom - t, arm, t), color);
        renderList.FillRect(new BRect(inner.Right - t, inner.Bottom - arm, t, arm), color);
    }

    public static void DrawFolder(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        double left = box.Left + (box.Width * 0.10);
        double w = box.Width * 0.80;
        double tabH = box.Height * 0.16;
        double top = box.Top + (box.Height * 0.20);
        double bodyH = box.Height * 0.56;
        StageControlPaint.FillRounded(renderList, new BRect(left, top, w * 0.42, tabH + 4), color, 4);
        StageControlPaint.FillRounded(renderList, new BRect(left, top + tabH, w, bodyH), color, 5);
    }

    public static void DrawAudioWave(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        ReadOnlySpan<double> heights = [0.35, 0.70, 1.0, 0.55, 0.82];
        double gap = box.Width * 0.06;
        double barW = (box.Width - (gap * 4)) / 5.0;
        double cy = box.Top + (box.Height * 0.5);
        for (int i = 0; i < heights.Length; i++)
        {
            double h = box.Height * 0.78 * heights[i];
            double x = box.Left + (i * (barW + gap));
            StageControlPaint.FillRounded(renderList, new BRect(x, cy - (h * 0.5), barW, h), color, barW * 0.5);
        }
    }

    public static void DrawBackArrow(BRenderList renderList, BRect box, BColor color)
    {
        if (box.IsEmpty)
            return;
        double cy = box.Top + (box.Height * 0.5);
        renderList.FillTriangle(
            new BPoint(box.Left + (box.Width * 0.16), cy),
            new BPoint(box.Left + (box.Width * 0.52), box.Top + (box.Height * 0.20)),
            new BPoint(box.Left + (box.Width * 0.52), box.Bottom - (box.Height * 0.20)),
            color);
        renderList.FillRect(new BRect(box.Left + (box.Width * 0.44), cy - 1.5, box.Width * 0.40, 3.0), color);
    }
}
