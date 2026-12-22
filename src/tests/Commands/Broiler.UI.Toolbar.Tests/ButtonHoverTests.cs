using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Input;
using Broiler.Input.Mouse;
using Broiler.UI.Button.Standard;
using Broiler.UI.Standard;
using Broiler.UI.ToggleButton.Standard;
using Broiler.UI.Toolbar.Standard;

namespace Broiler.UI.Toolbar.Tests;

public sealed class ButtonHoverTests
{
    [Fact]
    public void Button_Hover_Background_Clears_After_Pointer_Leaves()
    {
        var host = new TestHost(new BSize(220, 60));
        using UiSession session = CreateSession(host);
        var toolbar = new StandardToolbar { Padding = 6, Spacing = 8 };
        var button = new StandardButton
        {
            Text = "Hover",
            PreferredSize = new BSize(72, 30),
            Background = BColor.FromArgb(0xFF, 0x11, 0x22, 0x33),
            SecondaryHoverBackground = BColor.FromArgb(0xFF, 0x44, 0x55, 0x66),
        };
        toolbar.AddChild(button);
        session.AddRoot(toolbar);
        session.RenderFrame();

        var route = new StandardInputRoute(session);
        route.Dispatch(MouseMove(button.Bounds.Left + 1, button.Bounds.Top + 1, 1));
        BRenderList hovered = session.RenderFrame();

        Assert.Equal(button.SecondaryHoverBackground, ButtonFillColor(hovered, button));

        route.Dispatch(MouseMove(button.Bounds.Right + 16, button.Bounds.Top + 1, 2));
        BRenderList unhovered = session.RenderFrame();

        Assert.Equal(button.Background, ButtonFillColor(unhovered, button));
    }

    [Fact]
    public void Moving_Inside_A_Button_Asks_For_A_New_Frame_Only_When_The_Pointer_Enters_Or_Leaves()
    {
        UiElement[] buttons = [new StandardButton { Text = "Hover" }, new StandardToggleButton { Text = "Hover" }];
        foreach (UiElement button in buttons)
        {
            var host = new TestHost(new BSize(220, 60));
            using UiSession session = CreateSession(host);
            session.AddRoot(button);
            session.RenderFrame();
            BRect bounds = button.Bounds;
            Assert.Equal(1, InvalidationsWhile(() => button.DispatchInput(UiInputEvent.FromMouseMove(MouseMove(bounds.Left + 1, bounds.Top + 1, 1)))));
            Assert.Equal(0, InvalidationsWhile(() =>
            {
                for (int step = 2; step < 20; step++)
                    button.DispatchInput(UiInputEvent.FromMouseMove(MouseMove(bounds.Left + step, bounds.Top + 1, step)));
            }));
            Assert.Equal(1, InvalidationsWhile(() => button.DispatchInput(UiInputEvent.FromMouseMove(MouseMove(bounds.Right + 5, bounds.Top + 1, 20)))));

            int InvalidationsWhile(Action action)
            {
                int before = host.InvalidationCount;
                action();
                return host.InvalidationCount - before;
            }
        }
    }

    private static UiSession CreateSession(TestHost host) =>
        new StandardUiSessionBuilder()
            .WithDispatcher(new ImmediateUiDispatcher())
            .Build(host);

    private static MouseMoveEvent MouseMove(double x, double y, long sequence) =>
        new(
            new InputEventHeader(
                InputDeviceId.FromOpaqueValue("mouse:hover"),
                new InputTimestamp(sequence, TimeSpan.TicksPerSecond, "button-hover"),
                sequence),
            InputPoint.ClientDeviceIndependentPixels(x, y),
            MouseButtons.None,
            InputEventSource.Synthetic);

    private static BColor ButtonFillColor(BRenderList renderList, StandardButton button) =>
        renderList.Commands
            .OfType<BRenderCommand.FillRoundedRect>()
            .Single(command => command.Rect == button.Bounds)
            .Color;

    private sealed class TestHost : IUiHost
    {
        public TestHost(BSize viewportSize)
        {
            ViewportSize = viewportSize;
        }

        public BSize ViewportSize { get; }

        public double Scale => 1;

        public BRenderList CreateRenderList(int capacity = 0) => new(capacity);

        public int InvalidationCount { get; private set; }

        public void Invalidate(UiInvalidation invalidation) => InvalidationCount++;

        public void Present(BRenderList renderList)
        {
        }
    }
}
