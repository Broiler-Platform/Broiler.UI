using System;
using System.Collections.Generic;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.UI.Stage;

namespace Broiler.UI.MediaStage.Stage;

/// <summary>
/// Full-bleed cinema playback stage managing video viewport bounds, audio artwork/waveform visualization,
/// subtitle lift above visible OSD chrome, and top/bottom auto-hiding overlays.
/// </summary>
public sealed class StageMediaStage : UiMediaStage, IStageThemedControl
{
    private const double EdgeMargin = 28;
    private const double HeaderBarHeight = 84;
    private const double DefaultTransportHeight = 136;

    private UiElement? _headerActions;
    private UiElement? _transportOverlay;
    private BRect _headerScrimRect;
    private BRect _transportRect;
    private BRect _captionSafeRect;

    public StageMediaStage()
    {
        Focusable = true;
    }

    /// <summary>
    /// Optional action bar rendered on the right side of the top OSD scrim (e.g., Back to Folder, Open Media).
    /// </summary>
    public UiElement? HeaderActions
    {
        get => _headerActions;
        set
        {
            ThrowIfDisposed();
            if (ReferenceEquals(_headerActions, value))
                return;
            if (_headerActions is not null)
                RemoveChild(_headerActions);
            _headerActions = value;
            if (_headerActions is not null)
            {
                AddChild(_headerActions);
                SetHiddenFromAccessibility(_headerActions, !IsChromeVisible);
            }
        }
    }

    /// <summary>
    /// Optional bottom transport bar (typically <c>StageMediaTransport</c>) concealed automatically when
    /// <see cref="UiMediaStage.IsChromeVisible"/> becomes <see langword="false"/>.
    /// </summary>
    public UiElement? TransportOverlay
    {
        get => _transportOverlay;
        set
        {
            ThrowIfDisposed();
            if (ReferenceEquals(_transportOverlay, value))
                return;
            if (_transportOverlay is not null)
                RemoveChild(_transportOverlay);
            _transportOverlay = value;
            if (_transportOverlay is not null)
            {
                AddChild(_transportOverlay);
                SetHiddenFromAccessibility(_transportOverlay, !IsChromeVisible);
            }
        }
    }

    public override BRect VideoViewportBounds => Bounds.Width > 2 && Bounds.Height > 2 ? Bounds : BRect.Empty;

