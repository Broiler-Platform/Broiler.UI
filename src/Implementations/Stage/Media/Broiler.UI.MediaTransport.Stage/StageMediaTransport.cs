using System;
using Broiler.Graphics.Geometry;
using Broiler.UI.Button.Stage;
using Broiler.UI.Label.Stage;
using Broiler.UI.Slider.Stage;
using Broiler.UI.Stage;

namespace Broiler.UI.MediaTransport.Stage;

/// <summary>
/// Ten-foot floating OSD playback transport bar with an accelerated scrub timeline, tabular time readout,
/// primary Play/Pause pill, Previous/Next/Stop actions, Mute/Volume controls, and Fullscreen/Stage toggle.
/// </summary>
public sealed class StageMediaTransport : UiMediaTransport, IStageThemedControl, IStageFocusMemoryScope
{
    private const double OuterPaddingX = 24;
    private const double OuterPaddingY = 16;

    private readonly StageSlider _seekSlider;
    private readonly StageButton _previousButton;
    private readonly StageButton _playPauseButton;
    private readonly StageButton _stopButton;
    private readonly StageButton _nextButton;
    private readonly StageLabel _timeLabel;
    private readonly StageButton _muteButton;
    private readonly StageSlider _volumeSlider;
    private readonly StageButton _fullscreenButton;
    private bool _syncing;

    public StageMediaTransport()
    {
        _seekSlider = new StageSlider
        {
            AccessibleName = "Playback position in seconds",
            StepFrequency = 0,
            SmallChange = 5,
            LargeChange = 30,
            ValueFormatter = static seconds => FormatTimestamp(TimeSpan.FromSeconds(seconds)),
        };

        _previousButton = new StageButton
        {
            Text = "Previous",
            AccessibleName = "Previous track",
            ShowText = false,
            IconPainter = StageGlyphs.DrawPrevious,
            PreferredSize = new BSize(56, 56),
        };

        _playPauseButton = new StageButton
        {
            Text = "Play",
            AccessibleName = "Play",
            IsDefault = true,
            IconPainter = StageGlyphs.DrawPlay,
            PreferredSize = new BSize(148, 56),
        };

        _stopButton = new StageButton
        {
            Text = "Stop",
            AccessibleName = "Stop",
            ShowText = false,
            IconPainter = StageGlyphs.DrawStop,
            PreferredSize = new BSize(56, 56),
        };

        _nextButton = new StageButton
        {
            Text = "Next",
            AccessibleName = "Next track",
            ShowText = false,
            IconPainter = StageGlyphs.DrawNext,
            PreferredSize = new BSize(56, 56),
        };

        _timeLabel = new StageLabel
        {
            Role = StageTextRole.Clock,
            Text = "00:00 / —",
        };

        _muteButton = new StageButton
        {
            Text = "Mute",
            AccessibleName = "Mute",
            ShowText = false,
            IconPainter = StageGlyphs.DrawVolume,
            PreferredSize = new BSize(56, 56),
        };

        _volumeSlider = new StageSlider
        {
            AccessibleName = "Volume percent",
            Minimum = 0,
            Maximum = 100,
            SmallChange = 5,
            LargeChange = 15,
            PreferredSize = new BSize(150, 48),
            ValueFormatter = static pct => $"{(int)Math.Round(pct)}%",
        };

        _fullscreenButton = new StageButton
        {
            Text = "Exit stage",
            AccessibleName = "Toggle stage fullscreen",
            ShowText = false,
            IconPainter = StageGlyphs.DrawFullscreen,
            PreferredSize = new BSize(56, 56),
        };

        foreach (UiElement child in new UiElement[]
        {
            _seekSlider,
            _previousButton,
            _playPauseButton,
            _stopButton,
            _nextButton,
            _timeLabel,
            _muteButton,
            _volumeSlider,
            _fullscreenButton,
        })
        {
            AddChild(child);
        }

        _playPauseButton.Clicked += (_, _) => RequestPlayPause();
        _stopButton.Clicked += (_, _) => RequestStop();
        _previousButton.Clicked += (_, _) => RequestPrevious();
        _nextButton.Clicked += (_, _) => RequestNext();
        _muteButton.Clicked += (_, _) => RequestMuteToggle();
        _fullscreenButton.Clicked += (_, _) => RequestFullscreenToggle();

        _seekSlider.ValueChanged += (_, _) =>
        {
            if (!_syncing && CanSeek)
                RequestSeek(TimeSpan.FromSeconds(_seekSlider.Value));
        };

        _volumeSlider.ValueChanged += (_, _) =>
        {
            if (!_syncing && CanAdjustVolume)
                RequestVolumeChange(_volumeSlider.Value / 100.0);
        };

        SyncChildrenFromProperties();
    }

    public StageSlider SeekSlider => _seekSlider;
    public StageButton PlayPauseButton => _playPauseButton;
    public StageButton StopButton => _stopButton;
    public StageButton MuteButton => _muteButton;
    public StageSlider VolumeSlider => _volumeSlider;
    public StageButton FullscreenButton => _fullscreenButton;

    public bool IsUserScrubbing => _seekSlider.IsScrubbing || _volumeSlider.IsScrubbing;

    public override void FocusPrimaryAction()
    {
        if (!_playPauseButton.Focus())
            _fullscreenButton.Focus();
    }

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

