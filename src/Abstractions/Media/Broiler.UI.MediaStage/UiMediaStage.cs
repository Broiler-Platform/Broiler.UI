using System;
using System.Collections.Generic;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Resources;

namespace Broiler.UI.MediaStage;

public enum UiMediaPresentationKind
{
    Empty = 0,
    Video = 1,
    Audio = 2,
}

/// <summary>
/// Platform-neutral contract for a full-bleed audio/video playback stage managing the video surface slot,
/// audio waveform/artwork presentation, caption/subtitle safe zone, and auto-hiding OSD chrome overlays.
/// </summary>
public abstract class UiMediaStage : UiElement
{
    private UiMediaPresentationKind _presentationKind;
    private string _headline = string.Empty;
    private string _metadataText = string.Empty;
    private string _captionText = string.Empty;
    private BImageHandle _artwork = BImageHandle.Invalid;
    private IReadOnlyList<float> _waveformPeaks = [];
    private double _playbackProgress;
    private bool _isLiveVideoSurfaceActive;
    private bool _isChromeVisible = true;

    public UiMediaPresentationKind PresentationKind
    {
        get => _presentationKind;
        set
        {
            ThrowIfDisposed();
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_presentationKind == value)
                return;
            _presentationKind = value;
            Invalidate(UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public string Headline
    {
        get => _headline;
        set
        {
            ThrowIfDisposed();
            value ??= string.Empty;
            if (StringComparer.Ordinal.Equals(_headline, value))
                return;
            _headline = value;
            Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public string MetadataText
    {
        get => _metadataText;
        set
        {
            ThrowIfDisposed();
            value ??= string.Empty;
            if (StringComparer.Ordinal.Equals(_metadataText, value))
                return;
            _metadataText = value;
            Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    /// <summary>
    /// Active timed subtitle/caption cue text. Positioned inside <see cref="CaptionSafeBounds"/> so it
    /// lifts clear of the bottom transport OSD whenever chrome is visible.
    /// </summary>
    public string CaptionText
    {
        get => _captionText;
        set
        {
            ThrowIfDisposed();
            value ??= string.Empty;
            if (StringComparer.Ordinal.Equals(_captionText, value))
                return;
            _captionText = value;
            Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public BImageHandle Artwork
    {
        get => _artwork;
        set
        {
            ThrowIfDisposed();
            if (_artwork == value)
                return;
            _artwork = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public IReadOnlyList<float> WaveformPeaks
    {
        get => _waveformPeaks;
        set
        {
            ThrowIfDisposed();
            _waveformPeaks = value ?? [];
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public double PlaybackProgress
    {
        get => _playbackProgress;
        set
        {
            ThrowIfDisposed();
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Playback progress must be finite.");
            double clamped = Math.Clamp(value, 0, 1);
            if (_playbackProgress.Equals(clamped))
                return;
            _playbackProgress = clamped;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    /// <summary>
    /// When <see langword="true"/> during <see cref="UiMediaPresentationKind.Video"/>, leaves the video
    /// stage clear behind native or composited video frames rather than painting placeholder status text.
    /// </summary>
    public bool IsLiveVideoSurfaceActive
    {
        get => _isLiveVideoSurfaceActive;
        set
        {
            ThrowIfDisposed();
            if (_isLiveVideoSurfaceActive == value)
                return;
            _isLiveVideoSurfaceActive = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public bool IsChromeVisible
    {
        get => _isChromeVisible;
        set
        {
            ThrowIfDisposed();
            if (_isChromeVisible == value)
                return;
            _isChromeVisible = value;
            OnChromeVisibilityChanged(value);
            Invalidate(UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public abstract BRect VideoViewportBounds { get; }

    public abstract BRect CaptionSafeBounds { get; }

    protected virtual void OnChromeVisibilityChanged(bool visible)
    {
    }

    protected override UiSemanticNode GetSemanticNodeCore()
    {
        var children = new List<UiSemanticNode>(Children.Count);
        foreach (UiElement child in Children)
        {
            if (child.Visibility != UiVisibility.Collapsed && !child.IsHiddenFromAccessibility)
                children.Add(child.GetSemanticNode());
        }

        string name = string.IsNullOrWhiteSpace(_headline) ? "Media stage" : _headline;
        return new UiSemanticNode(
            UiSemanticRole.Panel,
            name,
            Bounds,
            Visibility == UiVisibility.Visible ? UiSemanticState.Visible | UiSemanticState.Enabled : UiSemanticState.None,
            children)
        {
            Description = string.IsNullOrWhiteSpace(_metadataText) ? null : _metadataText,
        };
    }
}
