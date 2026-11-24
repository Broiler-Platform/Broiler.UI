using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.UI.Stage;

namespace Broiler.UI.ImageView.Stage;

/// <summary>
/// Stage image presentation control with dark artwork matting, rounded corners, and uniform/cover stretch modes.
/// </summary>
public sealed class StageImageView : UiImageView, IStageThemedControl
{
    private BColor _matBackground = StageControlPaint.Theme.Surface;
    private double _cornerRadius = StageControlPaint.Theme.CardRadius;

    public BColor MatBackground
    {
        get => _matBackground;
        set { _matBackground = value; Invalidate(UiInvalidationKind.Render); }
    }

    public double CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (value < 0 || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Corner radius must be finite and non-negative.");
            _cornerRadius = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _matBackground = theme.Surface;
        _cornerRadius = theme.CardRadius;
        Invalidate(UiInvalidationKind.Render);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        if (!PreferredSize.IsEmpty)
            return PreferredSize;

        BSize natural = NaturalImageSize;
        if (natural.IsEmpty)
        {
            return new BSize(
                double.IsFinite(availableSize.Width) ? availableSize.Width : 240,
                double.IsFinite(availableSize.Height) ? availableSize.Height : 135);
        }

        double w = double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, natural.Width) : natural.Width;
        double h = double.IsFinite(availableSize.Height) ? Math.Min(availableSize.Height, natural.Height) : natural.Height;
        return new BSize(w, h);
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        if (_matBackground.A > 0)
            StageControlPaint.FillRounded(context.RenderList, Bounds, _matBackground, _cornerRadius);

        if (!Image.IsValid)
            return;

        BRect src = SourceRect ?? new BRect(0, 0, Image.PixelSize.Width, Image.PixelSize.Height);
        if (src.IsEmpty)
            return;

        BRect dest = ComputeDestination(src.Size, Bounds, Stretch);
        if (dest.IsEmpty)
            return;

        context.RenderList.PushClip(Bounds);
        context.RenderList.DrawImage(Image, src, dest, Opacity);
        context.RenderList.PopClip();
    }

    private static BRect ComputeDestination(BSize source, BRect box, UiImageStretch stretch)
    {
        if (source.IsEmpty || box.IsEmpty)
            return BRect.Empty;

        return stretch switch
        {
            UiImageStretch.None => new BRect(
                box.Left + ((box.Width - source.Width) * 0.5),
                box.Top + ((box.Height - source.Height) * 0.5),
                source.Width,
                source.Height),
            UiImageStretch.Fill => box,
            UiImageStretch.UniformToFill => ScaleBox(source, box, Math.Max(box.Width / source.Width, box.Height / source.Height)),
            _ => ScaleBox(source, box, Math.Min(box.Width / source.Width, box.Height / source.Height)),
        };
    }

    private static BRect ScaleBox(BSize source, BRect box, double scale)
    {
        double w = source.Width * scale;
        double h = source.Height * scale;
        return new BRect(
            box.Left + ((box.Width - w) * 0.5),
            box.Top + ((box.Height - h) * 0.5),
            w,
            h);
    }
}

public sealed class StageImageViewFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiImageView);

    public UiElement Create(UiElementFactoryContext context) => new StageImageView();
}
