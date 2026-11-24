using System;

namespace Broiler.UI.Stage;

/// <summary>
/// Computes scroll offsets that keep focused ten-foot cards and rows within a comfortable viewport window
/// with look-ahead peek padding, avoiding abrupt edge clipping.
/// </summary>
public static class StageScrollCamera
{
    public static double ComputeNextOffset(
        double currentOffset,
        double viewportExtent,
        double contentExtent,
        double itemStart,
        double itemExtent,
        double peekPadding = 96.0)
    {
        double maxOffset = Math.Max(0, contentExtent - Math.Max(0, viewportExtent));
        if (maxOffset <= 0 || viewportExtent <= 0)
            return 0;

        double clampedCurrent = Math.Clamp(currentOffset, 0, maxOffset);
        double padding = Math.Max(0, peekPadding);
        double itemEnd = itemStart + Math.Max(0, itemExtent);

        // If the item plus symmetric peek padding exceeds the viewport, center the item directly.
        if (itemExtent + (padding * 2) >= viewportExtent)
        {
            double centered = itemStart + (itemExtent * 0.5) - (viewportExtent * 0.5);
            return Math.Clamp(centered, 0, maxOffset);
        }

        double visibleStart = clampedCurrent + padding;
        double visibleEnd = clampedCurrent + viewportExtent - padding;

        if (itemStart < visibleStart)
            return Math.Clamp(itemStart - padding, 0, maxOffset);

        if (itemEnd > visibleEnd)
            return Math.Clamp(itemEnd + padding - viewportExtent, 0, maxOffset);

        return clampedCurrent;
    }
}
