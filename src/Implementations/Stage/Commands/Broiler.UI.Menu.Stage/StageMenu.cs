using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.Menu.Stage;

/// <summary>
/// Ten-foot action-sheet menu: renders a pill trigger button when closed and presents items in a centered
/// D-pad-navigable overlay sheet when opened, supporting nested submenu drill-down and <c>Back</c> navigation.
/// </summary>
public sealed class StageMenu : UiMenu, IStageThemedControl
{
    private const double RowHeight = 56;
    private const double SeparatorHeight = 14;
    private const double SheetWidth = 440;
    private const double SheetPadding = 18;

    private string _triggerText = "Options";
    private BFontStyle _font;
    private BFontStyle _themeFont;
    private BRect _sheetBounds;

    public StageMenu()
    {
        Focusable = true;
        PresentationMode = UiMenuPresentationMode.BottomSheet;
        StageThemeTokens theme = StageControlPaint.Theme;
        _themeFont = theme.FontBody;
        _font = _themeFont;
        PreferredSize = new BSize(148, theme.MinTargetHeight);
    }

    public string TriggerText
    {
        get => _triggerText;
        set
        {
            _triggerText = value ?? "Options";
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public override BRect OverlayBounds => IsOpen ? ResolveBackdropBounds() : BRect.Empty;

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
        double textW = BTextMeasurer.Measure(_triggerText, _font).Size.Width;
        double width = Math.Max(PreferredSize.Width, textW + 48);
        double height = Math.Max(PreferredSize.Height, theme.MinTargetHeight);
        return new BSize(
            double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, width) : width,
            double.IsFinite(availableSize.Height) ? Math.Min(availableSize.Height, height) : height);
    }

    protected override void RenderCore(UiRenderContext context)
    {
        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        if (!Bounds.IsEmpty)
        {
            bool focused = IsFocused && !IsOpen && (Session?.IsFocusVisible ?? true);
            BColor fill = focused || IsOpen ? theme.SurfaceElevated : theme.Surface;
            BColor stroke = focused || IsOpen ? theme.BorderStrong : theme.Border;
            StageControlPaint.FillRounded(context.RenderList, Bounds, fill, theme.PillRadius);
            StageControlPaint.StrokeRounded(context.RenderList, Bounds, stroke, theme.PillRadius, 1.5);
            StageControlPaint.DrawText(context.RenderList, _triggerText, _font, theme.Text, Bounds, centerHorizontally: true);
            if (focused)
                StageControlPaint.DrawFocusHalo(context.RenderList, Bounds, theme.PillRadius, theme);
        }

        if (IsOpen)
            context.Defer(RenderSheetOverlay);
    }

