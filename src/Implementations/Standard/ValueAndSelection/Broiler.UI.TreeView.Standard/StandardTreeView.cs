using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;
using Broiler.Graphics.Windowing;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Standard;

namespace Broiler.UI.TreeView.Standard;

/// <summary>
/// The Standard tree.
///
/// It paints the visible rows and nothing else. There is no child element per
/// node, so a 50,000-file solution costs the forty-odd rows on screen rather
/// than 50,000 elements — which is the difference between opening a workspace
/// and waiting for one.
/// </summary>
public sealed class StandardTreeView : UiTreeView, IStandardThemedControl
{
    /// <summary>
    /// How long after a press a second press still counts as a double click.
    /// It matches the window the Standard editors use, so a double click means
    /// the same thing everywhere in a window.
    /// </summary>
    private static readonly TimeSpan DoubleClickWindow = TimeSpan.FromMilliseconds(400);

    private BFontStyle _font = new("sans-serif", 14);
    private double _rowHeight = 20;
    private double _indentWidth = 16;
    private BColor _background = new(0xFF, 0xFF, 0xFF);
    private BColor _foreground = new(0x1F, 0x23, 0x28);
    private BColor _mutedForeground = new(0x6B, 0x72, 0x80);
    private BColor _selection = new(0xB3, 0xD4, 0xFC);
    private BColor? _selectionForeground;
    private BColor? _selectionMutedForeground;
    private BColor _inactiveSelection = new(0xDC, 0xE3, 0xEB);
    private BColor _focusRing = new(0x25, 0x63, 0xEB);
    private BColor _errorColor = new(0xD1, 0x24, 0x2F);
    private BColor _warningColor = new(0xBF, 0x83, 0x00);
    private BColor _informationColor = new(0x0A, 0x6C, 0xBD);
    private bool _highContrast;
    private string _typeAheadBuffer = string.Empty;
    private long _typeAheadTicks;
    private UiTimestamp _lastClickTime;
    private TreeNodeId _lastClickRow = TreeNodeId.None;

    /// <summary>
    /// The bar down the right-hand edge, and the rectangle it leaves the rows.
    ///
    /// A tree that virtualizes has always known how much it was not showing —
    /// Rows.Count against VisibleRowCapacity — and never said so. A pane that
    /// scrolls with no bar on it looks like a pane that ends where the last row
    /// does, which for the Solution Explorer of a real repository is wrong by
    /// thousands of files.
    /// </summary>
    private readonly StandardScrollbars _scrollbars = new();

    /// <summary>
    /// How far the rows are scrolled sideways, and the widest one seen so far.
    ///
    /// The width is a running maximum over the rows that have been rendered,
    /// not a measurement of every row: this control paints the forty rows on
    /// screen rather than the fifty thousand it has, and measuring them all to
    /// size a scrollbar would give back the cost that virtualization is for.
    /// The consequence is that the extent grows as a reader scrolls into wider
    /// rows, which is a bar that settles rather than one that is wrong — and it
    /// is reset whenever the row set changes, so a collapsed subtree does not
    /// leave the bar sized for rows that are no longer there.
    /// </summary>
    private double _horizontalOffset;
    private double _widestRow;
    private int _measuredRowCount = -1;
    private double _wheelRemainder;