    protected override void OnTransportStateChanged()
    {
        SyncChildrenFromProperties();
        base.OnTransportStateChanged();
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : 960;
        foreach (UiElement child in Children)
            child.Measure(new BSize(width, 64));

        return new BSize(width, 136);
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        double innerLeft = finalRect.Left + OuterPaddingX;
        double innerRight = Math.Max(innerLeft, finalRect.Right - OuterPaddingX);
        double innerW = Math.Max(0, innerRight - innerLeft);

        double seekTop = finalRect.Top + OuterPaddingY;
        _seekSlider.Arrange(new BRect(innerLeft, seekTop, innerW, 44));

        double rowTop = seekTop + 50;
        double rowH = 56;
        double leftCursor = innerLeft;

        if (_previousButton.Visibility == UiVisibility.Visible)
        {
            _previousButton.Arrange(new BRect(leftCursor, rowTop, 56, rowH));
            leftCursor += 66;
        }
        else
        {
            _previousButton.Arrange(BRect.Empty);
        }

        double playW = Math.Min(148, Math.Max(96, innerW * 0.22));
        _playPauseButton.Arrange(new BRect(leftCursor, rowTop, playW, rowH));
        leftCursor += playW + 12;

        _stopButton.Arrange(new BRect(leftCursor, rowTop, 56, rowH));
        leftCursor += 68;

        if (_nextButton.Visibility == UiVisibility.Visible)
        {
            _nextButton.Arrange(new BRect(leftCursor, rowTop, 56, rowH));
            leftCursor += 68;
        }
        else
        {
            _nextButton.Arrange(BRect.Empty);
        }

        // Right-aligned cluster: Fullscreen, VolumeSlider, Mute
        double rightCursor = innerRight;
        if (_fullscreenButton.Visibility == UiVisibility.Visible)
        {
            rightCursor -= 56;
            _fullscreenButton.Arrange(new BRect(rightCursor, rowTop, 56, rowH));
            rightCursor -= 12;
        }
        else
        {
            _fullscreenButton.Arrange(BRect.Empty);
        }

        bool showVolumeSlider = rightCursor - leftCursor >= 280;
        if (showVolumeSlider)
        {
            double volW = Math.Min(156, Math.Max(100, (rightCursor - leftCursor) * 0.35));
            rightCursor -= volW;
            _volumeSlider.Arrange(new BRect(rightCursor, rowTop + 4, volW, 48));
            rightCursor -= 10;
        }
        else
        {
            _volumeSlider.Arrange(BRect.Empty);
        }

        if (rightCursor - leftCursor >= 64)
        {
            rightCursor -= 56;
            _muteButton.Arrange(new BRect(rightCursor, rowTop, 56, rowH));
            rightCursor -= 16;
        }
        else
        {
            _muteButton.Arrange(BRect.Empty);
        }

        double timeW = Math.Max(0, rightCursor - leftCursor);
        _timeLabel.Arrange(timeW >= 60 ? new BRect(leftCursor, rowTop, timeW, rowH) : BRect.Empty);
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        StageControlPaint.FillRounded(context.RenderList, Bounds, theme.ScrimBottom, theme.CardRadius);
        StageControlPaint.StrokeRounded(context.RenderList, Bounds, theme.Border, theme.CardRadius, 1.0);

        base.RenderCore(context);
    }

    private void SyncChildrenFromProperties()
    {
        _syncing = true;
        try
        {
            _playPauseButton.IsEnabled = CanPlayPause;
            _playPauseButton.Text = IsPlaying ? "Pause" : "Play";
            _playPauseButton.AccessibleName = _playPauseButton.Text;
            _playPauseButton.IconPainter = IsPlaying ? StageGlyphs.DrawPause : StageGlyphs.DrawPlay;

            _stopButton.IsEnabled = CanStop;
            _previousButton.Visibility = CanStepTrack ? UiVisibility.Visible : UiVisibility.Collapsed;
            _nextButton.Visibility = CanStepTrack ? UiVisibility.Visible : UiVisibility.Collapsed;
            _previousButton.IsEnabled = CanStepTrack;
            _nextButton.IsEnabled = CanStepTrack;

            _seekSlider.IsEnabled = CanSeek && Duration > TimeSpan.Zero;
            _seekSlider.Maximum = Math.Max(1.0, Duration.TotalSeconds);
            _seekSlider.BufferedValue = Math.Clamp(BufferedDuration.TotalSeconds, 0, _seekSlider.Maximum);
            if (!_seekSlider.IsScrubbing)
                _seekSlider.Value = Math.Clamp(Position.TotalSeconds, 0, _seekSlider.Maximum);

            _muteButton.IsEnabled = CanAdjustVolume;
            _muteButton.Text = IsMuted ? "Unmute" : "Mute";
            _muteButton.AccessibleName = _muteButton.Text;
            _muteButton.IconPainter = IsMuted || Volume <= 0.001 ? StageGlyphs.DrawMuted : StageGlyphs.DrawVolume;

            _volumeSlider.IsEnabled = CanAdjustVolume;
            if (!_volumeSlider.IsScrubbing)
                _volumeSlider.Value = Math.Round(Volume * 100.0);

            _fullscreenButton.Visibility = ShowFullscreenButton ? UiVisibility.Visible : UiVisibility.Collapsed;
            _fullscreenButton.AccessibleName = IsFullscreen ? "Exit stage mode" : "Enter stage mode";

            string durationPart = Duration > TimeSpan.Zero ? FormatTimestamp(Duration) : "—";
            _timeLabel.Text = $"{FormatTimestamp(Position)} / {durationPart}";
        }
        finally
        {
            _syncing = false;
        }
    }
}

public sealed class StageMediaTransportFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiMediaTransport);

    public UiElement Create(UiElementFactoryContext context) => new StageMediaTransport();
}