    public override BRect CaptionSafeBounds => _captionSafeRect;

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        foreach (UiElement child in Children)
        {
            if (child is IStageThemedControl themed)
                themed.ApplyStageTheme(theme);
        }
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    }

    protected override void OnChromeVisibilityChanged(bool visible)
    {
        if (_headerActions is not null)
            SetHiddenFromAccessibility(_headerActions, !visible);
        if (_transportOverlay is not null)
            SetHiddenFromAccessibility(_transportOverlay, !visible);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        BSize resolved = new(
            double.IsFinite(availableSize.Width) ? availableSize.Width : 1280,
            double.IsFinite(availableSize.Height) ? availableSize.Height : 720);

        double innerW = Math.Max(0, resolved.Width - (EdgeMargin * 2));
        _headerActions?.Measure(new BSize(innerW * 0.55, HeaderBarHeight));
        _transportOverlay?.Measure(new BSize(innerW, DefaultTransportHeight));
        return resolved;
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        double innerLeft = finalRect.Left + EdgeMargin;
        double innerW = Math.Max(0, finalRect.Width - (EdgeMargin * 2));

        _headerScrimRect = new BRect(innerLeft, finalRect.Top + EdgeMargin, innerW, HeaderBarHeight);
        if (_headerActions is not null)
        {
            double actionW = Math.Min(innerW * 0.58, _headerActions.DesiredSize.Width);
            double actionH = Math.Min(HeaderBarHeight - 16, Math.Max(56, _headerActions.DesiredSize.Height));
            _headerActions.Arrange(new BRect(
                _headerScrimRect.Right - actionW - 16,
                _headerScrimRect.Top + ((HeaderBarHeight - actionH) * 0.5),
                actionW,
                actionH));
        }

        double transportH = _transportOverlay is not null && _transportOverlay.DesiredSize.Height > 0
            ? _transportOverlay.DesiredSize.Height
            : DefaultTransportHeight;
        _transportRect = new BRect(
            innerLeft,
            Math.Max(finalRect.Top + EdgeMargin, finalRect.Bottom - EdgeMargin - transportH),
            innerW,
            Math.Min(transportH, Math.Max(0, finalRect.Height - (EdgeMargin * 2))));
        _transportOverlay?.Arrange(_transportRect);

        // Lift captions smoothly above the bottom transport bar when OSD chrome is shown; rest near the bottom when concealed.
        double captionBottom = IsChromeVisible && _transportOverlay is not null
            ? _transportRect.Top - 18
            : finalRect.Bottom - EdgeMargin - 16;
        double captionHeight = Math.Min(110, Math.Max(48, finalRect.Height * 0.14));
        _captionSafeRect = new BRect(
            innerLeft + (innerW * 0.08),
            Math.Max(finalRect.Top + EdgeMargin, captionBottom - captionHeight),
            innerW * 0.84,
            captionHeight);
    }

    protected override bool ShouldHitTestChildren(BPoint point) => IsChromeVisible;

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);

        // When a native child video surface is actively presenting, avoid painting opaque status text over it;
        // still paint the backdrop matte for letterbox edges and OSD scrims when chrome is visible.
        context.RenderList.FillRect(Bounds, theme.Backdrop);

        switch (PresentationKind)
        {
            case UiMediaPresentationKind.Audio:
                RenderAudioCanvas(context, theme);
                break;
            case UiMediaPresentationKind.Video:
                if (!IsLiveVideoSurfaceActive)
                    RenderVideoPlaceholder(context, theme);
                break;
            default:
                RenderVideoPlaceholder(context, theme);
                break;
        }

        if (!string.IsNullOrWhiteSpace(CaptionText) && !_captionSafeRect.IsEmpty)
            RenderCaptions(context, theme);

        if (IsChromeVisible)
        {
            RenderHeaderScrim(context, theme);
            _headerActions?.Render(context);
            _transportOverlay?.Render(context);
        }
    }

    private void RenderAudioCanvas(UiRenderContext context, StageThemeTokens theme)
    {
        double topLimit = IsChromeVisible ? _headerScrimRect.Bottom + 24 : Bounds.Top + 48;
        double bottomLimit = IsChromeVisible && _transportOverlay is not null
            ? _transportRect.Top - 24
            : Bounds.Bottom - 48;
        BRect stage = new(
            Bounds.Left + (EdgeMargin * 1.5),
            topLimit,
            Math.Max(0, Bounds.Width - (EdgeMargin * 3)),
            Math.Max(0, bottomLimit - topLimit));

        if (stage.Width < 80 || stage.Height < 60)
            return;

        if (Artwork.IsValid && !Artwork.PixelSize.IsEmpty)
        {
            double artSize = Math.Min(280, Math.Min(stage.Width * 0.38, stage.Height * 0.82));
            BRect artRect = new(
                stage.Left + ((stage.Width - artSize) * 0.5),
                stage.Top + ((stage.Height - artSize) * 0.5),
                artSize,
                artSize);
            StageControlPaint.FillRounded(context.RenderList, artRect, theme.Surface, theme.CardRadius);
            context.RenderList.PushClip(artRect);
            context.RenderList.DrawImage(
                Artwork,
                new BRect(0, 0, Artwork.PixelSize.Width, Artwork.PixelSize.Height),
                artRect);
            context.RenderList.PopClip();
            return;
        }

        IReadOnlyList<float> peaks = WaveformPeaks;
        if (peaks.Count == 0)
        {
            double iconSize = Math.Min(112, Math.Min(stage.Width, stage.Height) * 0.45);
            BRect iconRect = new(
                stage.Left + ((stage.Width - iconSize) * 0.5),
                stage.Top + ((stage.Height - iconSize) * 0.5),
                iconSize,
                iconSize);
            StageGlyphs.DrawAudioWave(context.RenderList, iconRect, theme.AccentText);
            return;
        }

        int barCount = peaks.Count;
        double slotW = stage.Width / barCount;
        double barW = Math.Max(2.5, slotW - 3.0);
        double centerY = stage.Top + (stage.Height * 0.5);
        for (int i = 0; i < barCount; i++)
        {
            double normalized = Math.Clamp(Math.Max(0.08, peaks[i]), 0.08, 1.0);
            double h = Math.Max(6, normalized * (stage.Height * 0.82));
            double x = stage.Left + (i * slotW);
            bool played = (double)i / barCount <= PlaybackProgress;
            BColor barColor = played ? theme.AccentHover : theme.BorderStrong;
            StageControlPaint.FillRounded(
                context.RenderList,
                new BRect(x, centerY - (h * 0.5), barW, h),
                barColor,
                barW * 0.5);
        }
    }

    private void RenderVideoPlaceholder(UiRenderContext context, StageThemeTokens theme)
    {
        if (Bounds.Width < 120 || Bounds.Height < 100)
            return;

        double centerY = Bounds.Top + (Bounds.Height * 0.5);
        string title = string.IsNullOrWhiteSpace(Headline) ? "Ready to play" : Headline;
        StageControlPaint.DrawText(
            context.RenderList,
            title,
            theme.FontTitle,
            theme.Text,
            new BRect(Bounds.Left + 48, centerY - 36, Math.Max(0, Bounds.Width - 96), 44),
            centerHorizontally: true);

        if (!string.IsNullOrWhiteSpace(MetadataText))
        {
            StageControlPaint.DrawText(
                context.RenderList,
                MetadataText,
                theme.FontSubtitle,
                theme.TextMuted,
                new BRect(Bounds.Left + 48, centerY + 14, Math.Max(0, Bounds.Width - 96), 34),
                centerHorizontally: true);
        }
    }

    private void RenderHeaderScrim(UiRenderContext context, StageThemeTokens theme)
    {
        if (_headerScrimRect.IsEmpty)
            return;

        StageControlPaint.FillRounded(context.RenderList, _headerScrimRect, theme.ScrimTop, theme.CardRadius);
        StageControlPaint.StrokeRounded(context.RenderList, _headerScrimRect, theme.Border, theme.CardRadius, 1.0);

        double rightReserved = _headerActions is not null ? _headerActions.Bounds.Width + 32 : 24;
        double textW = Math.Max(0, _headerScrimRect.Width - 48 - rightReserved);
        if (textW <= 0)
            return;

        string headline = string.IsNullOrWhiteSpace(Headline) ? "Broadplay Stage" : Headline;
        if (!string.IsNullOrWhiteSpace(MetadataText))
        {
            StageControlPaint.DrawText(
                context.RenderList,
                headline,
                theme.FontSubtitle,
                theme.Text,
                new BRect(_headerScrimRect.Left + 24, _headerScrimRect.Top + 12, textW, 32));
            StageControlPaint.DrawText(
                context.RenderList,
                MetadataText,
                theme.FontCaption,
                theme.TextMuted,
                new BRect(_headerScrimRect.Left + 24, _headerScrimRect.Top + 46, textW, 24));
        }
        else
        {
            StageControlPaint.DrawText(
                context.RenderList,
                headline,
                theme.FontSubtitle,
                theme.Text,
                new BRect(_headerScrimRect.Left + 24, _headerScrimRect.Top, textW, _headerScrimRect.Height));
        }
    }

    private void RenderCaptions(UiRenderContext context, StageThemeTokens theme)
    {
        BSize size = BTextMeasurer.Measure(CaptionText, theme.FontSubtitle).Size;
        double boxW = Math.Min(_captionSafeRect.Width, size.Width + 36);
        double boxH = Math.Min(_captionSafeRect.Height, Math.Max(46, size.Height + 18));
        BRect pill = new(
            _captionSafeRect.Left + ((_captionSafeRect.Width - boxW) * 0.5),
            _captionSafeRect.Bottom - boxH,
            boxW,
            boxH);
        StageControlPaint.FillRounded(context.RenderList, pill, theme.ScrimBottom, theme.ControlRadius);
        StageControlPaint.DrawText(context.RenderList, CaptionText, theme.FontSubtitle, theme.Text, pill, centerHorizontally: true);
    }
}

public sealed class StageMediaStageFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiMediaStage);

    public UiElement Create(UiElementFactoryContext context) => new StageMediaStage();
}
