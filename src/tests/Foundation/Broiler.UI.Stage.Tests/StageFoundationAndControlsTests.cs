using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Button.Stage;
using Broiler.UI.Dialog;
using Broiler.UI.Dialog.Stage;
using Broiler.UI.Edit.Stage;
using Broiler.UI.Label.Stage;
using Broiler.UI.Panel;
using Broiler.UI.Panel.Stage;
using Broiler.UI.Slider.Stage;
using Broiler.UI.Window.Stage;

namespace Broiler.UI.Stage.Tests;

public sealed class StageFoundationAndControlsTests
{
    [Fact]
    public void Presets_Meet_Distance_And_Wcag_Contrast_Gates()
    {
        foreach (StageThemeTokens preset in new[]
        {
            StageThemeTokens.CinemaDark,
            StageThemeTokens.AmbientLight,
            StageThemeTokens.HighContrast,
        })
        {
            Assert.True(preset.TextOnBackdropContrast >= StageContrast.AaNormalText, $"{preset.Name} Text/Backdrop contrast was {preset.TextOnBackdropContrast:F2}");
            Assert.True(preset.TextOnSurfaceContrast >= StageContrast.AaNormalText, $"{preset.Name} Text/Surface contrast was {preset.TextOnSurfaceContrast:F2}");
            Assert.True(preset.TextMutedOnSurfaceContrast >= StageContrast.AaNormalText, $"{preset.Name} TextMuted/Surface contrast was {preset.TextMutedOnSurfaceContrast:F2}");
            Assert.True(preset.AccentContrast >= StageContrast.AaNormalText, $"{preset.Name} OnAccent/Accent contrast was {preset.AccentContrast:F2}");
            Assert.True(preset.FocusHaloOnBackdropContrast >= StageContrast.AaLargeOrUi, $"{preset.Name} FocusHalo/Backdrop contrast was {preset.FocusHaloOnBackdropContrast:F2}");
            Assert.True(preset.FocusHaloOnSurfaceContrast >= StageContrast.AaLargeOrUi, $"{preset.Name} FocusHalo/Surface contrast was {preset.FocusHaloOnSurfaceContrast:F2}");
        }

        StageThemeTokens scaledOnce = StageThemeTokens.CinemaDark.WithTextScale(1.25);
        StageThemeTokens scaledTwice = scaledOnce.WithTextScale(1.25);
        Assert.Equal(scaledOnce.FontBody.Size, scaledTwice.FontBody.Size);
        Assert.Equal(1.0, (StageThemeTokens.CinemaDark with { ReducedMotion = true }).EffectiveFocusScale);
    }

    [Fact]
    public void FocusVisibilityPolicy_Always_Keeps_Focus_Halo_Visible_Across_Pointer_Input()
    {
        var host = new TestStageHost(new BSize(1280, 720));
        using UiSession session = new StageUiSessionBuilder().Build(host);
        var window = new StageWindow();
        var button = new StageButton { Text = "Play" };
        window.Content = button;
        session.AddRoot(window);
        session.RenderFrame();
        session.SetFocus(button);

        Assert.Equal(UiFocusVisibilityPolicy.Always, session.FocusVisibilityPolicy);
        Assert.True(session.IsFocusVisible);

        session.DispatchInput(StageTestInput.PointerMove(new BPoint(100, 100)));
        Assert.True(session.IsFocusVisible);
    }

    [Fact]
    public void StageSpatialNavigator_Navigates_2D_Rails_And_Restores_Remembered_Rail_Item()
    {
        var host = new TestStageHost(new BSize(1280, 720));
        using UiSession session = new StageUiSessionBuilder().Build(host);
        var navigator = new StageSpatialNavigator(session);
        var window = new StageWindow { Navigator = navigator };

        var rootStack = new StagePanel { StackOrientation = UiStackOrientation.Vertical, Spacing = 36, Padding = 24, RememberFocus = true };
        var topRail = new StagePanel { StackOrientation = UiStackOrientation.Horizontal, Spacing = 20 };
        var bottomRail = new StagePanel { StackOrientation = UiStackOrientation.Horizontal, Spacing = 20 };
        var footerAction = new StageButton { Text = "Browse All" };

        var topButtons = Enumerable.Range(0, 4).Select(i => new StageButton { Text = $"Top {i}" }).ToArray();
        var bottomButtons = Enumerable.Range(0, 4).Select(i => new StageButton { Text = $"Bottom {i}" }).ToArray();
        foreach (StageButton b in topButtons) topRail.AddChild(b);
        foreach (StageButton b in bottomButtons) bottomRail.AddChild(b);

        rootStack.AddChild(topRail);
        rootStack.AddChild(bottomRail);
        rootStack.AddChild(footerAction);
        window.Content = rootStack;
        session.AddRoot(window);
        session.RenderFrame();

        session.SetFocus(topButtons[0]);
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowRight", 0x27)));
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowRight", 0x27)));
        Assert.Same(topButtons[2], session.FocusedElement);

        // Move Down to bottom rail, move Left to Bottom 0, then press Up: focus memory restores Top 2!
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowDown", 0x28)));
        Assert.Contains(session.FocusedElement, bottomButtons);
        session.SetFocus(bottomButtons[0]);
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowUp", 0x26)));
        Assert.Same(topButtons[2], session.FocusedElement);

        // Exiting an inner rail Down into a direct child of an outer memory scope must not bounce back
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowDown", 0x28)));
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowDown", 0x28)));
        Assert.Same(footerAction, session.FocusedElement);
    }

