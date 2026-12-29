using System;
using System.Collections.Generic;
using Broiler.Graphics;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;

namespace Broiler.UI;

public sealed class UiSession : IDisposable
{
    private readonly List<UiElement> _roots = [];
    // One entry per element. While a frame is under way the entries it started with are no longer indexed, so what
    // is invalidated meanwhile gets an entry of its own, which outlives the frame.
    private readonly List<UiInvalidation> _invalidations = [];
    private readonly Dictionary<UiElement, int> _invalidationIndex = new(ReferenceEqualityComparer.Instance);
    private readonly List<UiElement> _modalElements = [];
    private readonly Dictionary<long, TouchRoute> _touchRoutes = [];
    // Elements whose StructureChanged waits for the end of the input dispatch or frame under way, in
    // the order they first changed.
    private readonly List<UiElement> _structureChanges = [];
    private int _structureBatchDepth;
    // How many commands the last frame took, which the next one most likely needs again.
    private int _lastCommandCount;
    private UiElement? _lastPointerTarget;
    private int _externalModalDepth;
    private bool _isDisposed;

    public UiSession(IUiHost host, IUiDispatcher dispatcher, IUiClock clock, UiFactorySet? factories = null)
    {
        Host = host ?? throw new ArgumentNullException(nameof(host));
        Dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        Clock = clock ?? throw new ArgumentNullException(nameof(clock));
        Factories = factories ?? new UiFactorySet([]);
    }

    public IUiHost Host { get; }

    public IUiDispatcher Dispatcher { get; }

    public IUiClock Clock { get; }

    public UiFactorySet Factories { get; }

    public IReadOnlyList<UiElement> Roots => _roots;

    /// <summary>
    /// What was invalidated since the last frame, in no particular order: one entry per element, with every kind asked
    /// for. An element that leaves the session is dropped. (During a frame, an element can have a second entry for what
    /// was invalidated meanwhile.)
    /// </summary>
    public IReadOnlyList<UiInvalidation> Invalidations => _invalidations;

    public bool HasPendingInvalidations => _invalidations.Count > 0;

    public UiElement? FocusedElement { get; private set; }

    public UiElement? CapturedElement { get; private set; }

    public IReadOnlyList<UiElement> ModalElements => _modalElements;

    public UiElement? ModalElement => _modalElements.Count == 0 ? null : _modalElements[^1];

    /// <summary>
    /// True while at least one modal window that broke out into another host window is blocking
    /// this session. Its input is swallowed (application-modal) even though the modal now lives
    /// in a different session; rendering continues.
    /// </summary>
    public bool IsBlockedByExternalModal => _externalModalDepth > 0;

    public event EventHandler<UiSemanticChangedEventArgs>? SemanticChanged;
    public event EventHandler<UiInputEvent>? InputDispatched;

    public bool IsDisposed => _isDisposed;

    public void AddRoot(UiElement root)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(root);
        ObjectDisposedException.ThrowIf(root.IsDisposed, root);
        if (root.Parent is not null)
            throw new InvalidOperationException("Root elements cannot already have a parent.");
        if (root.Session is not null)
            throw new InvalidOperationException("Root elements cannot already be attached to a session.");

        _roots.Add(root);
        root.AttachToSession(this);
        Invalidate(root, UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
    }

    public bool RemoveRoot(UiElement root)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(root);

        if (!_roots.Remove(root))
            return false;

        DetachSubtree(root);
        Invalidate(root, UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        return true;
    }

    internal void DetachSubtree(UiElement root)
    {
        if (CapturedElement is not null && IsWithinSubtree(CapturedElement, root))
            CapturedElement = null;
        if (_lastPointerTarget is not null && IsWithinSubtree(_lastPointerTarget, root))
            _lastPointerTarget = null;
        RemoveModalElements(root);
        foreach (TouchRoute route in _touchRoutes.Values)
        {
            if (route.Target is not null && IsWithinSubtree(route.Target, root))
            {
                // Keep a cancelled contact until release so its remaining events do
                // not start targeting a different element. Also clears an in-flight
                // dispatch's route when the handler itself detaches the subtree.
                route.Target = null;
                route.PointerFallbackCancelled = true;
            }
        }
        if (FocusedElement is not null && IsWithinSubtree(FocusedElement, root))
            SetFocus(null);
        root.DetachFromSession();
    }

