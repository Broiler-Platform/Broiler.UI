using System;

namespace Broiler.UI.Stage;

/// <summary>
/// Monotonic <see cref="IUiClock"/> implementation for Stage sessions.
/// </summary>
public sealed class StageUiClock : IUiClock
{
    private readonly long _startTicks = Environment.TickCount64;

    public UiTimestamp Now => new(TimeSpan.FromMilliseconds(Environment.TickCount64 - _startTicks));
}

/// <summary>
/// Immediate single-threaded <see cref="IUiDispatcher"/> for Stage sessions and deterministic tests.
/// </summary>
public sealed class StageImmediateDispatcher : IUiDispatcher
{
    public bool CheckAccess() => true;

    public void Post(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        callback();
    }
}

/// <summary>
/// Fluent builder for creating a <see cref="UiSession"/> pre-configured with ten-foot focus-visibility
/// policy and a <see cref="StageThemeTokens"/> palette.
/// </summary>
public sealed class StageUiSessionBuilder
{
    private IUiDispatcher? _dispatcher;
    private IUiClock? _clock;
    private UiFactorySet? _factories;
    private StageThemeTokens _theme = StageThemeTokens.CinemaDark;

    public StageUiSessionBuilder WithDispatcher(IUiDispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        return this;
    }

    public StageUiSessionBuilder WithClock(IUiClock clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        return this;
    }

    public StageUiSessionBuilder WithFactories(UiFactorySet factories)
    {
        _factories = factories ?? throw new ArgumentNullException(nameof(factories));
        return this;
    }

    public StageUiSessionBuilder WithTheme(StageThemeTokens theme)
    {
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        return this;
    }

    public UiSession Build(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var session = new UiSession(
            host,
            _dispatcher ?? new StageImmediateDispatcher(),
            _clock ?? new StageUiClock(),
            _factories)
        {
            FocusVisibilityPolicy = UiFocusVisibilityPolicy.Always,
        };
        StageControlPaint.SetSessionTheme(session, _theme);
        return session;
    }
}
