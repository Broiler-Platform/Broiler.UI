using System.Globalization;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;
using Broiler.UI.Label;
using Broiler.UI.Label.Standard;

namespace Broiler.UI.Standard.Tests;

public sealed class TextTrimmingTests
{
    // Emoji of two chars, a family joined from several, and letters with a combining accent.
    private const string Text = "Re: \U0001F600\U0001F600 e\u0301te\u0301 \U0001F468\u200D\U0001F469\u200D\U0001F467 report draft";

    private static readonly BFontStyle Font = StandardControlPaint.FontBody;

    [Fact]
    public void A_Title_Keeps_The_Longest_Beginning_That_Fits_In_Whole_Characters()
    {
        foreach (double width in Widths())
        {
            var list = new BRenderList();
            StandardWindowChromePaint.DrawTitleText(list, new BRect(0, 0, width, 30), Text, Font, StandardControlPaint.Text);
            string drawn = list.Commands.OfType<BRenderCommand.DrawText>().SingleOrDefault()?.Text.Text ?? string.Empty;
            Assert.Equal(Longest(width, "\u2026"), drawn);
        }
    }

    [Fact]
    public void A_Label_Keeps_The_Longest_Beginning_That_Fits_In_Whole_Characters()
    {
        foreach (double width in Widths())
        {
            using UiSession session = new StandardUiSessionBuilder().Build(new Host(new BSize(width, 30)));
            session.AddRoot(new StandardLabel { Text = Text, Trimming = UiTextTrimming.CharacterEllipsis });
            string drawn = session.RenderFrame().Commands.OfType<BRenderCommand.DrawText>().SingleOrDefault()?.Text.Text ?? string.Empty;
            Assert.Equal(Longest(width, "..."), drawn);
        }
    }

    [Fact]
    public void Text_That_Fits_Is_Returned_As_It_Is_And_No_Room_Gives_No_Text()
    {
        double full = BTextMeasurer.MeasureAdvance(Text, Font);

        Assert.Same(Text, StandardTextTrimming.TruncateWithEllipsis(Text, Font, full));
        Assert.Same(Text, StandardTextTrimming.TruncateWithEllipsis(Text, Font, double.PositiveInfinity));
        Assert.Empty(StandardTextTrimming.TruncateWithEllipsis(Text, Font, 0));
        Assert.Empty(StandardTextTrimming.TruncateWithEllipsis(Text, Font, 0.5));
    }

    private static IEnumerable<double> Widths()
    {
        double full = BTextMeasurer.MeasureAdvance(Text, Font);
        for (double width = 1; width < full; width += 3.3)
            yield return width;
        yield return full + 1;
    }

    private static string Longest(double width, string ellipsis)
    {
        if (BTextMeasurer.MeasureAdvance(Text, Font) <= width)
            return Text;

        double room = width - BTextMeasurer.MeasureAdvance(ellipsis, Font);
        if (room < 0)
            return string.Empty;

        return StringInfo.ParseCombiningCharacters(Text).Reverse().Select(start => Text[..start])
            .First(beginning => BTextMeasurer.MeasureAdvance(beginning, Font) <= room) + ellipsis;
    }

    private sealed class Host(BSize viewportSize) : IUiHost
    {
        public BSize ViewportSize { get; } = viewportSize;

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
