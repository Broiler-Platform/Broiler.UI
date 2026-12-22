using Broiler.Input.Keyboard;
using Broiler.UI.Standard;

using static Broiler.UI.Edit.Standard.Tests.EditStandardHarness;

namespace Broiler.UI.Edit.Standard.Tests;

/// <summary>Hosts report a typed character twice: as the key, by its name and the platform's code, and as text.</summary>
public sealed class StandardEditKeyTests
{
    [Theory]
    [InlineData("Equal", 13, "=")] // Linux; 13 is Enter on Windows
    [InlineData("Quote", 40, "'")] // Linux; the down arrow
    [InlineData("Semicolon", 39, ";")] // Linux; the right arrow
    [InlineData("BracketRight", 27, "]")] // Linux; Escape
    [InlineData("C", 46, "c")] // Linux, as Broiler.Code sends it; Delete
    [InlineData("KeyR", 46, "r")] // Android; Delete
    [InlineData("Digit1", 8, "1")] // Android; Backspace
    [InlineData("Digit6", 13, "6")] // Android; Enter
    public void A_Typed_Character_Appears_And_Nothing_Else_Happens(string key, int code, string character)
    {
        EditScene scene = Create("ab");
        scene.Edit.SetSelection(1, 0);
        int submitted = 0;
        scene.Edit.Submitted += (_, _) => submitted++;

        Assert.False(scene.Route.Dispatch(Key(key, code)));
        Assert.True(scene.Route.Dispatch(Text(character)));

        Assert.Equal("a" + character + "b", scene.Edit.Text);
        Assert.Equal(0, submitted);
    }

    [Theory]
    [InlineData("VirtualKey:65", TestKey.A)] // StandardLegacyGraphicsInputAdapter
    [InlineData("KeyA", TestKey.A)] // Broiler.Input.Keyboard.Windows
    [InlineData("VirtualKey:88", TestKey.X)]
    [InlineData("VirtualKey:90", TestKey.Z)]
    public void AltGr_Types_A_Character_And_Runs_No_Shortcut(string key, int code)
    {
        // Windows reports AltGr as Ctrl+Alt. A Polish keyboard types a letter with it.
        EditScene scene = Create("a text");
        scene.Edit.SetSelection(0, 6);
        scene.Route.Dispatch(Text("A text"));
        scene.Edit.SetSelection(1, 0);

        Assert.False(scene.Route.Dispatch(Key(key, code, KeyboardModifierState.Control | KeyboardModifierState.Alt)));
        Assert.True(scene.Route.Dispatch(Text("\u0105")));

        Assert.Equal("A\u0105 text", scene.Edit.Text);
        Assert.Null(scene.Host.ClipboardText);
    }
}