    public bool BringRootToFront(UiElement root) => MoveRoot(root, _roots.Count - 1);

    public bool SendRootToBack(UiElement root) => MoveRoot(root, 0);

    public bool MoveRoot(UiElement root, int newIndex)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(root);
        if ((uint)newIndex >= (uint)_roots.Count)
            throw new ArgumentOutOfRangeException(nameof(newIndex));

        int oldIndex = _roots.IndexOf(root);
        if (oldIndex < 0)
            return false;
        if (oldIndex == newIndex)
            return false;

        _roots.RemoveAt(oldIndex);
        _roots.Insert(newIndex, root);
        Invalidate(root, UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        return true;
    }

    public void SetFocus(UiElement? element)
    {
        ThrowIfDisposed();
        if (element is not null && element.Session != this)
            throw new InvalidOperationException("Focused elements must belong to this session.");

        UiElement? previous = FocusedElement;
        if (ReferenceEquals(previous, element))
            return;

        if (previous is not null && Host is IUiTextInputHost textInputHost)
            textInputHost.ClearCaret(previous);
        if (previous is not null)
            Invalidate(previous, UiInvalidationKind.Semantic | UiInvalidationKind.Render);

        FocusedElement = element;
        if (element is not null)
        {
            Invalidate(element, UiInvalidationKind.Semantic | UiInvalidationKind.Render);
            RaiseSemanticChanged(element, UiSemanticChangeKind.FocusChanged);
        }
        else if (previous is not null)
        {
            RaiseSemanticChanged(previous, UiSemanticChangeKind.FocusChanged);
        }
    }

    public void CaptureInput(UiElement element)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(element);
        if (element.Session != this)
            throw new InvalidOperationException("Captured elements must belong to this session.");