    [Fact]
    public void StageIdleController_Conceals_After_Idle_Unless_Pinned_And_Wakes_On_Activity()
    {
        var clock = new TestStageClock();
        var idle = new StageIdleController(clock, TimeSpan.FromSeconds(3));

        Assert.True(idle.IsChromeVisible);
        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.False(idle.Tick());
        Assert.True(idle.IsChromeVisible);

        clock.Advance(TimeSpan.FromSeconds(1.5));
        Assert.True(idle.Tick());
        Assert.False(idle.IsChromeVisible);

        Assert.True(idle.RecordActivity());
        Assert.True(idle.IsChromeVisible);

        idle.IsPinned = true;
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.False(idle.Tick());
        Assert.True(idle.IsChromeVisible);
    }

    [Fact]
    public void StageSlider_And_StageEdit_Pass_Orthogonal_Directions_To_Spatial_Navigator()
    {
        var host = new TestStageHost(new BSize(1280, 720));
        using UiSession session = new StageUiSessionBuilder().Build(host);
        var navigator = new StageSpatialNavigator(session);
        var window = new StageWindow { Navigator = navigator };

        var stack = new StagePanel { StackOrientation = UiStackOrientation.Vertical, Spacing = 24, Padding = 24 };
        var edit = new StageEdit { Text = "/media" };
        var slider = new StageSlider { Minimum = 0, Maximum = 100, Value = 20, SmallChange = 5 };
        var playButton = new StageButton { Text = "Play" };

        stack.AddChild(edit);
        stack.AddChild(slider);
        stack.AddChild(playButton);
        window.Content = stack;
        session.AddRoot(window);
        session.RenderFrame();

        // Unactivated StageEdit passes Down arrow to spatial navigator
        session.SetFocus(edit);
        Assert.False(edit.IsEditing);
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowDown", 0x28)));
        Assert.Same(slider, session.FocusedElement);

        // Horizontal StageSlider scrubs on Right arrow, passes Down arrow to Play button
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowRight", 0x27)));
        Assert.Equal(25, slider.Value);
        Assert.True(session.DispatchInput(StageTestInput.Key("ArrowDown", 0x28)));
        Assert.Same(playButton, session.FocusedElement);
    }

    [Fact]
    public void A_Dialog_That_Gets_A_Title_Makes_Room_For_It()
    {
        using UiSession session = new StageUiSessionBuilder().Build(new TestStageHost(new BSize(800, 600)));
        var content = new StageLabel { Text = "Content" };
        var dialog = new StageDialog();
        dialog.AddChild(content);
        session.AddRoot(dialog);
        session.RenderFrame();
        double top = content.Bounds.Top;

        dialog.Title = "Select folder";
        session.RenderFrame();
        Assert.True(content.Bounds.Top > top);

        dialog.Title = string.Empty;
        session.RenderFrame();
        Assert.Equal(top, content.Bounds.Top);
    }

    [Fact]
    public async Task StageDialog_Stays_In_Canvas_And_Dismisses_On_Back()
    {
        var host = new TestBreakOutCapableStageHost(new BSize(1280, 720));
        using UiSession session = new StageUiSessionBuilder().Build(host);
        var window = new StageWindow();
        session.AddRoot(window);
        session.RenderFrame();

        var dialog = new StageDialog { Title = "Select folder" };
        Task<UiDialogResult> resultTask = dialog.ShowModal(window);
        session.RenderFrame();

        Assert.False(dialog.IsBrokenOut);
        Assert.Equal(0, host.BreakOutCount);

        Assert.True(session.DispatchInput(StageTestInput.Key("Escape", 0x1B)));
        UiDialogResult result = await resultTask;
        Assert.Equal(UiDialogResultKind.Cancelled, result.Kind);
    }
}

internal static class StageTestInput
{
    public static UiInputEvent Key(string name, int vk) =>
        UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
            new InputEventHeader(InputDeviceId.FromOpaqueValue("kbd"), new InputTimestamp(1, TimeSpan.TicksPerSecond, "test"), 1),
            KeyboardKey.FromName(name),
            KeyboardKeyTransition.Down,
            KeyboardModifierState.None,
            vk,
            0,
            0,
            false,
            false,
            Source: InputEventSource.Synthetic));

    public static UiInputEvent PointerMove(BPoint point) =>
        UiInputEvent.FromMouseMove(new MouseMoveEvent(
            new InputEventHeader(InputDeviceId.FromOpaqueValue("mouse"), new InputTimestamp(1, TimeSpan.TicksPerSecond, "test"), 2),
            new InputPoint(point.X, point.Y, "client"),
            MouseButtons.None,
            InputEventSource.Synthetic));
}

internal sealed class TestStageClock : IUiClock
{
    public UiTimestamp Now { get; private set; }

    public void Advance(TimeSpan delta) => Now = new UiTimestamp(Now.Elapsed + delta);
}

internal class TestStageHost(BSize size) : IUiHost
{
    public BSize ViewportSize { get; } = size;
    public double Scale => 1.0;
    public BRenderList CreateRenderList(int capacity = 0) => new(capacity);
    public void Invalidate(UiInvalidation invalidation) { }
    public void Present(BRenderList renderList) { }
}

internal sealed class TestBreakOutCapableStageHost(BSize size) : TestStageHost(size), IUiWindowHost
{
    public int BreakOutCount { get; private set; }

    public IUiHostWindow CreateHostWindow(UiHostWindowRequest request)
    {
        BreakOutCount++;
        throw new InvalidOperationException("StageDialog must not request native host window breakout.");
    }
}
