using Broiler.Graphics.Geometry;

namespace Broiler.UI.TreeView.Tests;

/// <summary>
/// The wheel moves the tree by whole rows, three a notch. A mouse sends whole notches; a precision
/// touchpad sends a notch in many small parts.
/// </summary>
public sealed class TreeViewWheelTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(0.5)]
    [InlineData(0.25)]
    [InlineData(0.125)]
    [InlineData(0.0625)]
    public void Parts_Of_A_Notch_Scroll_As_Far_As_Whole_Ones(double step)
    {
        using TreeScene scene = Create(100);

        // The tree takes every part, also one that moves no row yet, or a view around it would scroll with it.
        for (double turned = 0; turned < 8; turned += step)
            Assert.True(Turn(scene, -step));
        Assert.Equal(24, scene.Tree.FirstVisibleRow);

        for (double turned = 0; turned < 8; turned += step)
            Assert.True(Turn(scene, step));
        Assert.Equal(0, scene.Tree.FirstVisibleRow);
        Assert.False(Turn(scene, step));
    }

    [Theory]
    [InlineData(TreeSecondaryLabelPlacement.Inline)]
    [InlineData(TreeSecondaryLabelPlacement.BelowLabel)]
    public void The_Wheel_Stops_Once_The_Last_Row_Shows_In_Full(TreeSecondaryLabelPlacement placement)
    {
        using TreeScene scene = Create(100);
        scene.Tree.SecondaryLabelPlacement = placement;
        scene.Render();

        // From there on it is left to a view around the tree.
        int notches = 0;
        while (Turn(scene, -1))
            Assert.True(++notches < 100, "the wheel never stopped");

        int wholeRows = (int)(scene.Tree.ContentBounds.Height / scene.Tree.RowHeight);
        Assert.Equal(100 - wholeRows, scene.Tree.FirstVisibleRow);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0.125)]
    public void Rows_That_All_Fit_Stay_In_View(double step)
    {
        using TreeScene scene = Create(4);

        for (double turned = 0; turned < 2; turned += step)
            Assert.False(Turn(scene, -step));

        Assert.Equal(0, scene.Tree.FirstVisibleRow);
    }

    /// <summary>Collapsing a node can leave a few rows that would all fit, with some of them scrolled away.</summary>
    [Fact]
    public void The_Wheel_Brings_Back_Rows_That_Were_Left_Above_The_View()
    {
        using TreeScene scene = Create(4);
        scene.Tree.FirstVisibleRow = 3;

        Assert.False(Turn(scene, -1));
        Assert.Equal(3, scene.Tree.FirstVisibleRow);

        Assert.True(Turn(scene, 1));
        Assert.Equal(0, scene.Tree.FirstVisibleRow);
    }

    private static TreeScene Create(int rows) => TreeStandardHarness.Create(new FlatSource(rows));

    /// <summary>Turns the wheel over the tree and says whether the tree took it.</summary>
    private static bool Turn(TreeScene scene, double notches)
    {
        BPoint over = scene.RowPoint(scene.Tree.FirstVisibleRow);
        bool taken = scene.Route.Dispatch(TreeStandardHarness.MouseWheel(over.X, over.Y, notches));
        scene.Render();
        return taken;
    }

    private sealed class FlatSource(int count) : ITreeDataSource
    {
        public TreeNodeId Root => new("/");

        public int GetChildCount(TreeNodeId node) => node == Root ? count : 0;

        public TreeNodeId GetChild(TreeNodeId node, int index) => new("/" + index);

        public bool CanExpand(TreeNodeId node) => false;

        public TreeNodePresentation GetPresentation(TreeNodeId node) => new(node, node.Value);
    }
}