        CapturedElement = element;
    }

    public void ReleaseInputCapture(UiElement element)
    {
        ThrowIfDisposed();
        if (ReferenceEquals(CapturedElement, element))
            CapturedElement = null;
    }

    public void PushModalElement(UiElement element)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(element);
        if (element.Session != this)
            throw new InvalidOperationException("Modal elements must belong to this session.");
        if (_modalElements.Contains(element))
            throw new InvalidOperationException("The modal element is already in the session modal stack.");

        _modalElements.Add(element);
    }

    public void PopModalElement(UiElement element)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(element);
        int index = _modalElements.LastIndexOf(element);
        if (index >= 0)
            _modalElements.RemoveAt(index);
    }

    /// <summary>
    /// Registers a modal window that has broken out into another host window. While any external
    /// modal is active, this session ignores input to its own tree (application-modal behavior
    /// across host windows). Balanced by <see cref="PopExternalModal"/>.
    /// </summary>
    public void PushExternalModal()
    {
        ThrowIfDisposed();
        _externalModalDepth++;
    }

    /// <summary>Removes one external modal registered by <see cref="PushExternalModal"/>.</summary>
    public void PopExternalModal()
    {
        ThrowIfDisposed();
        if (_externalModalDepth > 0)
            _externalModalDepth--;
    }

    public void Invalidate(UiElement element, UiInvalidationKind kind)
    {
        if (_isDisposed || kind == UiInvalidationKind.None)
            return;

        var invalidation = new UiInvalidation(element, kind);
        RecordInvalidation(invalidation);
        Host.Invalidate(invalidation);
        if (kind.HasFlag(UiInvalidationKind.Semantic))
            RaiseSemanticChanged(element, UiSemanticChangeKind.StateChanged);
    }

    // Merged, so a host that draws no frames, such as a minimized window, does not collect an entry per change.
    private void RecordInvalidation(UiInvalidation invalidation)
    {
        if (_invalidationIndex.TryGetValue(invalidation.Element, out int index))
        {
            _invalidations[index] = invalidation with { Kind = _invalidations[index].Kind | invalidation.Kind };
            return;
        }

        _invalidationIndex.Add(invalidation.Element, _invalidations.Count);
        _invalidations.Add(invalidation);
    }

    /// <summary>Drops what is recorded for an element that leaves the session, which would keep it alive until the next frame.</summary>
    internal void ForgetInvalidation(UiElement element)
    {
        if (!_invalidationIndex.Remove(element, out int index))
            return;

        // The last entry takes the place of the one that goes. During a frame both are entries made meanwhile, since
        // no others are indexed.
        int last = _invalidations.Count - 1;
        if (index != last)
        {
            _invalidations[index] = _invalidations[last];
            _invalidationIndex[_invalidations[index].Element] = index;
        }

        _invalidations.RemoveAt(last);
    }

    // Removes the entries a frame started with, once it has drawn them, and indexes the rest again.
    private void EndInvalidationFrame(int drawnCount)
    {
        IReadOnlyList<UiInvalidation> remaining = _invalidations.Count == drawnCount
            ? []
            : _invalidations.GetRange(drawnCount, _invalidations.Count - drawnCount);
        _invalidations.Clear();
        _invalidationIndex.Clear();
        foreach (UiInvalidation invalidation in remaining)
            RecordInvalidation(invalidation);
    }

    public void AnnounceStatus(UiElement source, string message)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(message);
        RaiseSemanticChanged(source, UiSemanticChangeKind.StatusAnnounced, message);
    }

    /// <summary>
    /// Raises <see cref="UiSemanticChangeKind.StructureChanged"/> for an element whose children, as
    /// assistive technology sees them, changed.
    /// </summary>
    /// <remarks>
    /// Outside <see cref="DispatchInput"/> and <see cref="RenderFrame"/> it is raised at once, one per
    /// change. During them it is raised once per changed element when the call returns: a click that
    /// adds a form's fields or switches a tab reaches a host as one event per container, after the
    /// handler has finished, and a layout that shows or collapses feedback is reported after the frame
    /// rather than while elements are being measured.
    /// </remarks>
    internal void NotifyStructureChanged(UiElement element)
    {
        if (_isDisposed)
            return;

        if (_structureBatchDepth == 0)
            RaiseSemanticChanged(element, UiSemanticChangeKind.StructureChanged);
        else if (!_structureChanges.Contains(element))
            _structureChanges.Add(element);
    }

    private void BeginStructureBatch() => _structureBatchDepth++;

    private void EndStructureBatch()
    {
        if (--_structureBatchDepth > 0)
            return;

        // One at a time, in the order they first changed: a handler that changes the tree again is told
        // at once, and one that throws leaves the rest for the next batch.
        while (!_isDisposed && _structureChanges.Count > 0)
        {
            UiElement element = _structureChanges[0];
            _structureChanges.RemoveAt(0);
            // An element that has left the session since was reported by the parent it left.
            if (element.Session == this && !element.IsDisposed)
                RaiseSemanticChanged(element, UiSemanticChangeKind.StructureChanged);
        }
    }

    private void RaiseSemanticChanged(UiElement element, UiSemanticChangeKind change, string? message = null)
    {
        if (Host is IUiAccessibilityHost a11yHost)
            a11yHost.NotifySemanticChanged(element, change);
        SemanticChanged?.Invoke(this, new UiSemanticChangedEventArgs(element, change, element.SemanticId, message));
    }

    public BRenderList RenderFrame()
    {
        ThrowIfDisposed();
        BeginStructureBatch();
        int initialInvalidationCount = _invalidations.Count;
        int drawnInvalidationCount = 0;
        _invalidationIndex.Clear();
        try
        {
            BRenderList renderList = Host.CreateRenderList(_lastCommandCount);
            var context = new UiRenderContext(renderList, this, Host);

            foreach (UiElement root in _roots)
            {
                root.Measure(Host.ViewportSize);
                root.Arrange(new BRect(0, 0, Host.ViewportSize.Width, Host.ViewportSize.Height));
                root.Render(context);
            }
            context.FlushDeferred();

            renderList.Validate();
            _lastCommandCount = renderList.Count;
            Host.Present(renderList);
            drawnInvalidationCount = Math.Min(initialInvalidationCount, _invalidations.Count);
            return renderList;
        }
        finally
        {
            EndInvalidationFrame(drawnInvalidationCount);
            EndStructureBatch();
        }
    }

    /// <summary>
    /// Whether a focus ring should currently be drawn for a control that only wants one during
    /// keyboard navigation.
    /// </summary>
    /// <remarks>
    /// The web calls this :focus-visible, and this is the same approximation: focus arriving by
    /// keyboard is worth a ring, focus arriving by a click is not - the user knows what they just
    /// clicked, and ringing it leaves a toolbar looking permanently boxed. It is a property of the
    /// last input rather than of the focus change, so <see cref="SetFocus"/> keeps its signature
    /// and every caller keeps working. A session that has seen no input at all reports true: a
    /// focus ring is the safer default, and it is what a keyboard-only session starts as.
    ///
    /// Controls opt in. A text editor draws its ring whenever it has focus, because there the ring
    /// says where typing will go; a toolbar button consults this first.
    /// </remarks>
    private UiFocusVisibilityPolicy _focusVisibilityPolicy;
    public bool IsFocusVisible { get; private set; } = true;

    /// <summary>
    /// Policy governing whether pointer or touch input hides keyboard focus rings.
    /// Defaults to <see cref="UiFocusVisibilityPolicy.Auto"/>; ten-foot / stage sessions set
    /// <see cref="UiFocusVisibilityPolicy.Always"/> so focus remains visible at viewing distance.
    /// </summary>
    public UiFocusVisibilityPolicy FocusVisibilityPolicy
    {
        get => _focusVisibilityPolicy;
        set
        {
            ThrowIfDisposed();
            if (_focusVisibilityPolicy == value)
                return;

            _focusVisibilityPolicy = value;
            if (value == UiFocusVisibilityPolicy.Always && !IsFocusVisible)
            {
                IsFocusVisible = true;
                if (FocusedElement is not null)
                    Invalidate(FocusedElement, UiInvalidationKind.Render);
            }
        }
    }

    public bool DispatchInput(UiInputEvent input)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(input);

        UpdateFocusVisibility(input.Kind);

        // A modal window that broke out into another host window blocks this window's input.
        if (_externalModalDepth > 0)
            return false;

        BeginStructureBatch();
        try
        {
            if (input.Kind == UiInputEventKind.TouchContact)
                return DispatchTouchContact(input);

            if (input.Kind == UiInputEventKind.PointerMove)
                return DispatchPointerMove(input);

            UiElement? target = ResolveDispatchTarget(input);
            if (input.Kind == UiInputEventKind.PointerButton)
                _lastPointerTarget = target;

            return DispatchToTarget(input, target);
        }
        finally
        {
            EndStructureBatch();
            InputDispatched?.Invoke(this, input);
        }
    }

    /// <summary>
    /// Records whether the most recent input was the kind that earns a focus ring. Text and
    /// composition count as keyboard: they are how a typed character arrives.
    /// </summary>
    private void UpdateFocusVisibility(UiInputEventKind kind)
    {
        bool? visible = kind switch
        {
            UiInputEventKind.KeyboardKey or UiInputEventKind.TextInput or UiInputEventKind.TextComposition => true,
            UiInputEventKind.PointerMove or UiInputEventKind.PointerButton or UiInputEventKind.PointerWheel => false,
            UiInputEventKind.TouchContact or UiInputEventKind.PenContact => false,

            // Unknown says nothing about how the user is driving, so it changes nothing.
            _ => null,
        };

        if (_focusVisibilityPolicy == UiFocusVisibilityPolicy.Always)
            return;

        if (visible is not { } resolved || resolved == IsFocusVisible)
            return;

        IsFocusVisible = resolved;
        if (FocusedElement is not null)
            Invalidate(FocusedElement, UiInvalidationKind.Render);
    }

    private UiElement? ResolveDispatchTarget(UiInputEvent input)
    {
        UiElement? modal = ModalElement;
        if (modal is null)
            return CapturedElement ?? ResolveInputTarget(input);

        if (CapturedElement is not null && IsWithinSubtree(CapturedElement, modal))
            return CapturedElement;

        if (input.Kind is UiInputEventKind.KeyboardKey or UiInputEventKind.TextInput or UiInputEventKind.TextComposition)
            return FocusedElement is not null && IsWithinSubtree(FocusedElement, modal) ? FocusedElement : modal;

        UiElement? hit = HitTest(input.Position);
        return hit is not null && IsWithinSubtree(hit, modal) ? hit : modal;
    }

    private UiElement? ResolveInputTarget(UiInputEvent input) =>
        input.Kind is UiInputEventKind.KeyboardKey or UiInputEventKind.TextInput or UiInputEventKind.TextComposition
            ? FocusedElement ?? HitTest(input.Position)
            : HitTest(input.Position) ?? FocusedElement;

    /// <summary>
    /// The element under a point, overlays first.
    /// </summary>
    /// <remarks>
    /// An element's box is where it is; its <see cref="UiElement.OverlayBounds"/>
    /// is where it currently reaches - the drop-down it is showing outside
    /// itself. Those are drawn after everything else in the frame, so they are
    /// what a point over them belongs to, whatever the boxes underneath say. A
    /// tree walk finds the deepest one, because a list opened from inside another
    /// list is drawn over it and answers first.
    /// </remarks>
    public UiElement? HitTest(BPoint point)
    {
        ThrowIfDisposed();
        for (int index = _roots.Count - 1; index >= 0; index--)
        {
            UiElement root = _roots[index];
            if (root.Visibility != UiVisibility.Visible)
                continue;

            if (HitTestOverlay(root, point) is UiElement showing)
                return HitTest(showing, point) ?? showing;
        }

        for (int index = _roots.Count - 1; index >= 0; index--)
        {
            UiElement root = _roots[index];
            if (root.Visibility == UiVisibility.Visible && root.Bounds.Contains(point))
                return HitTest(root, point) ?? root;
        }

        return null;
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        if (FocusedElement is not null && Host is IUiTextInputHost textInputHost)
            textInputHost.ClearCaret(FocusedElement);

        foreach (UiElement root in _roots.ToArray())
            root.Dispose();
        _roots.Clear();
        _invalidations.Clear();
        _invalidationIndex.Clear();
        _structureChanges.Clear();
        FocusedElement = null;
        CapturedElement = null;
        _modalElements.Clear();
        _touchRoutes.Clear();
        _lastPointerTarget = null;
        _isDisposed = true;
    }

    private bool DispatchPointerMove(UiInputEvent input)
    {
        UiElement? previous = _lastPointerTarget;
        UiElement? target = ResolveDispatchTarget(input);
        _lastPointerTarget = target;

        bool handled = false;
        if (previous is not null && !ReferenceEquals(previous, target) && previous.Session == this)
            handled = previous.DispatchInput(input);

        return DispatchToTarget(input, target) || handled;
    }

    private bool DispatchTouchContact(UiInputEvent input)
    {
        if (input.TouchContactState is not Broiler.Input.Touch.TouchContactState state)
            return false;

        TouchRoute? route;
        if (state == Broiler.Input.Touch.TouchContactState.Pressed)
        {
            UiElement? hit = ResolveDispatchTarget(input);
            route = new TouchRoute(hit);
            _touchRoutes[input.ContactId] = route;
        }
        else if (!_touchRoutes.TryGetValue(input.ContactId, out route))
        {
            route = new TouchRoute(ResolveDispatchTarget(input));
        }

        bool handled = DispatchToTarget(input, route.Target);

        if (state == Broiler.Input.Touch.TouchContactState.Pressed && !handled && route.Target is not null)
        {
            UiInputEvent pointer = input.AsTouchPointerFallback();
            handled = DispatchToTarget(pointer, route.Target);
            route.PointerFallbackStarted = true;
            _lastPointerTarget = route.Target;
        }
        else if (state == Broiler.Input.Touch.TouchContactState.Moved && route.PointerFallbackStarted && !route.PointerFallbackCancelled)
        {
            if (handled)
            {
                _ = DispatchToTarget(input.AsTouchPointerCancellation(), route.Target);
                route.PointerFallbackCancelled = true;
            }
            else
            {
                handled = DispatchToTarget(input.AsTouchPointerFallback(), route.Target);
            }
        }
        else if (state is Broiler.Input.Touch.TouchContactState.Released or Broiler.Input.Touch.TouchContactState.Cancelled)
        {
            // Always balance a synthetic pointer down, even when a parent consumed the gesture as
            // a scroll. Otherwise the original child would retain pointer capture indefinitely.
            if (route.PointerFallbackStarted && !route.PointerFallbackCancelled)
            {
                UiInputEvent pointer = handled
                    ? input.AsTouchPointerCancellation()
                    : input.AsTouchPointerFallback();
                handled = DispatchToTarget(pointer, route.Target) || handled;
            }

            _touchRoutes.Remove(input.ContactId);
        }

        return handled;
    }

    private bool DispatchToTarget(UiInputEvent input, UiElement? target)
    {
        UiElement? current = target;
        while (current is not null && current.Session == this && !current.IsDisposed)
        {
            if (current.DispatchInput(input))
                return true;

            current = current.Parent;
        }

        return false;
    }

    /// <summary>
    /// The deepest, last-drawn element showing an overlay over <paramref name="point"/>.
    /// </summary>
    private static UiElement? HitTestOverlay(UiElement element, BPoint point)
    {
        if (element.Visibility != UiVisibility.Visible || element.IsHiddenByContainer)
            return null;

        for (int index = element.Children.Count - 1; index >= 0; index--)
        {
            if (HitTestOverlay(element.Children[index], point) is UiElement showing)
                return showing;
        }

        return element.OverlayBounds.Contains(point) ? element : null;
    }

    private static UiElement? HitTest(UiElement element, BPoint point)
    {
        if (!element.ShouldHitTestChildren(point))
            return null;

        for (int index = element.Children.Count - 1; index >= 0; index--)
        {
            // Content its container hides while keeping it alive (an inactive tab) keeps its last
            // bounds, which lie under what is shown in its place.
            UiElement child = element.Children[index];
            if (child.Visibility == UiVisibility.Visible && !child.IsHiddenByContainer && child.Bounds.Contains(point))
                return HitTest(child, point) ?? child;
        }

        return null;
    }

    private void RemoveModalElements(UiElement root)
    {
        for (int index = _modalElements.Count - 1; index >= 0; index--)
        {
            UiElement modal = _modalElements[index];
            if (ReferenceEquals(modal, root) || modal.IsDescendantOf(root))
                _modalElements.RemoveAt(index);
        }
    }

    private static bool IsWithinSubtree(UiElement element, UiElement root) =>
        ReferenceEquals(element, root) || element.IsDescendantOf(root);

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_isDisposed, this);

    private sealed class TouchRoute(UiElement? target)
    {
        public UiElement? Target { get; set; } = target;
        public bool PointerFallbackStarted { get; set; }
        public bool PointerFallbackCancelled { get; set; }
    }
}
