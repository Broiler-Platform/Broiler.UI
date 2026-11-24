using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.UI.Stage;

namespace Broiler.UI.ProgressBar.Stage;

/// <summary>
/// High-contrast pill progress bar sized for ten-foot legibility and media card resume bars.
/// </summary>
public sealed class StageProgressBar : UiProgressBar, IStageThemedControl
{
    private BColor _trackColor = StageControlPaint.Theme.Border;
    private BColor _fillColor = StageControlPaint.Theme.Accent;

    public StageProgressBar()
    {
        PreferredSize = new BSize(240, 12);
    }

    public BColor TrackColor
    {
        get => _trackColor;
        set { _trackColor = value; Invalidate(UiInvalidationKind.Render); }
    }

    public BColor FillColor
    {
        get => _fillColor;
        set { _fillColor = value; Invalidate(UiInvalidationKind.Render); }
    }

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _trackColor = theme.Border;
        _fillColor = theme.Accent;
        IsReducedMotion = theme.ReducedMotion;
        Invalidate(UiInvalidationKind.Render);
    }

    protected override BSize MeasureCore(BSize availableSize) => new(
        double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, PreferredSize.Width) : PreferredSize.Width,
        double.IsFinite(availableSize.Height) ? Math.Min(availableSize.Height, PreferredSize.Height) : PreferredSize.Height);

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        StageControlPaint.FillRounded(context.RenderList, Bounds, _trackColor, theme.PillRadius);

        double fraction = IsIndeterminate ? 0.35 : Math.Clamp(NormalizedValue, 0, 1);
        if (fraction <= 0)
            return;

        BRect fillRect;
        if (Orientation == UiProgressBarOrientation.Vertical)
        {
            double h = Bounds.Height * fraction;
            double top = IsDirectionReversed ? Bounds.Top : Bounds.Bottom - h;
            fillRect = new BRect(Bounds.Left, top, Bounds.Width, h);
        }
        else
        {
            double w = Bounds.Width * fraction;
            double left = IsDirectionReversed ? Bounds.Right - w : Bounds.Left;
            fillRect = new BRect(left, Bounds.Top, w, Bounds.Height);
        }

        StageControlPaint.FillRounded(context.RenderList, fillRect, _fillColor, theme.PillRadius);
    }
}

public sealed class StageProgressBarFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiProgressBar);

    public UiElement Create(UiElementFactoryContext context) => new StageProgressBar();
}
