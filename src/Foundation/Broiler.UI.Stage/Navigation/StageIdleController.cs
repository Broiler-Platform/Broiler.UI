using System;

namespace Broiler.UI.Stage;

/// <summary>
/// Deterministic <see cref="IUiClock"/>-driven controller that reveals ambient Stage/OSD chrome on user
/// activity and conceals it after an idle window unless pinned (for example when paused or showing a modal).
/// </summary>
public sealed class StageIdleController
{
    private readonly IUiClock _clock;
    private TimeSpan _idleTimeout;
    private UiTimestamp _lastActivity;
    private bool _isChromeVisible = true;
    private bool _isPinned;

    public StageIdleController(IUiClock clock, TimeSpan? idleTimeout = null)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _idleTimeout = idleTimeout ?? TimeSpan.FromMilliseconds(3500);
        if (_idleTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(idleTimeout), "Idle timeout must be positive.");
        _lastActivity = _clock.Now;
    }

    public event EventHandler? VisibilityChanged;

    public TimeSpan IdleTimeout
    {
        get => _idleTimeout;
        set
        {
            if (value <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(value), "Idle timeout must be positive.");
            _idleTimeout = value;
        }
    }

    public bool IsChromeVisible => _isChromeVisible;

    /// <summary>
    /// When <see langword="true"/>, chrome stays visible and the idle countdown is held reset
    /// (for example while media is paused, stopped, scrubbing, or an overlay dialog is open).
    /// </summary>
    public bool IsPinned
    {
        get => _isPinned;
        set
        {
            if (_isPinned == value)
                return;

            _isPinned = value;
            _lastActivity = _clock.Now;
            if (_isPinned && !_isChromeVisible)
            {
                _isChromeVisible = true;
                VisibilityChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>
    /// True while chrome is visible and unpinned, meaning periodic <see cref="Tick"/> calls are needed
    /// to observe the idle deadline.
    /// </summary>
    public bool IsWaitingForIdle => _isChromeVisible && !_isPinned;

    public bool RecordActivity()
    {
        _lastActivity = _clock.Now;
        if (_isChromeVisible)
            return false;

        _isChromeVisible = true;
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool Reveal() => RecordActivity();

    public bool Conceal()
    {
        if (_isPinned || !_isChromeVisible)
            return false;

        _isChromeVisible = false;
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool Tick()
    {
        if (_isPinned || !_isChromeVisible)
            return false;

        TimeSpan elapsed = _clock.Now.Elapsed - _lastActivity.Elapsed;
        if (elapsed < _idleTimeout)
            return false;

        _isChromeVisible = false;
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
