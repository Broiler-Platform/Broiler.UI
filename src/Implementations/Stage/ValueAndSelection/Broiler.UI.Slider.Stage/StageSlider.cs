using System;
using System.Collections.Generic;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.Slider.Stage;

/// <summary>
/// Ten-foot scrubbable slider with buffered-progress rendering, chapter markers, floating value/timestamp badge,
/// hold-acceleration, and orthogonal D-pad pass-through so vertical focus movement never gets trapped on a horizontal bar.
/// </summary>
public sealed class StageSlider : UiSlider, IStageThemedControl
{
    private const double TrackThickness = 12;
    private const double FocusedTrackThickness = 16;
    private const double ThumbDiameter = 24;

    private double _bufferedValue;
    private IReadOnlyList<double> _chapterMarkers = [];
    private Func<double, string>? _valueFormatter;
    private bool _isDragging;
    private TimeSpan _lastKeyStepAt = TimeSpan.MinValue;
    private int _consecutiveSteps;

    public StageSlider()
    {
        PreferredSize = new BSize(320, 48);
    }

    public double BufferedValue
    {
        get => _bufferedValue;
        set
        {
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Buffered value must be finite.");
            if (_bufferedValue.Equals(value))
                return;
            _bufferedValue = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public IReadOnlyList<double> ChapterMarkers
    {
        get => _chapterMarkers;
        set
        {
            _chapterMarkers = value ?? [];
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public Func<double, string>? ValueFormatter
    {
        get => _valueFormatter;
        set
        {
            _valueFormatter = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public bool IsScrubbing => _isDragging;

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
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
        bool focused = IsFocused && (Session?.IsFocusVisible ?? true);
        double thickness = focused || _isDragging ? FocusedTrackThickness : TrackThickness;

        BRect track = ComputeTrackRect(thickness);
        BColor trackColor = IsEnabled ? theme.Border : theme.SurfaceDisabled;
        BColor fillColor = !IsEnabled
            ? theme.TextDisabled
            : (focused || _isDragging ? theme.AccentHover : theme.Accent);

        StageControlPaint.FillRounded(context.RenderList, track, trackColor, theme.PillRadius);

        // Buffered range (when above Minimum)
        double range = Maximum - Minimum;
        if (range > 0 && _bufferedValue > Minimum && Orientation == UiSliderOrientation.Horizontal)
        {
            double bufNorm = Math.Clamp((_bufferedValue - Minimum) / range, 0, 1);
            double bufW = track.Width * bufNorm;
            double bufLeft = IsDirectionReversed ? track.Right - bufW : track.Left;
            StageControlPaint.FillRounded(
                context.RenderList,
                new BRect(bufLeft, track.Top, bufW, track.Height),
                theme.BorderStrong,
                theme.PillRadius);
        }

        // Active progress fill
        double norm = Math.Clamp(NormalizedValue, 0, 1);
        double visualNorm = IsDirectionReversed ? 1.0 - norm : norm;
        if (Orientation == UiSliderOrientation.Horizontal)
        {
            double fillW = track.Width * norm;
            double fillLeft = IsDirectionReversed ? track.Right - fillW : track.Left;
            StageControlPaint.FillRounded(
                context.RenderList,
                new BRect(fillLeft, track.Top, fillW, track.Height),
                fillColor,
                theme.PillRadius);
        }
        else
        {
            double fillH = track.Height * norm;
            double fillTop = IsDirectionReversed ? track.Top : track.Bottom - fillH;
            StageControlPaint.FillRounded(
                context.RenderList,
                new BRect(track.Left, fillTop, track.Width, fillH),
                fillColor,
                theme.PillRadius);
        }

        // Chapter ticks
        if (range > 0 && _chapterMarkers.Count > 0 && Orientation == UiSliderOrientation.Horizontal)
        {
            foreach (double marker in _chapterMarkers)
            {
                if (marker <= Minimum || marker >= Maximum)
                    continue;
                double mNorm = (marker - Minimum) / range;
                if (IsDirectionReversed)
                    mNorm = 1.0 - mNorm;
                double x = track.Left + (track.Width * mNorm);
                context.RenderList.FillRect(new BRect(x - 1, track.Top, 2, track.Height), theme.Backdrop);
            }
        }

        // Thumb + outer halo
        if (IsEnabled)
        {
            BRect thumb = ComputeThumbRect(track, visualNorm);
            StageControlPaint.FillRounded(context.RenderList, thumb, theme.OnAccent, theme.PillRadius);
            StageControlPaint.StrokeRounded(context.RenderList, thumb, fillColor, theme.PillRadius, 2.5);
            if (focused)
                StageControlPaint.DrawFocusHalo(context.RenderList, thumb, theme.PillRadius, theme);

            if ((focused || _isDragging) && _valueFormatter is not null)
            {
                string badgeText = _valueFormatter(Value);
                if (!string.IsNullOrEmpty(badgeText))
                {
                    context.Defer(ctx => RenderValueBadge(ctx, thumb, badgeText, theme));
                }
            }
        }
    }

    private static void RenderValueBadge(UiRenderContext context, BRect thumb, string text, StageThemeTokens theme)
    {
        BSize textSize = BTextMeasurer.Measure(text, theme.FontClock).Size;
        double w = textSize.Width + 24;
        double h = Math.Max(32, textSize.Height + 10);
        double x = thumb.Left + (thumb.Width * 0.5) - (w * 0.5);
        double y = Math.Max(4, thumb.Top - h - 10);
        if (context.Session.Host.ViewportSize.Width > w)
            x = Math.Clamp(x, 8, context.Session.Host.ViewportSize.Width - w - 8);

        var badge = new BRect(x, y, w, h);
        StageControlPaint.FillRounded(context.RenderList, badge, theme.SurfaceElevated, theme.PillRadius);
        StageControlPaint.StrokeRounded(context.RenderList, badge, theme.FocusHalo, theme.PillRadius, 1.5);
        StageControlPaint.DrawText(context.RenderList, text, theme.FontClock, theme.Text, badge, centerHorizontally: true, ellipsis: false);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsEnabled)
            return false;

        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action))
        {
            if (Orientation == UiSliderOrientation.Horizontal)
            {
                if (action == UiNavigationAction.Left)
                {
                    StepWithAcceleration(IsDirectionReversed ? 1 : -1);
                    return true;
                }
                if (action == UiNavigationAction.Right)
                {
                    StepWithAcceleration(IsDirectionReversed ? -1 : 1);
                    return true;
                }
            }
            else
            {
                if (action == UiNavigationAction.Up)
                {
                    StepWithAcceleration(IsDirectionReversed ? -1 : 1);
                    return true;
                }
                if (action == UiNavigationAction.Down)
                {
                    StepWithAcceleration(IsDirectionReversed ? 1 : -1);
                    return true;
                }
            }

            if (action == UiNavigationAction.PageUp)
            {
                ChangeByLargeStep(1);
                return true;
            }
            if (action == UiNavigationAction.PageDown)
            {
                ChangeByLargeStep(-1);
                return true;
            }

            // Orthogonal directions intentionally return false so StageSpatialNavigator moves focus across rows.
            return false;
        }

        if (input.Kind == UiInputEventKind.PointerButton && input.MouseButton == MouseButton.Left)
        {
            if (input.MouseButtonTransition == MouseButtonTransition.Down && Bounds.Contains(input.Position))
            {
                Focus();
                Session?.CaptureInput(this);
                _isDragging = true;
                UpdateFromPointer(input.Position);
                return true;
            }

            if (input.MouseButtonTransition == MouseButtonTransition.Up && _isDragging)
            {
                _isDragging = false;
                Session?.ReleaseInputCapture(this);
                UpdateFromPointer(input.Position);
                Invalidate(UiInvalidationKind.Render);
                return true;
            }
        }

        if (input.Kind == UiInputEventKind.PointerMove && _isDragging)
        {
            UpdateFromPointer(input.Position);
            return true;
        }

        return base.OnInput(input);
    }

    private void StepWithAcceleration(int sign)
    {
        TimeSpan now = Session?.Clock.Now.Elapsed ?? TimeSpan.Zero;
        if (_lastKeyStepAt != TimeSpan.MinValue && (now - _lastKeyStepAt) <= TimeSpan.FromMilliseconds(260))
            _consecutiveSteps++;
        else
            _consecutiveSteps = 0;

        _lastKeyStepAt = now;
        int multiplier = _consecutiveSteps >= 12 ? 6 : (_consecutiveSteps >= 5 ? 3 : 1);
        for (int i = 0; i < multiplier; i++)
            ChangeBySmallStep(sign);
    }

    private void UpdateFromPointer(BPoint pointer)
    {
        BRect track = ComputeTrackRect(TrackThickness);
        if (track.IsEmpty)
            return;

        double normalized = Orientation == UiSliderOrientation.Horizontal
            ? (pointer.X - track.Left) / Math.Max(1, track.Width)
            : 1.0 - ((pointer.Y - track.Top) / Math.Max(1, track.Height));

        SetValueFromNormalized(Math.Clamp(normalized, 0, 1));
    }

    private BRect ComputeTrackRect(double thickness)
    {
        double pad = ThumbDiameter * 0.5;
        if (Orientation == UiSliderOrientation.Horizontal)
        {
            double w = Math.Max(0, Bounds.Width - (pad * 2));
            return new BRect(Bounds.Left + pad, Bounds.Top + ((Bounds.Height - thickness) * 0.5), w, thickness);
        }

        double h = Math.Max(0, Bounds.Height - (pad * 2));
        return new BRect(Bounds.Left + ((Bounds.Width - thickness) * 0.5), Bounds.Top + pad, thickness, h);
    }

    private BRect ComputeThumbRect(BRect track, double visualNorm)
    {
        if (Orientation == UiSliderOrientation.Horizontal)
        {
            double cx = track.Left + (track.Width * visualNorm);
            double cy = track.Top + (track.Height * 0.5);
            return new BRect(cx - (ThumbDiameter * 0.5), cy - (ThumbDiameter * 0.5), ThumbDiameter, ThumbDiameter);
        }
        else
        {
            double cx = track.Left + (track.Width * 0.5);
            double cy = track.Bottom - (track.Height * visualNorm);
            return new BRect(cx - (ThumbDiameter * 0.5), cy - (ThumbDiameter * 0.5), ThumbDiameter, ThumbDiameter);
        }
    }
}

public sealed class StageSliderFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiSlider);

    public UiElement Create(UiElementFactoryContext context) => new StageSlider();
}
