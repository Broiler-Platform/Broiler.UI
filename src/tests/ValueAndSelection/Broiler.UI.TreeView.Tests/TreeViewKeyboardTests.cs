using Broiler.Graphics.Windowing;

namespace Broiler.UI.TreeView.Tests;

/// <summary>
/// The tree answers a key however the host reports it: a browser says "ArrowDown", the Linux host "Down", and the
/// Win32 host gives the key's code.
/// </summary>
public sealed class TreeViewKeyboardTests
{
    public static TheoryData<string, int, string> Keys => new()
    {
        { "Down", BVirtualKey.Down, "/A/one" },
        { "Up", BVirtualKey.Up, "/A" },
        { "Home", BVirtualKey.Home, "/A" },
        { "End", BVirtualKey.End, "/C" },
        { "PageDown", BVirtualKey.PageDown, "/C" },
        { "PageUp", BVirtualKey.PageUp, "/A" },
        { "Right", BVirtualKey.Right, "/A/one" },
        { "Left", BVirtualKey.Left, "/A" },
    };

    [Theory]
    [MemberData(nameof(Keys))]
    public void A_Key_Works_By_Every_Name_And_By_Its_Code(string name, int code, string expected)
    {
        foreach ((string Name, int Code) key in new[] { (name, 0), ("Arrow" + name, 0), ("VirtualKey:" + code, 0), ("Unidentified", code) })
        {
            using TreeScene scene = CreateScene();
            // Down and Right start on the expanded parent, the others below it.
            scene.Tree.SetSelection([new TreeNodeId(name is "Down" or "Right" ? "/A" : "/A/one")]);

            Assert.True(scene.Route.Dispatch(TreeStandardHarness.Key(key.Name) with { NativeKeyCode = key.Code }), $"{key} was not handled.");
            Assert.Equal((key.ToString(), expected), (key.ToString(), scene.Tree.FocusedNode.Value));
        }
    }

    [Fact]
    public void Enter_Activates_The_Focused_Node_By_Its_Code_Too()
    {
        using TreeScene scene = CreateScene();
        scene.Tree.SetSelection([new TreeNodeId("/B")]);

        Assert.True(scene.Route.Dispatch(TreeStandardHarness.Key("Unidentified") with { NativeKeyCode = BVirtualKey.Enter }));

        Assert.Equal(["/B"], scene.Activated);
    }

    [Fact]
    public void Collapsing_A_Tree_On_Screen_Moves_Focus_From_A_Hidden_Child_To_Its_Parent()
    {
        using TreeScene scene = CreateScene();
        scene.Tree.SetSelection([new TreeNodeId("/A/one")]);
        scene.Render();

        Assert.True(scene.Tree.Collapse(new TreeNodeId("/A")));
        Assert.Equal("/A", scene.Tree.FocusedNode.Value);

        // A node that is still on screen keeps focus.
        scene.Tree.Expand(new TreeNodeId("/A"));
        scene.Tree.SetSelection([new TreeNodeId("/C")]);
        scene.Tree.Collapse(new TreeNodeId("/A"));
        Assert.Equal("/C", scene.Tree.FocusedNode.Value);
    }

    private static TreeScene CreateScene()
    {
        var source = new CountingTreeSource();
        source.Add("/", "/A", "/B", "/C");
        source.Add("/A", "/A/one", "/A/two");
        TreeScene scene = TreeStandardHarness.Create(source);
        scene.Tree.Expand(new TreeNodeId("/A"));
        scene.Render();
        return scene;
    }
}
