using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.ComboBox.Stage;

/// <summary>
/// Ten-foot selector pill that opens a centered D-pad-navigable overlay picker sheet (for audio tracks,
/// captions, or playback speed) instead of a cramped desktop dropdown.
/// </summary>
public sealed class StageComboBox : UiComboBox, IStageThemedControl
{
    private const double RowHeight = 56;
    private const double SheetPadding = 18;
    private const double SheetWidth = 420;

    private string _placeholderText = "Select…";
    private BFontStyle _font;
    private BFontStyle _themeFont;
    private int _highlightedIndex = -1;
    private BRect _sheetBounds;

    public StageComboBox()
    {
        StageThemeTokens theme = StageControlPaint.Theme;
        _themeFont = theme.FontBody;
        _font = _themeFont;
    }

    public string PlaceholderText
    {
        get => _placeholderText;
        set
        {
            _placeholderText = value ?? string.Empty;
            Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public override BRect OverlayBounds => IsDropDownOpen ? ResolveBackdropBounds() : BRect.Empty;

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _font = StageThemeFonts.Follow(_font, _themeFont, theme.FontBody);
        _themeFont = theme.FontBody;
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        string text = SelectedItem?.Text ?? _placeholderText;
        double textW = BTextMeasurer.Measure(text, _font).Size.Width;
        double width = IsPreferredSizeSet ? PreferredSize.Width : Math.Max(220, textW + 64);
        double height = IsPreferredSizeSet ? PreferredSize.Height : Math.Max(theme.MinTargetHeight, BTextMeasurer.GetLineHeight(_font) + 24);
        return new BSize(
            double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, width) : width,
            double.IsFinite(availableSize.Height) ? Math.Min(availableSize.Height, height) : height);
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        bool focused = IsFocused && !IsDropDownOpen && (Session?.IsFocusVisible ?? true);

        BColor fill = !IsEnabled ? theme.SurfaceDisabled : (focused || IsDropDownOpen ? theme.SurfaceElevated : theme.Surface);
        BColor stroke = !IsEnabled ? theme.Border : (focused || IsDropDownOpen ? theme.BorderStrong : theme.Border);
        BColor fg = !IsEnabled ? theme.TextDisabled : (SelectedItem is null ? theme.TextMuted : theme.Text);

        StageControlPaint.FillRounded(context.RenderList, Bounds, fill, theme.PillRadius);
        StageControlPaint.StrokeRounded(context.RenderList, Bounds, stroke, theme.PillRadius, 1.5);

        string display = SelectedItem?.Text ?? _placeholderText;
        StageControlPaint.DrawText(
            context.RenderList,
            display,
            _font,
            fg,
            new BRect(Bounds.Left + 22, Bounds.Top, Math.Max(0, Bounds.Width - 62), Bounds.Height));
        StageControlPaint.DrawText(
            context.RenderList,
            "▾",
            _font,
            theme.TextMuted,
            new BRect(Bounds.Right - 42, Bounds.Top, 28, Bounds.Height),
            centerHorizontally: true,
            ellipsis: false);

        if (focused)
            StageControlPaint.DrawFocusHalo(context.RenderList, Bounds, theme.PillRadius, theme);

        if (IsDropDownOpen)
            context.Defer(RenderPickerSheet);
    }