    private void RenderSheetOverlay(UiRenderContext context)
    {
        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        BRect backdrop = ResolveBackdropBounds();
        if (!backdrop.IsEmpty)
            context.RenderList.FillRect(backdrop, theme.ModalDim);

        IReadOnlyList<UiMenuItem> levelItems = CurrentLevelItems(out string headerTitle);
        double totalRowsH = 0;
        foreach (UiMenuItem item in levelItems)
            totalRowsH += item.IsSeparator ? SeparatorHeight : RowHeight;

        double headerH = BTextMeasurer.GetLineHeight(theme.FontSubtitle) + 16;
        double sheetW = Math.Min(Math.Max(260, backdrop.Width - 64), SheetWidth);
        double sheetH = Math.Min(Math.Max(160, backdrop.Height - 64), (SheetPadding * 2) + headerH + totalRowsH);
        _sheetBounds = new BRect(
            backdrop.Left + ((backdrop.Width - sheetW) * 0.5),
            backdrop.Top + ((backdrop.Height - sheetH) * 0.5),
            sheetW,
            sheetH);

        StageControlPaint.FillRounded(context.RenderList, _sheetBounds, theme.SurfaceElevated, theme.CardRadius);
        StageControlPaint.StrokeRounded(context.RenderList, _sheetBounds, theme.BorderStrong, theme.CardRadius, 1.5);

        BRect headerRect = new(
            _sheetBounds.Left + SheetPadding,
            _sheetBounds.Top + SheetPadding,
            Math.Max(0, _sheetBounds.Width - (SheetPadding * 2)),
            BTextMeasurer.GetLineHeight(theme.FontSubtitle));
        StageControlPaint.DrawText(context.RenderList, headerTitle, theme.FontSubtitle, theme.TextMuted, headerRect);

        int activeIndex = SelectedPath.Count > 0 ? SelectedPath[^1] : 0;
        double y = _sheetBounds.Top + SheetPadding + headerH;
        for (int i = 0; i < levelItems.Count; i++)
        {
            UiMenuItem item = levelItems[i];
            if (item.IsSeparator)
            {
                double lineY = y + (SeparatorHeight * 0.5);
                context.RenderList.FillRect(
                    new BRect(_sheetBounds.Left + SheetPadding, lineY, Math.Max(0, _sheetBounds.Width - (SheetPadding * 2)), 1),
                    theme.Border);
                y += SeparatorHeight;
                continue;
            }

            BRect rowRect = new(_sheetBounds.Left + SheetPadding, y, Math.Max(0, _sheetBounds.Width - (SheetPadding * 2)), RowHeight - 4);
            if (y + RowHeight <= _sheetBounds.Bottom)
            {
                bool selected = i == activeIndex;
                if (selected)
                {
                    StageControlPaint.FillRounded(context.RenderList, rowRect, theme.AccentSoft, theme.ControlRadius);
                    StageControlPaint.DrawFocusHalo(context.RenderList, rowRect, theme.ControlRadius, theme);
                }

                BColor textColor = !item.IsEnabled
                    ? theme.TextDisabled
                    : (selected ? theme.AccentText : theme.Text);
                string prefix = item.IsCheckable ? (item.IsChecked ? "✓  " : "   ") : string.Empty;
                BRect textBox = new(rowRect.Left + 16, rowRect.Top, Math.Max(0, rowRect.Width - 72), rowRect.Height);
                StageControlPaint.DrawText(context.RenderList, prefix + item.Text, _font, textColor, textBox);

                string? rightHint = item.Children.Count > 0 ? "›" : item.Accelerator;
                if (!string.IsNullOrEmpty(rightHint))
                {
                    BRect hintBox = new(rowRect.Right - 64, rowRect.Top, 50, rowRect.Height);
                    StageControlPaint.DrawText(context.RenderList, rightHint, theme.FontCaption, theme.TextMuted, hintBox, centerHorizontally: true);
                }
            }

            y += RowHeight;
        }
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsOpen)
        {
            if (UiNavigationMapper.TryMap(input, out UiNavigationAction closedAction) && closedAction == UiNavigationAction.Select)
                return Open();

            if (input.Kind == UiInputEventKind.PointerButton &&
                input.MouseButton == MouseButton.Left &&
                input.MouseButtonTransition == MouseButtonTransition.Down &&
                Bounds.Contains(input.Position))
            {
                Focus();
                return Open();
            }

            return false;
        }

        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action))
        {
            switch (action)
            {
                case UiNavigationAction.Up:
                    StepSelection(-1);
                    return true;
                case UiNavigationAction.Down:
                    StepSelection(1);
                    return true;
                case UiNavigationAction.Right:
                    return TryEnterSubmenu();
                case UiNavigationAction.Left:
                    if (SelectedPath.Count > 1)
                    {
                        SetSelectedPath(SelectedPath.Take(SelectedPath.Count - 1));
                        return true;
                    }
                    return true;
                case UiNavigationAction.Back:
                    if (SelectedPath.Count > 1)
                        SetSelectedPath(SelectedPath.Take(SelectedPath.Count - 1));
                    else
                        Close();
                    return true;
                case UiNavigationAction.Select:
                    ActivateCurrentItem();
                    return true;
            }
        }

        if (input.Kind == UiInputEventKind.PointerButton &&
            input.MouseButton == MouseButton.Left &&
            input.MouseButtonTransition == MouseButtonTransition.Down)
        {
            if (!_sheetBounds.Contains(input.Position))
            {
                Close();
                return true;
            }

            if (TryHitItem(input.Position, out int hitIndex))
            {
                int[] nextPath = [.. SelectedPath.Take(Math.Max(0, SelectedPath.Count - 1)), hitIndex];
                SetSelectedPath(nextPath);
                ActivateCurrentItem();
            }
            return true;
        }

        return true;
    }

    private void StepSelection(int delta)
    {
        IReadOnlyList<UiMenuItem> items = CurrentLevelItems(out _);
        if (items.Count == 0)
            return;

        int current = SelectedPath.Count > 0 ? SelectedPath[^1] : 0;
        for (int attempt = 0; attempt < items.Count; attempt++)
        {
            current = (current + delta + items.Count) % items.Count;
            if (!items[current].IsSeparator)
            {
                int[] path = SelectedPath.Count <= 1
                    ? [current]
                    : [.. SelectedPath.Take(SelectedPath.Count - 1), current];
                SetSelectedPath(path);
                return;
            }
        }
    }

    private bool TryEnterSubmenu()
    {
        UiMenuItem? current = GetItem(SelectedPath);
        if (current is null || !current.IsEnabled || current.Children.Count == 0 || SelectedPath.Count >= MaxDepth)
            return false;

        int firstChild = 0;
        for (int i = 0; i < current.Children.Count; i++)
        {
            if (!current.Children[i].IsSeparator)
            {
                firstChild = i;
                break;
            }
        }

        return SetSelectedPath([.. SelectedPath, firstChild]);
    }

    private void ActivateCurrentItem()
    {
        UiMenuItem? item = GetItem(SelectedPath);
        if (item is null || item.IsSeparator || !item.IsEnabled)
            return;

        if (item.Children.Count > 0)
        {
            TryEnterSubmenu();
            return;
        }

        item.Invoke();
        if (InvokeSelected())
            Close();
    }

    private bool TryHitItem(BPoint point, out int hitIndex)
    {
        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        IReadOnlyList<UiMenuItem> items = CurrentLevelItems(out _);
        double headerH = BTextMeasurer.GetLineHeight(theme.FontSubtitle) + 16;
        double y = _sheetBounds.Top + SheetPadding + headerH;
        for (int i = 0; i < items.Count; i++)
        {
            double h = items[i].IsSeparator ? SeparatorHeight : RowHeight;
            if (!items[i].IsSeparator && point.Y >= y && point.Y < y + h)
            {
                hitIndex = i;
                return true;
            }
            y += h;
        }

        hitIndex = -1;
        return false;
    }

    private IReadOnlyList<UiMenuItem> CurrentLevelItems(out string title)
    {
        if (SelectedPath.Count <= 1)
        {
            title = _triggerText;
            return Items;
        }

        UiMenuItem? parent = GetItem(SelectedPath.Take(SelectedPath.Count - 1).ToArray());
        title = parent?.Text ?? _triggerText;
        return parent is not null ? parent.Children.ToArray() : Items;
    }

    private BRect ResolveBackdropBounds()
    {
        if (Session is not null)
            return new BRect(0, 0, Session.Host.ViewportSize.Width, Session.Host.ViewportSize.Height);
        return Bounds;
    }
}

public sealed class StageMenuFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiMenu);

    public UiElement Create(UiElementFactoryContext context) => new StageMenu();
}
