using Broiler.Graphics;
using Broiler.Graphics.Geometry;
using Broiler.Input;
using Broiler.Input.Text;
using Broiler.UI.Edit.Stage;
using Broiler.UI.Panel;
using Broiler.UI.Panel.Stage;
using Broiler.UI.ScrollView.Stage;

namespace Broiler.UI.Stage.Tests;

public sealed class StageEditTests
{
    [Fact]
    public void Text_Of_Any_Length_Is_Taken_Without_Its_Control_Characters()
    {
        using UiSession session = Edit(out StageEdit edit);

        // Pasted text can be far larger than the stack.
        string text = new('x', 5_000_000);
        Assert.True(session.DispatchInput(Text("a\r\n\t" + text)));

        Assert.Equal(1 + text.Length, edit.Text.Length);
        Assert.StartsWith("axx", edit.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("\U0001F600")]
    [InlineData("e\u0301")]
    public void The_Keys_Treat_What_Reads_As_One_Character_As_One(string character)
    {
        using UiSession session = Edit(out StageEdit edit);
        edit.Text = "a" + character + "b";
        edit.SetSelection(1, 0);

        session.DispatchInput(StageTestInput.Key("Right", 0x27));
        Assert.Equal(1 + character.Length, edit.CaretIndex);
        session.DispatchInput(StageTestInput.Key("Left", 0x25));
        Assert.Equal(1, edit.CaretIndex);

        session.DispatchInput(StageTestInput.Key("Delete", 0x2E));
        Assert.Equal("ab", edit.Text);

        edit.Text = "a" + character + "b";
        edit.SetSelection(1 + character.Length, 0);
        session.DispatchInput(StageTestInput.Key("Backspace", 0x08));
        Assert.Equal(("ab", 1), (edit.Text, edit.CaretIndex));
    }

    [Theory]
    [InlineData("Equal", 13, "=")] // Linux; 13 is Enter on Windows
    [InlineData("Quote", 40, "'")] // Linux; the down arrow
    [InlineData("BracketRight", 27, "]")] // Linux; Escape
    [InlineData("KeyR", 46, "r")] // Android; Delete
    [InlineData("Digit1", 8, "1")] // Android; Backspace
    public void A_Typed_Character_Appears_And_Nothing_Else_Happens(string key, int code, string character)
    {
        using UiSession session = Edit(out StageEdit edit);
        edit.Text = "ab";
        edit.SetSelection(1, 0);
        int submitted = 0;
        edit.Submitted += (_, _) => submitted++;

        Assert.False(edit.DispatchInput(StageTestInput.Key(key, code)));
        Assert.True(session.DispatchInput(Text(character)));

        Assert.Equal("a" + character + "b", edit.Text);
        Assert.Equal(0, submitted);

        // Still editing: the arrow keys move the caret.
        Assert.True(edit.DispatchInput(StageTestInput.Key("ArrowLeft", 105)));
    }

    [Theory]
    [InlineData("NumpadEnter", 96)] // Linux
    [InlineData("VirtualKey:13", 13)]
    [InlineData("DPAD_CENTER", 23)]
    public void Enter_Submits_However_A_Host_Sends_It(string key, int code)
    {
        using UiSession session = Edit(out StageEdit edit);
        int submitted = 0;
        edit.Submitted += (_, _) => submitted++;

        Assert.True(session.DispatchInput(StageTestInput.Key(key, code)));
        Assert.Equal(1, submitted);
    }

    [Fact]
    public void Editing_Ends_With_Focus_Even_Where_The_Field_Cannot_Be_Seen()
    {
        var edit = new StageEdit { Text = "abc", PreferredSize = new BSize(200, 60) };
        var other = new StageEdit { PreferredSize = new BSize(200, 60) };
        var panel = new StagePanel { LayoutMode = UiPanelLayoutMode.Stack };
        panel.AddChild(edit);
        for (int row = 0; row < 40; row++)
            panel.AddChild(new StageEdit { PreferredSize = new BSize(200, 60) });
        panel.AddChild(other);
        var scroll = new StageScrollView();
        scroll.AddChild(panel);
        using UiSession session = new StageUiSessionBuilder().Build(new RecordingUiHost(new BSize(400, 300)));
        session.AddRoot(scroll);
        session.RenderFrame();
        session.SetFocus(edit);
        session.DispatchInput(StageTestInput.Key("Enter", 0x0D));
        Assert.True(session.DispatchInput(StageTestInput.Key("Left", 0x25)));

        session.SetFocus(other);
        scroll.SetOffset(new BPoint(0, 2000));
        session.RenderFrame();
        Assert.True(edit.GetVisibleBounds().IsEmpty);

        // Back in the field, the arrow keys navigate again instead of moving a caret.
        session.SetFocus(edit);
        Assert.False(edit.DispatchInput(StageTestInput.Key("Left", 0x25)));
    }

    private static UiSession Edit(out StageEdit edit)
    {
        edit = new StageEdit();
        UiSession session = new StageUiSessionBuilder().Build(new RecordingUiHost(new BSize(400, 300)));
        session.AddRoot(edit);
        session.RenderFrame();
        session.SetFocus(edit);
        session.DispatchInput(StageTestInput.Key("Enter", 0x0D));
        return session;
    }

    private static UiInputEvent Text(string text) =>
        UiInputEvent.FromTextInput(new TextInputEvent(
            new InputEventHeader(InputDeviceId.FromOpaqueValue("text"), new InputTimestamp(1, TimeSpan.TicksPerSecond, "test"), 1),
            text,
            InputEventSource.Synthetic));
}
