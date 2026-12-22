using Broiler.Graphics.Geometry;
using Broiler.UI.TreeView.Standard;

namespace Broiler.UI.TreeView.Tests;

/// <summary>
/// A view is seldom a whole number of rows high, so the last row in it is cut off. A row the user moves to is
/// shown in full all the same, and the tree never stays scrolled past its last page.
/// </summary>
public sealed class TreeViewScrollRangeTests
{
    [Theory]
    [InlineData("End", 1)]
    [InlineData("Down", 40)]
    [InlineData("PageDown", 12)]
    public void A_Row_That_A_Key_Moves_To_Shows_In_Full(string key, int times)
    {
        using TreeScene scene = CreateWithACutOffRow();

        for (int press = 0; press < times; press++)
        {
            Press(scene, key);
            AssertShowsInFull(scene.Tree, FocusedRow(scene.Tree));
        }

        Assert.True(scene.Tree.FirstVisibleRow > 0);
    }

    /// <summary>How wide a row is shows only once it is drawn, and the bar that it brings takes room from the rows.</summary>
    [Theory]
    [InlineData("End", 1)]
    [InlineData("Down", 40)]
    public void The_Sideways_Bar_Does_Not_Appear_On_Top_Of_The_Row_A_Key_Moved_To(string key, int times)
    {
        var source = new CountingTreeSource();
        source.Add("/", [.. Enumerable.Range(0, 39).Select(index => $"/{index}")]);
        source.Add("/", "/" + new string('w', 200));
        using TreeScene scene = TreeStandardHarness.Create(source);
        scene.Render();
        Assert.False(scene.Tree.HasHorizontalScrollbar);

        for (int press = 0; press < times; press++)
            Press(scene, key);
        scene.Render();

        Assert.True(scene.Tree.HasHorizontalScrollbar);
        Assert.Equal(39, FocusedRow(scene.Tree));
        AssertShowsInFull(scene.Tree, 39);
    }

    [Fact]
    public void Paging_Keeps_One_Row_Of_The_Page_Before_In_View()
    {
        using TreeScene scene = CreateWithACutOffRow();
        Press(scene, "Home");

        // The first press only moves to the last row in view.
        Press(scene, "PageDown");
        int last = FocusedRow(scene.Tree);
        Assert.True(last > 0);
        Assert.Equal(0, scene.Tree.FirstVisibleRow);

        Press(scene, "PageDown");
        Assert.Equal(last, scene.Tree.FirstVisibleRow);
    }

    [Fact]
    public void The_Scroll_Bar_At_Its_End_Shows_The_Last_Row_In_Full()
    {
        using TreeScene scene = CreateWithACutOffRow();
        BRect bounds = scene.Tree.Bounds;

        scene.Route.Dispatch(TreeStandardHarness.MouseDown(bounds.Right - 2, bounds.Top + 4));
        scene.Route.Dispatch(TreeStandardHarness.MouseMove(bounds.Right - 2, bounds.Bottom + 100));
        scene.Route.Dispatch(TreeStandardHarness.MouseUp(bounds.Right - 2, bounds.Bottom + 100));

        AssertShowsInFull(scene.Tree, scene.Tree.Rows.Count - 1);
    }

    /// <summary>The bar still knows only the rows of the last frame when more of them are added.</summary>
    [Fact]
    public void Scrolling_Sideways_Leaves_The_Rows_Where_They_Are_Also_Right_After_Some_Were_Added()
    {
        var source = new CountingTreeSource();
        source.Add("/", [.. Enumerable.Range(0, 60).Select(index => $"/{index}{new string('w', 200)}")]);
        source.Add("/A", [.. Enumerable.Range(0, 60).Select(index => $"/A/{index}")]);
        source.Add("/", "/A");
        using TreeScene scene = TreeStandardHarness.Create(source);
        scene.Render();
        Assert.True(scene.Tree.HasHorizontalScrollbar);
        Assert.Equal(0, scene.Tree.FirstVisibleRow);
        Press(scene, "End");
        int first = scene.Tree.FirstVisibleRow;

        scene.Tree.Expand(new TreeNodeId("/A"));
        BPoint over = scene.RowPoint(first);
        Assert.True(scene.Route.Dispatch(TreeStandardHarness.MouseWheel(over.X, over.Y, -1, shift: true)));

        Assert.Equal(first, scene.Tree.FirstVisibleRow);
    }

