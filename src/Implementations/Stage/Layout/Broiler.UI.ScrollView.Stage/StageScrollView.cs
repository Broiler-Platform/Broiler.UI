using System;
using Broiler.Graphics.Geometry;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.ScrollView.Stage;

/// <summary>
/// Ten-foot scroll container that conceals scrollbars by default and uses <see cref="StageScrollCamera"/>
/// with look-ahead peek padding whenever descendant focus moves.
/// </summary>
public sealed class StageScrollView : UiScrollView, IStageThemedControl
{
    private double _peekPadding = StageControlPaint.Theme.PeekPadding;

    public StageScrollView()
    {
        HorizontalScrollBarVisibility = UiScrollBarVisibility.Hidden;
        VerticalScrollBarVisibility = UiScrollBarVisibility.Hidden;
        LineScrollAmount = 64;
    }

    public double PeekPadding
    {
        get => _peekPadding;
        set
        {
            if (value < 0 || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Peek padding must be finite and non-negative.");
            _peekPadding = value;
        }
    }

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _peekPadding = theme.PeekPadding;
        Invalidate(UiInvalidationKind.Render);
    }

    public override bool MakeVisible(BRect targetRect)
    {
        ThrowIfDisposed();
        if (targetRect.IsEmpty || ViewportSize.IsEmpty)
            return false;

        // Convert targetRect from screen/session coordinates into content-local coordinates.
        double contentX = (targetRect.Left - Bounds.Left) + HorizontalOffset;
        double contentY = (targetRect.Top - Bounds.Top) + VerticalOffset;

        double nextX = StageScrollCamera.ComputeNextOffset(
            HorizontalOffset,
            ViewportSize.Width,
            ExtentSize.Width,
            contentX,
            targetRect.Width,
            _peekPadding);

        double nextY = StageScrollCamera.ComputeNextOffset(
            VerticalOffset,
            ViewportSize.Height,
            ExtentSize.Height,
            contentY,
            targetRect.Height,
            _peekPadding);

        return SetOffset(new BPoint(nextX, nextY));
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        BSize viewport = new(
            double.IsFinite(availableSize.Width) ? availableSize.Width : PreferredSize.Width,
            double.IsFinite(availableSize.Height) ? availableSize.Height : PreferredSize.Height);

        BSize childConstraint = Constraint switch
        {
            UiScrollConstraint.ConstrainWidth => new BSize(viewport.Width, double.PositiveInfinity),
            UiScrollConstraint.ConstrainHeight => new BSize(double.PositiveInfinity, viewport.Height),
            _ => new BSize(double.PositiveInfinity, double.PositiveInfinity),
        };

        double maxW = 0, maxH = 0;
        foreach (UiElement child in Children)
        {
            if (child.Visibility == UiVisibility.Collapsed)
                continue;
            BSize desired = child.Measure(childConstraint);
            maxW = Math.Max(maxW, desired.Width);
            maxH = Math.Max(maxH, desired.Height);
        }

        SetViewportAndExtent(viewport, new BSize(Math.Max(viewport.Width, maxW), Math.Max(viewport.Height, maxH)));
        return viewport;
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        BSize viewport = finalRect.Size;
        double extentW = Math.Max(viewport.Width, ExtentSize.Width);
        double extentH = Math.Max(viewport.Height, ExtentSize.Height);
        SetViewportAndExtent(viewport, new BSize(extentW, extentH));

        foreach (UiElement child in Children)
        {
            if (child.Visibility == UiVisibility.Collapsed)
            {
                child.Arrange(BRect.Empty);
                continue;
            }

            double w = Constraint == UiScrollConstraint.ConstrainWidth
                ? viewport.Width
                : Math.Max(viewport.Width, child.DesiredSize.Width);
            double h = Constraint == UiScrollConstraint.ConstrainHeight
                ? viewport.Height
                : Math.Max(viewport.Height, child.DesiredSize.Height);

            child.Arrange(new BRect(
                finalRect.Left - HorizontalOffset,
                finalRect.Top - VerticalOffset,
                w,
                h));
        }
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        context.RenderList.PushClip(Bounds);
        foreach (UiElement child in Children)
            child.Render(context);

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        if (VerticalScrollBarVisibility == UiScrollBarVisibility.Visible && MaxVerticalOffset > 0)
        {
            double thumbH = Math.Max(28, Bounds.Height * (ViewportSize.Height / ExtentSize.Height));
            double thumbY = Bounds.Top + ((VerticalOffset / MaxVerticalOffset) * Math.Max(0, Bounds.Height - thumbH));
            StageControlPaint.FillRounded(
                context.RenderList,
                new BRect(Bounds.Right - 8, thumbY, 5, thumbH),
                theme.BorderStrong,
                theme.PillRadius);
        }

        context.RenderList.PopClip();
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (input.Kind == UiInputEventKind.PointerWheel && input.WheelDeltaNotches != 0)
        {
            double delta = -input.WheelDeltaNotches * LineScrollAmount;
            return input.WheelAxis == MouseWheelAxis.Horizontal
                ? ScrollBy(delta, 0)
                : ScrollBy(0, delta);
        }

        return base.OnInput(input);
    }
}

public sealed class StageScrollViewFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiScrollView);

    public UiElement Create(UiElementFactoryContext context) => new StageScrollView();
}
