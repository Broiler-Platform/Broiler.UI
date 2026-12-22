using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Graphics.Windowing;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Standard;

namespace Broiler.UI.Menu.Standard;

public sealed class StandardMenu : UiMenu, IStandardThemedControl
{
    public void ApplyTheme(StandardThemeTokens theme)
    {
        // Follow the theme's body font, including a text-scaled theme, unless the application set its own.
        BFontStyle themeFont = StandardThemeFonts.For(theme, StandardTextStyle.Body);
        Font = StandardThemeFonts.Follow(Font, _themeFont, themeFont);
        _themeFont = themeFont;
        PopupBackground = theme.Surface;
        Foreground = theme.Text;
        DisabledForeground = theme.TextDisabled;
        SelectedBackground = theme.AccentSoft;
        // The open item keeps following Foreground unless the theme gives the selection a text color of its own.
        _selectedForeground = theme.SelectionText == theme.Text ? null : theme.SelectionText;
        BorderColor = theme.Border;
    }

    private readonly List<BRect> _topLevelBounds = [];
    private UiElement? _focusBeforeOpen;
    private BColor? _selectedForeground;

    public BColor Background { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); } = BColor.Transparent;

    public BColor PopupBackground { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); } = StandardControlPaint.Surface;

    public BColor Foreground { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); } = StandardControlPaint.Text;

    public BColor DisabledForeground { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); } = StandardControlPaint.TextDisabled;

    public BColor SelectedBackground { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); } = StandardControlPaint.AccentSoft;

    /// <summary>
    /// The color of the open or highlighted item's text, drawn on <see cref="SelectedBackground"/>. Until it is
    /// set it is <see cref="Foreground"/>. <see cref="ApplyTheme"/> sets it to the theme's
    /// <see cref="StandardThemeTokens.SelectionText"/> when that differs from the theme's text color, and
    /// otherwise lets it follow <see cref="Foreground"/> again. Disabled items keep
    /// <see cref="DisabledForeground"/>.
    /// </summary>
    public BColor SelectedForeground
    {
        get => _selectedForeground ?? Foreground;
        set => SetAndInvalidate(ref _selectedForeground, value, UiInvalidationKind.Render);
    }

    public BColor BorderColor { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); } = StandardControlPaint.Border;

    public BFontStyle Font
    {
        get;
        set => SetAndInvalidate(ref field, value, UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    } = StandardControlPaint.Theme.FontBody;

    private BFontStyle _themeFont = StandardControlPaint.Theme.FontBody;

    public double MenuBarHeight
    {
        get;
        set => SetAndInvalidate(ref field, value, UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    } = 28;

    public double ItemHeight
    {
        get;
        set => SetAndInvalidate(ref field, value, UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    } = 26;

    /// <summary>Minimum popup width before fitting its labels and clamping to the viewport.</summary>
    public double PopupWidth
    {
        get;
        set => SetAndInvalidate(ref field, value, UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    } = 180;

    /// <summary>Optional trigger bounds used to place an overflowing popup above its trigger.</summary>
    public BRect? PopupAnchorBounds { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); }

    public double CornerRadius { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); } = StandardControlPaint.ControlRadius;

    public StandardCommandDispatcher? CommandDispatcher { get; set; }

    public IReadOnlyList<BRect> TopLevelBounds => _topLevelBounds;

    /// <summary>
    /// The glyph or text drawn on the trigger button in <see cref="UiMenuPresentationMode.Overflow"/> mode.
    /// Defaults to the vertical ellipsis "⋮".
    /// </summary>
    public string OverflowGlyph { get; set => SetAndInvalidate(ref field, value, UiInvalidationKind.Render); } = "⋮";

    public override BRect OverlayBounds
    {
        get
        {
            if (!IsOpen)
                return BRect.Empty;

            if (PresentationMode == UiMenuPresentationMode.BottomSheet)
            {
                BSize viewport = Session?.Host.ViewportSize ?? Bounds.Size;
                return new BRect(0, 0, viewport.Width, viewport.Height);
            }

            if (!TryGetFirstPopupLevel(out IReadOnlyList<UiMenuItem> level, out BPoint origin, out _))
                return BRect.Empty;

            return GetPopupBounds(origin, level);
        }
    }

    protected override UiSemanticNode GetSemanticNodeCore()
    {
        UiSemanticNode node = base.GetSemanticNodeCore();
        if (!IsOpen || PresentationMode is not (UiMenuPresentationMode.ContextMenu or UiMenuPresentationMode.Overflow))
            return node;

        // Popup rows are virtual children, with the same bounds and selection as the painted rows.
        var children = new List<UiSemanticNode>();
        if (TryGetFirstPopupLevel(out IReadOnlyList<UiMenuItem> level, out BPoint origin, out int depth))
        {
            for (; level.Count > 0 && depth < MaxDepth; depth++)
            {
                BRect popup = GetPopupBounds(origin, level);
                int selected = GetSelectedIndexAtDepth(depth, level.Count);
                for (int i = 0; i < level.Count; i++)
                {
                    UiMenuItem item = level[i];
                    if (item.IsSeparator) continue;
                    UiSemanticState state = UiSemanticState.Visible;
                    if (item.IsEnabled) state |= UiSemanticState.Enabled;
                    if (i == selected) state |= UiSemanticState.Selected;
                    if (item.IsCheckable && item.IsChecked) state |= UiSemanticState.Checked;
                    children.Add(new UiSemanticNode(UiSemanticRole.MenuItem, item.Text,
                        new BRect(popup.Left, popup.Top + RowOffset(level, i, ItemHeight), popup.Width, RowHeight(item, ItemHeight)), state, []));
                }
                if (selected < 0 || level[selected].Children.Count == 0) break;
                origin = new BPoint(popup.Right - 2, popup.Top + RowOffset(level, selected, ItemHeight));
                level = level[selected].Children.ToArray();
            }
        }
        return node with { Bounds = OverlayBounds, Children = children };
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        double height = PresentationMode switch
        {
            UiMenuPresentationMode.MenuBar => MenuBarHeight,
            UiMenuPresentationMode.Overflow => MenuBarHeight,
            UiMenuPresentationMode.TabBar => Math.Max(MenuBarHeight, 48),
            UiMenuPresentationMode.Drawer => Math.Max(ItemHeight, RowOffset(Items, Items.Count, Math.Max(ItemHeight, 36))),
            _ => ItemHeight,
        };
        double width = PresentationMode switch
        {
            UiMenuPresentationMode.Overflow => Math.Max(MenuBarHeight, 32),
            UiMenuPresentationMode.Drawer => PopupWidth,
            _ => PreferredSize.Width,
        };
        return new BSize(ClampDesired(width, availableSize.Width), ClampDesired(height, availableSize.Height));
    }

    protected override void RenderCore(UiRenderContext context)
    {
        _topLevelBounds.Clear();
        if (!Background.IsEmpty && Background.A > 0)
            context.RenderList.FillRect(Bounds, Background);

        switch (PresentationMode)
        {
            case UiMenuPresentationMode.MenuBar:
                RenderTopLevel(context);
                break;
            case UiMenuPresentationMode.Overflow:
                RenderOverflowTrigger(context);
                break;
            case UiMenuPresentationMode.Drawer:
                RenderDrawer(context);
                break;
            case UiMenuPresentationMode.TabBar:
                RenderTabBar(context);
                break;
            case UiMenuPresentationMode.ContextMenu:
            case UiMenuPresentationMode.BottomSheet:
                break;
        }

        if (IsOpen)
            context.Defer(RenderOpenPopups);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        return input.Kind switch
        {
            UiInputEventKind.PointerMove => HandlePointerMove(input.Position),
            UiInputEventKind.PointerButton => HandlePointer(input),
            UiInputEventKind.KeyboardKey => HandleKeyboard(input),
            UiInputEventKind.TextInput => HandleText(input.Text),
            _ => false,
        };
    }

    private bool HandlePointerMove(BPoint position)
    {
        if (!IsOpen)
            return false;

        IReadOnlyList<int>? path = HitTestPopup(position);
        if (path is null && PresentationMode == UiMenuPresentationMode.MenuBar)
        {
            for (int index = 0; index < _topLevelBounds.Count; index++)
            {
                if (_topLevelBounds[index].Contains(position))
                {
                    path = new[] { index };
                    break;
                }
            }
        }

        if (path is null)
            return false;

        if (GetItem(path) is { } item && IsSelectable(item))
        {
            // Keep an open submenu when the pointer returns to its parent row.
            if (!SelectedPath.Take(path.Count).SequenceEqual(path))
                SetSelectedPath(path);
        }

        return true;
    }

    private bool HandlePointer(UiInputEvent input)
    {
        if (input.MouseButton != MouseButton.Left || input.MouseButtonTransition != MouseButtonTransition.Down)
            return false;

        for (int index = 0; index < _topLevelBounds.Count; index++)
        {
            if (_topLevelBounds[index].Contains(input.Position))
            {
                if (PresentationMode == UiMenuPresentationMode.Overflow)
                {
                    if (IsOpen)
                        CloseManaged(restoreFocus: true);
                    else
                        OpenManaged([0]);
                    return true;
                }

                UiMenuItem item = Items[index];
                if (!IsSelectable(item))
                    return true;

                if (item.Children.Count == 0 && PresentationMode is UiMenuPresentationMode.TabBar or UiMenuPresentationMode.Drawer)
                {
                    SetSelectedPath([index]);
                    InvokeAndClose();
                    return true;
                }

                if (PresentationMode == UiMenuPresentationMode.MenuBar && IsOpen && SelectedPath.Count > 0 && SelectedPath[0] == index)
                    CloseManaged(restoreFocus: true);
                else
                    OpenManaged([index]);
                return true;
            }
        }

        if (IsOpen)
        {
            IReadOnlyList<int>? popupPath = HitTestPopup(input.Position);
            if (popupPath is not null)
            {
                UiMenuItem? item = GetItem(popupPath);
                if (item is null || !IsSelectable(item))
                    return true;
                SetSelectedPath(popupPath);
                if (item?.Children.Count > 0)
                    return true;

                InvokeAndClose();
                return true;
            }

            CloseManaged(restoreFocus: true);
            return true;
        }

        return false;
    }

    private bool HandleKeyboard(UiInputEvent input)
    {
        if (input.KeyTransition != KeyboardKeyTransition.Down || Items.Count == 0)
            return false;

        if (IsKey(input, BVirtualKey.Escape, "Escape"))
        {
            CloseManaged(restoreFocus: true);
            return true;
        }

        if (!IsOpen)
        {
            if (IsKey(input, BVirtualKey.Down, "Down") || IsKey(input, BVirtualKey.Enter, "Enter") || IsKey(input, BVirtualKey.Space, "Space"))
            {
                OpenManaged([Math.Max(0, SelectedPath.Count > 0 ? SelectedPath[0] : 0)]);
                return true;
            }

            return false;
        }

        if (IsKey(input, BVirtualKey.Right, "Right"))
            return MoveTopLevel(1);
        if (IsKey(input, BVirtualKey.Left, "Left"))
            return MoveTopLevel(-1);
        if (IsKey(input, BVirtualKey.Down, "Down"))
            return MoveWithinCurrentLevel(1);
        if (IsKey(input, BVirtualKey.Up, "Up"))
            return MoveWithinCurrentLevel(-1);
        if (IsKey(input, BVirtualKey.Enter, "Enter") || IsKey(input, BVirtualKey.Space, "Space"))
        {
            UiMenuItem? item = GetItem(SelectedPath);
            if (item is null || !IsSelectable(item))
                return true;
            if (item.Children.Count > 0 && SelectedPath.Count < MaxDepth)
            {
                int first = FindSelectable(item.Children.ToArray(), -1, 1);
                return first >= 0 && SetSelectedPath(SelectedPath.Concat([first]));
            }

            InvokeAndClose();
            return true;
        }

        return false;
    }

    private bool HandleText(string? text)
    {
        if (!IsOpen || string.IsNullOrEmpty(text))
            return false;

        char key = char.ToUpperInvariant(text[0]);
        IReadOnlyList<UiMenuItem> level = GetCurrentLevel(out int selectedInLevel);
        for (int offset = 1; offset <= level.Count; offset++)
        {
            int index = (selectedInLevel + offset) % level.Count;
            UiMenuItem item = level[index];
            if (!IsSelectable(item))
                continue;
            char? accessKey = item.AccessKey.HasValue ? char.ToUpperInvariant(item.AccessKey.Value) : null;
            if (accessKey == key || (!string.IsNullOrEmpty(item.Text) && char.ToUpperInvariant(item.Text[0]) == key))
                return SetSelectedPath(ReplaceLastPathIndex(index));
        }

        return false;
    }

    /// <summary>Opens a popup with input capture, keyboard focus and focus restoration on dismissal.</summary>
    public bool OpenPopup()
    {
        ThrowIfDisposed();
        if (IsOpen || Items.Count == 0) return false;
        OpenManaged([0]);
        return true;
    }

    /// <summary>Closes a popup and releases its input capture.</summary>
    public bool ClosePopup()
    {
        ThrowIfDisposed();
        if (!IsOpen) return false;
        CloseManaged(restoreFocus: true);
        return true;
    }

    private void OpenManaged(IEnumerable<int> path)
    {
        _focusBeforeOpen = Session?.FocusedElement;
        Open();
        SetSelectedPath(path);
        if (GetItem(SelectedPath) is not { } selected || !IsSelectable(selected))
        {
            int first = FindSelectable(Items, -1, 1);
            if (first >= 0)
                SetSelectedPath([first]);
        }
        Session?.SetFocus(this);
        Session?.CaptureInput(this);
    }

    private void CloseManaged(bool restoreFocus)
    {
        Close();
        Session?.ReleaseInputCapture(this);
        if (restoreFocus && _focusBeforeOpen is not null && _focusBeforeOpen.Session == Session)
            Session?.SetFocus(_focusBeforeOpen);
        else
            Session?.SetFocus(this);
    }

    private void InvokeAndClose()
    {
        UiMenuItem? item = GetItem(SelectedPath);
        if (item is null || !IsSelectable(item) || item.Children.Count > 0)
            return;
        if (!string.IsNullOrWhiteSpace(item.CommandName))
            CommandDispatcher?.TryExecute(item.CommandName);
        item.Invoke();
        InvokeSelected();
        CloseManaged(restoreFocus: true);
    }

    private bool MoveTopLevel(int delta)
    {
        int index = SelectedPath.Count > 0 ? SelectedPath[0] : 0;
        index = FindSelectable(Items, index, delta);
        return index >= 0 && SetSelectedPath([index]);
    }

    private bool MoveWithinCurrentLevel(int delta)
    {
        IReadOnlyList<UiMenuItem> level = GetCurrentLevel(out int selectedInLevel);
        if (level.Count == 0)
            return false;

        int start = PresentationMode == UiMenuPresentationMode.MenuBar && SelectedPath.Count == 1
            ? (delta > 0 ? -1 : 0) : selectedInLevel;
        int index = FindSelectable(level, start, delta);
        return index >= 0 && SetSelectedPath(ReplaceLastPathIndex(index));
    }

    private IReadOnlyList<UiMenuItem> GetCurrentLevel(out int selectedInLevel)
    {
        selectedInLevel = SelectedPath.Count == 0 ? 0 : SelectedPath[^1];
        if (SelectedPath.Count == 0)
            return Items;

        if (PresentationMode == UiMenuPresentationMode.MenuBar && SelectedPath.Count == 1)
        {
            selectedInLevel = -1;
            UiMenuItem? topLevel = GetItem(SelectedPath);
            return topLevel?.Children.ToArray() ?? [];
        }

        if (SelectedPath.Count == 1)
            return Items;

        UiMenuItem? parent = GetItem(SelectedPath.Take(SelectedPath.Count - 1).ToArray());
        return parent?.Children.ToArray() ?? [];
    }

    private IReadOnlyList<int> ReplaceLastPathIndex(int index)
    {
        int[] path = SelectedPath.ToArray();
        if (path.Length == 0)
            return [index];
        if (PresentationMode == UiMenuPresentationMode.MenuBar && path.Length == 1)
            return [path[0], index];
        path[^1] = index;
        return path;
    }

    private void RenderTopLevel(UiRenderContext context)
    {
        double x = Bounds.Left;
        for (int index = 0; index < Items.Count; index++)
        {
            UiMenuItem item = Items[index];
            double width = item.IsSeparator ? StandardMenuSeparator.Height : Math.Max(54, BTextMeasurer.MeasureAdvance(item.Text, Font) + 24);
            BRect rect = new(x, Bounds.Top, width, MenuBarHeight);
            _topLevelBounds.Add(rect);
            if (item.IsSeparator)
            {
                StandardMenuSeparator.Draw(context, rect, BorderColor, vertical: true);
                x = rect.Right;
                continue;
            }
            bool selected = SelectedPath.Count > 0 && SelectedPath[0] == index && IsOpen;
            if (selected)
                StandardControlPaint.FillRounded(context.RenderList, StandardControlPaint.Inset(rect, 2), SelectedBackground, CornerRadius);
            BColor foreground = !item.IsEnabled ? DisabledForeground : selected ? SelectedForeground : Foreground;
            StandardControlPaint.DrawText(context.RenderList, item.Text, Font, foreground, new BPoint(rect.Left + 10, rect.Top + Math.Max(0, (rect.Height - BTextMeasurer.GetLineHeight(Font)) / 2)), context.Host.Scale);
            x = rect.Right;
        }
    }

    private void RenderOverflowTrigger(UiRenderContext context)
    {
        BRect rect = Bounds;
        _topLevelBounds.Add(rect);
        bool selected = IsOpen;
        if (selected)
            StandardControlPaint.FillRounded(context.RenderList, StandardControlPaint.Inset(rect, 2), SelectedBackground, CornerRadius);

        BColor foreground = selected ? SelectedForeground : Foreground;
        string glyph = !string.IsNullOrEmpty(OverflowGlyph) ? OverflowGlyph : "⋮";
        BSize glyphSize = BTextMeasurer.Measure(glyph, Font).Size;
        double x = rect.Left + Math.Max(0, (rect.Width - glyphSize.Width) / 2);
        double y = rect.Top + Math.Max(0, (rect.Height - BTextMeasurer.GetLineHeight(Font)) / 2);
        StandardControlPaint.DrawText(context.RenderList, glyph, Font, foreground, new BPoint(x, y), context.Host.Scale);
    }

    private void RenderDrawer(UiRenderContext context)
    {
        double y = Bounds.Top;
        double rowHeight = Math.Max(ItemHeight, 36);
        for (int index = 0; index < Items.Count; index++)
        {
            UiMenuItem item = Items[index];
            BRect rect = new(Bounds.Left, y, Bounds.Width, RowHeight(item, rowHeight));
            _topLevelBounds.Add(rect);
            if (RenderSeparator(context, item, rect))
            {
                y = rect.Bottom;
                continue;
            }
            bool selected = SelectedPath.Count > 0 && SelectedPath[0] == index && IsOpen;
            if (selected)
                StandardControlPaint.FillRounded(context.RenderList, StandardControlPaint.Inset(rect, 2), SelectedBackground, CornerRadius);

            string suffix = item.Children.Count > 0 ? " >" : string.Empty;
            BColor foreground = !item.IsEnabled ? DisabledForeground : selected ? SelectedForeground : Foreground;
            StandardControlPaint.DrawText(context.RenderList, item.Text + suffix, Font, foreground, new BPoint(rect.Left + 12, rect.Top + Math.Max(0, (rect.Height - BTextMeasurer.GetLineHeight(Font)) / 2)), context.Host.Scale);
            y = rect.Bottom;
        }
    }

    private void RenderTabBar(UiRenderContext context)
    {
        if (Items.Count == 0)
            return;

        double itemWidth = Bounds.Width / Items.Count;
        for (int index = 0; index < Items.Count; index++)
        {
            UiMenuItem item = Items[index];
            BRect rect = new(Bounds.Left + (index * itemWidth), Bounds.Top, itemWidth, Bounds.Height);
            _topLevelBounds.Add(rect);
            if (item.IsSeparator)
            {
                StandardMenuSeparator.Draw(context, rect, BorderColor, vertical: true);
                continue;
            }
            bool selected = SelectedPath.Count > 0 && SelectedPath[0] == index && IsOpen;
            if (selected)
            {
                StandardControlPaint.FillRounded(context.RenderList, StandardControlPaint.Inset(rect, 2), SelectedBackground, CornerRadius);
                context.RenderList.FillRect(new BRect(rect.Left + 4, rect.Bottom - 3, Math.Max(0, rect.Width - 8), 3), SelectedForeground);
            }

            BColor foreground = !item.IsEnabled ? DisabledForeground : selected ? SelectedForeground : Foreground;
            BSize textSize = BTextMeasurer.Measure(item.Text, Font).Size;
            double x = rect.Left + Math.Max(0, (rect.Width - textSize.Width) / 2);
            double y = rect.Top + Math.Max(0, (rect.Height - BTextMeasurer.GetLineHeight(Font)) / 2);
            StandardControlPaint.DrawText(context.RenderList, item.Text, Font, foreground, new BPoint(x, y), context.Host.Scale);
        }
    }

    private const double PopupTextPadding = 8;

    private static string PopupLabel(UiMenuItem item)
    {
        string prefix = item.IsCheckable ? (item.IsChecked ? "x " : "  ") : string.Empty;
        string suffix = item.Children.Count > 0 ? " >" : string.Empty;
        return prefix + item.Text + suffix;
    }

    private void RenderOpenPopups(UiRenderContext context)
    {
        if (!TryGetFirstPopupLevel(out IReadOnlyList<UiMenuItem> level, out BPoint origin, out int pathDepth))
            return;

        if (PresentationMode == UiMenuPresentationMode.BottomSheet)
        {
            RenderBottomSheet(context, level);
            return;
        }

        for (; level.Count > 0 && pathDepth < MaxDepth; pathDepth++)
        {
            BRect popup = GetPopupBounds(origin, level);
            int selectedIndex = GetSelectedIndexAtDepth(pathDepth, level.Count);
            StandardControlPaint.FillRounded(context.RenderList, popup, PopupBackground, CornerRadius);
            StandardControlPaint.StrokeRounded(context.RenderList, popup, BorderColor, CornerRadius, 1);
            context.RenderList.PushClip(popup);
            for (int index = 0; index < level.Count; index++)
            {
                UiMenuItem item = level[index];
                BRect row = new(popup.Left, popup.Top + RowOffset(level, index, ItemHeight), popup.Width, RowHeight(item, ItemHeight));
                if (RenderSeparator(context, item, row))
                    continue;
                if (selectedIndex == index)
                    StandardControlPaint.FillRounded(context.RenderList, StandardControlPaint.Inset(row, 2), SelectedBackground, CornerRadius);
                BColor foreground = !item.IsEnabled ? DisabledForeground : selectedIndex == index ? SelectedForeground : Foreground;
                StandardControlPaint.DrawText(context.RenderList, PopupLabel(item), Font, foreground, new BPoint(row.Left + PopupTextPadding, row.Top + Math.Max(0, (row.Height - BTextMeasurer.GetLineHeight(Font)) / 2)), context.Host.Scale);
            }

            context.RenderList.PopClip();

            if (selectedIndex < 0)
                break;

            UiMenuItem selected = level[selectedIndex];
            if (!IsSelectable(selected) || selected.Children.Count == 0)
                break;
            origin = new BPoint(popup.Right - 2, popup.Top + RowOffset(level, selectedIndex, ItemHeight));
            level = selected.Children.ToArray();
        }
    }

    private void RenderBottomSheet(UiRenderContext context, IReadOnlyList<UiMenuItem> level)
    {
        BSize viewport = Session?.Host.ViewportSize ?? new BSize(Bounds.Right, Bounds.Bottom);
        context.RenderList.FillRect(new BRect(0, 0, viewport.Width, viewport.Height), new BColor(0, 0, 0, 96));

        BRect sheet = GetPopupBounds(new BPoint(0, viewport.Height), level);
        double rowHeight = Math.Max(ItemHeight, 44);
        double handleHeight = 24;

        StandardControlPaint.FillRounded(context.RenderList, sheet, PopupBackground, 16);
        StandardControlPaint.StrokeRounded(context.RenderList, sheet, BorderColor, 16, 1);

        double handleWidth = 40;
        BRect handle = new((viewport.Width - handleWidth) / 2, sheet.Top + 10, handleWidth, 4);
        StandardControlPaint.FillRounded(context.RenderList, handle, BorderColor, 2);

        int selectedIndex = GetSelectedIndexAtDepth(0, level.Count);
        for (int index = 0; index < level.Count; index++)
        {
            UiMenuItem item = level[index];
            BRect row = new(sheet.Left, sheet.Top + handleHeight + RowOffset(level, index, rowHeight), sheet.Width, RowHeight(item, rowHeight));
            if (RenderSeparator(context, item, row))
                continue;
            if (selectedIndex == index)
                StandardControlPaint.FillRounded(context.RenderList, StandardControlPaint.Inset(row, 2), SelectedBackground, CornerRadius);

            string prefix = item.IsCheckable ? (item.IsChecked ? "x " : "  ") : string.Empty;
            string suffix = item.Children.Count > 0 ? " >" : string.Empty;
            BColor foreground = !item.IsEnabled ? DisabledForeground : selectedIndex == index ? SelectedForeground : Foreground;
            StandardControlPaint.DrawText(context.RenderList, prefix + item.Text + suffix, Font, foreground, new BPoint(row.Left + 20, row.Top + Math.Max(0, (row.Height - BTextMeasurer.GetLineHeight(Font)) / 2)), context.Host.Scale);
        }
    }

    private IReadOnlyList<int>? HitTestPopup(BPoint point)
    {
        if (!TryGetFirstPopupLevel(out IReadOnlyList<UiMenuItem> level, out BPoint origin, out int pathDepth))
            return null;

        if (PresentationMode == UiMenuPresentationMode.BottomSheet)
        {
            BRect sheet = GetPopupBounds(origin, level);
            if (!sheet.Contains(point))
                return null;

            double rowHeight = Math.Max(ItemHeight, 44);
            double handleHeight = 24;
            int index = HitRow(level, point.Y - sheet.Top - handleHeight, rowHeight);
            if ((uint)index < (uint)level.Count)
                return [index];

            return null;
        }

        var path = new List<int>();
        if (pathDepth > 0 && SelectedPath.Count > 0)
            path.Add(SelectedPath[0]);

        for (; level.Count > 0 && pathDepth < MaxDepth; pathDepth++)
        {
            BRect popup = GetPopupBounds(origin, level);
            if (popup.Contains(point))
            {
                int index = HitRow(level, point.Y - popup.Top, ItemHeight);
                if ((uint)index < (uint)level.Count)
                {
                    path.Add(index);
                    return path;
                }
            }

            int selectedIndex = GetSelectedIndexAtDepth(pathDepth, level.Count);
            if (selectedIndex < 0)
                break;

            UiMenuItem selected = level[selectedIndex];
            path.Add(selectedIndex);
            if (!IsSelectable(selected) || selected.Children.Count == 0)
                break;
            origin = new BPoint(popup.Right - 2, popup.Top + RowOffset(level, selectedIndex, ItemHeight));
            level = selected.Children.ToArray();
        }

        return null;
    }

    private bool TryGetFirstPopupLevel(out IReadOnlyList<UiMenuItem> level, out BPoint origin, out int pathDepth)
    {
        if (PresentationMode is UiMenuPresentationMode.ContextMenu or UiMenuPresentationMode.Overflow or UiMenuPresentationMode.BottomSheet)
        {
            level = Items;
            origin = GetPopupOrigin(0, 0);
            pathDepth = 0;
            return level.Count > 0;
        }

        if (SelectedPath.Count == 0 || (uint)SelectedPath[0] >= (uint)Items.Count)
        {
            level = [];
            origin = Bounds.Location;
            pathDepth = 0;
            return false;
        }

        UiMenuItem topLevel = Items[SelectedPath[0]];
        level = topLevel.Children.ToArray();
        origin = GetPopupOrigin(SelectedPath[0], 0);
        pathDepth = 1;
        return level.Count > 0;
    }

    private int GetSelectedIndexAtDepth(int pathDepth, int levelCount)
    {
        if (SelectedPath.Count <= pathDepth)
            return -1;

        int index = SelectedPath[pathDepth];
        return (uint)index < (uint)levelCount ? index : -1;
    }

    private BPoint GetPopupOrigin(int topIndex, int depth)
    {
        if (PresentationMode == UiMenuPresentationMode.ContextMenu)
            return Bounds.Location;

        if (PresentationMode == UiMenuPresentationMode.Overflow)
            return new BPoint(Bounds.Left, Bounds.Bottom);

        if (PresentationMode == UiMenuPresentationMode.BottomSheet)
            return new BPoint(0, Bounds.Bottom);

        if (_topLevelBounds.Count == 0)
            return new BPoint(Bounds.Left, Bounds.Bottom);

        int index = SelectedPath.Count > 0 ? Math.Clamp(SelectedPath[0], 0, _topLevelBounds.Count - 1) : topIndex;
        if (PresentationMode == UiMenuPresentationMode.Drawer)
            return new BPoint(_topLevelBounds[index].Right - 2, _topLevelBounds[index].Top);

        return new BPoint(_topLevelBounds[index].Left, _topLevelBounds[index].Bottom);
    }

    private BRect GetPopupBounds(BPoint origin, IReadOnlyList<UiMenuItem> level)
    {
        double desiredWidth = PopupWidth;
        if (PresentationMode != UiMenuPresentationMode.BottomSheet)
        {
            foreach (UiMenuItem item in level)
                if (!item.IsSeparator)
                    desiredWidth = Math.Max(desiredWidth, Math.Ceiling(BTextMeasurer.MeasureAdvance(PopupLabel(item), Font)) + 2 * PopupTextPadding);
        }
        BSize viewport = Session?.Host.ViewportSize ?? new BSize(origin.X + desiredWidth, origin.Y + RowOffset(level, level.Count, ItemHeight));

        if (PresentationMode == UiMenuPresentationMode.BottomSheet)
        {
            double rowHeight = Math.Max(ItemHeight, 44);
            double handleHeight = 24;
            double sheetHeight = Math.Min(viewport.Height * 0.8, RowOffset(level, level.Count, rowHeight) + handleHeight + 16);
            return new BRect(0, viewport.Height - sheetHeight, viewport.Width, sheetHeight);
        }

        double height = Math.Max(ItemHeight, RowOffset(level, level.Count, ItemHeight));
        double width = Math.Min(desiredWidth, viewport.Width);
        double left = Math.Clamp(origin.X, 0, Math.Max(0, viewport.Width - width));
        double top = origin.Y;
        if (top + height > viewport.Height)
            top = PopupAnchorBounds is BRect anchor && anchor.Top >= height
                ? anchor.Top - height : Math.Max(0, viewport.Height - height);
        return new BRect(left, Math.Max(0, top), width, Math.Min(height, viewport.Height));
    }

    private static bool IsSelectable(UiMenuItem item) => !item.IsSeparator && item.IsEnabled;

    private static int FindSelectable(IReadOnlyList<UiMenuItem> items, int start, int delta)
    {
        for (int n = 1; n <= items.Count; n++)
        {
            int index = ((start + n * delta) % items.Count + items.Count) % items.Count;
            if (IsSelectable(items[index]))
                return index;
        }
        return -1;
    }

    private static double RowHeight(UiMenuItem item, double height) => item.IsSeparator ? StandardMenuSeparator.Height : height;

    private static double RowOffset(IReadOnlyList<UiMenuItem> items, int count, double height) =>
        items.Take(count).Sum(item => RowHeight(item, height));

    private static int HitRow(IReadOnlyList<UiMenuItem> items, double y, double height)
    {
        if (y < 0) return -1;
        for (int i = 0; i < items.Count; i++)
        {
            y -= RowHeight(items[i], height);
            if (y < 0) return i;
        }
        return -1;
    }

    private bool RenderSeparator(UiRenderContext context, UiMenuItem item, BRect row)
    {
        if (!item.IsSeparator) return false;
        StandardMenuSeparator.Draw(context, row, BorderColor);
        return true;
    }

    private static bool IsKey(UiInputEvent input, int nativeKeyCode, string name) =>
        input.NativeKeyCode == nativeKeyCode ||
        string.Equals(input.KeyName, name, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(input.KeyName, "VirtualKey:" + nativeKeyCode.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private static double ClampDesired(double desired, double available) =>
        double.IsInfinity(available) ? desired : Math.Min(desired, Math.Max(0, available));
}