    private void RenderPickerSheet(UiRenderContext context)
    {
        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        BRect backdrop = ResolveBackdropBounds();
        if (!backdrop.IsEmpty)
            context.RenderList.FillRect(backdrop, theme.ModalDim);

        int visibleRows = Math.Min(MaxDropDownItems, Items.Count);
        double sheetW = Math.Min(Math.Max(240, backdrop.Width - 64), SheetWidth);
        double sheetH = (SheetPadding * 2) + (visibleRows * RowHeight);
        _sheetBounds = new BRect(
            backdrop.Left + ((backdrop.Width - sheetW) * 0.5),
            backdrop.Top + ((backdrop.Height - sheetH) * 0.5),
            sheetW,
            sheetH);

        StageControlPaint.FillRounded(context.RenderList, _sheetBounds, theme.SurfaceElevated, theme.CardRadius);
        StageControlPaint.StrokeRounded(context.RenderList, _sheetBounds, theme.BorderStrong, theme.CardRadius, 1.5);

        int active = _highlightedIndex >= 0 && _highlightedIndex < Items.Count
            ? _highlightedIndex
            : Math.Max(0, SelectedIndex);
        int startIndex = Math.Clamp(active - (visibleRows / 2), 0, Math.Max(0, Items.Count - visibleRows));

        for (int row = 0; row < visibleRows; row++)
        {
            int idx = startIndex + row;
            UiComboBoxItem item = Items[idx];
            BRect rowRect = new(
                _sheetBounds.Left + SheetPadding,
                _sheetBounds.Top + SheetPadding + (row * RowHeight),
                Math.Max(0, _sheetBounds.Width - (SheetPadding * 2)),
                RowHeight - 4);

            bool highlighted = idx == active;
            if (highlighted)
            {
                StageControlPaint.FillRounded(context.RenderList, rowRect, theme.AccentSoft, theme.ControlRadius);
                StageControlPaint.DrawFocusHalo(context.RenderList, rowRect, theme.ControlRadius, theme);
            }

            string prefix = idx == SelectedIndex ? "✓  " : "   ";
            BColor color = highlighted ? theme.AccentText : theme.Text;
            StageControlPaint.DrawText(
                context.RenderList,
                prefix + item.Text,
                _font,
                color,
                new BRect(rowRect.Left + 16, rowRect.Top, Math.Max(0, rowRect.Width - 32), rowRect.Height));
        }
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsEnabled)
            return false;

        if (!IsDropDownOpen)
        {
            if (UiNavigationMapper.TryMap(input, out UiNavigationAction closedAction) && closedAction == UiNavigationAction.Select)
            {
                _highlightedIndex = Math.Max(0, SelectedIndex);
                return OpenDropDown();
            }

            if (input.Kind == UiInputEventKind.PointerButton &&
                input.MouseButton == MouseButton.Left &&
                input.MouseButtonTransition == MouseButtonTransition.Down &&
                Bounds.Contains(input.Position))
            {
                Focus();
                _highlightedIndex = Math.Max(0, SelectedIndex);
                return OpenDropDown();
            }

            return false;
        }

        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action))
        {
            switch (action)
            {
                case UiNavigationAction.Up:
                    _highlightedIndex = Math.Max(0, (_highlightedIndex < 0 ? Math.Max(0, SelectedIndex) : _highlightedIndex) - 1);
                    Invalidate(UiInvalidationKind.Render);
                    return true;
                case UiNavigationAction.Down:
                    _highlightedIndex = Math.Min(Items.Count - 1, (_highlightedIndex < 0 ? Math.Max(0, SelectedIndex) : _highlightedIndex) + 1);
                    Invalidate(UiInvalidationKind.Render);
                    return true;
                case UiNavigationAction.Select:
                    if ((uint)_highlightedIndex < (uint)Items.Count)
                        SelectIndex(_highlightedIndex);
                    CloseDropDown();
                    return true;
                case UiNavigationAction.Back:
                    CloseDropDown();
                    return true;
            }
        }

        if (input.Kind == UiInputEventKind.PointerButton &&
            input.MouseButton == MouseButton.Left &&
            input.MouseButtonTransition == MouseButtonTransition.Down)
        {
            if (!_sheetBounds.Contains(input.Position))
            {
                CloseDropDown();
                return true;
            }

            int visibleRows = Math.Min(MaxDropDownItems, Items.Count);
            int active = _highlightedIndex >= 0 && _highlightedIndex < Items.Count ? _highlightedIndex : Math.Max(0, SelectedIndex);
            int startIndex = Math.Clamp(active - (visibleRows / 2), 0, Math.Max(0, Items.Count - visibleRows));
            int row = (int)Math.Floor((input.Position.Y - _sheetBounds.Top - SheetPadding) / RowHeight);
            int hit = startIndex + row;
            if ((uint)hit < (uint)Items.Count)
                SelectIndex(hit);
            CloseDropDown();
            return true;
        }

        return true;
    }

    private BRect ResolveBackdropBounds() =>
        Session is not null
            ? new BRect(0, 0, Session.Host.ViewportSize.Width, Session.Host.ViewportSize.Height)
            : Bounds;
}

public sealed class StageComboBoxFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiComboBox);

    public UiElement Create(UiElementFactoryContext context) => new StageComboBox();
}
