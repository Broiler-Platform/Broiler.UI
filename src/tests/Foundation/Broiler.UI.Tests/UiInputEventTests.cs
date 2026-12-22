using Broiler.Input;
using Broiler.Input.Keyboard;

namespace Broiler.UI.Tests;

public sealed class UiInputEventTests
{
    private const int DownKey = 40;

    [Theory]
    [InlineData("Down", 0, true)]
    [InlineData("down", 0, true)]
    [InlineData("ArrowDown", 0, true)]
    [InlineData("VirtualKey:40", 0, true)]
    [InlineData("Unidentified", DownKey, true)]
    [InlineData("Up", 0, false)]
    [InlineData("ArrowUp", 38, false)]
    [InlineData("PageDown", 34, false)]
    [InlineData("VirtualKey:4", 0, false)]
    [InlineData("Unidentified", 0, false)]
    public void A_Key_Is_Known_By_Its_Code_And_By_Every_Name_That_Hosts_Give_It(string name, int code, bool isDown)
    {
        var header = new InputEventHeader(InputDeviceId.FromOpaqueValue("keyboard"), new InputTimestamp(1, TimeSpan.TicksPerSecond, "test"), 1);
        UiInputEvent input = UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
            header, KeyboardKey.FromName(name), KeyboardKeyTransition.Down, KeyboardModifierState.None, code, 0, 0, false, false, Source: InputEventSource.Synthetic));

        Assert.Equal(isDown, input.IsKey(DownKey, "Down"));
    }
}
