using System;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Graphics.Windowing;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Standard;

namespace Broiler.UI.ComboBox.Standard;

public sealed class StandardComboBox : UiComboBox, IStandardThemedControl
{
    public void ApplyTheme(StandardThemeTokens theme)
    {
        // Follow the theme's body font, including a text-scaled theme, unless the application set its own.
        BFontStyle themeFont = StandardThemeFonts.For(theme, StandardTextStyle.Body);
        BFontStyle followed = StandardThemeFonts.Follow(Font, _themeFont, themeFont);
        _themeFont = themeFont;
        if (followed != Font)
        {
            Font = followed;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
        Background = theme.Surface;
        Foreground = theme.Text;
        BorderColor = theme.Border;
        SelectedBackground = theme.AccentSoft;
        // The highlighted item keeps following Foreground unless the theme gives the selection a text color of its own.
        SetSelectedForeground(theme.SelectionText == theme.Text ? null : theme.SelectionText);
        PopupBackground = theme.Surface;
        FocusRing = theme.FocusRing;
    }

    private int _highlightedIndex = -1;
    // The first item the open list shows. It follows the highlight and the wheel, so every item can be reached.
    private int _firstVisibleIndex;
    private double _wheelRemainder;
    private int _openSelectedIndex = -1;
    private UiElement? _focusBeforeOpen;
    private BColor _background = StandardControlPaint.Surface;
    private BColor _foreground = StandardControlPaint.Text;
    private BColor _borderColor = StandardControlPaint.Border;
    private BColor _selectedBackground = StandardControlPaint.AccentSoft;
    private BColor? _selectedForeground;
    private BColor _popupBackground = StandardControlPaint.Surface;
    private BColor _focusRing = StandardControlPaint.Focus;
    private BFontStyle _font = StandardControlPaint.Theme.FontBody;
    private BFontStyle _themeFont = StandardControlPaint.Theme.FontBody;
    private double _itemHeight = DefaultItemHeight;
    private bool _itemHeightExplicit;
    private double _cornerRadius = StandardControlPaint.ControlRadius;

    public BColor Background
    {
        get => _background;
        set
        {
            if (_background == value) return;
            _background = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor Foreground
    {
        get => _foreground;
        set
        {
            if (_foreground == value) return;
            _foreground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor BorderColor
    {
        get => _borderColor;
        set
        {
            if (_borderColor == value) return;
            _borderColor = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor SelectedBackground
    {
        get => _selectedBackground;
        set
        {
            if (_selectedBackground == value) return;
            _selectedBackground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    /// <summary>
    /// The color of the highlighted drop-down item's text, drawn on <see cref="SelectedBackground"/>. Until it
    /// is set it is <see cref="Foreground"/>. <see cref="ApplyTheme"/> sets it to the theme's
    /// <see cref="StandardThemeTokens.SelectionText"/> when that differs from the theme's text color, and
    /// otherwise lets it follow <see cref="Foreground"/> again.
    /// </summary>
    public BColor SelectedForeground
    {
        get => _selectedForeground ?? Foreground;
        set => SetSelectedForeground(value);
    }

    private void SetSelectedForeground(BColor? value)
    {
        if (_selectedForeground == value) return;
        _selectedForeground = value;
        Invalidate(UiInvalidationKind.Render);
    }

    public BColor PopupBackground
    {
        get => _popupBackground;
        set
        {
            if (_popupBackground == value) return;
            _popupBackground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor FocusRing
    {
        get => _focusRing;
        set
        {
            if (_focusRing == value) return;
            _focusRing = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BFontStyle Font
    {
        get => _font;
        set
        {
            if (_font == value) return;
            _font = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    /// <summary>The drop-down row height at the default font.</summary>
    private const double DefaultItemHeight = 28;

    /// <summary>
    /// The height of a drop-down row. Until it is set it follows <see cref="Font"/>: 28 at the default font,
    /// and at a larger font tall enough for the text with the same margin around it. A value the application
    /// sets is kept whatever the font.
    /// </summary>
    public double ItemHeight
    {
        get => _itemHeightExplicit ? _itemHeight : HeightForFont(DefaultItemHeight);
        set
        {
            if (_itemHeight == value && _itemHeightExplicit) return;
            _itemHeight = value;
            _itemHeightExplicit = true;
            Invalidate(UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public double CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (_cornerRadius == value) return;
            _cornerRadius = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BRect PopupBounds { get; private set; } = BRect.Empty;

    public int HighlightedIndex => _highlightedIndex;

    /// <summary>The list, while it is down. It is drawn outside the control and worked outside it too.</summary>
    public override BRect OverlayBounds => IsDropDownOpen ? PopupBounds : BRect.Empty;

    /// <summary>
    /// <see cref="UiComboBox.PreferredSize"/>, except that until the application sets it the box is as tall
    /// as its font needs: the default height at the default font, and the same margin around a larger font,
    /// such as a text-scaled theme's.
    /// </summary>
    protected override BSize MeasureCore(BSize availableSize)
    {
        double height = IsPreferredSizeSet ? PreferredSize.Height : HeightForFont(PreferredSize.Height);
        return new(ClampDesired(PreferredSize.Width, availableSize.Width), ClampDesired(height, availableSize.Height));
    }

    /// <summary>
    /// <paramref name="defaultHeight"/>, or more when <see cref="Font"/> is taller than the default font:
    /// enough for a line of it with the margin <paramref name="defaultHeight"/> leaves around a default line.
    /// </summary>
    private double HeightForFont(double defaultHeight)
    {
        double defaultLine = BTextMeasurer.GetLineHeight(BFontStyle.Default);
        return Math.Max(defaultHeight, Math.Ceiling(BTextMeasurer.GetLineHeight(Font) + Math.Max(0, defaultHeight - defaultLine)));
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        double popupHeight = Math.Min(Items.Count, MaxDropDownItems) * ItemHeight;
        double below = Session is null ? popupHeight : Math.Max(0, Session.Host.ViewportSize.Height - finalRect.Bottom);
        double popupTop = below >= popupHeight || finalRect.Top < popupHeight
            ? finalRect.Bottom
            : Math.Max(0, finalRect.Top - popupHeight);
        PopupBounds = new BRect(finalRect.Left, popupTop, finalRect.Width, popupHeight).Intersect(new BRect(0, 0, Session?.Host.ViewportSize.Width ?? finalRect.Right, Session?.Host.ViewportSize.Height ?? popupTop + popupHeight));
        ScrollTo(_firstVisibleIndex);
    }

    /// <summary>How many items the list has room for: fewer than <see cref="UiComboBox.MaxDropDownItems"/> where the window cuts it short.</summary>
    private int VisibleItemCount => Math.Max(1, (int)(PopupBounds.Height / Math.Max(1, ItemHeight) + 0.001));

    private void ScrollTo(int index)
    {
        index = Math.Clamp(index, 0, Math.Max(0, Items.Count - VisibleItemCount));
        if (_firstVisibleIndex == index)
            return;

        _firstVisibleIndex = index;
        Invalidate(UiInvalidationKind.Render);
    }

    /// <summary>Highlights an item and scrolls the list no further than it takes to show it.</summary>
    private void Highlight(int index)
    {
        _highlightedIndex = index;
        ScrollTo(Math.Min(index, Math.Max(_firstVisibleIndex, index - VisibleItemCount + 1)));
        Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
    }

    /// <summary>
    /// The width of the slot at the right edge that the drop-down arrow is drawn in, at the default font. The
    /// arrow starts <see cref="DefaultArrowInset"/> from the edge, so the text stops 4 DIP before it.
    /// </summary>
    private const double DefaultArrowSlotWidth = 22;

    /// <summary>How far from the right edge the arrow starts, at the default font.</summary>
    private const double DefaultArrowInset = 18;

    /// <summary>
    /// How much the arrow's slot grows with <see cref="Font"/>: a line of it over a default line, never less than 1.
    /// The arrow is a glyph of the font, whose width keeps that ratio, so at twice the text size it is twice as wide;
    /// a slot of fixed width let it run up to the frame. The box's height grows differently: by the extra height of
    /// the line, with the default margin kept (<see cref="HeightForFont"/>).
    /// </summary>
    private double ArrowScale =>
        Math.Max(1, BTextMeasurer.GetLineHeight(Font) / BTextMeasurer.GetLineHeight(BFontStyle.Default));

    protected override void RenderCore(UiRenderContext context)
    {
        StandardControlPaint.FillRounded(context.RenderList, Bounds, IsEnabled ? Background : StandardControlPaint.GetTheme(this).SurfaceDisabled, CornerRadius);
        StandardControlPaint.StrokeRounded(context.RenderList, Bounds, BorderColor, CornerRadius, 1);
        double arrowScale = ArrowScale;
        double textTop = Bounds.Top + Math.Max(0, (Bounds.Height - BTextMeasurer.GetLineHeight(Font)) / 2);
        string text = SelectedItem?.Text ?? string.Empty;
        if (!string.IsNullOrEmpty(text))
        {
            // Clipped short of the arrow: an item named after a file format runs long, and a
            // closed combo box is often the narrowest thing on a dialog. Without this the label
            // paints straight over the arrow and out across whatever sits beside the control.
            BRect textBounds = new(Bounds.Left, Bounds.Top, Math.Max(0, Bounds.Width - DefaultArrowSlotWidth * arrowScale), Bounds.Height);
            context.RenderList.PushClip(textBounds);
            StandardControlPaint.DrawText(context.RenderList, text, Font, Foreground, new BPoint(Bounds.Left + 8, textTop), context.Host.Scale);
            context.RenderList.PopClip();
        }

        StandardControlPaint.DrawText(context.RenderList, IsDropDownOpen ? "^" : "v", Font, Foreground, new BPoint(Bounds.Right - DefaultArrowInset * arrowScale, textTop), context.Host.Scale);

        if (Session?.FocusedElement == this)
            StandardControlPaint.StrokeRounded(context.RenderList, StandardControlPaint.Inset(Bounds, 2), FocusRing, Math.Max(0, CornerRadius - 2), 1);

        if (IsDropDownOpen)
            context.Defer(RenderPopup);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsEnabled)
            return false;

        return input.Kind switch
        {
            UiInputEventKind.PointerButton => HandlePointerButton(input),
            UiInputEventKind.PointerWheel => HandleWheel(input),
            UiInputEventKind.KeyboardKey => HandleKeyboard(input),
            _ => false,
        };
    }

    private bool HandleWheel(UiInputEvent input)
    {
        if (!IsDropDownOpen || input.WheelAxis != MouseWheelAxis.Vertical)
            return false;

        // Three rows a notch. A precision touchpad reports fractions of one, which gather until they make a row.
        _wheelRemainder += input.WheelDeltaNotches * 3;
        int rows = (int)_wheelRemainder;
        _wheelRemainder -= rows;
        ScrollTo(_firstVisibleIndex - rows);
        return true;
    }

    public bool CommitHighlighted()
    {
        if (!IsDropDownOpen || (uint)_highlightedIndex >= (uint)Items.Count)
            return false;

        SelectIndex(_highlightedIndex);
        CloseManagedDropDown(restoreFocus: true);
        return true;
    }

    public bool CancelDropDown()
    {
        if (!IsDropDownOpen)
            return false;

        SelectIndex(_openSelectedIndex);
        CloseManagedDropDown(restoreFocus: true);
        return true;
    }

    private bool HandlePointerButton(UiInputEvent input)
    {
        if (input.MouseButton != MouseButton.Left || input.MouseButtonTransition != MouseButtonTransition.Down)
            return false;

        if (IsDropDownOpen && PopupBounds.Contains(input.Position))
        {
            int index = _firstVisibleIndex + (int)Math.Floor((input.Position.Y - PopupBounds.Top) / Math.Max(1, ItemHeight));
            if ((uint)index < (uint)Items.Count)
            {
                _highlightedIndex = index;
                CommitHighlighted();
            }
            return true;
        }

        if (Bounds.Contains(input.Position))
        {
            Session?.SetFocus(this);
            if (IsDropDownOpen)
                CloseManagedDropDown(restoreFocus: true);
            else
                OpenManagedDropDown();
            return true;
        }

        if (IsDropDownOpen)
        {
            CloseManagedDropDown(restoreFocus: true);
            return true;
        }

        return false;
    }

    private bool HandleKeyboard(UiInputEvent input)
    {
        if (input.KeyTransition != KeyboardKeyTransition.Down)
            return false;

        if (IsKey(input, BVirtualKey.Escape, "Escape"))
            return CancelDropDown();
        if (IsKey(input, BVirtualKey.Enter, "Enter") || IsKey(input, BVirtualKey.Space, "Space"))
        {
            if (IsDropDownOpen)
                return CommitHighlighted();
            return OpenManagedDropDown();
        }
        if (IsKey(input, BVirtualKey.Down, "Down"))
        {
            if (!IsDropDownOpen)
                return OpenManagedDropDown();
            Highlight(Math.Min(Items.Count - 1, Math.Max(0, _highlightedIndex + 1)));
            return true;
        }
        if (IsKey(input, BVirtualKey.Up, "Up"))
        {
            if (!IsDropDownOpen)
                return OpenManagedDropDown();
            Highlight(Math.Max(0, _highlightedIndex - 1));
            return true;
        }

        return false;
    }

    private bool OpenManagedDropDown()
    {
        _focusBeforeOpen = Session?.FocusedElement;
        _openSelectedIndex = SelectedIndex;
        if (!OpenDropDown())
            return false;
        Highlight(Math.Max(0, SelectedIndex));
        Session?.SetFocus(this);
        Session?.CaptureInput(this);
        return true;
    }

    private void CloseManagedDropDown(bool restoreFocus)
    {
        CloseDropDown();
        Session?.ReleaseInputCapture(this);
        if (restoreFocus && _focusBeforeOpen is not null && _focusBeforeOpen.Session == Session)
            Session?.SetFocus(_focusBeforeOpen);
        else
            Session?.SetFocus(this);
    }

    private void RenderPopup(UiRenderContext context)
    {
        StandardControlPaint.FillRounded(context.RenderList, PopupBounds, PopupBackground, CornerRadius);
        StandardControlPaint.StrokeRounded(context.RenderList, PopupBounds, BorderColor, CornerRadius, 1);
        context.RenderList.PushClip(PopupBounds);
        int end = Math.Min(Items.Count, _firstVisibleIndex + MaxDropDownItems);
        for (int index = _firstVisibleIndex; index < end; index++)
        {
            BRect itemRect = new(PopupBounds.Left, PopupBounds.Top + (index - _firstVisibleIndex) * ItemHeight, PopupBounds.Width, ItemHeight);
            bool highlighted = index == _highlightedIndex;
            if (highlighted)
                context.RenderList.FillRect(StandardControlPaint.Inset(itemRect, 2), SelectedBackground);
            BColor foreground = highlighted ? SelectedForeground : Foreground;
            StandardControlPaint.DrawText(context.RenderList, Items[index].Text, Font, foreground, new BPoint(itemRect.Left + 8, itemRect.Top + Math.Max(0, (itemRect.Height - BTextMeasurer.GetLineHeight(Font)) / 2)), context.Host.Scale);
        }
        context.RenderList.PopClip();
    }

    private static bool IsKey(UiInputEvent input, int nativeKeyCode, string name) =>
        input.NativeKeyCode == nativeKeyCode ||
        string.Equals(input.KeyName, name, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(input.KeyName, "VirtualKey:" + nativeKeyCode.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private static double ClampDesired(double desired, double available) =>
        double.IsInfinity(available) ? desired : Math.Min(desired, Math.Max(0, available));
}
