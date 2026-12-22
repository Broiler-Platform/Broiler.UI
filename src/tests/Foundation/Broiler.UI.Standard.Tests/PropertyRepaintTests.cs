using System.Reflection;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Paging;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Resources;
using Broiler.Graphics.Text;
using Broiler.Graphics.Windowing;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Button;
using Broiler.UI.Button.Standard;
using Broiler.UI.CheckBox;
using Broiler.UI.CheckBox.Standard;
using Broiler.UI.ComboBox;
using Broiler.UI.ComboBox.Standard;
using Broiler.UI.Dialog.Standard;
using Broiler.UI.Edit.Standard;
using Broiler.UI.Forms.Standard;
using Broiler.UI.ImageView.Standard;
using Broiler.UI.Label.Standard;
using Broiler.UI.ListView;
using Broiler.UI.ListView.Standard;
using Broiler.UI.Menu;
using Broiler.UI.Menu.Standard;
using Broiler.UI.Panel;
using Broiler.UI.Panel.Standard;
using Broiler.UI.PrintPreview.Standard;
using Broiler.UI.ProgressBar.Standard;
using Broiler.UI.RadioButton;
using Broiler.UI.RadioButton.Standard;
using Broiler.UI.ScrollView.Standard;
using Broiler.UI.Slider.Standard;
using Broiler.UI.SpinBox.Standard;
using Broiler.UI.Splitter.Standard;
using Broiler.UI.TabView.Standard;
using Broiler.UI.ToggleButton;
using Broiler.UI.ToggleButton.Standard;
using Broiler.UI.Toolbar;
using Broiler.UI.Toolbar.Standard;
using Broiler.UI.Tooltip;
using Broiler.UI.Tooltip.Standard;
using Broiler.UI.TreeView;
using Broiler.UI.TreeView.Standard;
using Broiler.UI.Window;
using Broiler.UI.Window.Standard;

namespace Broiler.UI.Standard.Tests;

/// <summary>
/// Whatever changes what a control shows has to ask for a repaint, and for a new layout where a size depends on
/// it. So after any property has changed, the next frame has to look like one that is drawn from scratch.
/// </summary>
[Collection(GlobalThemeCollection.Name)]
public sealed class PropertyRepaintTests
{
    /// <summary>Most controls draw something in one of these that they do not draw in the others.</summary>
    public enum State
    {
        Plain,
        Focused,
        Disabled,
        Hovered,
        Pressed,
        Checked,
        Open,
    }

    private const int F2 = 0x71;

    private static readonly BImageHandle Image = new(new BResourceHandle(BResourceKind.Image, 7), new BSize(20, 20));

    private static readonly Dictionary<string, Func<UiElement>> Controls = new()
    {
        ["Button"] = () => new StandardButton { Text = "Text" },
        ["Default button"] = () => new StandardButton { Text = "Text", IsDefault = true },
        ["Split button"] = () => new StandardSplitButton { Text = "Text" },
        ["Toggle button"] = () => new StandardToggleButton { Text = "Text" },
        ["Check box"] = () => new StandardCheckBox { Text = "Text" },
        ["Radio button"] = () => new StandardRadioButton { Text = "Text" },
        ["Label"] = () => new StandardLabel { Text = "Text" },
        ["Feedback"] = () => new InlineFeedback(),
        ["Image"] = () => new StandardImageView(),
        ["Progress bar"] = () => new StandardProgressBar { Value = 40 },
        ["Slider"] = () => new StandardSlider { Value = 40 },
        ["Spin box"] = () => new StandardSpinBox { Value = 5 },
        ["Edit"] = () => new StandardEdit { Text = "Text" },
        ["Empty edit"] = () => new StandardEdit { PlaceholderText = "Text" },
        ["Combo box"] = CreateComboBox,
        ["List"] = CreateList,
        ["Tree"] = () => new StandardTreeView { DataSource = new Nodes() },
        ["Menu bar"] = () => CreateMenu(UiMenuPresentationMode.MenuBar),
        ["Context menu"] = () => CreateMenu(UiMenuPresentationMode.ContextMenu),
        ["Overflow menu"] = () => CreateMenu(UiMenuPresentationMode.Overflow),
        ["Drawer"] = () => CreateMenu(UiMenuPresentationMode.Drawer),
        ["Bottom sheet"] = () => CreateMenu(UiMenuPresentationMode.BottomSheet),
        ["Tab bar"] = () => CreateMenu(UiMenuPresentationMode.TabBar),
        ["Toolbar"] = CreateToolbar,
        ["Tabs"] = CreateTabs,
        ["Panel"] = () => CreatePanel(3),
        ["Scroll view"] = CreateScrollView,
        ["Split container"] = () => new StandardSplitContainer { FirstPane = CreatePanel(1), SecondPane = CreatePanel(1) },
        ["Splitter"] = () => new StandardSplitter(),
        ["Print preview"] = () => new StandardPrintPreview { Pages = new BPageCollection([new BPageBuilder(new BSize(200, 200)).Build()]) },
        ["Tooltip"] = () => new StandardTooltip { Text = "Text" },
        ["Window"] = () => FillWindow(new StandardWindow()),
        ["Dialog"] = () => FillWindow(new StandardDialog()),
    };

