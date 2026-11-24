using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Resources;

namespace Broiler.UI.TileGrid;

public enum UiTileKind
{
    Generic = 0,
    Video = 1,
    Audio = 2,
    Folder = 3,
    Application = 4,
}

public enum UiTileLayoutOrientation
{
    VerticalGrid = 0,
    HorizontalShelf = 1,
}

public sealed record UiTileItem(
    string Id,
    string Title,
    string? Subtitle = null,
    string? BadgeText = null,
    UiTileKind Kind = UiTileKind.Generic,
    BImageHandle Artwork = default,
    double ResumeProgress = 0);

public sealed class UiTileActivatedEventArgs(UiTileItem item, int index) : EventArgs
{
    public UiTileItem Item { get; } = item ?? throw new ArgumentNullException(nameof(item));
    public int Index { get; } = index;
}

public sealed class UiTileSelectionChangedEventArgs(int oldIndex, int newIndex) : EventArgs
{
    public int OldIndex { get; } = oldIndex;
    public int NewIndex { get; } = newIndex;
}

/// <summary>
/// Platform-neutral contract for a virtualized 2D media tile grid or single-row horizontal carousel shelf.
/// </summary>
public abstract class UiTileGrid : UiElement, IUiScrollable
{
    private UiTileItem[] _items = [];
    private int _selectedIndex = -1;
    private double _scrollOffset;
    private BSize _tileSize = new(244, 208);
    private double _tileGap = 20;
    private string _emptyStateText = "No items.";
    private UiTileLayoutOrientation _orientation;

    protected UiTileGrid()
    {
        Focusable = true;
    }

    public event EventHandler<UiTileSelectionChangedEventArgs>? SelectionChanged;

    public event EventHandler<UiTileActivatedEventArgs>? ItemActivated;

    public IReadOnlyList<UiTileItem> Items => _items;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            ThrowIfDisposed();
            SelectIndex(value);
        }
    }

    public UiTileItem? SelectedItem =>
        (uint)_selectedIndex < (uint)_items.Length ? _items[_selectedIndex] : null;

    public double ScrollOffset
    {
        get => _scrollOffset;
        protected set
        {
            double normalized = double.IsFinite(value) ? Math.Max(0, value) : 0;
            if (_scrollOffset.Equals(normalized))
                return;
            _scrollOffset = normalized;
            Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public BSize TileSize
    {
        get => _tileSize;
        set
        {
            ThrowIfDisposed();
            if (value.Width <= 0 || value.Height <= 0 || !double.IsFinite(value.Width) || !double.IsFinite(value.Height))
                throw new ArgumentOutOfRangeException(nameof(value), "Tile size must be positive and finite.");
            if (_tileSize == value)
                return;
            _tileSize = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public double TileGap
    {
        get => _tileGap;
        set
        {
            ThrowIfDisposed();
            if (value < 0 || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Tile gap must be finite and non-negative.");
            if (_tileGap.Equals(value))
                return;
            _tileGap = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public string EmptyStateText
    {
        get => _emptyStateText;
        set
        {
            ThrowIfDisposed();
            _emptyStateText = value ?? string.Empty;
            Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public UiTileLayoutOrientation Orientation
    {
        get => _orientation;
        set
        {
            ThrowIfDisposed();
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_orientation == value)
                return;
            _orientation = value;
            ScrollOffset = 0;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }
    }

    public void SetItems(IEnumerable<UiTileItem> items)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(items);
        UiTileItem[] copy = items.ToArray();
        if (copy.Any(static i => string.IsNullOrWhiteSpace(i.Id)))
            throw new ArgumentException("Tile item IDs must be non-empty.", nameof(items));

        _items = copy;
        ScrollOffset = 0;
        int nextSelection = copy.Length == 0 ? -1 : 0;
        int old = _selectedIndex;
        _selectedIndex = nextSelection;
        if (old != nextSelection)
            SelectionChanged?.Invoke(this, new UiTileSelectionChangedEventArgs(old, nextSelection));

        OnItemsReplaced();
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        NotifyStructureChanged();
    }

    public bool UpdateArtwork(int index, BImageHandle artwork)
    {
        ThrowIfDisposed();
        if ((uint)index >= (uint)_items.Length)
            return false;
        if (_items[index].Artwork == artwork)
            return false;

        _items[index] = _items[index] with { Artwork = artwork };
        Invalidate(UiInvalidationKind.Render);
        return true;
    }

    public bool SelectIndex(int index)
    {
        ThrowIfDisposed();
        if (index < -1 || index >= _items.Length)
            return false;
        if (_selectedIndex == index)
            return false;

        int old = _selectedIndex;
        _selectedIndex = index;
        if (index >= 0)
            ScrollIntoView(index);
        SelectionChanged?.Invoke(this, new UiTileSelectionChangedEventArgs(old, _selectedIndex));
        Invalidate(UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        return true;
    }

    public bool ActivateIndex(int index)
    {
        ThrowIfDisposed();
        if ((uint)index >= (uint)_items.Length)
            return false;

        SelectIndex(index);
        ItemActivated?.Invoke(this, new UiTileActivatedEventArgs(_items[index], index));
        return true;
    }

    public abstract (int First, int LastExclusive) GetVisibleIndexRange();

    public abstract void ScrollIntoView(int index);

    public virtual bool MakeVisible(BRect targetRect) => false;

    protected virtual void OnItemsReplaced()
    {
    }

    protected virtual IReadOnlyList<UiSemanticNode> CreateVisibleTileSemanticNodes() => [];

    protected override UiSemanticNode GetSemanticNodeCore()
    {
        UiSemanticState state = Visibility == UiVisibility.Visible ? UiSemanticState.Visible | UiSemanticState.Enabled : UiSemanticState.None;
        if (IsFocused)
            state |= UiSemanticState.Focused;

        string name = _items.Length == 0
            ? _emptyStateText
            : _items.Length.ToString(CultureInfo.InvariantCulture);

        return new UiSemanticNode(
            UiSemanticRole.ListView,
            name,
            Bounds,
            state,
            CreateVisibleTileSemanticNodes());
    }
}
