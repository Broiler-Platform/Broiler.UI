using System;
using System.Collections.Generic;
using System.Globalization;

namespace Broiler.UI.MediaTransport;

public sealed class UiMediaSeekEventArgs(TimeSpan position) : EventArgs
{
    public TimeSpan Position { get; } = position < TimeSpan.Zero ? TimeSpan.Zero : position;
}

public sealed class UiMediaVolumeChangedEventArgs(double volume) : EventArgs
{
    public double Volume { get; } = Math.Clamp(volume, 0, 1);
}

/// <summary>
/// Platform-neutral contract for an individually accessible audio/video playback transport bar.
/// </summary>
public abstract class UiMediaTransport : UiElement
{
    private bool _isPlaying;
    private bool _canPlayPause;
    private bool _canStop;
    private bool _canSeek;
    private bool _canStepTrack;
    private bool _canAdjustVolume;
    private bool _isMuted;
    private double _volume = 1.0;
    private TimeSpan _position;
    private TimeSpan _duration;
    private TimeSpan _bufferedDuration;
    private bool _showFullscreenButton = true;
    private bool _isFullscreen;

    public event EventHandler? PlayPauseRequested;
    public event EventHandler? StopRequested;
    public event EventHandler? PreviousRequested;
    public event EventHandler? NextRequested;
    public event EventHandler<UiMediaSeekEventArgs>? SeekRequested;
    public event EventHandler? MuteToggleRequested;
    public event EventHandler<UiMediaVolumeChangedEventArgs>? VolumeChangeRequested;
    public event EventHandler? FullscreenToggleRequested;

    public bool IsPlaying
    {
        get => _isPlaying;
        set { if (_isPlaying != value) { _isPlaying = value; OnTransportStateChanged(); } }
    }

    public bool CanPlayPause
    {
        get => _canPlayPause;
        set { if (_canPlayPause != value) { _canPlayPause = value; OnTransportStateChanged(); } }
    }

    public bool CanStop
    {
        get => _canStop;
        set { if (_canStop != value) { _canStop = value; OnTransportStateChanged(); } }
    }

    public bool CanSeek
    {
        get => _canSeek;
        set { if (_canSeek != value) { _canSeek = value; OnTransportStateChanged(); } }
    }

    public bool CanStepTrack
    {
        get => _canStepTrack;
        set { if (_canStepTrack != value) { _canStepTrack = value; OnTransportStateChanged(); } }
    }

    public bool CanAdjustVolume
    {
        get => _canAdjustVolume;
        set { if (_canAdjustVolume != value) { _canAdjustVolume = value; OnTransportStateChanged(); } }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set { if (_isMuted != value) { _isMuted = value; OnTransportStateChanged(); } }
    }

    public double Volume
    {
        get => _volume;
        set
        {
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Volume must be finite.");
            double clamped = Math.Clamp(value, 0, 1);
            if (!_volume.Equals(clamped))
            {
                _volume = clamped;
                OnTransportStateChanged();
            }
        }
    }

    public TimeSpan Position
    {
        get => _position;
        set
        {
            TimeSpan clamped = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            if (_position != clamped)
            {
                _position = clamped;
                OnTransportStateChanged();
            }
        }
    }

    public TimeSpan Duration
    {
        get => _duration;
        set
        {
            TimeSpan clamped = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            if (_duration != clamped)
            {
                _duration = clamped;
                OnTransportStateChanged();
            }
        }
    }

    public TimeSpan BufferedDuration
    {
        get => _bufferedDuration;
        set
        {
            TimeSpan clamped = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            if (_bufferedDuration != clamped)
            {
                _bufferedDuration = clamped;
                OnTransportStateChanged();
            }
        }
    }

    public bool ShowFullscreenButton
    {
        get => _showFullscreenButton;
        set
        {
            if (_showFullscreenButton != value)
            {
                _showFullscreenButton = value;
                Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
            }
        }
    }

    public bool IsFullscreen
    {
        get => _isFullscreen;
        set { if (_isFullscreen != value) { _isFullscreen = value; OnTransportStateChanged(); } }
    }

    public abstract void FocusPrimaryAction();

    public static string FormatTimestamp(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
            value = TimeSpan.Zero;

        return value.TotalHours >= 1
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:D2}:{2:D2}", (int)value.TotalHours, value.Minutes, value.Seconds)
            : string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", (int)value.TotalMinutes, value.Seconds);
    }

    protected void RequestPlayPause()
    {
        if (CanPlayPause)
            PlayPauseRequested?.Invoke(this, EventArgs.Empty);
    }

    protected void RequestStop()
    {
        if (CanStop)
            StopRequested?.Invoke(this, EventArgs.Empty);
    }

    protected void RequestPrevious()
    {
        if (CanStepTrack)
            PreviousRequested?.Invoke(this, EventArgs.Empty);
    }

    protected void RequestNext()
    {
        if (CanStepTrack)
            NextRequested?.Invoke(this, EventArgs.Empty);
    }

    protected void RequestSeek(TimeSpan target)
    {
        if (CanSeek)
            SeekRequested?.Invoke(this, new UiMediaSeekEventArgs(target));
    }

    protected void RequestMuteToggle()
    {
        if (CanAdjustVolume)
            MuteToggleRequested?.Invoke(this, EventArgs.Empty);
    }

    protected void RequestVolumeChange(double target)
    {
        if (CanAdjustVolume)
            VolumeChangeRequested?.Invoke(this, new UiMediaVolumeChangedEventArgs(target));
    }

    protected void RequestFullscreenToggle() => FullscreenToggleRequested?.Invoke(this, EventArgs.Empty);

    protected virtual void OnTransportStateChanged() =>
        Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);

    protected override UiSemanticNode GetSemanticNodeCore()
    {
        var children = new List<UiSemanticNode>(Children.Count);
        foreach (UiElement child in Children)
        {
            if (child.Visibility != UiVisibility.Collapsed && !child.IsHiddenFromAccessibility)
                children.Add(child.GetSemanticNode());
        }

        return new UiSemanticNode(
            UiSemanticRole.Toolbar,
            "Playback controls",
            Bounds,
            Visibility == UiVisibility.Visible ? UiSemanticState.Visible | UiSemanticState.Enabled : UiSemanticState.None,
            children);
    }
}