    public static TheoryData<string, State> Cases
    {
        get
        {
            var cases = new TheoryData<string, State>();
            foreach (string control in Controls.Keys)
            {
                foreach (State state in Enum.GetValues<State>())
                {
                    if (Scene.Show(control, state) is { } scene)
                    {
                        scene.Dispose();
                        cases.Add(control, state);
                    }
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_Next_Frame_After_A_Change_Looks_Like_One_Drawn_From_Scratch(string control, State state)
    {
        var stale = new List<string>();
        foreach (PropertyInfo property in Controls[control]().GetType().GetProperties().Where(property => property.SetMethod is { IsPublic: true }))
        {
            foreach (object value in OtherValues(property.PropertyType, property.GetValue(Controls[control]())))
            {
                using Scene scene = Scene.Show(control, state)!;
                try
                {
                    property.SetValue(scene.Control, value);
                }
                catch (TargetInvocationException)
                {
                    continue; // The control does not take this value.
                }

                BRenderCommand[] next = scene.NextFrame();
                if (!next.SequenceEqual(scene.FrameFromScratch()))
                    stale.Add($"{property.Name} = {value}");
            }
        }

        Assert.Empty(stale);
    }

    [Fact]
    public void Every_Standard_Control_Takes_Part()
    {
        IEnumerable<Type> all = Directory.EnumerateFiles(AppContext.BaseDirectory, "Broiler.UI.*.Standard.dll")
            .SelectMany(file => Assembly.LoadFrom(file).GetExportedTypes())
            .Where(type => type.IsSubclassOf(typeof(UiElement)) && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) is not null);

        Assert.Empty(all.Except(Controls.Values.Select(create => create().GetType())));
    }

    private static IEnumerable<object> OtherValues(Type type, object? current)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(bool))
            return [!(current is true)];
        if (type == typeof(double))
            return [(current as double? ?? 0) + 3, ((current as double? ?? 0) / 2) + 1];
        if (type == typeof(int))
            return current is int.MaxValue ? [1] : [(current as int? ?? 0) + 1];
        if (type == typeof(string))
            return ["A much longer text", string.Empty];
        if (type == typeof(BColor))
            return [BColor.FromArgb(0xFF, 0x12, 0x34, 0x56)];
        if (type == typeof(BFontStyle))
            return [BFontStyle.Default with { Size = 23 }];
        if (type == typeof(BSize))
            return [new BSize(90, 70)];
        if (type == typeof(BRect))
            return [new BRect(70, 50, 30, 40)];
        if (type == typeof(BImageHandle))
            return [Image];
        if (type == typeof(UiWindowIcon))
            return [new UiWindowIcon(Image)];
        return type.IsEnum ? Enum.GetValues(type).Cast<object>().Where(value => !value.Equals(current)) : [];
    }

    private static StandardComboBox CreateComboBox()
    {
        var comboBox = new StandardComboBox();
        comboBox.SetItems(Enumerable.Range(0, 10).Select(index => new UiComboBoxItem("item" + index, "Item " + index)));
        comboBox.SelectIndex(1);
        return comboBox;
    }

    private static StandardListView CreateList()
    {
        var list = new StandardListView();
        list.SetItems(Enumerable.Range(0, 30).Select(index => new UiListItem("item" + index, "Item " + index)));
        list.SelectedItemId = "item1";
        return list;
    }

    private static StandardMenu CreateMenu(UiMenuPresentationMode mode)
    {
        var menu = new StandardMenu { PresentationMode = mode };
        menu.SetItems(
        [
            new UiMenuItem("first", "First") { Accelerator = "F1" },
            new UiMenuItem("checked", "Checked") { IsCheckable = true, IsChecked = true },
            new UiMenuItem("separator", string.Empty) { IsSeparator = true },
            new UiMenuItem("disabled", "Disabled") { IsEnabled = false },
        ]);
        return menu;
    }

    private static StandardToolbar CreateToolbar()
    {
        var toolbar = new StandardToolbar();
        for (int item = 0; item < 8; item++)
        {
            var button = new StandardButton { Text = "Item " + item, PreferredSize = new BSize(70, 28) };
            toolbar.AddChild(button);
            if (item is 1 or 2)
                toolbar.SetBreakBefore(button, item == 1 ? UiToolbarBreak.Gap : UiToolbarBreak.Separator);
        }

        return toolbar;
    }

    private static StandardTabView CreateTabs()
    {
        var tabs = new StandardTabView();
        tabs.AddTab("first", "First", CreatePanel(1));
        tabs.AddTab("second", "Second", CreatePanel(1)).IsDirty = true;
        return tabs;
    }

    private static StandardPanel CreatePanel(int rows)
    {
        var panel = new StandardPanel { LayoutMode = UiPanelLayoutMode.Stack };
        for (int row = 0; row < rows; row++)
            panel.AddChild(new StandardLabel { Text = "Row " + row });
        return panel;
    }

    private static UiWindow FillWindow(UiWindow window)
    {
        window.Title = "Text";
        window.AddChild(CreatePanel(1));
        return window;
    }

    private static StandardScrollView CreateScrollView()
    {
        var scroll = new StandardScrollView { FocusWhenScrollable = true };
        scroll.AddChild(CreatePanel(40));
        return scroll;
    }

    private sealed class Nodes : ITreeDataSource
    {
        public TreeNodeId Root => new("/");

        public int GetChildCount(TreeNodeId node) => node == Root ? 40 : 0;

        public TreeNodeId GetChild(TreeNodeId node, int index) => new("/" + index);

        public bool CanExpand(TreeNodeId node) => false;

        public TreeNodePresentation GetPresentation(TreeNodeId node) => new(node, "Node " + node.Value, "More");
    }

    /// <summary>One control in one state, with something below it that moves when the control changes its size.</summary>
    private sealed class Scene : IUiHost, IUiClock, IDisposable
    {
        private readonly UiSession _session;
        private readonly UiElement _root;
        private UiInvalidationKind _asked;
        private BRenderCommand[] _frame = [];

        private Scene(UiElement control)
        {
            Control = control;
            _root = control;
            if (control is not UiTooltip)
            {
                // A window fills the panel. It draws its own title bar there, because it is not the session's root.
                var panel = new StandardPanel { LayoutMode = control is UiWindow ? UiPanelLayoutMode.Overlay : UiPanelLayoutMode.Stack };
                panel.AddChild(control);
                panel.AddChild(new StandardLabel { Text = "Below" });
                _root = panel;
            }

            _session = new StandardUiSessionBuilder().WithDispatcher(new ImmediateUiDispatcher()).WithClock(this).Build(this);
            _session.AddRoot(_root);
            FrameFromScratch();
        }

        public UiElement Control { get; }

        public BSize ViewportSize => new(420, 320);

        public double Scale => 1;

        public UiTimestamp Now { get; private set; }

        /// <summary>The scene, or null for a control that does not have this state.</summary>
        public static Scene? Show(string control, State state)
        {
            var scene = new Scene(Controls[control]());
            if (scene.Enter(state))
            {
                scene.FrameFromScratch();
                return scene;
            }

            scene.Dispose();
            return null;
        }

        /// <summary>The frame a host shows next: the same one again, unless something asked for a repaint.</summary>
        public BRenderCommand[] NextFrame()
        {
            for (int frame = 0; _asked != UiInvalidationKind.None; frame++)
            {
                Assert.True(frame < 10, "The control asks for one frame after the other.");
                _asked = UiInvalidationKind.None;
                _session.RenderFrame();
            }

            return _frame;
        }

        public BRenderCommand[] FrameFromScratch()
        {
            InvalidateAll(_root);
            return NextFrame();
        }

        public BRenderList CreateRenderList(int capacity = 0) => new(capacity);

        // Hosts tell screen readers about a semantic change; it does not make them paint.
        public void Invalidate(UiInvalidation invalidation) => _asked |= invalidation.Kind & ~UiInvalidationKind.Semantic;

        public void Present(BRenderList renderList) => _frame = [.. renderList.Commands];

        public void Dispose() => _session.Dispose();

        private bool Enter(State state)
        {
            BRect bounds = Control.Bounds;
            var center = new BPoint(bounds.Left + (bounds.Width / 2), bounds.Top + Math.Min(bounds.Height / 2, 14));
            switch (state)
            {
                case State.Focused:
                    if (Control is StandardWindow or StandardDialog)
                    {
                        ((UiWindow)Control).Activate();
                        return true;
                    }

                    if (FindFocusable(Control) is not { } focusable)
                        return false;
                    _session.SetFocus(focusable);
                    // The ring is only shown to someone who works with the keyboard.
                    Press(F2);
                    return true;
                case State.Disabled:
                    if (Control.GetType().GetProperty("IsEnabled") is not { } isEnabled)
                        return false;
                    isEnabled.SetValue(Control, false);
                    return true;
                case State.Hovered:
                case State.Pressed:
                    if (Control is StandardWindow or StandardDialog)
                        center = CenterOf(Control is StandardWindow window ? window.ChromeLayout.CloseButton : ((StandardDialog)Control).ChromeLayout.CloseButton);
                    _session.DispatchInput(UiInputEvent.FromMouseMove(new MouseMoveEvent(Header("mouse"), Point(center), MouseButtons.None, InputEventSource.Synthetic)));
                    if (state == State.Pressed)
                    {
                        _session.DispatchInput(UiInputEvent.FromMouseButton(new MouseButtonEvent(
                            Header("mouse"), Point(center), MouseButtons.Left, MouseButton.Left, MouseButtonTransition.Down, InputEventSource.Synthetic)));
                    }

                    return true;
                case State.Checked:
                    switch (Control)
                    {
                        case UiCheckBox checkBox: checkBox.IsChecked = true; return true;
                        case UiRadioButton radioButton: radioButton.IsChecked = true; return true;
                        case UiToggleButton toggleButton: toggleButton.IsChecked = true; return true;
                        default: return false;
                    }

                case State.Open:
                    if (!Open())
                        return false;
                    // Moves the highlight to an item. A tooltip has none, and any key closes it.
                    if (Control is not UiTooltip)
                        Press(BVirtualKey.Down);
                    return true;
                default:
                    return true;
            }
        }

        private bool Open()
        {
            _session.SetFocus(Control);
            switch (Control)
            {
                case StandardMenu menu: return menu.OpenPopup();
                case UiComboBox comboBox: return comboBox.OpenDropDown();
                case UiToolbar toolbar: return toolbar.OpenOverflow();
                case UiSplitButton splitButton: return splitButton.Expand();
                case StandardEdit edit: return edit.OpenContextMenu(new BPoint(edit.Bounds.Left + 20, edit.Bounds.Top + 10));
                case UiTooltip tooltip:
                    tooltip.Start(new BRect(40, 40, 60, 20));
                    Now = new UiTimestamp(tooltip.InitialDelay);
                    return tooltip.UpdateVisibility();
                default: return false;
            }
        }

        private void Press(int virtualKey) =>
            _session.DispatchInput(UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
                Header("keyboard"), KeyboardKey.FromName("VirtualKey:" + virtualKey), KeyboardKeyTransition.Down, KeyboardModifierState.None,
                virtualKey, 0, 0, false, false, Source: InputEventSource.Synthetic)));

        private static UiElement? FindFocusable(UiElement element) =>
            element.CanFocus ? element : element.Children.Select(FindFocusable).FirstOrDefault(focusable => focusable is not null);

        private static void InvalidateAll(UiElement element)
        {
            element.InvalidateMeasure();
            element.InvalidateRender();
            foreach (UiElement child in element.Children)
                InvalidateAll(child);
        }

        private static BPoint CenterOf(BRect bounds) => new(bounds.Left + (bounds.Width / 2), bounds.Top + (bounds.Height / 2));

        private static InputPoint Point(BPoint position) => InputPoint.ClientDeviceIndependentPixels(position.X, position.Y);

        private static InputEventHeader Header(string id) =>
            new(InputDeviceId.FromOpaqueValue(id), new InputTimestamp(1, TimeSpan.TicksPerSecond, "repaint"), 1);
    }
}
