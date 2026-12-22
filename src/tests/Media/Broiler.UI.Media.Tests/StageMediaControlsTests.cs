using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.UI.Button.Stage;
using Broiler.UI.MediaCard.Stage;
using Broiler.UI.MediaStage;
using Broiler.UI.MediaStage.Stage;
using Broiler.UI.MediaTransport.Stage;
using Broiler.UI.Panel;
using Broiler.UI.Panel.Stage;
using Broiler.UI.Stage;
using Broiler.UI.TileGrid;
using Broiler.UI.TileGrid.Stage;
using Broiler.UI.Window.Stage;

namespace Broiler.UI.Media.Tests;

public sealed class StageMediaControlsTests
{
    [Fact]
    public void StageTileGrid_Navigates_2D_Virtualizes_And_Hands_Top_Row_Up_To_Header()
    {
        var host = new MediaTestHost(new BSize(1280, 720));
        using UiSession session = new StageUiSessionBuilder().Build(host);
        var navigator = new StageSpatialNavigator(session);
        var window = new StageWindow { Navigator = navigator };

        var root = new StagePanel { LayoutMode = UiPanelLayoutMode.Dock };
        var headerButton = new StageButton { Text = "Open folder" };
        var grid = new StageTileGrid { TileSize = new BSize(240, 200), TileGap = 20 };
        grid.SetItems(Enumerable.Range(0, 40).Select(i => new UiTileItem($"id-{i}", $"Clip {i}", "MP4", "VIDEO", UiTileKind.Video)));

        root.AddChild(headerButton);
        root.SetDock(headerButton, UiDock.Top);
        root.AddChild(grid);
        window.Content = root;
        session.AddRoot(window);
        session.RenderFrame();

        var (first, last) = grid.GetVisibleIndexRange();
        Assert.Equal(0, first);
        Assert.True(last < 40, $"Expected virtualized window smaller than 40 items, got {last}.");

        session.SetFocus(grid);
        Assert.Equal(0, grid.SelectedIndex);

        int cols = grid.Columns;
        Assert.True(cols >= 3);

        // Move Down one row, then Right one column
        Assert.True(session.DispatchInput(Key("ArrowDown", 0x28)));
        Assert.Equal(cols, grid.SelectedIndex);
        Assert.True(session.DispatchInput(Key("ArrowRight", 0x27)));
        Assert.Equal(cols + 1, grid.SelectedIndex);

        // Move Up back to row 0, then Up again escapes grid into headerButton!
        Assert.True(session.DispatchInput(Key("ArrowUp", 0x26)));
        Assert.Equal(1, grid.SelectedIndex);
        Assert.True(session.DispatchInput(Key("ArrowUp", 0x26)));
        Assert.Same(headerButton, session.FocusedElement);
    }

    [Fact]
    public void A_Card_That_Gets_A_Subtitle_Makes_Room_For_It()
    {
        using UiSession session = new StageUiSessionBuilder().Build(new MediaTestHost(new BSize(1280, 720)));
        var card = new StageMediaCard { Title = "Clip", PreferredSize = new BSize(200, 0) };
        var panel = new StagePanel { LayoutMode = UiPanelLayoutMode.Stack };
        panel.AddChild(card);
        session.AddRoot(panel);
        session.RenderFrame();
        double height = card.Bounds.Height;

        card.Subtitle = "10 minutes";
        session.RenderFrame();
        Assert.True(card.Bounds.Height > height);

        card.Subtitle = string.Empty;
        session.RenderFrame();
        Assert.Equal(height, card.Bounds.Height);
    }

    [Fact]
    public void StageMediaStage_Lifts_Captions_Above_Visible_Transport_And_Hides_Concealed_Transport_Semantics()
    {
        var host = new MediaTestHost(new BSize(1280, 720));
        using UiSession session = new StageUiSessionBuilder().Build(host);
        var window = new StageWindow();
        var transport = new StageMediaTransport
        {
            CanPlayPause = true,
            CanSeek = true,
            CanAdjustVolume = true,
            Duration = TimeSpan.FromMinutes(10),
            Position = TimeSpan.FromMinutes(2),
        };
        var stage = new StageMediaStage
        {
            PresentationKind = UiMediaPresentationKind.Video,
            Headline = "Sample Feature",
            MetadataText = "1920x1080",
            CaptionText = "Subtitles remain unobstructed.",
            TransportOverlay = transport,
        };
        window.Content = stage;
        session.AddRoot(window);
        session.RenderFrame();

        double captionBottomWhenVisible = stage.CaptionSafeBounds.Bottom;
        Assert.True(captionBottomWhenVisible <= transport.Bounds.Top);

        UiSemanticNode visibleStageNode = stage.GetSemanticNode();
        Assert.Contains(visibleStageNode.Children, static child => child.Role == UiSemanticRole.Toolbar);

        // Conceal OSD chrome: captions drop lower and transport leaves the semantic tree / hit-testing
        stage.IsChromeVisible = false;
        session.RenderFrame();

        Assert.True(stage.CaptionSafeBounds.Bottom > captionBottomWhenVisible);
        Assert.True(transport.IsHiddenFromAccessibility);
        UiSemanticNode concealedStageNode = stage.GetSemanticNode();
        Assert.DoesNotContain(concealedStageNode.Children, static child => child.Role == UiSemanticRole.Toolbar);
    }

    private static UiInputEvent Key(string name, int vk) =>
        UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
            new InputEventHeader(InputDeviceId.FromOpaqueValue("kbd"), new InputTimestamp(1, TimeSpan.TicksPerSecond, "media"), 1),
            KeyboardKey.FromName(name),
            KeyboardKeyTransition.Down,
            KeyboardModifierState.None,
            vk,
            0,
            0,
            false,
            false,
            Source: InputEventSource.Synthetic));

    private sealed class MediaTestHost(BSize size) : IUiHost
    {
        public BSize ViewportSize { get; } = size;
        public double Scale => 1.0;
        public BRenderList CreateRenderList(int capacity = 0) => new(capacity);
        public void Invalidate(UiInvalidation invalidation) { }
        public void Present(BRenderList renderList) { }
    }
}
