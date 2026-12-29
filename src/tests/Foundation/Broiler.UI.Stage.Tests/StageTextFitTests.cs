using System.Globalization;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;
using Broiler.UI.Button.Stage;
using Broiler.UI.Label.Stage;

namespace Broiler.UI.Stage.Tests;

public sealed class StageTextFitTests
{
    // Emoji of two chars, a family joined from several, and letters with a combining accent.
    private const string Text = "Re: \U0001F600\U0001F600 e\u0301te\u0301 \U0001F468\u200D\U0001F469\u200D\U0001F467 report draft";

    [Fact]
    public void Shortened_Text_Keeps_The_Longest_Beginning_That_Fits_In_Whole_Characters()
    {
        BFontStyle font = StageThemeTokens.CinemaDark.FontBody;
        double full = Width(Text, font);

        for (double width = 1; width < full; width += 1.7)
            Assert.Equal(Escape(Longest(font, width)), Escape(StageControlPaint.FitTextWithEllipsis(Text, font, width)));

        Assert.Same(Text, StageControlPaint.FitTextWithEllipsis(Text, font, full));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Label_And_A_Button_Beside_Its_Icon_Never_Draw_Part_Of_A_Character(bool isButton)
    {
        for (double width = 60; width < 900; width += 7)
        {
            UiElement element = isButton
                ? new StageButton { Text = Text, IconPainter = static (_, _, _) => { } }
                : new StageLabel { Text = Text };
            using UiSession session = new StageUiSessionBuilder().Build(new RecordingUiHost(new BSize(width, 80)));
            session.AddRoot(element);

            foreach (BRenderCommand.DrawText command in session.RenderFrame().Commands.OfType<BRenderCommand.DrawText>())
                Assert.Contains(Escape(command.Text.Text), Beginnings().Append(Text).Select(Escape));
        }
    }

    // Half an emoji in a failure message makes dotnet test drop the result, and the failure with it.
    private static string Escape(string text) =>
        string.Concat(text.Select(static character => character < 128 ? character.ToString() : $"\\u{(int)character:x4}"));

    private static string Longest(BFontStyle font, double width)
    {
        if (Width("\u2026", font) > width)
            return string.Empty;

        // Measured before the space at the end is dropped, as the control does.
        int start = StringInfo.ParseCombiningCharacters(Text).Last(start => Width(Text[..start] + "\u2026", font) <= width);
        return Text[..start].TrimEnd() + "\u2026";
    }

    private static IEnumerable<string> Beginnings() =>
        StringInfo.ParseCombiningCharacters(Text).Select(start => Text[..start].TrimEnd() + "\u2026");

    private static double Width(string text, BFontStyle font) => BTextMeasurer.Measure(text, font).Size.Width;
}
