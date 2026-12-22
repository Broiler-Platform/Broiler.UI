using Broiler.Graphics;
using Broiler.Input.Keyboard;

using static Broiler.UI.Edit.Standard.Tests.EditStandardHarness;

namespace Broiler.UI.Edit.Standard.Tests;

/// <summary>
/// The caret moves and deletes by what reads as one character. An emoji, a flag or a letter with a combining accent
/// takes several chars, and stopping between them left half a character in the text.
/// </summary>
public sealed class StandardEditCharacterTests
{
    private const int Backspace = 0x08;
    private const int Left = 0x25;
    private const int Right = 0x27;

    public static TheoryData<string> Characters =>
    [
        "x",
        "\U0001F600", // an emoji: a surrogate pair
        "e\u0301", // e with a combining acute accent
        "\U0001F1E9\U0001F1EA", // a flag: two regional indicators
        "\U0001F468\u200D\U0001F469\u200D\U0001F467", // a family: three emoji joined
    ];

    [Theory]
    [MemberData(nameof(Characters))]
    public void Backspace_And_Delete_Remove_A_Whole_Character(string character)
    {
        EditScene scene = Create("a" + character + "b");
        scene.Edit.SetSelection(1 + character.Length, 0);
        Assert.True(scene.Route.Dispatch(Key("Backspace", Backspace)));
        Assert.Equal(("ab", 1), (scene.Edit.Text, scene.Edit.CaretIndex));

        scene.Edit.Text = "a" + character + "b";
        scene.Edit.SetSelection(1, 0);
        Assert.True(scene.Route.Dispatch(Key("Delete", TestKey.Delete)));
        Assert.Equal(("ab", 1), (scene.Edit.Text, scene.Edit.CaretIndex));
    }

    [Theory]
    [MemberData(nameof(Characters))]
    public void The_Arrow_Keys_Step_Over_A_Whole_Character(string character)
    {
        EditScene scene = Create("a" + character + "b");
        scene.Edit.SetSelection(1, 0);

        scene.Route.Dispatch(Key("Right", Right));
        Assert.Equal(1 + character.Length, scene.Edit.CaretIndex);
        scene.Route.Dispatch(Key("Left", Left));
        Assert.Equal(1, scene.Edit.CaretIndex);

        scene.Route.Dispatch(Key("Right", Right, KeyboardModifierState.Shift));
        Assert.Equal((1, character.Length), (scene.Edit.SelectionStart, scene.Edit.SelectionLength));
    }

    [Theory]
    [MemberData(nameof(Characters))]
    public void At_Either_End_Of_The_Text_The_Keys_Do_Nothing(string character)
    {
        EditScene scene = Create(character);
        scene.Edit.SetSelection(0, 0);
        scene.Route.Dispatch(Key("Left", Left));
        scene.Route.Dispatch(Key("Backspace", Backspace));
        Assert.Equal((character, 0), (scene.Edit.Text, scene.Edit.CaretIndex));

        scene.Edit.SetSelection(character.Length, 0);
        scene.Route.Dispatch(Key("Right", Right));
        scene.Route.Dispatch(Key("Delete", TestKey.Delete));
        Assert.Equal((character, character.Length), (scene.Edit.Text, scene.Edit.CaretIndex));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Click_Never_Puts_The_Caret_Inside_A_Character(bool isPassword)
    {
        const string character = "\U0001F468\u200D\U0001F469\u200D\U0001F467";
        EditScene scene = Create("a" + character + "b");
        scene.Edit.IsPassword = isPassword;

        var carets = new HashSet<int>();
        for (double x = scene.Edit.Bounds.Left; x < scene.Edit.Bounds.Right; x++)
        {
            scene.Clock.Advance(TimeSpan.FromSeconds(1));
            scene.Route.Dispatch(MouseDown(x, scene.CenterY()));
            scene.Route.Dispatch(MouseUp(x, scene.CenterY()));
            carets.Add(scene.Edit.CaretIndex);
        }

        Assert.Equal([0, 1, 1 + character.Length, 2 + character.Length], carets.Order());
    }

    [Theory]
    [MemberData(nameof(Characters))]
    public void Max_Length_Leaves_Out_A_Character_That_Does_Not_Fit_As_A_Whole(string character)
    {
        int tooShort = 2 + character.Length - 1;
        EditScene typed = Create("ab");
        typed.Edit.MaxLength = tooShort;
        typed.Edit.SetSelection(2, 0);
        typed.Route.Dispatch(Text(character));
        Assert.Equal("ab", typed.Edit.Text);

        EditScene assigned = Create();
        assigned.Edit.MaxLength = tooShort;
        assigned.Edit.Text = "ab" + character;
        Assert.Equal("ab", assigned.Edit.Text);

        EditScene shortened = Create("ab" + character);
        shortened.Edit.MaxLength = tooShort;
        Assert.Equal("ab", shortened.Edit.Text);
        shortened.Edit.MaxLength = tooShort + 1;
        shortened.Edit.Text = "ab" + character;
        Assert.Equal("ab" + character, shortened.Edit.Text);
    }

    [Fact]
    public void New_Text_Does_Not_Leave_The_Caret_Inside_A_Character()
    {
        EditScene scene = Create("abc");
        scene.Edit.SetSelection(1, 0);

        scene.Edit.Text = "\U0001F600!";

        Assert.Equal(0, scene.Edit.CaretIndex);
    }
}
