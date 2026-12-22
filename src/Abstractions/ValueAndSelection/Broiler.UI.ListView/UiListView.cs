using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.Graphics;
using Broiler.Graphics.Geometry;

namespace Broiler.UI.ListView;

// Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=5; Fingerprint=TBF
// Broiler-Falsified-If: after a selection method or SetItems returns, SelectedItemIds holds an id that is not among Items
// Broiler-Human:        PENDING
public abstract class UiListView : UiElement, IUiScrollable
{
    private IReadOnlyList<UiListItem> _items = [];
    private Dictionary<string, int> _indexById = new(StringComparer.Ordinal);
    private string? _selectedItemId;
    private readonly List<string> _selectedItemIds = [];
    // The ids in _selectedItemIds, for IsSelected, which every row drawn asks.
    private readonly HashSet<string> _selectedLookup = new(StringComparer.Ordinal);
    private UiListSelectionMode _selectionMode = UiListSelectionMode.Single;
    private double _verticalOffset;
    private BSize _preferredSize = new(200, 160);

    protected UiListView()
    {
        Focusable = true;
    }

    // Broiler-AI:           Origin=AI; IP=None; Security=Low; Resources=0; Fingerprint=TBF
    // Broiler-Human:        PENDING
    public event EventHandler<UiListSelectionChangedEventArgs>? SelectionChanged;

    /// <summary>
    /// Raised when an item is activated, for example by pressing Enter on the keyboard or double-clicking.
    /// </summary>
    public event EventHandler<UiListItemEventArgs>? ItemActivated;

    private IUiListItemPresenter? _itemPresenter;
    private UiDensity _density = UiDensity.Comfortable;