    public BFontStyle Font
    {
        get => _font;
        set
        {
            ThrowIfDisposed();
            ArgumentNullException.ThrowIfNull(value);
            if (_font == value)
                return;
            _font = value;
            RecomputeRowHeight();
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public double RowHeight => _rowHeight;

    protected override void OnSecondaryLabelPlacementChanged() => RecomputeRowHeight();

    /// <summary>
    /// A row is two lines tall when the secondary label is placed under the
    /// label, and one when it is beside it.
    ///
    /// Uniform either way, and deliberately: a row that was only two lines tall
    /// when it happened to carry a secondary label would make the height a
    /// function of the data, and the hit test, the scroll offset and the visible
    /// capacity are all one division by a single number.
    /// </summary>
    private void RecomputeRowHeight()
    {
        double line = BTextMeasurer.GetLineHeight(_font);
        _rowHeight = Math.Max(
            1,
            SecondaryLabelPlacement == TreeSecondaryLabelPlacement.BelowLabel
                ? (line * 2) + 6
                : line + 4);
    }

    public void ApplyTheme(StandardThemeTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        _background = tokens.Surface;
        _foreground = tokens.Text;
        _mutedForeground = tokens.TextMuted;
        _selection = tokens.AccentSoft;
        // Rows on the selection keep the ordinary text colors unless the theme gives the selection its own,
        // as a palette built from a system highlight pair does.
        _selectionForeground = tokens.SelectionText == tokens.Text ? null : tokens.SelectionText;
        _selectionMutedForeground = tokens.SelectionTextMuted == tokens.TextMuted ? null : tokens.SelectionTextMuted;
        _inactiveSelection = tokens.SurfaceDisabled;
        _focusRing = tokens.FocusRing;
        _errorColor = tokens.Danger;
        _warningColor = tokens.Warning;
        _informationColor = tokens.Info;

        _scrollbars.ApplyPaint(tokens.ScrollbarTrack, tokens.ScrollbarThumb);

        // A theme that says it is high contrast, or whose surface and text sit
        // at the extremes whatever it is called. There, decorations carry a
        // glyph as well as a colour so a row's state does not depend on hue.
        _highContrast = tokens.IsHighContrast || Math.Abs(Luminance(tokens.Surface) - Luminance(tokens.Text)) > 0.9;
        Invalidate(UiInvalidationKind.Render);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        double width = double.IsFinite(availableSize.Width) && availableSize.Width > 0
            ? Math.Min(PreferredSize.Width, availableSize.Width)
            : PreferredSize.Width;
        double height = double.IsFinite(availableSize.Height) && availableSize.Height > 0
            ? Math.Min(PreferredSize.Height, availableSize.Height)
            : PreferredSize.Height;
        return new BSize(width, height);
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        base.ArrangeCore(finalRect);

        // The row set changed, so what was learnt about how wide the rows are
        // no longer describes them.
        if (_measuredRowCount != Rows.Count)
        {
            _measuredRowCount = Rows.Count;
            _widestRow = 0;
        }

        bool hadHorizontalScrollbar = HasHorizontalScrollbar;
        int fullyVisibleBefore = FullyVisibleRowCapacity;

        // The bars take their thickness before the capacity is worked out, so
        // the count is of rows that fit beside them rather than under them.
        BRect content = _scrollbars.Layout(
            finalRect, new BSize(_widestRow, Rows.Count * _rowHeight));

        VisibleRowCapacity = content.Height <= 0
            ? 0
            : Math.Max(1, (int)Math.Ceiling(content.Height / _rowHeight));

        _horizontalOffset = Math.Clamp(_horizontalOffset, 0, _scrollbars.Horizontal.MaximumOffset);

        // Fewer rows, as after a collapse, or more room for them must not leave
        // rows scrolled away above while there is space for them below.
        FirstVisibleRow = Math.Min(FirstVisibleRow, LastPageStart);

        // How wide a row is shows only once it is drawn, so the sideways bar can
        // appear on top of rows that were just moved into view.
        if (HasHorizontalScrollbar && !hadHorizontalScrollbar)
            UncoverRows(fullyVisibleBefore);
    }

    /// <summary>
    /// Makes up for the room a sideways bar has just taken: a tree that was
    /// scrolled to its end stays there, and the focused row stays in full view.
    /// </summary>
    private void UncoverRows(int fullyVisibleBefore)
    {
        int end = Math.Min(Rows.Count, FirstVisibleRow + fullyVisibleBefore);
        if (FirstVisibleRow > 0 && end == Rows.Count)
        {
            FirstVisibleRow = LastPageStart;
            return;
        }

        for (int row = FirstVisibleRow + FullyVisibleRowCapacity; row < end; row++)
        {
            if (Rows[row].Id == FocusedNode)
            {
                FirstVisibleRow = row - FullyVisibleRowCapacity + 1;
                return;
            }
        }
    }

    // At least one, so that a row brought into view while the tree has no room
    // is the first to show once it has.
    protected override int FullyVisibleRowCapacity =>
        Math.Max(1, (int)((ContentBounds.Height / _rowHeight) + 0.001));

    /// <summary>
    /// The first row of the last page, which shows the last row in full. The
    /// tree scrolls no further, so rows that all fit stay where they are.
    /// </summary>
    private int LastPageStart => Math.Max(0, Rows.Count - FullyVisibleRowCapacity);

    /// <summary>Where the rows go: the control's bounds, less whichever bars are showing.</summary>
    public BRect ContentBounds =>
        _scrollbars.ContentBounds.IsEmpty ? Bounds : _scrollbars.ContentBounds;

    /// <summary>True when there are more rows than fit, so the bar is showing.</summary>
    public bool HasVerticalScrollbar => _scrollbars.Vertical.IsVisible;

    /// <summary>True when a row is wider than the pane, so the bar is showing.</summary>
    public bool HasHorizontalScrollbar => _scrollbars.Horizontal.IsVisible;

    /// <summary>How far the rows are scrolled, in layout units.</summary>
    private BPoint ScrollOffset => new(_horizontalOffset, FirstVisibleRow * _rowHeight);

    protected override void RenderCore(UiRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        BRenderList list = context.RenderList;
        BRect bounds = Bounds;
        list.FillRect(bounds, _background);
        if (DataSource is null || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        IReadOnlyList<TreeRow> rows = Rows;
        int first = Math.Clamp(FirstVisibleRow, 0, Math.Max(0, rows.Count - 1));
        int last = Math.Min(rows.Count - 1, first + VisibleRowCapacity - 1);
        bool focused = Session?.FocusedElement == this;

        BRect content = ContentBounds;
        list.PushClip(content);
        try
        {
            for (int i = first; i <= last; i++)
                RenderRow(list, rows[i], content, content.Top + ((i - first) * _rowHeight), focused);
        }
        finally
        {
            list.PopClip();
        }

        // Outside the clip, because the bars are beside the rows rather than
        // among them.
        _scrollbars.Render(list, ScrollOffset);
    }

    private void RenderRow(BRenderList list, TreeRow row, BRect bounds, double top, bool viewFocused)
    {
        TreeNodePresentation presentation = DataSource!.GetPresentation(row.Id);

        // Everything in the row moves together with the horizontal offset,
        // including the expander, so a row indented four levels can be read
        // when the pane is narrower than the path that got to it.
        double indent = bounds.Left + 4 + (row.Depth * _indentWidth) - _horizontalOffset;

        // Only a focused view fills its selection with the selection color; an
        // inactive selection is a muted surface the ordinary text reads on.
        bool onSelection = Selection.Contains(row.Id);
        BColor foreground = _foreground;
        BColor mutedForeground = _mutedForeground;
        BColor? decorationColor = null;
        if (onSelection)
        {
            list.FillRect(
                new BRect(bounds.Left, top, bounds.Width, _rowHeight),
                viewFocused ? _selection : _inactiveSelection);
            if (viewFocused)
            {
                foreground = _selectionForeground ?? _foreground;
                mutedForeground = _selectionMutedForeground ?? _mutedForeground;
                decorationColor = _selectionForeground;
            }
        }

        if (FocusedNode == row.Id && viewFocused)
        {
            // A focus ring, not just a selection fill: keyboard focus and
            // selection are different states and can be on different rows.
            list.FillRect(new BRect(bounds.Left, top, bounds.Width, 1), _focusRing);
            list.FillRect(new BRect(bounds.Left, top + _rowHeight - 1, bounds.Width, 1), _focusRing);
        }

        // Everything but the text is aligned to the row's first line rather than
        // to the whole row. On a two-line row the label is the first line, and a
        // triangle or a decoration floating between the two lines would belong
        // to neither of them.
        double firstLine = FirstLineHeight;

        if (row.HasChildren)
        {
            // A triangle drawn as nested rectangles: pointing right when
            // collapsed, down when expanded, so expansion is legible without
            // colour or an icon font.
            double size = Math.Max(4, firstLine / 3);
            double glyphTop = top + ((firstLine - size) / 2);
            if (row.IsExpanded)
            {
                for (double step = 0; step < size / 2; step++)
                    list.FillRect(new BRect(indent + step, glyphTop + step, size - (step * 2), 1), foreground);
            }
            else
            {
                for (double step = 0; step < size / 2; step++)
                    list.FillRect(new BRect(indent + step, glyphTop + step, 1, size - (step * 2)), foreground);
            }
        }

        double textLeft = indent + _indentWidth;
        list.DrawText(StandardControlPaint.TextRun(presentation.Label, _font, foreground), new BPoint(textLeft, top + Math.Max(0, (firstLine - BTextMeasurer.GetLineHeight(_font)) / 2)));

        double advance = BTextMeasurer.MeasureAdvance(presentation.Label, _font);
        if (presentation.SecondaryLabel is { Length: > 0 } secondary)
        {
            if (SecondaryLabelPlacement == TreeSecondaryLabelPlacement.BelowLabel)
            {
                // Its own line, at the label's own left edge, so a column of
                // answers reads down the pane instead of starting wherever the
                // name above it happened to end.
                list.DrawText(
                    StandardControlPaint.TextRun(secondary, _font, mutedForeground),
                    new BPoint(textLeft, top + 2 + BTextMeasurer.GetLineHeight(_font)));
            }
            else
            {
                list.DrawText(
                    StandardControlPaint.TextRun(secondary, _font, mutedForeground),
                    new BPoint(textLeft + advance + 8, top + Math.Max(0, (firstLine - BTextMeasurer.GetLineHeight(_font)) / 2)));
                advance += BTextMeasurer.MeasureAdvance(secondary, _font) + 8;
            }
        }

        RenderDecoration(list, presentation.Decoration, textLeft + advance + 8, top, firstLine, decorationColor);

        // What this row would need to be read in full, learnt while it is being
        // measured to draw anyway. See _widestRow for why it is a running
        // maximum over the rows on screen rather than over all of them.
        double needed = textLeft + advance + 24 + _horizontalOffset - bounds.Left;
        if (needed > _widestRow)
        {
            _widestRow = needed;
            Invalidate(UiInvalidationKind.Arrange);
        }
    }

    /// <summary>
    /// The height of the line the label sits on, which is the whole row unless
    /// the secondary label takes a second line.
    /// </summary>
    private double FirstLineHeight =>
        SecondaryLabelPlacement == TreeSecondaryLabelPlacement.BelowLabel
            ? BTextMeasurer.GetLineHeight(_font) + 2
            : _rowHeight;

    /// <summary>
    /// Draws a row's decoration. On a focused selection whose theme gives selected text a color of its own,
    /// <paramref name="selectionColor"/> is that color and every decoration is drawn in it: the status colors
    /// are chosen for the surface, not for the selection fill, and the glyph or shape still tells the
    /// decorations apart.
    /// </summary>
    private void RenderDecoration(
        BRenderList list, TreeNodeDecoration decoration, double x, double top, double lineHeight, BColor? selectionColor)
    {
        if (decoration == TreeNodeDecoration.None)
            return;

        BColor color = selectionColor ?? decoration switch
        {
            TreeNodeDecoration.Error => _errorColor,
            TreeNodeDecoration.Warning => _warningColor,
            TreeNodeDecoration.Information => _informationColor,
            _ => _foreground,
        };

        // In high contrast the decoration is a character, so it survives a
        // theme that flattens every hue to one of two values.
        if (_highContrast)
        {
            string glyph = decoration switch
            {
                TreeNodeDecoration.Dirty => "*",
                TreeNodeDecoration.Error => "!",
                TreeNodeDecoration.Warning => "?",
                _ => "i",
            };
            list.DrawText(StandardControlPaint.TextRun(glyph, _font, color), new BPoint(x, top + Math.Max(0, (lineHeight - BTextMeasurer.GetLineHeight(_font)) / 2)));
            return;
        }

        double size = Math.Max(4, lineHeight / 3);
        double y = top + ((lineHeight - size) / 2);
        switch (decoration)
        {
            case TreeNodeDecoration.Dirty:
                list.FillRect(new BRect(x, y, size, size), color);
                break;
            case TreeNodeDecoration.Error:
                list.FillRect(new BRect(x, y, size, size), color);
                // The hole shows the fill behind the mark: the selection's when the mark is in the selection
                // color, so the hole still stands out against it.
                list.FillRect(new BRect(x + (size / 3), y + (size / 4), size / 3, size / 2), selectionColor is null ? _background : _selection);
                break;
            case TreeNodeDecoration.Warning:
                for (double step = 0; step < size; step++)
                    list.FillRect(new BRect(x + (size / 2) - (step / 2), y + step, step + 1, 1), color);
                break;
            default:
                list.FillRect(new BRect(x + (size / 3), y, size / 3, size), color);
                break;
        }
    }

    /// <summary>The row under a point, or -1.</summary>
    public int HitTestRow(BPoint point)
    {
        if (_rowHeight <= 0)
            return -1;

        // A point on either bar is on no row. Without this a caller that asks
        // directly — rather than going through the press handler, which offers
        // the bars the point first — would be told the row beside it.
        if (_scrollbars.Vertical.IsVisible && point.X >= _scrollbars.Vertical.TrackBounds.Left)
            return -1;
        if (_scrollbars.Horizontal.IsVisible && point.Y >= _scrollbars.Horizontal.TrackBounds.Top)
            return -1;

        int offset = (int)Math.Floor((point.Y - Bounds.Top) / _rowHeight);
        int index = FirstVisibleRow + offset;
        return index >= 0 && index < Rows.Count ? index : -1;
    }

    protected override bool OnInput(UiInputEvent input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input.Kind switch
        {
            UiInputEventKind.PointerButton => OnPointerButton(input),
            UiInputEventKind.PointerMove => OnPointerMove(input),
            UiInputEventKind.PointerWheel => OnWheel(input),
            UiInputEventKind.KeyboardKey => OnKey(input),
            UiInputEventKind.TextInput => OnTextInput(input),
            _ => false,
        };
    }

    private bool OnPointerButton(UiInputEvent input)
    {
        if (input.MouseButton != MouseButton.Left)
            return false;

        if (input.MouseButtonTransition == MouseButtonTransition.Up)
        {
            if (!_scrollbars.IsDragging)
                return false;

            _scrollbars.EndDrag();
            Session?.ReleaseInputCapture(this);
            return true;
        }

        if (input.MouseButtonTransition != MouseButtonTransition.Down)
            return false;

        // Before the rows, so a press on the bar scrolls rather than selecting
        // whatever row happens to be beside it.
        if (_scrollbars.TryPress(input.Position, ScrollOffset, out BPoint pressed))
        {
            ScrollTo(pressed);
            if (_scrollbars.IsDragging)
                Session?.CaptureInput(this);
            return true;
        }

        int index = HitTestRow(input.Position);
        if (index < 0)
            return false;

        TreeRow row = Rows[index];

        // Clicking the expander toggles without changing the selection, which
        // is what lets a user explore the tree without losing their place. The
        // horizontal offset is subtracted because the expander is drawn with
        // the row rather than pinned to the pane.
        double expanderLeft = Bounds.Left + 4 + (row.Depth * _indentWidth) - _horizontalOffset;
        if (row.HasChildren && input.Position.X >= expanderLeft &&
            input.Position.X < expanderLeft + _indentWidth)
        {
            ToggleExpansion(row.Id);
            return true;
        }

        // A double click consumes the pair, so a third press starts a fresh
        // one. Without that, click-click-click on a file opens it twice.
        bool activate = IsDoubleClick(row.Id);
        _lastClickTime = Session?.Clock.Now ?? default;
        _lastClickRow = activate ? TreeNodeId.None : row.Id;

        bool extend = input.KeyModifiers.HasFlag(KeyboardModifierState.Control) &&
            SelectionMode == TreeSelectionMode.Extended;
        if (extend)
        {
            var next = new List<TreeNodeId>(Selection);
            if (!next.Remove(row.Id))
                next.Add(row.Id);
            SetSelection(next);
        }
        else
        {
            SetSelection([row.Id]);
        }

        // The second click opens what the first one selected. Without it the
        // mouse could select a row but never activate one — Enter was the only
        // route to NodeActivated, so a user who clicked a file in the explorer
        // saw nothing happen at all.
        if (activate)
        {
            // A row with children expands rather than opens, which is what
            // every file tree does and the only thing a folder can offer. It is
            // still announced as activated, so a host that has something else
            // to do with a folder gets the chance.
            if (row.HasChildren)
                ToggleExpansion(row.Id);

            ActivateNode(row.Id);
        }

        return true;
    }

    /// <summary>
    /// Whether this press completes a double click on <paramref name="row"/>.
    ///
    /// The second press must land on the same row rather than merely near the
    /// first, which is the editors' rule. A row is the thing being clicked, so
    /// a press that drifts along one is still on it, and a press that lands on
    /// the neighbour is not — however few pixels it moved.
    /// </summary>
    private bool IsDoubleClick(TreeNodeId row)
    {
        if (Session is null || row.IsNone || row != _lastClickRow)
            return false;

        TimeSpan delta = Session.Clock.Now.Elapsed - _lastClickTime.Elapsed;
        return delta >= TimeSpan.Zero && delta <= DoubleClickWindow;
    }

    private bool OnPointerMove(UiInputEvent input)
    {
        if (!_scrollbars.TryDrag(input.Position, ScrollOffset, out BPoint dragged))
            return false;

        ScrollTo(dragged);
        return true;
    }

    /// <summary>
    /// Applies a scroll offset. The vertical half is put back into rows, which
    /// is the only unit this tree scrolls in vertically: a bar that left it half
    /// way down a row would draw every row half out of its own rectangle, and
    /// the hit test divides by a whole one. The end of the bar is the last page,
    /// which rounding could miss by a row. Sideways there is no such unit, so
    /// the offset is taken as it comes.
    /// </summary>
    private void ScrollTo(BPoint offset)
    {
        _horizontalOffset = Math.Clamp(offset.X, 0, _scrollbars.Horizontal.MaximumOffset);

        // Scrolling sideways leaves the rows alone.
        if (_rowHeight > 0 && offset.Y != ScrollOffset.Y)
        {
            FirstVisibleRow = offset.Y >= _scrollbars.Vertical.MaximumOffset
                ? LastPageStart
                : (int)Math.Round(offset.Y / _rowHeight);
        }

        Invalidate(UiInvalidationKind.Render);
    }

    /// <summary>
    /// The wheel scrolls rows, and sideways with Shift held or on a wheel that
    /// tilts — the convention every editor and browser shares, and the only way
    /// to reach a wide row on a mouse that has one wheel. Where the rows cannot
    /// move any further, the wheel is left to a view around the tree.
    /// </summary>
    private bool OnWheel(UiInputEvent input)
    {
        // Shift turns the wheel sideways, whether it arrives as a vertical notch
        // or as one a host has already turned (Broiler.Hosting.Windows keeps
        // Shift and the vertical sign); only a horizontal notch without Shift is
        // a wheel that tilts.
        bool shift = input.KeyModifiers.HasFlag(KeyboardModifierState.Shift);
        bool tilted = input.WheelAxis == MouseWheelAxis.Horizontal && !shift;

        if (shift || tilted)
        {
            if (!_scrollbars.Horizontal.IsVisible)
                return false;

            // Against the notch, like the vertical case: a positive notch
            // scrolls the content towards its start.
            double moved = input.WheelDeltaNotches * _indentWidth * 3;
            if (moved == 0)
                return false;

            // A wheel tilted right scrolls right; a wheel turned up with shift
            // scrolls left, which is the same sign the vertical axis uses.
            double next = tilted
                ? _horizontalOffset + moved
                : _horizontalOffset - moved;

            ScrollTo(new BPoint(next, ScrollOffset.Y));
            return true;
        }

        double turned = input.WheelDeltaNotches * 3;
        int end = LastPageStart;
        bool canMove = turned > 0 ? FirstVisibleRow > 0 : turned < 0 && FirstVisibleRow < end;
        if (!canMove)
            return false;

        // Three rows a notch. A precision touchpad reports fractions of one,
        // which gather until they make a row.
        _wheelRemainder += turned;
        int rows = (int)_wheelRemainder;
        _wheelRemainder -= rows;
        FirstVisibleRow = Math.Min(FirstVisibleRow - rows, end);
        return true;
    }

    private bool OnKey(UiInputEvent input)
    {
        if (input.KeyTransition != KeyboardKeyTransition.Down)
            return false;

        bool shift = input.KeyModifiers.HasFlag(KeyboardModifierState.Shift);
        TreeRow? focusedRow = FindFocusedRow();

        if (IsKey(input, BVirtualKey.Down, "Down"))
            return MoveFocus(1, shift);
        if (IsKey(input, BVirtualKey.Up, "Up"))
            return MoveFocus(-1, shift);
        if (IsKey(input, BVirtualKey.Home, "Home"))
            return MoveFocusToFirst();
        if (IsKey(input, BVirtualKey.End, "End"))
            return MoveFocusToLast();
        if (IsKey(input, BVirtualKey.PageDown, "PageDown"))
            return MoveFocus(Math.Max(1, FullyVisibleRowCapacity - 1), shift);
        if (IsKey(input, BVirtualKey.PageUp, "PageUp"))
            return MoveFocus(-Math.Max(1, FullyVisibleRowCapacity - 1), shift);

        if (IsKey(input, BVirtualKey.Right, "Right"))
        {
            // Right opens a closed node, then steps into it — the
            // conventional behaviour, and the one that makes a tree
            // navigable with two keys.
            if (focusedRow is { HasChildren: true, IsExpanded: false })
                return Expand(focusedRow.Value.Id);
            return MoveFocus(1, shift);
        }

        if (IsKey(input, BVirtualKey.Left, "Left"))
        {
            if (focusedRow is { IsExpanded: true })
                return Collapse(focusedRow.Value.Id);
            return MoveFocusToParent();
        }

        if (IsKey(input, BVirtualKey.Enter, "Enter"))
        {
            ActivateFocused();
            return true;
        }

        return false;
    }

    // Hosts name an arrow key "ArrowDown" or "Down", or give its code alone.
    private static bool IsKey(UiInputEvent input, int nativeKeyCode, string name) =>
        input.NativeKeyCode == nativeKeyCode ||
        string.Equals(input.KeyName, name, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(input.KeyName, "Arrow" + name, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(input.KeyName, "VirtualKey:" + nativeKeyCode.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private bool OnTextInput(UiInputEvent input)
    {
        if (string.IsNullOrEmpty(input.Text) || char.IsControl(input.Text[0]))
            return false;

        // Type-ahead accumulates while the user keeps typing and resets after a
        // pause, so "re" finds Report rather than jumping to R then E.
        long now = Environment.TickCount64;
        _typeAheadBuffer = now - _typeAheadTicks > 800 ? input.Text : _typeAheadBuffer + input.Text;
        _typeAheadTicks = now;
        return TypeAhead(_typeAheadBuffer);
    }

    private bool MoveFocusToParent()
    {
        IReadOnlyList<TreeRow> rows = Rows;
        int index = IndexOfFocused();
        if (index <= 0)
            return false;

        int depth = rows[index].Depth;
        for (int i = index - 1; i >= 0; i--)
        {
            if (rows[i].Depth < depth)
                return MoveFocus(i - index, extendSelection: false);
        }

        return false;
    }

    private TreeRow? FindFocusedRow()
    {
        int index = IndexOfFocused();
        return index < 0 ? null : Rows[index];
    }

    private int IndexOfFocused()
    {
        IReadOnlyList<TreeRow> rows = Rows;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Id == FocusedNode)
                return i;
        }

        return -1;
    }

    private static double Luminance(BColor color) =>
        ((0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B)) / 255.0;
}
