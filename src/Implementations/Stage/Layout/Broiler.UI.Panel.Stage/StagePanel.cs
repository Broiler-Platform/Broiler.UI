using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.UI.Stage;

namespace Broiler.UI.Panel.Stage;

/// <summary>
/// Ten-foot stack, dock, and overlay container supporting focus-memory grouping for horizontal rails and action bars.
/// </summary>
public sealed class StagePanel : UiPanel, IStageThemedControl, IStageFocusMemoryScope
{
    private BColor _background = BColor.Transparent;
    private double _padding;
    private double _cornerRadius;
    private bool? _rememberFocus;

    public StagePanel()
    {
        Spacing = StageControlPaint.Theme.SpacingMd;
    }

    /// <summary>
    /// Controls whether <see cref="StageSpatialNavigator"/> remembers the last focused child when leaving
    /// and re-entering this panel. Defaults to <see langword="true"/> for horizontal stack rails.
    /// </summary>
    public bool RememberFocus
    {
        get => _rememberFocus ?? (LayoutMode == UiPanelLayoutMode.Stack && StackOrientation == UiStackOrientation.Horizontal);
        set => _rememberFocus = value;
    }

    public BColor Background
    {
        get => _background;
        set
        {
            if (_background == value)
                return;
            _background = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public double Padding
    {
        get => _padding;
        set
        {
            if (value < 0 || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Padding must be a finite non-negative number.");
            if (_padding.Equals(value))
                return;
            _padding = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public double CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (value < 0 || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Corner radius must be finite and non-negative.");
            if (_cornerRadius.Equals(value))
                return;
            _cornerRadius = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        double pad2 = _padding * 2;
        BSize innerAvailable = new(
            double.IsFinite(availableSize.Width) ? Math.Max(0, availableSize.Width - pad2) : availableSize.Width,
            double.IsFinite(availableSize.Height) ? Math.Max(0, availableSize.Height - pad2) : availableSize.Height);

        BSize content = LayoutMode switch
        {
            UiPanelLayoutMode.Dock => MeasureDock(innerAvailable),
            UiPanelLayoutMode.Overlay => MeasureOverlay(innerAvailable),
            _ => MeasureStack(innerAvailable),
        };

        return new BSize(content.Width + pad2, content.Height + pad2);
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        BRect inner = StageControlPaint.Inset(finalRect, _padding);
        switch (LayoutMode)
        {
            case UiPanelLayoutMode.Dock:
                ArrangeDock(inner);
                break;
            case UiPanelLayoutMode.Overlay:
                foreach (UiElement child in Children)
                    child.Arrange(inner);
                break;
            default:
                ArrangeStack(inner);
                break;
        }
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (_background.A > 0 && !Bounds.IsEmpty)
            StageControlPaint.FillRounded(context.RenderList, Bounds, _background, _cornerRadius);

        base.RenderCore(context);
    }

    private BSize MeasureStack(BSize available)
    {
        double totalPrimary = 0;
        double maxCross = 0;
        int visibleCount = 0;

        foreach (UiElement child in Children)
        {
            if (child.Visibility == UiVisibility.Collapsed)
                continue;

            BSize constraint = StackOrientation == UiStackOrientation.Vertical
                ? new BSize(available.Width, double.PositiveInfinity)
                : new BSize(double.PositiveInfinity, available.Height);

            BSize desired = child.Measure(constraint);
            if (StackOrientation == UiStackOrientation.Vertical)
            {
                totalPrimary += desired.Height;
                maxCross = Math.Max(maxCross, desired.Width);
            }
            else
            {
                totalPrimary += desired.Width;
                maxCross = Math.Max(maxCross, desired.Height);
            }

            visibleCount++;
        }

        if (visibleCount > 1)
            totalPrimary += Spacing * (visibleCount - 1);

        return StackOrientation == UiStackOrientation.Vertical
            ? new BSize(maxCross, totalPrimary)
            : new BSize(totalPrimary, maxCross);
    }

    private void ArrangeStack(BRect inner)
    {
        double cursor = StackOrientation == UiStackOrientation.Vertical ? inner.Top : inner.Left;
        foreach (UiElement child in Children)
        {
            if (child.Visibility == UiVisibility.Collapsed)
            {
                child.Arrange(BRect.Empty);
                continue;
            }

            if (StackOrientation == UiStackOrientation.Vertical)
            {
                double h = child.DesiredSize.Height;
                child.Arrange(new BRect(inner.Left, cursor, inner.Width, h));
                cursor += h + Spacing;
            }
            else
            {
                double w = child.DesiredSize.Width;
                child.Arrange(new BRect(cursor, inner.Top, w, inner.Height));
                cursor += w + Spacing;
            }
        }
    }

    private BSize MeasureDock(BSize available)
    {
        double usedW = 0, usedH = 0, maxW = 0, maxH = 0;
        foreach (UiElement child in Children)
        {
            if (child.Visibility == UiVisibility.Collapsed)
                continue;

            BSize remaining = new(
                double.IsFinite(available.Width) ? Math.Max(0, available.Width - usedW) : available.Width,
                double.IsFinite(available.Height) ? Math.Max(0, available.Height - usedH) : available.Height);

            BSize desired = child.Measure(remaining);
            switch (GetDock(child))
            {
                case UiDock.Left or UiDock.Right:
                    maxH = Math.Max(maxH, usedH + desired.Height);
                    usedW += desired.Width;
                    break;
                case UiDock.Top or UiDock.Bottom:
                    maxW = Math.Max(maxW, usedW + desired.Width);
                    usedH += desired.Height;
                    break;
                default:
                    maxW = Math.Max(maxW, usedW + desired.Width);
                    maxH = Math.Max(maxH, usedH + desired.Height);
                    break;
            }
        }

        return new BSize(Math.Max(maxW, usedW), Math.Max(maxH, usedH));
    }

    private void ArrangeDock(BRect inner)
    {
        double left = inner.Left, top = inner.Top, right = inner.Right, bottom = inner.Bottom;
        foreach (UiElement child in Children)
        {
            if (child.Visibility == UiVisibility.Collapsed)
            {
                child.Arrange(BRect.Empty);
                continue;
            }

            BSize desired = child.DesiredSize;
            switch (GetDock(child))
            {
                case UiDock.Left:
                {
                    double w = Math.Min(desired.Width, Math.Max(0, right - left));
                    child.Arrange(new BRect(left, top, w, Math.Max(0, bottom - top)));
                    left += w;
                    break;
                }
                case UiDock.Right:
                {
                    double w = Math.Min(desired.Width, Math.Max(0, right - left));
                    child.Arrange(new BRect(right - w, top, w, Math.Max(0, bottom - top)));
                    right -= w;
                    break;
                }
                case UiDock.Top:
                {
                    double h = Math.Min(desired.Height, Math.Max(0, bottom - top));
                    child.Arrange(new BRect(left, top, Math.Max(0, right - left), h));
                    top += h;
                    break;
                }
                case UiDock.Bottom:
                {
                    double h = Math.Min(desired.Height, Math.Max(0, bottom - top));
                    child.Arrange(new BRect(left, bottom - h, Math.Max(0, right - left), h));
                    bottom -= h;
                    break;
                }
                default:
                    child.Arrange(new BRect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top)));
                    break;
            }
        }
    }

    private BSize MeasureOverlay(BSize available)
    {
        double maxW = 0, maxH = 0;
        foreach (UiElement child in Children)
        {
            if (child.Visibility == UiVisibility.Collapsed)
                continue;
            BSize desired = child.Measure(available);
            maxW = Math.Max(maxW, desired.Width);
            maxH = Math.Max(maxH, desired.Height);
        }

        return new BSize(maxW, maxH);
    }
}

public sealed class StagePanelFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiPanel);

    public UiElement Create(UiElementFactoryContext context) => new StagePanel();
}
