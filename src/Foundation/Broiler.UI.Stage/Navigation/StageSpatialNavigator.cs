using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Broiler.Graphics.Geometry;

namespace Broiler.UI.Stage;

/// <summary>
/// Provides 2D geometric focus traversal (<see cref="UiNavigationDirection"/>), per-rail focus memory,
/// and a LIFO <c>Back</c> navigation stack for ten-foot and media stage interfaces.
/// </summary>
public sealed class StageSpatialNavigator
{
    private readonly UiSession _session;
    private readonly ConditionalWeakTable<UiElement, WeakReference<UiElement>> _rememberedFocus = new();
    private readonly HashSet<UiElement> _explicitMemoryScopes = new(ReferenceEqualityComparer.Instance);
    private readonly List<BackEntry> _backStack = [];

    public StageSpatialNavigator(UiSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public UiElement? FocusedElement => _session.FocusedElement;

    /// <summary>
    /// Registers an arbitrary container element as a focus-memory group (in addition to any element
    /// implementing <see cref="IStageFocusMemoryScope"/>).
    /// </summary>
    public void RegisterFocusMemoryScope(UiElement container)
    {
        ArgumentNullException.ThrowIfNull(container);
        _explicitMemoryScopes.Add(container);
    }

    public bool UnregisterFocusMemoryScope(UiElement container)
    {
        ArgumentNullException.ThrowIfNull(container);
        return _explicitMemoryScopes.Remove(container);
    }

    /// <summary>
    /// Pushes a <c>Back</c> handler onto the LIFO stack. Disposing the returned token removes it.
    /// </summary>
    public IDisposable PushBackHandler(Func<bool> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var entry = new BackEntry(this, handler);
        _backStack.Add(entry);
        return entry;
    }

    /// <summary>
    /// Invokes active <c>Back</c> handlers from top to bottom until one returns <see langword="true"/>.
    /// </summary>
    public bool TryNavigateBack()
    {
        for (int i = _backStack.Count - 1; i >= 0; i--)
        {
            BackEntry entry = _backStack[i];
            if (!entry.IsActive)
            {
                _backStack.RemoveAt(i);
                continue;
            }

            if (entry.Handler())
                return true;
        }

        return false;
    }

    /// <summary>
    /// Routes a directional or <c>Back</c> input event through this navigator.
    /// </summary>
    public bool RouteInput(UiInputEvent input, UiElement? scopeRoot = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!UiNavigationMapper.TryMap(input, out UiNavigationAction action))
            return false;

        if (action == UiNavigationAction.Back)
            return TryNavigateBack();

        if (UiNavigationMapper.TryGetDirection(action, out UiNavigationDirection direction))
            return MoveFocus(direction, scopeRoot);

        return false;
    }

