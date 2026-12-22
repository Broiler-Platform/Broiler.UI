using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Paging;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Windowing;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Button.Standard;
using Broiler.UI.CheckBox.Standard;
using Broiler.UI.ComboBox.Standard;
using Broiler.UI.Dialog.Standard;
using Broiler.UI.Edit.Standard;
using Broiler.UI.PrintPreview.Standard;
using Broiler.UI.RadioButton.Standard;
using Broiler.UI.Slider.Standard;
using Broiler.UI.SpinBox.Standard;
using Broiler.UI.Splitter.Standard;
using Broiler.UI.ToggleButton.Standard;
using Broiler.UI.Toolbar.Standard;
using Broiler.UI.Window.Standard;

namespace Broiler.UI.Standard.Tests;

/// <summary>
/// Every session draws in its own theme. Some of what a control draws has no property of its own, such as the fill
/// of a disabled button, and is looked up while drawing. It was looked up in the palette of the whole process, so a
/// theme applied to one window showed up in every other one with its next frame.
/// </summary>
[Collection(GlobalThemeCollection.Name)]
public sealed class SessionThemeDrawingTests : IDisposable
{
    private const int F2 = 0x71;
    private const int ContextMenu = 0x5D;

    private static readonly BRect ControlBounds = new(20, 20, 200, 120);

    /// <summary>Differs from the dark theme in everything a control might look up, and not only in its colors.</summary>
    private static readonly StandardThemeTokens Other = StandardThemeTokens.Light.WithTextScale(1.5) with
    {
        ControlRadius = 13,
        SmallRadius = 11,
        FocusRingThickness = 4,
        FocusRingOffset = 5,
    };

    private static readonly Dictionary<string, (Func<UiElement> Create, Action<UiSession, UiElement>? Prepare)> Scenes = new()
    {
        ["Disabled button"] = (() => new StandardButton { Text = "Text", IsEnabled = false }, null),
        ["Disabled toggle button"] = (() => new StandardToggleButton { Text = "Text", IsEnabled = false }, null),
        ["Disabled toolbar"] = (() => Toolbar(isEnabled: false), null),
        ["Toolbar with its overflow open"] = (() => Toolbar(), (_, element) => Assert.True(((StandardToolbar)element).OpenOverflow())),
        ["Focused toolbar"] = (() => Toolbar(), Focus),
        ["Disabled splitter"] = (() => new StandardSplitter { IsEnabled = false }, null),
        ["Focused slider"] = (() => new StandardSlider(), Focus),
        ["Radio button"] = (() => new StandardRadioButton { Text = "Text" }, null),
        ["Focused radio button"] = (() => new StandardRadioButton { Text = "Text", IsChecked = true }, Focus),
        ["Check box"] = (() => new StandardCheckBox { Text = "Text" }, null),
        ["Focused check box"] = (() => new StandardCheckBox { Text = "Text" }, Focus),
        ["Disabled spin box"] = (() => new StandardSpinBox { IsEnabled = false }, null),
        ["Disabled edit"] = (() => new StandardEdit { Text = "Text", IsEnabled = false }, null),
        ["Edit with its menu open"] = (() => new StandardEdit { Text = "Text" }, OpenEditMenu),
        ["Disabled combo box"] = (() => new StandardComboBox { IsEnabled = false }, null),
        ["Focused print preview"] = (() => new StandardPrintPreview { Pages = new BPageCollection([new BPageBuilder(new BSize(200, 200)).Build()]) }, Focus),
        ["Window with the pointer on its close button"] = (() => new StandardWindow { Title = "Text" }, (session, element) => PointAt(session, ((StandardWindow)element).ChromeLayout.CloseButton)),
        ["Window with its close button pressed"] = (() => new StandardWindow { Title = "Text" }, (session, element) => PointAt(session, ((StandardWindow)element).ChromeLayout.CloseButton, press: true)),
        ["Dialog with the pointer on its close button"] = (() => new StandardDialog { Title = "Text" }, (session, element) => PointAt(session, ((StandardDialog)element).ChromeLayout.CloseButton)),
        ["Dialog with its close button pressed"] = (() => new StandardDialog { Title = "Text" }, (session, element) => PointAt(session, ((StandardDialog)element).ChromeLayout.CloseButton, press: true)),
    };

    private readonly StandardThemeTokens _originalTheme = StandardControlPaint.Theme;

    public void Dispose() => StandardControlPaint.ApplyTheme(_originalTheme);

    public static TheoryData<string> SceneNames => [.. Scenes.Keys];

    [Theory]
    [MemberData(nameof(SceneNames))]
    public void A_Theme_Applied_To_One_Session_Changes_Nothing_In_Another(string scene)
    {
        using UiSession session = Show(scene, StandardThemeTokens.Dark);
        BRenderCommand[] before = [.. session.RenderFrame().Commands];
        using UiSession other = CreateSession();

        StandardThemeController.Apply(other, Other);

        Assert.Same(Other, StandardControlPaint.Theme);
        Assert.Equal(before, session.RenderFrame().Commands);
    }

