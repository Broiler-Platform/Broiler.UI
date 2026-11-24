using System;
using System.Collections.Generic;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.ListView.Stage;

/// <summary>
/// Virtualized ten-foot single/multi-selection list view with `60px` rows, peek-padded camera scrolling,
/// and boundary-aware D-pad pass-through so focus can leave the top/bottom of the list cleanly.
/// </summary>
public sealed class StageListView : UiListView, IStageThemedControl
{
    private double _itemHeight = 60;
    private BFontStyle _primaryFont;
    private BFontStyle _themePrimaryFont;
    private BFontStyle _secondaryFont;
    private BFontStyle _themeSecondaryFont;

    public StageListView()
    {
        StageThemeTokens theme = StageControlPaint.Theme;
        _themePrimaryFont = theme.FontBody;
        _primaryFont = _themePrimaryFont;
        _themeSecondaryFont = theme.FontCaption;
        _secondaryFont = _themeSecondaryFont;
        PreferredSize = new BSize(360, 300);
    }

    public double ItemHeight
    {
        get => _itemHeight;
        set
        {
            if (value <= 0 || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Item height must be positive and finite.");
            if (_itemHeight.Equals(value))
                return;
            _itemHeight = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _primaryFont = StageThemeFonts.Follow(_primaryFont, _themePrimaryFont, theme.FontBody);
        _themePrimaryFont = theme.FontBody;
        _secondaryFont = StageThemeFonts.Follow(_secondaryFont, _themeSecondaryFont, theme.FontCaption);
        _themeSecondaryFont = theme.FontCaption;
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    }

    public override void ScrollIntoView(string itemId)
    {
        ThrowIfDisposed();
        int index = IndexOf(itemId);
        if (index < 0 || Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        double contentExtent = Items.Count * _itemHeight;
        double itemStart = index * _itemHeight;
        double next = StageScrollCamera.ComputeNextOffset(
            VerticalOffset,
            Bounds.Height,
            contentExtent,
            itemStart,
            _itemHeight,
            Math.Min(theme.PeekPadding, _itemHeight));
        SetVerticalOffset(Math.Clamp(next, 0, MaxOffset));
    }

    protected override double GetItemHeightForAnchoring() => _itemHeight;

    protected override BRect GetItemBoundsForAccessibility(int index)
    {
        if ((uint)index >= (uint)Items.Count || Bounds.IsEmpty)
            return BRect.Empty;

        return new BRect(
            Bounds.Left + 6,
            Bounds.Top + (index * _itemHeight) - VerticalOffset,
            Math.Max(0, Bounds.Width - 12),
            _itemHeight - 4);
    }

    protected override IReadOnlyList<UiSemanticNode> CreateVisibleSemanticNodes()
    {
        if (Items.Count == 0 || Bounds.IsEmpty)
            return [];

        var (first, last) = VisibleRange();
        var nodes = new List<UiSemanticNode>(Math.Max(0, last - first));
        for (int i = first; i < last; i++)
        {
            if (GetItemSemanticNode(i) is { } node)
                nodes.Add(node);
        }

        return nodes;
    }

    protected override BSize MeasureCore(BSize availableSize) => new(
        double.IsFinite(availableSize.Width) ? availableSize.Width : PreferredSize.Width,
        double.IsFinite(availableSize.Height) ? availableSize.Height : PreferredSize.Height);

    protected override void ArrangeCore(BRect finalRect)
    {
        SetVerticalOffset(Math.Clamp(VerticalOffset, 0, MaxOffset));
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        bool listFocused = IsFocused && (Session?.IsFocusVisible ?? true);

        StageControlPaint.FillRounded(context.RenderList, Bounds, theme.Surface, theme.CardRadius);
        StageControlPaint.StrokeRounded(
            context.RenderList,
            Bounds,
            listFocused ? theme.BorderStrong : theme.Border,
            theme.CardRadius,
            1.5);

        context.RenderList.PushClip(Bounds);

        var (first, last) = VisibleRange();
        for (int i = first; i < last; i++)
        {
            UiListItem item = Items[i];
            BRect row = GetItemBoundsForAccessibility(i);
            bool selected = IsSelected(item.Id);

            if (selected)
            {
                StageControlPaint.FillRounded(context.RenderList, row, theme.AccentSoft, theme.ControlRadius);
                if (theme.IsHighContrast)
                    StageControlPaint.StrokeRounded(context.RenderList, row, theme.AccentText, theme.ControlRadius, 2.0);
                if (listFocused && SelectedIndex == i)
                    StageControlPaint.DrawFocusHalo(context.RenderList, row, theme.ControlRadius, theme);
            }

            BColor primaryColor = selected ? theme.AccentText : theme.Text;
            BColor secondaryColor = selected ? theme.AccentText : theme.TextMuted;

            if (!string.IsNullOrEmpty(item.SecondaryText))
            {
                double half = row.Height * 0.52;
                StageControlPaint.DrawText(
                    context.RenderList,
                    item.Text,
                    _primaryFont,
                    primaryColor,
                    new BRect(row.Left + 18, row.Top + 4, Math.Max(0, row.Width - 36), half));
                StageControlPaint.DrawText(
                    context.RenderList,
                    item.SecondaryText,
                    _secondaryFont,
                    secondaryColor,
                    new BRect(row.Left + 18, row.Top + half, Math.Max(0, row.Width - 36), row.Height - half - 4));
            }
            else
            {
                StageControlPaint.DrawText(
                    context.RenderList,
                    item.Text,
                    _primaryFont,
                    primaryColor,
                    new BRect(row.Left + 18, row.Top, Math.Max(0, row.Width - 36), row.Height));
            }
        }

        context.RenderList.PopClip();

        if (listFocused && SelectedIndex < 0)
            StageControlPaint.DrawFocusHalo(context.RenderList, Bounds, theme.CardRadius, theme);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action))
        {
            switch (action)
            {
                case UiNavigationAction.Down:
                    if (Items.Count == 0)
                        return false;
                    if (SelectedIndex < 0)
                    {
                        SelectIndex(0);
                        EnsureSelectedVisible();
                        return true;
                    }
                    if (SelectedIndex + 1 < Items.Count)
                    {
                        SelectIndex(SelectedIndex + 1);
                        EnsureSelectedVisible();
                        return true;
                    }
                    // At bottom row: let StageSpatialNavigator move focus to buttons below.
                    return false;

                case UiNavigationAction.Up:
                    if (SelectedIndex > 0)
                    {
                        SelectIndex(SelectedIndex - 1);
                        EnsureSelectedVisible();
                        return true;
                    }
                    return false;

                case UiNavigationAction.PageDown:
                    if (Items.Count > 0)
                    {
                        int step = Math.Max(1, (int)Math.Floor(Bounds.Height / _itemHeight) - 1);
                        SelectIndex(Math.Min(Items.Count - 1, Math.Max(0, SelectedIndex) + step));
                        EnsureSelectedVisible();
                        return true;
                    }
                    return false;

                case UiNavigationAction.PageUp:
                    if (Items.Count > 0)
                    {
                        int step = Math.Max(1, (int)Math.Floor(Bounds.Height / _itemHeight) - 1);
                        SelectIndex(Math.Max(0, SelectedIndex - step));
                        EnsureSelectedVisible();
                        return true;
                    }
                    return false;

                case UiNavigationAction.Select:
                    if (SelectedItemId is not null)
                    {
                        ActivateItem(SelectedItemId);
                        return true;
                    }
                    if (Items.Count > 0)
                    {
                        SelectIndex(0);
                        EnsureSelectedVisible();
                        return true;
                    }
                    return false;
            }
        }

        if (input.Kind == UiInputEventKind.PointerWheel && input.WheelDeltaNotches != 0)
        {
            double next = Math.Clamp(VerticalOffset - (input.WheelDeltaNotches * _itemHeight), 0, MaxOffset);
            SetVerticalOffset(next);
            return true;
        }

        if (input.Kind == UiInputEventKind.PointerButton &&
            input.MouseButton == MouseButton.Left &&
            input.MouseButtonTransition == MouseButtonTransition.Down &&
            Bounds.Contains(input.Position))
        {
            Focus();
            int hit = (int)Math.Floor((input.Position.Y - Bounds.Top + VerticalOffset) / _itemHeight);
            if ((uint)hit < (uint)Items.Count)
            {
                bool alreadySelected = SelectedIndex == hit;
                SelectIndex(hit);
                EnsureSelectedVisible();
                if (alreadySelected && SelectedItemId is not null)
                    ActivateItem(SelectedItemId);
            }
            return true;
        }

        return base.OnInput(input);
    }

    private double MaxOffset => Math.Max(0, (Items.Count * _itemHeight) - Bounds.Height);

    private (int First, int Last) VisibleRange()
    {
        int first = Math.Max(0, (int)Math.Floor(VerticalOffset / _itemHeight));
        int last = Math.Min(Items.Count, (int)Math.Ceiling((VerticalOffset + Bounds.Height) / _itemHeight));
        return (first, last);
    }
}

public sealed class StageListViewFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiListView);

    public UiElement Create(UiElementFactoryContext context) => new StageListView();
}
