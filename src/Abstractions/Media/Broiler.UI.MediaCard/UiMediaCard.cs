using System;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Resources;

namespace Broiler.UI.MediaCard;

public enum UiMediaAspectRatio
{
    Widescreen = 0,
    Poster = 1,
    Square = 2,
}

public enum UiMediaCardKind
{
    Video = 0,
    Audio = 1,
    Folder = 2,
    Application = 3,
    Generic = 4,
}

public sealed class UiMediaCardActivatedEventArgs(UiMediaCard card) : EventArgs
{
    public UiMediaCard Card { get; } = card ?? throw new ArgumentNullException(nameof(card));
}

/// <summary>
/// Platform-neutral contract for a focusable media poster, thumbnail, folder, or application card.
/// </summary>
public abstract class UiMediaCard : UiElement
{
    private string _title = string.Empty;
    private string _subtitle = string.Empty;
    private string _badgeText = string.Empty;
    private UiMediaCardKind _kind;
    private UiMediaAspectRatio _aspectRatio;
    private BImageHandle _artwork = BImageHandle.Invalid;
    private double _resumeProgress;
    private bool _isEnabled = true;
    private BSize _preferredSize = new(248, 212);

    protected UiMediaCard()
    {
        Focusable = true;
    }

    public override bool CanFocus => base.CanFocus && IsEnabled;

    public event EventHandler<UiMediaCardActivatedEventArgs>? Activated;

    public string Title
    {
        get => _title;
        set
        {
            ThrowIfDisposed();
            value ??= string.Empty;
            SetAndInvalidate(ref _title, value,
                UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public string Subtitle
    {
        get => _subtitle;
        set
        {
            ThrowIfDisposed();
            value ??= string.Empty;
            SetAndInvalidate(ref _subtitle, value,
                UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public string BadgeText
    {
        get => _badgeText;
        set
        {
            ThrowIfDisposed();
            value ??= string.Empty;
            SetAndInvalidate(ref _badgeText, value, UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public UiMediaCardKind Kind
    {
        get => _kind;
        set
        {
            ThrowIfDisposed();
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            SetAndInvalidate(ref _kind, value, UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public UiMediaAspectRatio AspectRatio
    {
        get => _aspectRatio;
        set
        {
            ThrowIfDisposed();
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            SetAndInvalidate(ref _aspectRatio, value, UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public BImageHandle Artwork
    {
        get => _artwork;
        set
        {
            ThrowIfDisposed();
            SetAndInvalidate(ref _artwork, value, UiInvalidationKind.Render);
        }
    }

    /// <summary>
    /// Normalized playback resume progress in <c>[0, 1]</c>; zero hides the resume bar.
    /// </summary>
    public double ResumeProgress
    {
        get => _resumeProgress;
        set
        {
            ThrowIfDisposed();
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Resume progress must be finite.");
            double clamped = Math.Clamp(value, 0, 1);
            SetAndInvalidate(ref _resumeProgress, clamped, UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            ThrowIfDisposed();
            SetAndInvalidate(ref _isEnabled, value, UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public BSize PreferredSize
    {
        get => _preferredSize;
        set
        {
            ThrowIfDisposed();
            if (value.Width < 0 || value.Height < 0 || !double.IsFinite(value.Width) || !double.IsFinite(value.Height))
                throw new ArgumentOutOfRangeException(nameof(value), "Preferred card size must be finite and non-negative.");
            SetAndInvalidate(ref _preferredSize, value, UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public void Activate()
    {
        ThrowIfDisposed();
        if (!IsEnabled)
            return;
        Activated?.Invoke(this, new UiMediaCardActivatedEventArgs(this));
    }

    protected override UiSemanticNode GetSemanticNodeCore()
    {
        UiSemanticState state = Visibility == UiVisibility.Visible ? UiSemanticState.Visible : UiSemanticState.None;
        if (IsEnabled)
            state |= UiSemanticState.Enabled;
        if (IsFocused)
            state |= UiSemanticState.Focused;

        string? description = string.IsNullOrWhiteSpace(_subtitle)
            ? (string.IsNullOrWhiteSpace(_badgeText) ? null : _badgeText)
            : (string.IsNullOrWhiteSpace(_badgeText) ? _subtitle : $"{_subtitle} ({_badgeText})");

        return new UiSemanticNode(UiSemanticRole.Button, _title, Bounds, state, []) { Description = description };
    }
}
