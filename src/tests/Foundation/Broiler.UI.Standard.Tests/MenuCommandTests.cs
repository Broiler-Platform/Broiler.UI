using Broiler.Graphics;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Windowing;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.UI.Menu;
using Broiler.UI.Menu.Standard;

namespace Broiler.UI.Standard.Tests;

/// <summary>An item bound to an <see cref="IUiCommand"/> runs it when it is invoked.</summary>
public sealed class MenuCommandTests
{
    [Fact]
    public void Invoking_An_Item_Runs_Its_Command_Once_Before_It_Is_Announced()
    {
        List<string> log = [];
        var paste = new UiMenuItem("paste", new UiCommand("Paste", parameter => log.Add("ran with " + parameter)), "plain text");
        using UiSession session = Open(paste, out StandardMenu menu);
        menu.ItemInvoked += (_, e) => log.Add("announced " + e.Item.Id);

        session.DispatchInput(Key(BVirtualKey.Enter));

        Assert.Equal(["ran with plain text", "announced paste"], log);
        Assert.False(menu.IsOpen);
    }

    [Fact]
    public void An_Item_With_A_Name_And_A_Command_Runs_Both()
    {
        List<string> log = [];
        var dispatcher = new StandardCommandDispatcher();
        dispatcher.Add(new StandardCommand("edit.paste", () => log.Add("by name")));
        var paste = new UiMenuItem("paste", new UiCommand("Paste", () => log.Add("command"))) { CommandName = "edit.paste" };
        using UiSession session = Open(paste, out StandardMenu menu);
        menu.CommandDispatcher = dispatcher;

        session.DispatchInput(Key(BVirtualKey.Enter));

        Assert.Equal(["by name", "command"], log);
    }

    [Fact]
    public void A_Command_That_Cannot_Execute_Does_Not_Run()
    {
        int runs = 0;
        bool canPaste = true;
        var paste = new UiMenuItem("paste", new UiCommand("Paste", () => runs++, () => canPaste));
        using UiSession session = Open(paste, out _);

        canPaste = false;
        session.DispatchInput(Key(BVirtualKey.Enter));

        Assert.Equal(0, runs);
    }

    private static UiSession Open(UiMenuItem item, out StandardMenu menu)
    {
        menu = new StandardMenu { PresentationMode = UiMenuPresentationMode.ContextMenu };
        menu.SetItems([item]);
        UiSession session = new StandardUiSessionBuilder().Build(new Host());
        session.AddRoot(menu);
        session.RenderFrame();
        Assert.True(menu.OpenPopup());
        return session;
    }

    private static UiInputEvent Key(int virtualKey) =>
        UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
            new InputEventHeader(InputDeviceId.FromOpaqueValue("keyboard"), new InputTimestamp(1, TimeSpan.TicksPerSecond, "menu"), 1),
            KeyboardKey.FromName("VirtualKey:" + virtualKey), KeyboardKeyTransition.Down, KeyboardModifierState.None,
            virtualKey, 0, 0, false, false, Source: InputEventSource.Synthetic));

    private sealed class Host : IUiHost
    {
        public BSize ViewportSize { get; } = new(300, 200);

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