    [Fact]
    public void Rows_Come_Back_Into_View_When_A_Collapse_Makes_Room_For_Them()
    {
        var source = new CountingTreeSource();
        source.Add("/", "/A", "/B", "/C", "/D");
        source.Add("/C", [.. Enumerable.Range(0, 60).Select(index => $"/C/{index}")]);
        using TreeScene scene = TreeStandardHarness.Create(source);
        scene.Tree.Expand(new TreeNodeId("/C"));
        scene.Render();
        scene.Tree.FirstVisibleRow = 2;
        scene.Render();

        // The rows in view are what a host describes to a screen reader, so it has to hear where they end up.
        int described = 0;
        scene.Session.SemanticChanged += (_, _) => described = scene.Tree.GetSemanticNode().Children.Count;
        scene.Tree.Collapse(new TreeNodeId("/C"));
        scene.Render();

        Assert.False(scene.Tree.HasVerticalScrollbar);
        Assert.Equal(0, scene.Tree.FirstVisibleRow);
        Assert.Equal(4, described);
    }

    [Fact]
    public void Rows_Come_Back_Into_View_When_More_Of_Them_Fit()
    {
        using TreeScene scene = CreateWithACutOffRow();
        Press(scene, "End");
        int first = scene.Tree.FirstVisibleRow;

        scene.Tree.SecondaryLabelPlacement = TreeSecondaryLabelPlacement.Inline;
        scene.Render();

        int wholeRows = (int)(scene.Tree.ContentBounds.Height / scene.Tree.RowHeight);
        Assert.Equal(scene.Tree.Rows.Count - wholeRows, scene.Tree.FirstVisibleRow);
        Assert.True(scene.Tree.FirstVisibleRow < first);
    }

    /// <summary>A split view leaves a pane that it hides no room. The tree is where it was once the pane is back.</summary>
    [Fact]
    public void A_Tree_Without_Room_Keeps_Its_Place()
    {
        using TreeScene scene = CreateWithACutOffRow();
        scene.Tree.FirstVisibleRow = 40;

        scene.Tree.Arrange(BRect.Empty);
        Assert.Equal(40, scene.Tree.FirstVisibleRow);

        scene.Tree.Arrange(TreeStandardHarness.TreeBounds);
        Assert.Equal(40, scene.Tree.FirstVisibleRow);
    }

    [Fact]
    public void A_Row_Revealed_While_The_Tree_Has_No_Room_Shows_Once_It_Has()
    {
        using TreeScene scene = CreateWithACutOffRow();

        scene.Tree.Arrange(BRect.Empty);
        Assert.True(scene.Tree.RevealNode(new TreeNodeId("/row50"), []));

        scene.Tree.Arrange(TreeStandardHarness.TreeBounds);
        AssertShowsInFull(scene.Tree, 50);
    }

    private static TreeScene CreateWithACutOffRow()
    {
        var source = new CountingTreeSource();
        source.Add("/", [.. Enumerable.Range(0, 100).Select(index => $"/row{index}")]);
        TreeScene scene = TreeStandardHarness.Create(source);
        scene.Tree.SecondaryLabelPlacement = TreeSecondaryLabelPlacement.BelowLabel;
        scene.Render();
        Assert.NotEqual(0, scene.Tree.ContentBounds.Height % scene.Tree.RowHeight);
        return scene;
    }

    private static void Press(TreeScene scene, string key)
    {
        scene.Route.Dispatch(TreeStandardHarness.Key(key));
        scene.Render();
    }

    private static int FocusedRow(StandardTreeView tree) =>
        tree.Rows.ToList().FindIndex(row => row.Id == tree.FocusedNode);

    private static void AssertShowsInFull(StandardTreeView tree, int row)
    {
        double top = tree.ContentBounds.Top + ((row - tree.FirstVisibleRow) * tree.RowHeight);
        Assert.InRange(top, tree.ContentBounds.Top, tree.ContentBounds.Bottom - tree.RowHeight);
    }
}
