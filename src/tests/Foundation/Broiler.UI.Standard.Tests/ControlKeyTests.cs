using Broiler.Graphics.RenderList;
using Broiler.Input.Keyboard;

namespace Broiler.UI.Standard.Tests;

/// <summary>
/// Hosts name and number the same key differently. Every control has to react to a key the same way whichever host
/// sends it, and must not take a key for another one because the two share a code on different platforms.
/// </summary>
[Collection(GlobalThemeCollection.Name)]
public sealed class ControlKeyTests
{
    private const string FirstHost = "Win32 adapter";

    // What Windows, Linux and Android number the keys that controls react to. The last ones close what is open.
    private static readonly (string Press, int Windows, int Linux, int Android)[] Presses =
    [
        ("Down", 40, 108, 20), ("Down", 40, 108, 20), ("Right", 39, 106, 22), ("End", 35, 107, 123), ("Up", 38, 103, 19),
        ("Home", 36, 102, 122), ("PageDown", 34, 109, 93), ("Left", 37, 105, 21), ("PageUp", 33, 104, 92), ("Space", 32, 57, 62),
        ("Delete", 46, 111, 112), ("Shift+Down", 40, 108, 20), ("Ctrl+A", 65, 30, 29), ("Ctrl+C", 67, 46, 31), ("Ctrl+X", 88, 45, 52),
        ("Ctrl+V", 86, 47, 50), ("Backspace", 8, 14, 67), ("Ctrl+Z", 90, 44, 54), ("Shift+Insert", 45, 110, 124), ("F4", 115, 62, 134),
        ("Tab", 9, 15, 61), ("Shift+F10", 121, 68, 140), ("Down", 40, 108, 20), ("Enter", 13, 28, 66), ("Shift+F10", 121, 68, 140), ("Escape", 27, 1, 111),
    ];

    // Keys of Linux and Android, with their codes there. Windows has another key under each of these codes.
    private static readonly (string Name, int Code, KeyboardModifierState Modifiers)[] SharedCodes =
    [
        ("Quote", 40, KeyboardModifierState.None), ("Semicolon", 39, KeyboardModifierState.None), ("L", 38, KeyboardModifierState.None),
        ("K", 37, KeyboardModifierState.None), ("J", 36, KeyboardModifierState.None), ("H", 35, KeyboardModifierState.None),
        ("G", 34, KeyboardModifierState.None), ("F", 33, KeyboardModifierState.None), ("D", 32, KeyboardModifierState.None),
        ("X", 45, KeyboardModifierState.Shift), ("C", 46, KeyboardModifierState.None), ("KeyR", 46, KeyboardModifierState.None),
        ("7", 8, KeyboardModifierState.None), ("Digit1", 8, KeyboardModifierState.None), ("8", 9, KeyboardModifierState.None),
        ("KEY_115", 115, KeyboardModifierState.None), ("Pause", 121, KeyboardModifierState.Shift), ("KEY_93", 93, KeyboardModifierState.None),
        ("F7", 65, KeyboardModifierState.Control), ("F12", 88, KeyboardModifierState.Control),
        ("Equal", 13, KeyboardModifierState.None), ("Digit6", 13, KeyboardModifierState.None), ("BracketRight", 27, KeyboardModifierState.None),
    ];

    public static TheoryData<string> Controls => [.. ControlScene.Controls.Keys];

    [Theory]
    [MemberData(nameof(Controls))]
    public void A_Key_Does_The_Same_Whichever_Host_Sends_It(string control)
    {
        foreach (ControlState state in new[] { ControlState.Focused, ControlState.Open })
        {
            string[] expected = React(control, state, Presses.Select(press => Sent(FirstHost, press)));
            foreach (string host in new[] { "Windows package", "Broiler.Code on Windows", "Linux host", "Broiler.Code on Linux", "Android", "browser" })
            {
                string[] actual = React(control, state, Presses.Select(press => Sent(host, press)));
                Assert.Equal(expected.Prepend($"{state}, {host}"), actual.Prepend($"{state}, {host}"));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void The_Code_Counts_For_Nothing_Where_The_Name_Tells_The_Key(string control)
    {
        foreach (ControlState state in new[] { ControlState.Focused, ControlState.Open })
        {
            string[] expected = React(control, state, SharedCodes.Select(key => (key.Name, key.Name, 0, key.Modifiers)));
            string[] actual = React(control, state, SharedCodes.Select(key => (key.Name, key.Name, key.Code, key.Modifiers)));
            Assert.Equal(expected, actual);
        }
    }

    /// <summary>Presses the keys one after the other. Tells for each whether it was taken and what the control looks like after it.</summary>
    private static string[] React(string control, ControlState state, IEnumerable<(string Press, string Name, int Code, KeyboardModifierState Modifiers)> keys)
    {
        using ControlScene? scene = ControlScene.Show(control, state);
        return scene is null ? [] : [.. keys.Select(key =>
        {
            bool isTaken = scene.Press(key.Name, key.Code, key.Modifiers);
            int picture = 0;
            foreach (BRenderCommand command in scene.NextFrame())
                picture = HashCode.Combine(picture, command);
            return $"{key.Press}: {(isTaken ? "taken" : "left")}, picture {picture:x8}";
        })];
    }

    private static (string Press, string Name, int Code, KeyboardModifierState Modifiers) Sent(string host, (string Press, int Windows, int Linux, int Android) press)
    {
        string key = press.Press[(press.Press.LastIndexOf('+') + 1)..];
        KeyboardModifierState modifiers = press.Press.StartsWith("Ctrl", StringComparison.Ordinal) ? KeyboardModifierState.Control
            : press.Press.StartsWith("Shift", StringComparison.Ordinal) ? KeyboardModifierState.Shift : KeyboardModifierState.None;
        string arrow = key is "Left" or "Right" or "Up" or "Down" ? "Arrow" + key : key;
        string full = key.Length == 1 ? "Key" + key : arrow;
        (string name, int code) = host switch
        {
            FirstHost => ($"VirtualKey:{press.Windows}", press.Windows),
            "Windows package" => (full, press.Windows),
            "Broiler.Code on Windows" => (key == "Insert" ? "VK45" : arrow, press.Windows),
            "Linux host" => (key, key is "Insert" or "F4" or "F10" ? press.Linux : press.Windows),
            "Broiler.Code on Linux" => (arrow, press.Linux),
            "Android" => (full, press.Android),
            "browser" => (key.Length == 1 ? key.ToLowerInvariant() : key, press.Windows),
            _ => throw new ArgumentOutOfRangeException(nameof(host), host, null),
        };
        return (press.Press, name, code, modifiers);
    }
}
