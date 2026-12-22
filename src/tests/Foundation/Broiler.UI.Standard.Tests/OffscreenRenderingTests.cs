using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.UI.ComboBox;
using Broiler.UI.ComboBox.Standard;
using Broiler.UI.Label.Standard;
using Broiler.UI.ScrollView.Standard;
using Broiler.UI.Tooltip.Standard;

namespace Broiler.UI.Standard.Tests;

/// <summary>
/// An element that the clip of an ancestor hides is not drawn, so a frame costs what can be seen and not what the
/// tree holds. What draws outside its own box, or does work in every frame, is drawn all the same.
/// </summary>
public sealed class OffscreenRenderingTests
{
    private const double RowHeight = 20;

    [Fact]
    public void Rows_Scrolled_Out_Of_View_Are_Not_Drawn()
    {
        UiElement[] rows = [.. Enumerable.Range(0, 1000).Select(row => new StandardLabel { Text = "Row " + row })];
        (UiSession session, StandardScrollView scroll) = Attach(rows);
        using (session)
        {
            Assert.Subset(RowTexts(0, 7), DrawnTexts(session));
            Assert.Superset(RowTexts(0, 5), DrawnTexts(session));

            scroll.SetOffset(new BPoint(0, 500 * RowHeight));
            Assert.Subset(RowTexts(498, 9), DrawnTexts(session));
            Assert.Superset(RowTexts(500, 5), DrawnTexts(session));
        }
    }

    [Fact]
    public void A_Row_Just_Outside_The_View_Is_Drawn_Because_A_Focus_Ring_Or_Shadow_Reaches_Past_Its_Box()
    {
        Probe[] rows = [.. Enumerable.Range(0, 20).Select(_ => new Probe())];
        (UiSession session, _) = Attach(rows);
        using (session)
        {
            Assert.Equal((1, 1, 0), (rows[4].RenderCount, rows[5].RenderCount, rows[8].RenderCount));
        }
    }

    [Fact]
    public void Rows_Of_A_List_That_Is_Itself_Scrolled_Out_Of_View_Are_Not_Drawn()
    {
        // The inner view shows its first rows, but nothing of the inner view shows in the outer one.
        var row = new Probe();
        var inner = new StandardScrollView();
        inner.AddChild(new Column([row, .. Fillers(20)]));
        (UiSession session, StandardScrollView outer) = Attach([inner, .. Fillers(50)]);
        using (session)
        {
            Assert.Equal(1, row.RenderCount);
            outer.SetOffset(new BPoint(0, 400));
            session.RenderFrame();
            Assert.Equal(1, row.RenderCount);

            outer.SetOffset(new BPoint(0, 0));
            session.RenderFrame();
            Assert.Equal(2, row.RenderCount);
        }
    }

    [Fact]
    public void An_Element_With_Focus_Or_An_Overlay_Is_Drawn_While_Scrolled_Out_Of_View()
    {
        var plain = new Probe();
        var focused = new Probe { Focusable = true };
        var overlay = new Probe { Overlay = new BRect(0, 0, 50, 50) };
        var always = new Probe { AlwaysDrawn = true };
        // One level down as well: whatever contains such an element has to be drawn for it.
        (UiSession session, StandardScrollView scroll) =
            Attach([new Column([plain]), new Column([focused]), new Column([overlay]), new Column([always]), .. Fillers(50)]);
        using (session)
        {
            session.SetFocus(focused);
            scroll.SetOffset(new BPoint(0, 600));
            session.RenderFrame();

            Assert.Equal((1, 2, 2, 2), (plain.RenderCount, focused.RenderCount, overlay.RenderCount, always.RenderCount));
        }
    }

    [Fact]
    public void A_Child_Arranged_Outside_Its_Parent_Is_Drawn_Where_It_Can_Be_Seen()
    {
        var child = new Probe();
        (UiSession session, StandardScrollView scroll) = Attach([new Displaced(child, by: 600), .. Fillers(50)]);
        using (session)
        {
            Assert.Equal(0, child.RenderCount);
            scroll.SetOffset(new BPoint(0, 600));
            session.RenderFrame();
            Assert.Equal(1, child.RenderCount);
        }
    }

