using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;

namespace Broiler.UI.Standard.Tests;

/// <summary>
/// The ink of a caption is found by drawing its glyphs, which takes a 256 KB bitmap each. A glyph is drawn once, so
/// neither a window with hundreds of different captions nor a caption that changes in every frame draws them again.
/// </summary>
public sealed class CaptionCacheTests
{
    [Fact]
    public void New_Captions_Made_Of_Known_Glyphs_Draw_No_Glyph_Again()
    {
        DrawCaptions(first: 0);

        long before = GC.GetAllocatedBytesForCurrentThread();
        BRenderList list = DrawCaptions(first: 500);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(500, list.Count);
        Assert.True(allocated < 4 * 256 * 1024, $"500 captions made of known glyphs allocated {allocated:N0} bytes.");
    }

    [Fact]
    public void A_Caption_Is_Placed_By_All_Of_Its_Glyphs()
    {
        // With one glyph below the line and one accent above it, the ink is as high as both together.
        double plain = Baseline("on");
        double below = Baseline("ong");
        double above = Baseline("onÉ");

        Assert.True(below < plain, $"A descender must move the baseline up: {below} against {plain}.");
        Assert.True(above > plain, $"An accent must move the baseline down: {above} against {plain}.");
        Assert.InRange(Baseline("onÉg"), below, above);
        // In any order, and with spaces, which have no ink.
        Assert.Equal(Baseline("onÉg"), Baseline("g É no"));
    }

    private static double Baseline(string text) =>
        StandardControlPaint.CaptionTextRun(text, BFontStyle.Default, BColor.Black).Baseline!.Value;

    private static BRenderList DrawCaptions(int first)
    {
        var list = new BRenderList();
        for (int row = first; row < first + 500; row++)
            StandardControlPaint.DrawText(list, "Caption " + (1000 + row), BFontStyle.Default, BColor.Black, new BPoint(0, 0), 1);
        return list;
    }
}
