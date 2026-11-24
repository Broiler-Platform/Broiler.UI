using System;
using System.Collections.Generic;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.TileGrid.Stage;

/// <summary>
/// Virtualized ten-foot 2D media tile grid and horizontal shelf with responsive columns, focus-halo zoom,
/// peek-padded <see cref="StageScrollCamera"/> scrolling, and seamless boundary pass-through to adjacent UI rails.
/// </summary>
public sealed class StageTileGrid : UiTileGrid, IStageThemedControl
{
    private const double OuterPadding = 12;
    private int _columns = 1;

    public int Columns => _columns;

    public event EventHandler? ViewportWindowChanged;

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    }

    public override (int First, int LastExclusive) GetVisibleIndexRange()
    {
        if (Items.Count == 0 || Bounds.IsEmpty)
            return (0, 0);

        if (Orientation == UiTileLayoutOrientation.HorizontalShelf)
        {
            double strideX = TileSize.Width + TileGap;
            int firstCol = Math.Max(0, (int)Math.Floor(ScrollOffset / Math.Max(1, strideX)));
            int lastCol = Math.Min(Items.Count, (int)Math.Ceiling((ScrollOffset + Bounds.Width) / Math.Max(1, strideX)) + 1);
            return (firstCol, lastCol);
        }

        double strideY = TileSize.Height + TileGap;
        int firstRow = Math.Max(0, (int)Math.Floor(ScrollOffset / Math.Max(1, strideY)));
        int lastRow = (int)Math.Ceiling((ScrollOffset + Bounds.Height) / Math.Max(1, strideY)) + 1;
        int first = Math.Min(Items.Count, firstRow * _columns);
        int last = Math.Min(Items.Count, lastRow * _columns);
        return (first, last);
    }

    public override void ScrollIntoView(int index)
    {
        ThrowIfDisposed();
        if ((uint)index >= (uint)Items.Count || Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        if (Orientation == UiTileLayoutOrientation.HorizontalShelf)
        {
            double strideX = TileSize.Width + TileGap;
            double itemStart = OuterPadding + (index * strideX);
            double next = StageScrollCamera.ComputeNextOffset(
                ScrollOffset,
                Bounds.Width,
                ContentExtent,
                itemStart,
                TileSize.Width,
                theme.PeekPadding);
            SetClampedOffset(next);
            return;
        }

        int row = index / _columns;
        double strideY = TileSize.Height + TileGap;
        double rowStart = OuterPadding + (row * strideY);
        double nextY = StageScrollCamera.ComputeNextOffset(
            ScrollOffset,
            Bounds.Height,
            ContentExtent,
            rowStart,
            TileSize.Height,
            theme.PeekPadding);
        SetClampedOffset(nextY);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        double w = double.IsFinite(availableSize.Width) ? availableSize.Width : 960;
        double h = Orientation == UiTileLayoutOrientation.HorizontalShelf
            ? TileSize.Height + (OuterPadding * 2)
            : (double.IsFinite(availableSize.Height) ? availableSize.Height : 540);
        return new BSize(w, h);
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        if (Orientation == UiTileLayoutOrientation.HorizontalShelf)
        {
            _columns = Math.Max(1, Items.Count);
        }
        else
        {
            double innerW = Math.Max(0, finalRect.Width - (OuterPadding * 2));
            _columns = Math.Max(1, (int)Math.Floor((innerW + TileGap) / Math.Max(1, TileSize.Width + TileGap)));
        }

        SetClampedOffset(ScrollOffset);
    }

    protected override IReadOnlyList<UiSemanticNode> CreateVisibleTileSemanticNodes()
    {
        var (first, last) = GetVisibleIndexRange();
        if (last <= first)
            return [];

        var nodes = new List<UiSemanticNode>(last - first);
        for (int i = first; i < last; i++)
        {
            UiTileItem item = Items[i];
            BRect tile = GetTileBounds(i);
            UiSemanticState state = UiSemanticState.Visible | UiSemanticState.Enabled;
            if (i == SelectedIndex)
            {
                state |= UiSemanticState.Selected;
                if (IsFocused)
                    state |= UiSemanticState.Focused;
            }

            nodes.Add(new UiSemanticNode(
                UiSemanticRole.ListItem,
                item.Title,
                tile,
                state,
                [])
            {
                Description = item.Subtitle ?? item.BadgeText,
            });
        }

        return nodes;
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        bool gridFocused = IsFocused && (Session?.IsFocusVisible ?? true);

        context.RenderList.PushClip(Bounds);

        if (Items.Count == 0)
        {
            StageControlPaint.DrawText(
                context.RenderList,
                EmptyStateText,
                theme.FontSubtitle,
                theme.TextMuted,
                StageControlPaint.Inset(Bounds, 32),
                centerHorizontally: true);
            context.RenderList.PopClip();
            return;
        }

        var (first, last) = GetVisibleIndexRange();
        int focusedTile = gridFocused ? SelectedIndex : -1;

        for (int i = first; i < last; i++)
        {
            if (i == focusedTile)
                continue;
            RenderTile(context, i, focused: false, selected: i == SelectedIndex, theme);
        }

        // Draw the focused tile last so its focus zoom and outer halo sit cleanly above neighbors.
        if (focusedTile >= first && focusedTile < last)
            RenderTile(context, focusedTile, focused: true, selected: true, theme);

        context.RenderList.PopClip();
    }

    private void RenderTile(UiRenderContext context, int index, bool focused, bool selected, StageThemeTokens theme)
    {
        UiTileItem item = Items[index];
        BRect baseRect = GetTileBounds(index);
        BRect visual = focused
            ? StageControlPaint.ScaleAroundCenter(baseRect, theme.EffectiveFocusScale)
            : baseRect;

        BColor fill = focused ? theme.SurfaceElevated : (selected ? theme.AccentSoft : theme.Surface);
        BColor stroke = focused ? theme.BorderStrong : (selected ? theme.AccentText : theme.Border);
        StageControlPaint.FillRounded(context.RenderList, visual, fill, theme.CardRadius);
        StageControlPaint.StrokeRounded(context.RenderList, visual, stroke, theme.CardRadius, 1.5);

        double footerH = string.IsNullOrEmpty(item.Subtitle) ? 48 : 68;
        double artH = Math.Max(36, visual.Height - footerH - 16);
        BRect artBox = new(visual.Left + 10, visual.Top + 10, Math.Max(0, visual.Width - 20), artH);
        StageControlPaint.FillRounded(context.RenderList, artBox, theme.Backdrop, Math.Max(4, theme.CardRadius - 4));

        if (item.Artwork.IsValid && !item.Artwork.PixelSize.IsEmpty)
        {
            BRect src = new(0, 0, item.Artwork.PixelSize.Width, item.Artwork.PixelSize.Height);
            double scale = Math.Min(artBox.Width / src.Width, artBox.Height / src.Height);
            double dw = src.Width * scale;
            double dh = src.Height * scale;
            BRect dst = new(artBox.Left + ((artBox.Width - dw) * 0.5), artBox.Top + ((artBox.Height - dh) * 0.5), dw, dh);
            context.RenderList.PushClip(artBox);
            context.RenderList.DrawImage(item.Artwork, src, dst);
            context.RenderList.PopClip();
        }
        else
        {
            double glyphSize = Math.Min(44, Math.Min(artBox.Width, artBox.Height) * 0.44);
            BRect glyphRect = new(
                artBox.Left + ((artBox.Width - glyphSize) * 0.5),
                artBox.Top + ((artBox.Height - glyphSize) * 0.5),
                glyphSize,
                glyphSize);
            BColor glyphColor = focused || selected ? theme.AccentText : theme.TextMuted;
            switch (item.Kind)
            {
                case UiTileKind.Folder:
                    StageGlyphs.DrawFolder(context.RenderList, glyphRect, glyphColor);
                    break;
                case UiTileKind.Audio:
                    StageGlyphs.DrawAudioWave(context.RenderList, glyphRect, glyphColor);
                    break;
                default:
                    StageGlyphs.DrawPlay(context.RenderList, glyphRect, glyphColor);
                    break;
            }
        }

        if (!string.IsNullOrWhiteSpace(item.BadgeText))
        {
            BSize badgeSize = BTextMeasurer.Measure(item.BadgeText, theme.FontCaption).Size;
            double bw = Math.Min(artBox.Width - 12, badgeSize.Width + 16);
            BRect badgeRect = new(artBox.Right - bw - 6, artBox.Top + 6, bw, 24);
            StageControlPaint.FillRounded(context.RenderList, badgeRect, theme.ScrimBottom, theme.PillRadius);
            StageControlPaint.DrawText(context.RenderList, item.BadgeText, theme.FontCaption, theme.Text, badgeRect, centerHorizontally: true);
        }

        if (item.ResumeProgress > 0)
        {
            double clamped = Math.Clamp(item.ResumeProgress, 0, 1);
            BRect track = new(artBox.Left + 6, artBox.Bottom - 7, Math.Max(0, artBox.Width - 12), 4);
            StageControlPaint.FillRounded(context.RenderList, track, theme.Border, theme.PillRadius);
            StageControlPaint.FillRounded(
                context.RenderList,
                new BRect(track.Left, track.Top, track.Width * clamped, track.Height),
                theme.Accent,
                theme.PillRadius);
        }

        double textLeft = visual.Left + 14;
        double textW = Math.Max(0, visual.Width - 28);
        if (!string.IsNullOrEmpty(item.Subtitle))
        {
            StageControlPaint.DrawText(context.RenderList, item.Title, theme.FontBody, theme.Text, new BRect(textLeft, artBox.Bottom + 4, textW, 28));
            StageControlPaint.DrawText(context.RenderList, item.Subtitle, theme.FontCaption, theme.TextMuted, new BRect(textLeft, artBox.Bottom + 32, textW, 22));
        }
        else
        {
            StageControlPaint.DrawText(
                context.RenderList,
                item.Title,
                theme.FontBody,
                theme.Text,
                new BRect(textLeft, artBox.Bottom + 4, textW, visual.Bottom - artBox.Bottom - 8));
        }

        if (focused)
            StageControlPaint.DrawFocusHalo(context.RenderList, visual, theme.CardRadius, theme);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action))
        {
            if (Items.Count == 0)
                return false;

            int current = Math.Max(0, SelectedIndex);
            switch (action)
            {
                case UiNavigationAction.Right:
                    if (current + 1 < Items.Count)
                    {
                        SelectIndex(current + 1);
                        return true;
                    }
                    return false;

                case UiNavigationAction.Left:
                    if (Orientation == UiTileLayoutOrientation.HorizontalShelf || current % _columns > 0)
                    {
                        if (current > 0)
                        {
                            SelectIndex(current - 1);
                            return true;
                        }
                    }
                    return false;

                case UiNavigationAction.Down:
                    if (Orientation == UiTileLayoutOrientation.HorizontalShelf)
                        return false;
                    if (current + _columns < Items.Count)
                    {
                        SelectIndex(current + _columns);
                        return true;
                    }
                    int currentRow = current / _columns;
                    int lastRow = (Items.Count - 1) / _columns;
                    if (currentRow < lastRow)
                    {
                        SelectIndex(Items.Count - 1);
                        return true;
                    }
                    return false;

                case UiNavigationAction.Up:
                    if (Orientation == UiTileLayoutOrientation.HorizontalShelf)
                        return false;
                    if (current - _columns >= 0)
                    {
                        SelectIndex(current - _columns);
                        return true;
                    }
                    // On top row: let StageSpatialNavigator move focus up to the Stage header actions!
                    return false;

                case UiNavigationAction.Select:
                    return ActivateIndex(current);
            }
        }

        if (input.Kind == UiInputEventKind.PointerWheel && input.WheelDeltaNotches != 0)
        {
            double step = (Orientation == UiTileLayoutOrientation.HorizontalShelf ? TileSize.Width : TileSize.Height) * 0.65;
            SetClampedOffset(ScrollOffset - (input.WheelDeltaNotches * step));
            return true;
        }

        if (input.Kind == UiInputEventKind.PointerButton &&
            input.MouseButton == MouseButton.Left &&
            input.MouseButtonTransition == MouseButtonTransition.Down &&
            Bounds.Contains(input.Position))
        {
            Focus();
            var (first, last) = GetVisibleIndexRange();
            for (int i = first; i < last; i++)
            {
                if (GetTileBounds(i).Contains(input.Position))
                {
                    ActivateIndex(i);
                    return true;
                }
            }
            return true;
        }

        return base.OnInput(input);
    }

    public BRect GetTileBounds(int index)
    {
        if ((uint)index >= (uint)Items.Count || Bounds.IsEmpty)
            return BRect.Empty;

        if (Orientation == UiTileLayoutOrientation.HorizontalShelf)
        {
            double strideX = TileSize.Width + TileGap;
            double x = Bounds.Left + OuterPadding + (index * strideX) - ScrollOffset;
            double y = Bounds.Top + ((Bounds.Height - TileSize.Height) * 0.5);
            return new BRect(x, y, TileSize.Width, TileSize.Height);
        }

        double innerW = Math.Max(0, Bounds.Width - (OuterPadding * 2));
        double cellW = _columns == 1
            ? Math.Min(innerW, TileSize.Width)
            : Math.Max(TileSize.Width, (innerW - (TileGap * (_columns - 1))) / _columns);

        int col = index % _columns;
        int row = index / _columns;
        double tileX = Bounds.Left + OuterPadding + (col * (cellW + TileGap));
        double tileY = Bounds.Top + OuterPadding + (row * (TileSize.Height + TileGap)) - ScrollOffset;
        return new BRect(tileX, tileY, cellW, TileSize.Height);
    }

    private double ContentExtent
    {
        get
        {
            if (Items.Count == 0)
                return 0;
            if (Orientation == UiTileLayoutOrientation.HorizontalShelf)
                return (OuterPadding * 2) + (Items.Count * TileSize.Width) + (Math.Max(0, Items.Count - 1) * TileGap);

            int rows = (Items.Count + _columns - 1) / _columns;
            return (OuterPadding * 2) + (rows * TileSize.Height) + (Math.Max(0, rows - 1) * TileGap);
        }
    }

    private void SetClampedOffset(double target)
    {
        double viewport = Orientation == UiTileLayoutOrientation.HorizontalShelf ? Bounds.Width : Bounds.Height;
        double max = Math.Max(0, ContentExtent - Math.Max(0, viewport));
        double clamped = Math.Clamp(target, 0, max);
        if (!ScrollOffset.Equals(clamped))
        {
            ScrollOffset = clamped;
            ViewportWindowChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

public sealed class StageTileGridFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiTileGrid);

    public UiElement Create(UiElementFactoryContext context) => new StageTileGrid();
}
