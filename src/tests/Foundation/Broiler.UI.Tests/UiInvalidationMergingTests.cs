using System.Runtime.CompilerServices;
using Broiler.Graphics.Geometry;

namespace Broiler.UI.Tests;

public sealed class UiInvalidationMergingTests
{
    [Fact]
    public void Repeated_Changes_Without_A_Frame_Keep_One_Entry_Per_Element_And_Still_Reach_The_Host()
    {
        using UiSession session = CreateSession(out RecordingUiHost host, out TestElement root);
        var child = new TestElement("child");
        root.AddChild(child);
        session.RenderFrame();
        host.Invalidations.Clear();

        for (int index = 0; index < 1000; index++)
            child.Invalidate(UiInvalidationKind.Render);
        child.Invalidate(UiInvalidationKind.Semantic);
        root.Invalidate(UiInvalidationKind.Arrange);

        Assert.Equal(
            [new UiInvalidation(child, UiInvalidationKind.Render | UiInvalidationKind.Semantic), new UiInvalidation(root, UiInvalidationKind.Arrange)],
            session.Invalidations);
        Assert.Equal(1002, host.Invalidations.Count);
    }

    [Fact]
    public void An_Element_Invalidated_Before_And_During_A_Frame_Stays_Pending_For_What_Came_During_It()
    {
        using UiSession session = CreateSession(out _, out TestElement root);
        var child = new FrameElement();
        root.AddChild(child);
        session.RenderFrame();

        child.Invalidate(UiInvalidationKind.Arrange);
        child.WhileRendering = () => child.Invalidate(UiInvalidationKind.Render);
        session.RenderFrame();

        Assert.Equal([new UiInvalidation(child, UiInvalidationKind.Render)], session.Invalidations);

        child.WhileRendering = null;
        session.RenderFrame();
        Assert.False(session.HasPendingInvalidations);
    }

    [Fact]
    public void A_Frame_That_Fails_Keeps_What_Was_Pending_Without_Collecting_Entries()
    {
        using UiSession session = CreateSession(out _, out TestElement root);
        var child = new FrameElement();
        root.AddChild(child);
        session.RenderFrame();

        child.Invalidate(UiInvalidationKind.Arrange);
        child.WhileRendering = () =>
        {
            child.Invalidate(UiInvalidationKind.Render);
            throw new InvalidOperationException("Test");
        };
        for (int index = 0; index < 5; index++)
            Assert.Throws<InvalidOperationException>(() => session.RenderFrame());

        Assert.Equal([new UiInvalidation(child, UiInvalidationKind.Arrange | UiInvalidationKind.Render)], session.Invalidations);
    }

    [Fact]
    public void A_Removed_Subtree_Is_Dropped_And_The_Entries_Of_Others_Go_On_Merging()
    {
        using UiSession session = CreateSession(out _, out TestElement root);
        TestElement removed = new("removed"), inside = new("inside"), kept = new("kept"), last = new("last");
        removed.AddChild(inside);
        root.AddChild(removed);
        root.AddChild(kept);
        root.AddChild(last);
        session.RenderFrame();

        foreach (UiElement element in new UiElement[] { inside, removed, kept, last })
            element.Invalidate(UiInvalidationKind.Render);
        root.RemoveChild(removed);
        kept.Invalidate(UiInvalidationKind.Semantic);
        last.Invalidate(UiInvalidationKind.Semantic);

        Assert.Equal(3, session.Invalidations.Count);
        Assert.Contains(session.Invalidations, entry => entry.Element == root);
        Assert.Contains(new UiInvalidation(kept, UiInvalidationKind.Render | UiInvalidationKind.Semantic), session.Invalidations);
        Assert.Contains(new UiInvalidation(last, UiInvalidationKind.Render | UiInvalidationKind.Semantic), session.Invalidations);
    }

    [Fact]
    public void Removing_An_Element_During_A_Frame_Leaves_Other_Entries_Alone()
    {
        using UiSession session = CreateSession(out _, out TestElement root);
        var child = new FrameElement();
        TestElement removed = new("removed"), other = new("other");
        var holder = new TestElement("holder");
        holder.AddChild(removed);
        session.AddRoot(holder);
        root.AddChild(child);
        root.AddChild(other);
        session.RenderFrame();

        removed.Invalidate(UiInvalidationKind.Render);
        child.WhileRendering = () =>
        {
            removed.Invalidate(UiInvalidationKind.Render);
            other.Invalidate(UiInvalidationKind.Render);
            holder.RemoveChild(removed);
        };
        session.RenderFrame();

        Assert.Equal(2, session.Invalidations.Count);
        Assert.Contains(session.Invalidations, entry => entry.Element == other);
        Assert.Contains(session.Invalidations, entry => entry.Element == holder);
    }

    [Fact]
    public void A_Removed_Element_Can_Be_Collected_Before_The_Next_Frame()
    {
        using UiSession session = CreateSession(out RecordingUiHost host, out TestElement root);
        WeakReference removed = AddInvalidateAndRemove(root);
        host.Invalidations.Clear();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(removed.IsAlive);
        Assert.True(session.HasPendingInvalidations);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddInvalidateAndRemove(UiElement root)
    {
        var child = new TestElement("child");
        root.AddChild(child);
        child.Invalidate(UiInvalidationKind.Render);
        root.RemoveChild(child);
        child.Dispose();
        return new WeakReference(child);
    }

    private static UiSession CreateSession(out RecordingUiHost host, out TestElement root)
    {
        host = new RecordingUiHost(new BSize(100, 50));
        var session = new UiSession(host, new InlineUiDispatcher(), new ManualUiClock());
        root = new TestElement("root");
        session.AddRoot(root);
        return session;
    }

    private sealed class FrameElement : UiElement
    {
        public Action? WhileRendering { get; set; }

        protected override void RenderCore(UiRenderContext context) => WhileRendering?.Invoke();
    }
}