    [Theory]
    [InlineData(StandardWindowChromeGlyph.Close)]
    [InlineData(StandardWindowChromeGlyph.Maximize)]
    public void The_System_Buttons_Take_Their_Colors_From_The_Theme_They_Are_Given(StandardWindowChromeGlyph glyph)
    {
        StandardControlPaint.ApplyTheme(StandardThemeTokens.Light);
        BColor background = StandardWindowChromePaint.ResolveButtonBackground(glyph, isHot: true, isPressed: true);
        BColor color = StandardWindowChromePaint.ResolveGlyphColor(glyph, isHot: true, isPressed: true, BColor.Black);

        StandardControlPaint.ApplyTheme(StandardThemeTokens.Dark);

        Assert.Equal(background, StandardWindowChromePaint.ResolveButtonBackground(glyph, isHot: true, isPressed: true, StandardThemeTokens.Light));
        Assert.Equal(color, StandardWindowChromePaint.ResolveGlyphColor(glyph, isHot: true, isPressed: true, BColor.Black, StandardThemeTokens.Light));
        Assert.NotEqual(background, StandardWindowChromePaint.ResolveButtonBackground(glyph, isHot: true, isPressed: true));
    }

    private static UiSession Show(string scene, StandardThemeTokens theme)
    {
        (Func<UiElement> create, Action<UiSession, UiElement>? prepare) = Scenes[scene];
        UiSession session = CreateSession();
        StandardThemeController.Apply(session, theme);
        UiElement element = create();
        session.AddRoot(new Frame(element));
        session.RenderFrame();
        prepare?.Invoke(session, element);
        return session;
    }

    private static UiSession CreateSession() =>
        new StandardUiSessionBuilder().WithDispatcher(new ImmediateUiDispatcher()).Build(new Host());

    private static StandardToolbar Toolbar(bool isEnabled = true)
    {
        var toolbar = new StandardToolbar { IsEnabled = isEnabled };
        for (int item = 0; item < 6; item++)
            toolbar.AddChild(new StandardButton { Text = "Item " + item, PreferredSize = new BSize(70, 28) });
        return toolbar;
    }

    private static void Focus(UiSession session, UiElement element)
    {
        session.SetFocus(element);
        Assert.Same(element, session.FocusedElement);
        // The ring is only shown to someone who works with the keyboard.
        session.DispatchInput(Key(F2));
    }

    private static void OpenEditMenu(UiSession session, UiElement element)
    {
        Focus(session, element);
        session.DispatchInput(Key(ContextMenu));
        Assert.True(((StandardEdit)element).IsContextMenuOpen);
        session.DispatchInput(Key(BVirtualKey.Down));
        Assert.True(((StandardEdit)element).ContextMenuHighlightedIndex >= 0);
    }

    private static void PointAt(UiSession session, BRect button, bool press = false)
    {
        Assert.False(button.IsEmpty);
        var position = InputPoint.ClientDeviceIndependentPixels(button.Left + (button.Width / 2), button.Top + (button.Height / 2));
        session.DispatchInput(UiInputEvent.FromMouseMove(new MouseMoveEvent(Header("mouse"), position, MouseButtons.None, InputEventSource.Synthetic)));
        if (press)
            session.DispatchInput(UiInputEvent.FromMouseButton(new MouseButtonEvent(
                Header("mouse"), position, MouseButtons.Left, MouseButton.Left, MouseButtonTransition.Down, InputEventSource.Synthetic)));
    }

    private static UiInputEvent Key(int virtualKey) =>
        UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
            Header("keyboard"), KeyboardKey.FromName("VirtualKey:" + virtualKey), KeyboardKeyTransition.Down, KeyboardModifierState.None,
            virtualKey, 0, 0, false, false, Source: InputEventSource.Synthetic));

    private static InputEventHeader Header(string id) =>
        new(InputDeviceId.FromOpaqueValue(id), new InputTimestamp(1, TimeSpan.TicksPerSecond, "theme"), 1);

    /// <summary>Lays its one child out at the same place whatever size the child asks for.</summary>
    private sealed class Frame : UiElement
    {
        private readonly UiElement _child;

        public Frame(UiElement child) => AddChild(_child = child);

        protected override BSize MeasureCore(BSize availableSize)
        {
            _child.Measure(ControlBounds.Size);
            return availableSize;
        }

        protected override void ArrangeCore(BRect finalRect) => _child.Arrange(ControlBounds);
    }

    private sealed class Host : IUiHost
    {
        public BSize ViewportSize { get; } = new(400, 300);

        public double Scale => 1;

        public BRenderList CreateRenderList(int capacity = 0) => new(capacity);

        public void Invalidate(UiInvalidation invalidation)
        {
        }

        public void Present(BRenderList renderList)
        {
        }
    }
}
