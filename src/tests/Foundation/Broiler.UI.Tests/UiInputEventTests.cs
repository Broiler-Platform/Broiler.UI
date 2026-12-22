using Broiler.Input;
using Broiler.Input.Keyboard;

namespace Broiler.UI.Tests;

public sealed class UiInputEventTests
{
    [Theory]
    [InlineData("VirtualKey:40", 40)] // StandardLegacyGraphicsInputAdapter
    [InlineData("ArrowDown", 40)] // Broiler.Input.Keyboard.Windows
    [InlineData("Down", 40)] // Broiler.Hosting.Linux, browsers
    [InlineData("ArrowDown", 108)] // Broiler.Code on Linux
    [InlineData("ArrowDown", 20)] // Broiler.Hosting.Android
    [InlineData("down", 0)]
    [InlineData("VirtualKey:40", 0)]
    [InlineData("Unidentified", 40)]
    public void The_Down_Arrow_Is_Known_However_A_Host_Sends_It(string name, int code) =>
        Assert.True(Key(name, code).IsKey(40, "Down"));

    [Theory]
    [InlineData("VirtualKey:67", 67)] // StandardLegacyGraphicsInputAdapter
    [InlineData("KeyC", 67)] // Broiler.Input.Keyboard.Windows
    [InlineData("KeyC", 31)] // Broiler.Hosting.Android
    [InlineData("C", 67)] // Broiler.Hosting.Linux
    [InlineData("C", 46)] // Broiler.Code on Linux
    [InlineData("c", 67)] // a browser
    [InlineData("\u0441", 67)] // a browser, where the C key types a Cyrillic letter
    public void A_Letter_Is_Known_However_A_Host_Sends_It(string name, int code) =>
        Assert.True(Key(name, code).IsKey(67, "C"));

    [Theory]
    [InlineData("VK_5D", 0x5D, 0x5D, "ContextMenu")] // Broiler.Input.Keyboard.Windows
    [InlineData("VK93", 0x5D, 0x5D, "ContextMenu")] // Broiler.Code on Windows
    [InlineData("Digit1", 8, '1', "1")] // Broiler.Hosting.Android
    [InlineData("NumpadEnter", 96, 13, "Enter")] // Linux
    public void Other_Forms_Of_A_Name_Are_Known(string name, int code, int virtualKey, string key) =>
        Assert.True(Key(name, code).IsKey(virtualKey, key));

    [Theory]
    [InlineData("Quote", 40, 40, "Down")] // Linux
    [InlineData("Equal", 13, 13, "Enter")] // Linux
    [InlineData("C", 46, 46, "Delete")] // Linux
    [InlineData("KEY_115", 115, 0x73, "F4")] // Linux, louder
    [InlineData("KeyR", 46, 46, "Delete")] // Android
    [InlineData("Digit6", 13, 13, "Enter")] // Android
    [InlineData("PageUp", 33, 38, "Up")]
    [InlineData("AltLeft", 0, 37, "Left")]
    [InlineData("AndroidHome", 3, 36, "Home")]
    [InlineData("VirtualKey:4", 0, 40, "Down")]
    [InlineData("Unidentified", 0, 40, "Down")]
    public void Another_Key_Is_Not_Taken_For_It(string name, int code, int virtualKey, string key) =>
        Assert.False(Key(name, code).IsKey(virtualKey, key));

    [Theory]
    [InlineData("VirtualKey:40", 40, UiNavigationAction.Down)]
    [InlineData("ArrowDown", 108, UiNavigationAction.Down)]
    [InlineData("Down", 40, UiNavigationAction.Down)]
    [InlineData("VK_A6", 0xA6, UiNavigationAction.Back)] // Windows, the browser's back button
    [InlineData("NumpadEnter", 96, UiNavigationAction.Select)]
    [InlineData("DPAD_DOWN", 0, UiNavigationAction.Down)]
    [InlineData("Quote", 40, UiNavigationAction.None)] // Linux
    [InlineData("Equal", 13, UiNavigationAction.None)] // Linux
    [InlineData("BracketRight", 27, UiNavigationAction.None)] // Linux
    [InlineData("KEY_166", 0xA6, UiNavigationAction.None)] // Linux, stop
    [InlineData("KeyL", 40, UiNavigationAction.None)] // Android
    [InlineData("Digit1", 8, UiNavigationAction.None)] // Android
    public void Navigation_Goes_By_The_Name_Too(string name, int code, UiNavigationAction expected)
    {
        Assert.Equal(expected != UiNavigationAction.None, UiNavigationMapper.TryMap(Key(name, code), out UiNavigationAction action));
        Assert.Equal(expected, action);
    }

    private static UiInputEvent Key(string name, int code) => UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
        new InputEventHeader(InputDeviceId.FromOpaqueValue("keyboard"), new InputTimestamp(1, TimeSpan.TicksPerSecond, "test"), 1),
        KeyboardKey.FromName(name), KeyboardKeyTransition.Down, KeyboardModifierState.None, code, 0, 0, false, false, Source: InputEventSource.Synthetic));
}
