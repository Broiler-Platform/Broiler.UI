using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.MediaCard.Stage;

/// <summary>
/// Ten-foot focusable media poster/thumbnail/folder card with focus zoom, outer halo, badge pill,
/// artwork placeholder glyphs, and bottom playback-resume bar.
/// </summary>
public sealed class StageMediaCard : UiMediaCard, IStageThemedControl
{
    private bool _isHovering;
    private bool _isPressed;

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        double w = PreferredSize.Width;
        double artH = AspectRatio switch
        {
            UiMediaAspectRatio.Poster => w * 1.42,
            UiMediaAspectRatio.Square => w,
            _ => w * 0.5625,
        };
        double footerH = string.IsNullOrEmpty(Subtitle) ? 56 : 78;
        double h = Math.Max(PreferredSize.Height, artH + footerH);
        return new BSize(
            double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, w) : w,
            double.IsFinite(availableSize.Height) ? Math.Min(availableSize.Height, h) : h);
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        bool focused = IsFocused && (Session?.IsFocusVisible ?? true);
        BRect visual = focused && IsEnabled
            ? StageControlPaint.ScaleAroundCenter(Bounds, theme.EffectiveFocusScale)
            : Bounds;

        BColor cardFill = _isPressed
            ? theme.AccentSoft
            : (focused || _isHovering ? theme.SurfaceElevated : theme.Surface);
        BColor stroke = focused || _isHovering ? theme.BorderStrong : theme.Border;

        StageControlPaint.FillRounded(context.RenderList, visual, cardFill, theme.CardRadius);
        StageControlPaint.StrokeRounded(context.RenderList, visual, stroke, theme.CardRadius, 1.5);

        double footerH = string.IsNullOrEmpty(Subtitle) ? 54 : 74;
        double artH = Math.Max(40, visual.Height - footerH - 16);
        BRect artBox = new(visual.Left + 10, visual.Top + 10, Math.Max(0, visual.Width - 20), artH);
        StageControlPaint.FillRounded(context.RenderList, artBox, theme.Backdrop, Math.Max(4, theme.CardRadius - 4));

        if (Artwork.IsValid && !Artwork.PixelSize.IsEmpty)
        {
            BRect src = new(0, 0, Artwork.PixelSize.Width, Artwork.PixelSize.Height);
            double scale = Math.Min(artBox.Width / src.Width, artBox.Height / src.Height);
            double dw = src.Width * scale;
            double dh = src.Height * scale;
            BRect dst = new(artBox.Left + ((artBox.Width - dw) * 0.5), artBox.Top + ((artBox.Height - dh) * 0.5), dw, dh);
            context.RenderList.PushClip(artBox);
            context.RenderList.DrawImage(Artwork, src, dst);
            context.RenderList.PopClip();
        }
        else
        {
            double glyphExtent = Math.Min(48, Math.Min(artBox.Width, artBox.Height) * 0.45);
            BRect glyphRect = new(
                artBox.Left + ((artBox.Width - glyphExtent) * 0.5),
                artBox.Top + ((artBox.Height - glyphExtent) * 0.5),
                glyphExtent,
                glyphExtent);
            BColor glyphColor = focused ? theme.AccentText : theme.TextMuted;
            switch (Kind)
            {
                case UiMediaCardKind.Folder:
                    StageGlyphs.DrawFolder(context.RenderList, glyphRect, glyphColor);
                    break;
                case UiMediaCardKind.Audio:
                    StageGlyphs.DrawAudioWave(context.RenderList, glyphRect, glyphColor);
                    break;
                default:
                    StageGlyphs.DrawPlay(context.RenderList, glyphRect, glyphColor);
                    break;
            }
        }

        if (!string.IsNullOrWhiteSpace(BadgeText))
        {
            BSize badgeSize = BTextMeasurer.Measure(BadgeText, theme.FontCaption).Size;
            double bw = Math.Min(artBox.Width - 12, badgeSize.Width + 16);
            BRect badgeRect = new(artBox.Right - bw - 8, artBox.Top + 8, bw, 26);
            StageControlPaint.FillRounded(context.RenderList, badgeRect, theme.ScrimBottom, theme.PillRadius);
            StageControlPaint.DrawText(context.RenderList, BadgeText, theme.FontCaption, theme.Text, badgeRect, centerHorizontally: true);
        }

        if (ResumeProgress > 0)
        {
            BRect barTrack = new(artBox.Left + 6, artBox.Bottom - 8, Math.Max(0, artBox.Width - 12), 5);
            StageControlPaint.FillRounded(context.RenderList, barTrack, theme.Border, theme.PillRadius);
            StageControlPaint.FillRounded(
                context.RenderList,
                new BRect(barTrack.Left, barTrack.Top, barTrack.Width * ResumeProgress, barTrack.Height),
                theme.Accent,
                theme.PillRadius);
        }

        double textLeft = visual.Left + 14;
        double textW = Math.Max(0, visual.Width - 28);
        if (!string.IsNullOrEmpty(Subtitle))
        {
            StageControlPaint.DrawText(
                context.RenderList,
                Title,
                theme.FontBody,
                IsEnabled ? theme.Text : theme.TextDisabled,
                new BRect(textLeft, artBox.Bottom + 6, textW, 30));
            StageControlPaint.DrawText(
                context.RenderList,
                Subtitle,
                theme.FontCaption,
                theme.TextMuted,
                new BRect(textLeft, artBox.Bottom + 36, textW, 24));
        }
        else
        {
            StageControlPaint.DrawText(
                context.RenderList,
                Title,
                theme.FontBody,
                IsEnabled ? theme.Text : theme.TextDisabled,
                new BRect(textLeft, artBox.Bottom + 6, textW, visual.Bottom - artBox.Bottom - 10));
        }

        if (focused)
            StageControlPaint.DrawFocusHalo(context.RenderList, visual, theme.CardRadius, theme);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsEnabled)
            return false;

        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action) && action == UiNavigationAction.Select)
        {
            Activate();
            return true;
        }

        if (input.Kind == UiInputEventKind.PointerMove)
        {
            bool inside = Bounds.Contains(input.Position);
            if (_isHovering != inside)
            {
                _isHovering = inside;
                Invalidate(UiInvalidationKind.Render);
            }
            return false;
        }

        if (input.Kind == UiInputEventKind.PointerButton && input.MouseButton == MouseButton.Left)
        {
            if (input.MouseButtonTransition == MouseButtonTransition.Down && Bounds.Contains(input.Position))
            {
                Focus();
                Session?.CaptureInput(this);
                _isPressed = true;
                Invalidate(UiInvalidationKind.Render);
                return true;
            }

            if (input.MouseButtonTransition == MouseButtonTransition.Up && _isPressed)
            {
                _isPressed = false;
                Session?.ReleaseInputCapture(this);
                Invalidate(UiInvalidationKind.Render);
                if (Bounds.Contains(input.Position))
                    Activate();
                return true;
            }
        }

        return base.OnInput(input);
    }
}

public sealed class StageMediaCardFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiMediaCard);

    public UiElement Create(UiElementFactoryContext context) => new StageMediaCard();
}