    /// <summary>
    /// Moves focus spatially in 2D from the currently focused element within <paramref name="scopeRoot"/>
    /// (or the active modal element, or all session roots).
    /// </summary>
    public bool MoveFocus(UiNavigationDirection direction, UiElement? scopeRoot = null)
    {
        UiElement? activeScope = scopeRoot ?? _session.ModalElement;
        List<UiElement> candidates = [];
        if (activeScope is not null)
        {
            CollectCandidates(activeScope, candidates);
        }
        else
        {
            foreach (UiElement root in _session.Roots)
                CollectCandidates(root, candidates);
        }

        if (candidates.Count == 0)
            return false;

        UiElement? origin = _session.FocusedElement;
        if (origin is null || !candidates.Contains(origin) || origin.Bounds.IsEmpty)
        {
            UiElement initial = ResolveInitialCandidate(activeScope, candidates);
            return CommitFocus(null, initial);
        }

        BRect originRect = origin.Bounds;
        UiElement? best = null;
        double bestScore = double.PositiveInfinity;

        foreach (UiElement candidate in candidates)
        {
            if (ReferenceEquals(candidate, origin))
                continue;

            if (!TryScoreCandidate(originRect, candidate.Bounds, direction, out double score))
                continue;

            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        if (best is null)
            return false;

        UiElement? originGroup = FindMemoryScope(origin);
        UiElement? targetGroup = FindMemoryScope(best);
        if (targetGroup is not null &&
            !ReferenceEquals(originGroup, targetGroup) &&
            !IsAncestorOf(targetGroup, origin) &&
            TryGetRemembered(targetGroup, candidates, out UiElement? remembered))
        {
            best = remembered!;
        }

        return CommitFocus(origin, best);
    }

    public bool TryFocusFirst(UiElement? scopeRoot = null)
    {
        UiElement? activeScope = scopeRoot ?? _session.ModalElement;
        List<UiElement> candidates = [];
        if (activeScope is not null)
        {
            CollectCandidates(activeScope, candidates);
        }
        else
        {
            foreach (UiElement root in _session.Roots)
                CollectCandidates(root, candidates);
        }

        if (candidates.Count == 0)
            return false;

        return CommitFocus(_session.FocusedElement, ResolveInitialCandidate(activeScope, candidates));
    }

    private UiElement ResolveInitialCandidate(UiElement? scopeRoot, List<UiElement> candidates)
    {
        if (scopeRoot is not null && TryGetRemembered(scopeRoot, candidates, out UiElement? remembered))
            return remembered!;

        return candidates[0];
    }

    private bool CommitFocus(UiElement? previous, UiElement next)
    {
        if (previous is not null)
            RememberNearestScope(previous);

        _session.SetFocus(next);
        if (_session.FocusedElement == next)
        {
            RememberNearestScope(next);
            next.BringIntoView();
            return true;
        }

        return false;
    }

    private void RememberNearestScope(UiElement element)
    {
        UiElement? scope = FindMemoryScope(element);
        if (scope is not null)
            _rememberedFocus.AddOrUpdate(scope, new WeakReference<UiElement>(element));
    }

    private UiElement? FindMemoryScope(UiElement element)
    {
        for (UiElement? current = element.Parent; current is not null; current = current.Parent)
        {
            if (IsMemoryScope(current))
                return current;
        }

        return null;
    }

    private static bool IsAncestorOf(UiElement potentialAncestor, UiElement element)
    {
        for (UiElement? current = element.Parent; current is not null; current = current.Parent)
        {
            if (ReferenceEquals(current, potentialAncestor))
                return true;
        }

        return false;
    }

    private bool IsMemoryScope(UiElement element) =>
        _explicitMemoryScopes.Contains(element) ||
        (element is IStageFocusMemoryScope scope && scope.RememberFocus);

    private bool TryGetRemembered(UiElement scope, List<UiElement> validCandidates, out UiElement? remembered)
    {
        if (_rememberedFocus.TryGetValue(scope, out WeakReference<UiElement>? weak) &&
            weak.TryGetTarget(out UiElement? target) &&
            validCandidates.Contains(target))
        {
            remembered = target;
            return true;
        }

        remembered = null;
        return false;
    }

    private static bool TryScoreCandidate(
        BRect source,
        BRect candidate,
        UiNavigationDirection direction,
        out double score)
    {
        score = double.PositiveInfinity;
        const double Epsilon = 0.5;

        double sx = source.Left + (source.Width * 0.5);
        double sy = source.Top + (source.Height * 0.5);
        double cx = candidate.Left + (candidate.Width * 0.5);
        double cy = candidate.Top + (candidate.Height * 0.5);

        double primaryCenterDelta;
        double primaryEdgeGap;
        double crossOverlap;
        double crossGap;
        double crossCenterDelta;

        switch (direction)
        {
            case UiNavigationDirection.Right:
                primaryCenterDelta = cx - sx;
                if (primaryCenterDelta <= Epsilon)
                    return false;
                primaryEdgeGap = Math.Max(0, candidate.Left - source.Right);
                crossOverlap = Math.Max(0, Math.Min(source.Bottom, candidate.Bottom) - Math.Max(source.Top, candidate.Top));
                crossGap = Math.Max(0, Math.Max(source.Top - candidate.Bottom, candidate.Top - source.Bottom));
                crossCenterDelta = Math.Abs(cy - sy);
                break;

            case UiNavigationDirection.Left:
                primaryCenterDelta = sx - cx;
                if (primaryCenterDelta <= Epsilon)
                    return false;
                primaryEdgeGap = Math.Max(0, source.Left - candidate.Right);
                crossOverlap = Math.Max(0, Math.Min(source.Bottom, candidate.Bottom) - Math.Max(source.Top, candidate.Top));
                crossGap = Math.Max(0, Math.Max(source.Top - candidate.Bottom, candidate.Top - source.Bottom));
                crossCenterDelta = Math.Abs(cy - sy);
                break;

            case UiNavigationDirection.Down:
                primaryCenterDelta = cy - sy;
                if (primaryCenterDelta <= Epsilon)
                    return false;
                primaryEdgeGap = Math.Max(0, candidate.Top - source.Bottom);
                crossOverlap = Math.Max(0, Math.Min(source.Right, candidate.Right) - Math.Max(source.Left, candidate.Left));
                crossGap = Math.Max(0, Math.Max(source.Left - candidate.Right, candidate.Left - source.Right));
                crossCenterDelta = Math.Abs(cx - sx);
                break;

            case UiNavigationDirection.Up:
                primaryCenterDelta = sy - cy;
                if (primaryCenterDelta <= Epsilon)
                    return false;
                primaryEdgeGap = Math.Max(0, source.Top - candidate.Bottom);
                crossOverlap = Math.Max(0, Math.Min(source.Right, candidate.Right) - Math.Max(source.Left, candidate.Left));
                crossGap = Math.Max(0, Math.Max(source.Left - candidate.Right, candidate.Left - source.Right));
                crossCenterDelta = Math.Abs(cx - sx);
                break;

            default:
                return false;
        }

        // Strongly prefer candidates aligned in the movement corridor (overlapping cross-axis projection),
        // while still allowing diagonal jumps to adjacent rails or buttons when no aligned item exists.
        double primaryDistance = primaryEdgeGap > 0 ? primaryEdgeGap : primaryCenterDelta * 0.5;
        double alignmentPenalty = crossOverlap > 0
            ? crossCenterDelta * 0.35
            : 1000.0 + (crossGap * 3.0) + (crossCenterDelta * 0.75);

        score = primaryDistance + alignmentPenalty;
        return true;
    }

    private static void CollectCandidates(UiElement element, List<UiElement> candidates)
    {
        if (element.Visibility != UiVisibility.Visible || element.IsHiddenFromAccessibility)
            return;

        if (element.CanFocus && element.IsTabStop && !element.Bounds.IsEmpty)
            candidates.Add(element);

        foreach (UiElement child in element.Children)
            CollectCandidates(child, candidates);
    }

    private sealed class BackEntry(StageSpatialNavigator owner, Func<bool> handler) : IDisposable
    {
        public Func<bool> Handler { get; } = handler;
        public bool IsActive { get; private set; } = true;

        public void Dispose()
        {
            if (!IsActive)
                return;

            IsActive = false;
            owner._backStack.Remove(this);
        }
    }
}