    /// <summary>
    /// Presenter responsible for measuring, painting, and providing accessibility semantics for items.
    /// </summary>
    public IUiListItemPresenter? ItemPresenter
    {
        get => _itemPresenter;
        set
        {
            ThrowIfDisposed();
            if (ReferenceEquals(_itemPresenter, value))
                return;
            _itemPresenter = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    /// <summary>
    /// Display density governing row heights and padding.
    /// </summary>
    public UiDensity Density
    {
        get => _density;
        set
        {
            ThrowIfDisposed();
            if (_density == value)
                return;
            _density = value;
            OnDensityChanged();
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    /// <summary>
    /// Whether scroll anchoring is enabled across item insertions and removals. While it is, the row at the
    /// top of the view keeps its place on screen when <see cref="SetItems"/> replaces the items; when that row
    /// is removed, the nearest row of the old order that is still there keeps its place instead.
    /// </summary>
    public bool EnableScrollAnchoring { get; set; } = true;

    protected virtual void OnDensityChanged() { }

    public IReadOnlyList<UiListItem> Items => _items;

    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=3; Fingerprint=TBF
    // Broiler-Falsified-If: assigning an id that is not among Items changes SelectedItemId or SelectedItemIds
    // Broiler-Human:        PENDING
    public string? SelectedItemId
    {
        get => _selectedItemId;
        set
        {
            ThrowIfDisposed();
            SelectItem(value);
        }
    }

    // Broiler-AI:           Origin=AI; IP=None; Security=Medium; Resources=3; Fingerprint=TBF
    // Broiler-Falsified-If: a primary id that is no longer among Items reports an index other than -1
    // Broiler-Human:        PENDING
    public int SelectedIndex => _selectedItemId is null ? -1 : IndexOf(_selectedItemId);

    /// <summary>
    /// Whether more than one item may be selected. <see cref="UiListSelectionMode.Single"/>
    /// by default, so a list that never asks for multi-selection behaves exactly as
    /// it always has.
    /// </summary>
    /// <remarks>
    /// Narrowing to <see cref="UiListSelectionMode.Single"/> keeps the primary
    /// selection and drops the rest, so the invariant "Single implies at most one
    /// selected item" holds however the mode is changed.
    /// </remarks>
    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=3; Fingerprint=TBF
    // Broiler-Falsified-If: narrowing from Multiple to Single while two or more items are selected leaves more than one id in SelectedItemIds
    // Broiler-Human:        PENDING
    public UiListSelectionMode SelectionMode
    {
        get => _selectionMode;
        set
        {
            ThrowIfDisposed();
            if (_selectionMode == value)
                return;

            _selectionMode = value;
            if (value == UiListSelectionMode.Single && _selectedItemIds.Count > 1)
                SelectItem(_selectedItemId);
        }
    }

    /// <summary>
    /// Every selected item, in item order. A single-selection list reports its one
    /// selection, or nothing.
    /// </summary>
    public IReadOnlyList<string> SelectedItemIds => _selectedItemIds;

    /// <summary>Whether <paramref name="itemId"/> is currently selected.</summary>
    // Broiler-AI:           Origin=AI; IP=None; Security=Low; Resources=3; Fingerprint=TBF
    // Broiler-Falsified-If: an id that differs from a selected id only in letter case reports true
    // Broiler-Human:        PENDING
    public bool IsSelected(string itemId) => _selectedLookup.Contains(itemId);

    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=1; Fingerprint=TBF
    // Broiler-Falsified-If: a NaN, negative or negative-infinity offset from wheel or drag input is stored as VerticalOffset
    // Broiler-Human:        PENDING
    public double VerticalOffset
    {
        get => _verticalOffset;
        protected set
        {
            double normalized = Normalize(value);
            if (_verticalOffset.Equals(normalized))
                return;

            _verticalOffset = normalized;
            Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    // Broiler-AI:           Origin=AI; IP=Low; Security=Low; Resources=1; Fingerprint=TBF
    // Broiler-Falsified-If: a size whose width or height is NaN passes the non-negative check and is stored as the preferred size
    // Broiler-Human:        PENDING
    public BSize PreferredSize
    {
        get => _preferredSize;
        set
        {
            ThrowIfDisposed();
            if (value.Width < 0 || value.Height < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Preferred list view size must be non-negative.");
            if (_preferredSize == value)
                return;

            _preferredSize = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=5; Fingerprint=TBF
    // Broiler-Falsified-If: after SetItems reorders items that stay selected, SelectedItemIds lists them in the old order rather than the new item order
    // Broiler-Human:        PENDING
    public void SetItems(IEnumerable<UiListItem> items)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(items);
        UiListItem[] copy = items.ToArray();
        if (copy.Any(static item => string.IsNullOrWhiteSpace(item.Id)))
            throw new ArgumentException("List item IDs must be non-empty.", nameof(items));
        var indexById = new Dictionary<string, int>(copy.Length, StringComparer.Ordinal);
        for (int index = 0; index < copy.Length; index++)
        {
            if (!indexById.TryAdd(copy[index].Id, index))
                throw new ArgumentException("List item IDs must be unique.", nameof(items));
        }

        IReadOnlyList<UiListItem> oldItems = _items;
        int anchorIndex = -1;
        double oldOffset = VerticalOffset;
        double itemHeight = GetItemHeightForAnchoring();
        if (EnableScrollAnchoring && _items.Count > 0 && VerticalOffset > 0 && itemHeight > 0)
        {
            int firstVisible = GetFirstVisibleIndexForAnchoring();
            if ((uint)firstVisible < (uint)_items.Count)
                anchorIndex = firstVisible;
        }

        string? oldSelection = _selectedItemId;
        string[] oldSelections = [.. _selectedItemIds];
        _items = copy;
        _indexById = indexById;

        // Items that are gone cannot stay selected.
        StoreSelection(InItemOrder(oldSelections));
        if (_selectedItemId is not null && IndexOf(_selectedItemId) < 0)
            _selectedItemId = _selectedItemIds.Count > 0 ? _selectedItemIds[0] : null;

        // The first visible row stays where it was on screen. When it is gone, the
        // nearest row of the old order that survived stays where it was instead, so
        // the rows around it do not jump; only when none survived is the offset kept.
        if (anchorIndex >= 0 && TryFindSurvivingRow(oldItems, copy, anchorIndex, out int oldIndex, out int newIndex))
            SetVerticalOffset(oldOffset + ((newIndex - oldIndex) * itemHeight));

        // Items that only changed places are the same selection.
        if (!StringComparer.Ordinal.Equals(oldSelection, _selectedItemId) || oldSelections.Length != _selectedItemIds.Count)
        {
            SelectionChanged?.Invoke(
                this,
                new UiListSelectionChangedEventArgs(oldSelection, _selectedItemId, oldSelections, [.. _selectedItemIds]));
        }

        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        NotifyStructureChanged();
    }

    /// <summary>
    /// Selects exactly <paramref name="itemId"/>, replacing anything else selected,
    /// and makes it the primary. Passing <c>null</c> clears the selection.
    /// </summary>
    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=3; Fingerprint=TBF
    // Broiler-Falsified-If: an id that is not among Items replaces the selection instead of returning false
    // Broiler-Human:        PENDING
    public bool SelectItem(string? itemId)
    {
        ThrowIfDisposed();
        if (itemId is not null && IndexOf(itemId) < 0)
            return false;

        return Apply(itemId, itemId is null ? [] : [itemId]);
    }

    /// <summary>
    /// Replaces the selection with <paramref name="itemIds"/>. Unknown ids are
    /// ignored; in <see cref="UiListSelectionMode.Single"/> only the first survives,
    /// so the mode's invariant cannot be broken from outside.
    /// </summary>
    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=5; Fingerprint=TBF
    // Broiler-Falsified-If: in Single mode a list of two known ids leaves two ids in SelectedItemIds
    // Broiler-Human:        PENDING
    public bool SetSelectedItems(IEnumerable<string> itemIds)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(itemIds);

        List<string> resolved = [.. itemIds.Where(id => IndexOf(id) >= 0).Distinct(StringComparer.Ordinal)];
        if (SelectionMode == UiListSelectionMode.Single && resolved.Count > 1)
            resolved.RemoveRange(1, resolved.Count - 1);

        return Apply(resolved.Count > 0 ? resolved[0] : null, resolved);
    }

    /// <summary>
    /// Adds <paramref name="itemId"/> to the selection, or removes it if already
    /// selected — Ctrl-clicking a row. In <see cref="UiListSelectionMode.Single"/>
    /// this is <see cref="SelectItem"/>, since there is nothing to add to.
    /// </summary>
    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=5; Fingerprint=TBF
    // Broiler-Falsified-If: in Single mode, toggling an unselected item leaves the previously selected item selected as well
    // Broiler-Human:        PENDING
    public bool ToggleItem(string itemId)
    {
        ThrowIfDisposed();
        if (IndexOf(itemId) < 0)
            return false;

        if (SelectionMode == UiListSelectionMode.Single)
            return SelectItem(itemId);

        List<string> next = [.. _selectedItemIds];
        if (!next.Remove(itemId))
            next.Add(itemId);

        // The toggled item becomes the anchor a later range extends from, whether it
        // was just added or just removed.
        return Apply(itemId, next);
    }

    /// <summary>
    /// Selects everything between the primary selection and <paramref name="itemId"/>
    /// inclusive — Shift-clicking a row. The anchor does not move, so shift-clicking
    /// repeatedly grows and shrinks one range rather than chaining them.
    /// </summary>
    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=5; Fingerprint=TBF
    // Broiler-Falsified-If: a range extension selects an item outside the inclusive span between the anchor and the target, omits either end, or moves the anchor
    // Broiler-Human:        PENDING
    public bool SelectRangeTo(string itemId)
    {
        ThrowIfDisposed();
        int target = IndexOf(itemId);
        if (target < 0)
            return false;

        if (SelectionMode == UiListSelectionMode.Single || _selectedItemId is null)
            return SelectItem(itemId);

        int anchor = IndexOf(_selectedItemId);
        if (anchor < 0)
            return SelectItem(itemId);

        List<string> range = [];
        for (int index = Math.Min(anchor, target); index <= Math.Max(anchor, target); index++)
            range.Add(Items[index].Id);

        return Apply(_selectedItemId, range);
    }

    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=5; Fingerprint=TBF
    // Broiler-Falsified-If: a selection naming an id that is not among Items stores that id in SelectedItemIds, or ids supplied out of item order are stored in supplied order
    // Broiler-Human:        PENDING
    private bool Apply(string? primary, IReadOnlyList<string> selection)
    {
        // Report in item order regardless of the order ids were supplied in, so a
        // consumer can rely on the selection matching the list it sees.
        List<string> ordered = InItemOrder(selection);

        if (StringComparer.Ordinal.Equals(_selectedItemId, primary) &&
            _selectedItemIds.SequenceEqual(ordered, StringComparer.Ordinal))
        {
            return false;
        }

        string? oldSelection = _selectedItemId;
        string[] oldSelections = [.. _selectedItemIds];

        _selectedItemId = primary;
        StoreSelection(ordered);

        SelectionChanged?.Invoke(
            this,
            new UiListSelectionChangedEventArgs(oldSelection, _selectedItemId, oldSelections, [.. _selectedItemIds]));
        Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        return true;
    }

    private List<string> InItemOrder(IEnumerable<string> ids) =>
        [.. ids.Where(id => IndexOf(id) >= 0).OrderBy(IndexOf)];

    private void StoreSelection(List<string> ordered)
    {
        _selectedItemIds.Clear();
        _selectedItemIds.AddRange(ordered);
        _selectedLookup.Clear();
        _selectedLookup.UnionWith(ordered);
    }

    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=3; Fingerprint=TBF
    // Broiler-Falsified-If: an index equal to Items.Count, or a negative index, reaches the Items indexer instead of returning false
    // Broiler-Human:        PENDING
    public bool SelectIndex(int index)
    {
        ThrowIfDisposed();
        if ((uint)index >= (uint)Items.Count)
            return false;
        return SelectItem(Items[index].Id);
    }

    /// <summary>
    /// The index of the item with <paramref name="itemId"/> (compared ordinally), or -1. A host that
    /// keeps item peers by id resolves their current index with this after the items change.
    /// </summary>
    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=3; Fingerprint=TBF
    // Broiler-Falsified-If: an id that differs from an item id only in letter case is reported as found
    // Broiler-Human:        PENDING
    public int IndexOf(string itemId) =>
        itemId is not null && _indexById.TryGetValue(itemId, out int index) ? index : -1;

    // Broiler-AI:           Origin=AI; IP=None; Security=Medium; Resources=1; Fingerprint=TBF
    // Broiler-Falsified-If: a NaN offset passed by a derived control is stored without going through Normalize
    // Broiler-Human:        PENDING
    protected void SetVerticalOffset(double value) => VerticalOffset = value;

    // Broiler-AI:           Origin=AI; Spec=ADR-0008; IP=Low; Security=Low; Resources=3; Fingerprint=TBF
    // Broiler-Falsified-If: the ListView node carries children other than the nodes CreateVisibleSemanticNodes returns
    // Broiler-Human:        PENDING
    protected override UiSemanticNode GetSemanticNodeCore() =>
        new(
            UiSemanticRole.ListView,
            Items.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Bounds,
            CreateSemanticState(),
            CreateVisibleSemanticNodes());

    // Broiler-AI:           Origin=AI; Spec=ADR-0008; IP=None; Security=Low; Resources=0; Fingerprint=TBF
    // Broiler-Human:        PENDING
    protected virtual IReadOnlyList<UiSemanticNode> CreateVisibleSemanticNodes() => [];

    // Broiler-AI:           Origin=AI; Spec=ADR-0008; IP=Low; Security=Low; Resources=0; Fingerprint=TBF
    // Broiler-Falsified-If: a list view whose Visibility is Collapsed reports the Visible semantic state
    // Broiler-Human:        PENDING
    protected UiSemanticState CreateSemanticState()
    {
        UiSemanticState state = Visibility == UiVisibility.Visible ? UiSemanticState.Visible : UiSemanticState.None;
        state |= UiSemanticState.Enabled;
        if (Session?.FocusedElement == this)
            state |= UiSemanticState.Focused;
        return state;
    }

    public abstract void ScrollIntoView(string itemId);

    public virtual void ScrollIntoView(int index)
    {
        ThrowIfDisposed();
        if ((uint)index < (uint)Items.Count)
            ScrollIntoView(Items[index].Id);
    }

    public void EnsureSelectedVisible()
    {
        ThrowIfDisposed();
        if (SelectedItemId is not null)
            ScrollIntoView(SelectedItemId);
    }

    public virtual bool MakeVisible(BRect targetRect) => false;

    public void ActivateItem(string itemId)
    {
        ThrowIfDisposed();
        int index = IndexOf(itemId);
        if (index >= 0)
            ItemActivated?.Invoke(this, new UiListItemEventArgs(Items[index]));
    }

    /// <summary>
    /// Selects the next item whose label or secondary text starts with <paramref name="prefix"/>,
    /// searching from the current selection and wrapping.
    /// </summary>
    public bool TypeAhead(string prefix)
    {
        ThrowIfDisposed();
        if (string.IsNullOrEmpty(prefix) || Items.Count == 0)
            return false;

        int start = SelectedIndex >= 0 ? SelectedIndex + 1 : 0;
        for (int i = 0; i < Items.Count; i++)
        {
            int index = (start + i) % Items.Count;
            UiListItem item = Items[index];
            if (item.Text.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase) ||
                (item.SecondaryText?.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase) ?? false))
            {
                SelectIndex(index);
                ScrollIntoView(item.Id);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Brings an off-screen item into view, realizing its visual presence for accessibility clients.
    /// </summary>
    public virtual bool RealizeItem(int index)
    {
        ThrowIfDisposed();
        if ((uint)index >= (uint)Items.Count)
            return false;

        ScrollIntoView(index);
        return true;
    }

    /// <summary>
    /// Generates or queries an accessibility semantic node for an item by index, even if currently off-screen.
    /// </summary>
    public virtual UiSemanticNode? GetItemSemanticNode(int index)
    {
        ThrowIfDisposed();
        if ((uint)index >= (uint)Items.Count)
            return null;

        UiListItem item = Items[index];
        UiSemanticState state = UiSemanticState.Enabled;
        if (IsSelected(item.Id))
            state |= UiSemanticState.Selected;
        if (Session?.FocusedElement == this && SelectedIndex == index)
            state |= UiSemanticState.Focused;

        BRect bounds = GetItemBoundsForAccessibility(index);
        if (ItemPresenter is not null)
        {
            var ctx = new UiListItemSemanticContext
            {
                Item = item,
                State = new UiListItemState(IsSelected(item.Id), Session?.FocusedElement == this && SelectedIndex == index, item.IsRead, index, Density),
                Bounds = bounds,
                Index = index,
            };
            return ClipItemSemanticNode(ItemPresenter.CreateSemanticNode(ctx), bounds);
        }

        return ClipItemSemanticNode(new UiSemanticNode(UiSemanticRole.ListItem, item.Text, bounds, state, []), bounds);
    }

    /// <summary>
    /// Fits an item's node, as its presenter made it, to what can be seen. An item partly in view is
    /// Visible with the part of <paramref name="itemBounds"/> inside the list's content area and its
    /// ancestors' clips as its bounds. An item entirely out of view is Offscreen rather than Visible
    /// and keeps its full bounds, which say where scrolling would bring it. The presenter's name and
    /// other states are kept.
    /// </summary>
    protected UiSemanticNode ClipItemSemanticNode(UiSemanticNode node, BRect itemBounds)
    {
        ArgumentNullException.ThrowIfNull(node);
        BRect visible = itemBounds.Intersect(ContentBoundsForAccessibility).Intersect(GetVisibleBounds());
        return visible.IsEmpty
            ? node with { Bounds = itemBounds, State = (node.State | UiSemanticState.Offscreen) & ~UiSemanticState.Visible }
            : node with { Bounds = visible, State = (node.State | UiSemanticState.Visible) & ~UiSemanticState.Offscreen };
    }

    /// <summary>
    /// The row of <paramref name="oldItems"/> nearest <paramref name="anchorIndex"/> that is also among
    /// <paramref name="newItems"/>, the anchor itself first. At equal distance the row after the anchor wins:
    /// it was on screen, while the row before it had scrolled off the top.
    /// </summary>
    private static bool TryFindSurvivingRow(
        IReadOnlyList<UiListItem> oldItems,
        IReadOnlyList<UiListItem> newItems,
        int anchorIndex,
        out int oldIndex,
        out int newIndex)
    {
        var newIndexes = new Dictionary<string, int>(newItems.Count, StringComparer.Ordinal);
        for (int index = 0; index < newItems.Count; index++)
            newIndexes[newItems[index].Id] = index;

        for (int distance = 0; distance < oldItems.Count; distance++)
        {
            int after = anchorIndex + distance;
            if (after < oldItems.Count && newIndexes.TryGetValue(oldItems[after].Id, out newIndex))
            {
                oldIndex = after;
                return true;
            }

            int before = anchorIndex - distance;
            if (distance > 0 && before >= 0 && newIndexes.TryGetValue(oldItems[before].Id, out newIndex))
            {
                oldIndex = before;
                return true;
            }

            if (after >= oldItems.Count && before < 0)
                break;
        }

        oldIndex = -1;
        newIndex = -1;
        return false;
    }

    protected virtual double GetItemHeightForAnchoring() => 26.0;
    protected virtual int GetFirstVisibleIndexForAnchoring() => (int)Math.Floor(VerticalOffset / Math.Max(1, GetItemHeightForAnchoring()));
    protected virtual BRect GetItemBoundsForAccessibility(int index) => BRect.Empty;
    protected virtual BRect ContentBoundsForAccessibility => Bounds;

    // Broiler-AI:           Origin=AI; IP=Low; Security=Medium; Resources=0; Fingerprint=TBF
    // Broiler-Falsified-If: a NaN value is returned unchanged rather than as 0
    // Broiler-Human:        PENDING
    private static double Normalize(double value)
    {
        if (double.IsNaN(value) || double.IsNegativeInfinity(value))
            return 0;
        if (double.IsPositiveInfinity(value))
            return double.MaxValue;
        return Math.Max(0, value);
    }
}