    [Fact]
    public void An_Open_Drop_Down_Stays_When_Its_Box_Is_Scrolled_Out_Of_View()
    {
        var combo = new StandardComboBox();
        combo.SetItems(Enumerable.Range(0, 8).Select(item => new UiComboBoxItem("item-" + item, "Item " + item)));
        (UiSession session, StandardScrollView scroll) = Attach([new Column([combo]), .. Fillers(50)]);
        using (session)
        {
            combo.OpenDropDown();
            scroll.SetOffset(new BPoint(0, 60));

            HashSet<string> drawn = DrawnTexts(session);
            Assert.True(combo.GetVisibleBounds().IsEmpty);
            Assert.Superset(new HashSet<string> { "Item 0", "Item 1" }, drawn);
        }
    }

    [Fact]
    public void A_Tooltip_Opens_While_Its_Own_Box_Is_Out_Of_View()
    {
        var tooltip = new StandardTooltip { Text = "Hint", InitialDelay = TimeSpan.Zero };
        (UiSession session, StandardScrollView scroll) = Attach([tooltip, .. Fillers(50)]);
        using (session)
        {
            scroll.SetOffset(new BPoint(0, 600));
            session.RenderFrame();
            tooltip.Start(new BRect(10, 10, 40, 20));

            session.RenderFrame();
            Assert.True(tooltip.IsTooltipOpen);
        }
    }

    private static HashSet<string> RowTexts(int first, int count) =>
        [.. Enumerable.Range(first, count).Select(row => "Row " + row)];

    private static IEnumerable<UiElement> Fillers(int count) => Enumerable.Range(0, count).Select(_ => new Probe());

    private static HashSet<string> DrawnTexts(UiSession session) =>
        [.. session.RenderFrame().Commands.OfType<BRenderCommand.DrawText>().Select(command => command.Text.Text)];

    /// <summary>Shows the rows, <see cref="RowHeight"/> high each, in a view 100 high, and draws the first frame.</summary>
    private static (UiSession Session, StandardScrollView Scroll) Attach(UiElement[] rows)
    {
        var scroll = new StandardScrollView();
        scroll.AddChild(new Column(rows));
        UiSession session = new StandardUiSessionBuilder()
            .WithDispatcher(new ImmediateUiDispatcher())
            .Build(new Host(new BSize(200, 100)));
        session.AddRoot(scroll);
        session.RenderFrame();
        return (session, scroll);
    }

    private class Column : UiElement
    {
        public Column(UiElement[] rows)
        {
            foreach (UiElement row in rows)
                AddChild(row);
        }

        protected override BSize MeasureCore(BSize availableSize)
        {
            foreach (UiElement row in Children)
                row.Measure(new BSize(180, RowHeight));
            return new BSize(180, Children.Count * RowHeight);
        }

        protected override void ArrangeCore(BRect finalRect)
        {
            for (int row = 0; row < Children.Count; row++)
                Children[row].Arrange(new BRect(finalRect.Left, finalRect.Top + (row * RowHeight), 180, RowHeight));
        }
    }

    private sealed class Displaced(UiElement child, double by) : Column([child])
    {
        protected override void ArrangeCore(BRect finalRect) =>
            Children[0].Arrange(new BRect(finalRect.Left, finalRect.Top + by, 180, RowHeight));
    }

    private sealed class Probe : UiElement
    {
        public int RenderCount { get; private set; }

        public BRect Overlay { get; init; } = BRect.Empty;

        public bool AlwaysDrawn { get; init; }

        public override BRect OverlayBounds => Overlay;

        protected override bool RenderWhenOutOfView => AlwaysDrawn;

        protected override void RenderCore(UiRenderContext context)
        {
            RenderCount++;
            context.RenderList.FillRect(Bounds, BColor.Black);
        }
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
