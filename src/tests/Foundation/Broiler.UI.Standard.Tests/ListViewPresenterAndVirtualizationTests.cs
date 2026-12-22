using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.Input.Text;
using Broiler.UI;
using Broiler.UI.ListView;
using Broiler.UI.ListView.Standard;
using Broiler.UI.Standard;
using Xunit;

namespace Broiler.UI.Standard.Tests;

public sealed class ListViewPresenterAndVirtualizationTests
{
    [Theory]
    [InlineData("A list item with a text that is too long for the row")]
    [InlineData("AVAVAV To. Ty, fi ffl WAWA")]
    [InlineData("\U0001F468\u200D\U0001F469\u200D\U0001F467 e\u0301e\u0301 \U0001F1E9\U0001F1EA \U0001F600\U0001F600")]
    public void Text_Too_Long_For_Its_Row_Is_Cut_After_As_Many_Whole_Characters_As_Fit(string text)
    {
        BFontStyle font = BFontStyle.Default;
        double full = BTextMeasurer.MeasureAdvance(text, font);
        Assert.Equal(text, DefaultListItemPresenter.TruncateWithEllipsis(text, font, full));

        int[] starts = System.Globalization.StringInfo.ParseCombiningCharacters(text);
        for (double width = 0; width < full; width += 1.5)
        {
            string expected = starts.Reverse().Select(start => text[..start] + "...")
                .FirstOrDefault(candidate => width > 0 && BTextMeasurer.MeasureAdvance(candidate, font) <= width, string.Empty);

            Assert.Equal(expected, DefaultListItemPresenter.TruncateWithEllipsis(text, font, width));
        }
    }

    [Fact]
    public void Presenter_Heights_Reflect_Density_Variants()
    {
        var defaultPresenter = DefaultListItemPresenter.Instance;
        Assert.Equal(24, defaultPresenter.GetItemHeight(null, UiDensity.Compact, 300));
        Assert.Equal(28, defaultPresenter.GetItemHeight(null, UiDensity.Comfortable, 300));
        Assert.Equal(36, defaultPresenter.GetItemHeight(null, UiDensity.Spacious, 300));

        var twoLinePresenter = StandardTwoLineListItemPresenter.Instance;
        Assert.Equal(38, twoLinePresenter.GetItemHeight(null, UiDensity.Compact, 300));
        Assert.Equal(52, twoLinePresenter.GetItemHeight(null, UiDensity.Comfortable, 300));
        Assert.Equal(64, twoLinePresenter.GetItemHeight(null, UiDensity.Spacious, 300));

        var listView = new StandardListView();
        Assert.Equal(28, listView.EffectiveItemHeight);

        listView.Density = UiDensity.Spacious;
        Assert.Equal(36, listView.EffectiveItemHeight);

        listView.ItemPresenter = StandardTwoLineListItemPresenter.Instance;
        Assert.Equal(64, listView.EffectiveItemHeight);

        listView.Density = UiDensity.Compact;
        Assert.Equal(38, listView.EffectiveItemHeight);

        // Explicit ItemHeight overrides presenter
        listView.ItemHeight = 42;
        Assert.Equal(42, listView.EffectiveItemHeight);
    }

    [Fact]
    public void TwoLinePresenter_Renders_Primary_Preview_And_Tertiary_Without_Overlap_At_Narrow_Width()
    {
        var listView = new StandardListView
        {
            ItemPresenter = StandardTwoLineListItemPresenter.Instance,
            Density = UiDensity.Comfortable,
        };

        var items = new[]
        {
            new UiListItem("msg-1", "Subject 1", "Detailed preview line 1 that is quite lengthy", "10:30 AM", isRead: false),
            new UiListItem("msg-2", "Subject 2 with very long subject line that must be truncated", "Preview line 2", "Yesterday", isRead: true),
        };
        listView.SetItems(items);

        // Render at a narrow width of 160 DIP: just enough for each date beside the start of its subject.
        using UiSession session = AttachAndRender(listView, new BSize(160, 200), out BRenderList renderList);

        // Verify that DrawText commands were emitted for primary, preview, and tertiary
        var texts = renderList.Commands.OfType<BRenderCommand.DrawText>().Select(t => t.Text.Text).ToList();
        Assert.NotEmpty(texts);
        Assert.Contains(texts, t => t.Contains("10:30 AM", StringComparison.Ordinal));
        Assert.Contains(texts, t => t.Contains("Yesterday", StringComparison.Ordinal));

        // Each subject keeps its first characters and ends at least 10 DIP before its date.
        List<BRenderCommand.DrawText> draws = DrawnTexts(renderList);
        foreach ((string subject, string date) in new[] { ("Subject 1", "10:30 AM"), ("Subject 2", "Yesterday") })
        {
            BRenderCommand.DrawText tertiary = Assert.Single(draws, t => t.Text.Text == date);
            BRenderCommand.DrawText primary = Assert.Single(draws, t => t.Text.Text.StartsWith("Sub", StringComparison.Ordinal) && Math.Abs(t.Origin.Y - tertiary.Origin.Y) < 4);
            Assert.StartsWith(primary.Text.Text.Replace("...", string.Empty, StringComparison.Ordinal), subject, StringComparison.Ordinal);
            Assert.True(RightEdge(primary) <= tertiary.Origin.X - 10 + 0.001, $"'{primary.Text.Text}' runs into '{date}'.");
        }

        // For unread item, unread accent indicator dot is drawn (6x6 fill)
        var fills = renderList.Commands.OfType<BRenderCommand.FillRect>().ToList();
        Assert.NotEmpty(fills);
        Assert.Contains(fills, f => f.Rect.Width == 6.0 && f.Rect.Height == 6.0);
    }

    [Fact]
    public void TwoLinePresenter_Draws_The_Tertiary_Text_Whole_Only_Beside_The_Start_Of_The_Primary_Text()
    {
        const string date = "September 27, 2026";
        var item = new UiListItem("m", "Ada Lovelace", "Re: analytical engines", date, isRead: false);
        BFontStyle senderFont = BFontStyle.Default with { Weight = BFontWeight.Bold };
        BFontStyle dateFont = BFontStyle.Default with { Size = BFontStyle.Default.Size - 2 };
        double dateWidth = BTextMeasurer.MeasureAdvance(date, dateFont);

        // The narrowest row that holds the whole date beside the sender's first three characters and an
        // ellipsis: the left margin and the unread dot, that much of the sender, the gap, the date, and the
        // right margin. Derived from the measurer, so each half below takes its branch whatever the fonts.
        double senderMinimum = BTextMeasurer.MeasureAdvance("Ada", senderFont) + BTextMeasurer.MeasureAdvance("...", senderFont);
        double threshold = 10 + 12 + senderMinimum + 10 + dateWidth + 8;

        // Wide enough: the date is drawn whole, right-aligned 8 DIP from the edge, and the sender keeps at least
        // its first three characters before the gap.
        var bounds = new BRect(0, 0, threshold + 0.5, 52);
        List<BRenderCommand.DrawText> texts = DrawnTexts(RenderTwoLineRow(bounds, item));
        BRenderCommand.DrawText tertiary = Assert.Single(texts, text => text.Text.Font == dateFont);
        Assert.Equal(date, tertiary.Text.Text);
        Assert.Equal(bounds.Right - 8 - dateWidth, tertiary.Origin.X, 6);
        BRenderCommand.DrawText sender = Assert.Single(texts, text => text.Text.Font == senderFont);
        Assert.StartsWith("Ada", sender.Text.Text, StringComparison.Ordinal);
        Assert.True(RightEdge(sender) <= tertiary.Origin.X - 10 + 0.001, $"'{sender.Text.Text}' runs into the date.");
        double senderWidthBesideDate = RightEdge(sender) - sender.Origin.X;

        // Narrower: the date is left out rather than shortened, and the sender gets the line.
        bounds = new BRect(0, 0, threshold - 0.5, 52);
        texts = DrawnTexts(RenderTwoLineRow(bounds, item));
        Assert.DoesNotContain(texts, text => text.Text.Font == dateFont);
        sender = Assert.Single(texts, text => text.Text.Font == senderFont);
        Assert.StartsWith("Ada", sender.Text.Text, StringComparison.Ordinal);
        Assert.True(RightEdge(sender) - sender.Origin.X > senderWidthBesideDate, "The sender gains the date's room.");
    }

    [Fact]
    public void TwoLinePresenter_Keeps_Every_Line_Inside_The_Row_At_Any_Width()
    {
        const string date = "September 27, 2026";
        var item = new UiListItem("m", "Ada Lovelace", "Re: analytical engines", date, isRead: false);
        BFontStyle dateFont = BFontStyle.Default with { Size = BFontStyle.Default.Size - 2 };

        for (double width = 40; width <= 400; width += 4)
        {
            var bounds = new BRect(0, 0, width, 52);
            List<BRenderCommand.DrawText> texts = DrawnTexts(RenderTwoLineRow(bounds, item));
            foreach (BRenderCommand.DrawText text in texts)
                Assert.True(RightEdge(text) <= bounds.Right - 8 + 0.001, $"At {width}: '{text.Text.Text}' ends at {RightEdge(text)}, inside the row's 8 DIP margin.");

            // The date is whole or absent, and when it is drawn the sender is still more than an ellipsis.
            BRenderCommand.DrawText? tertiary = texts.SingleOrDefault(text => text.Text.Font == dateFont);
            if (tertiary is not null)
            {
                Assert.Equal(date, tertiary.Text.Text);
                Assert.Contains(texts, text => text.Text.Text.StartsWith("Ada", StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void TwoLinePresenter_Keeps_The_Full_Tertiary_Text_In_Its_Semantic_Name()
    {
        var item = new UiListItem("m", "Ada", "Engines", "September 27, 2026", isRead: true);
        UiSemanticNode node = StandardTwoLineListItemPresenter.Instance.CreateSemanticNode(
            new UiListItemSemanticContext { Item = item, State = new UiListItemState(false, false, true, 0), Bounds = new BRect(0, 0, 60, 52), Index = 0 });

        Assert.Contains("September 27, 2026", node.Name, StringComparison.Ordinal);
    }

    [Fact]
    public void Presenter_Creates_Accurate_ListItem_Semantic_Nodes()
    {
        var listView = new StandardListView
        {
            ItemPresenter = StandardTwoLineListItemPresenter.Instance,
        };

        var item = new UiListItem("id-1", "Meeting Agenda", "Discussion on UI architecture", "2:00 PM", isRead: false);
        listView.SetItems([item]);
        listView.SelectedItemId = "id-1";

        using UiSession session = AttachAndRender(listView, new BSize(300, 200), out _);
        session.SetFocus(listView);

        var rootNode = listView.GetSemanticNode();
        var nodes = rootNode.Children;
        Assert.Single(nodes);

        UiSemanticNode node = nodes[0];
        Assert.Equal(UiSemanticRole.ListItem, node.Role);
        Assert.True(node.State.HasFlag(UiSemanticState.Selected));
        Assert.True(node.State.HasFlag(UiSemanticState.Focused));
        Assert.Contains("Unread", node.Name, StringComparison.Ordinal);
        Assert.Contains("Meeting Agenda", node.Name, StringComparison.Ordinal);
    }

    [Fact]
    public void Scroll_Anchoring_Preserves_Viewport_Across_Insertions_And_Removals()
    {
        var listView = new StandardListView
        {
            ItemHeight = 25,
            EnableScrollAnchoring = true,
        };

        var items = Enumerable.Range(0, 50).Select(i => new UiListItem($"item-{i}", $"Item {i}")).ToList();
        listView.SetItems(items);

        using UiSession session = AttachAndRender(listView, new BSize(200, 250), out _);

        // Scroll to item 19 (which will put item 10 at top of a 250px viewport: 10 items visible)
        listView.ScrollIntoView("item-19");
        Assert.Equal(250, listView.VerticalOffset);
        Assert.Equal(10, listView.FirstVisibleIndex);

        // Prepend 5 items at the beginning
        var newItems = Enumerable.Range(0, 5).Select(i => new UiListItem($"new-{i}", $"New {i}")).Concat(items).ToList();
        listView.SetItems(newItems);
        listView.Arrange(new BRect(0, 0, 200, 250));

        // Anchor ("item-10") should shift offset by 5 * 25 = 125, so offset becomes 375
        // and item-10 remains exactly at the top of the viewport
        Assert.Equal(375, listView.VerticalOffset);
        Assert.Equal(15, listView.FirstVisibleIndex);
        Assert.Equal("item-10", listView.Items[listView.FirstVisibleIndex].Id);

        // Remove 3 items from the beginning
        var reducedItems = newItems.Skip(3).ToList();
        listView.SetItems(reducedItems);
        listView.Arrange(new BRect(0, 0, 200, 250));

        // Anchor should decrease offset by 3 * 25 = 75, so offset becomes 300
        Assert.Equal(300, listView.VerticalOffset);
        Assert.Equal(12, listView.FirstVisibleIndex);
        Assert.Equal("item-10", listView.Items[listView.FirstVisibleIndex].Id);
    }

    [Fact]
    public void Scroll_Anchoring_Keeps_The_Nearest_Surviving_Row_In_Place_When_The_Anchor_Row_Is_Removed()
    {
        var listView = new StandardListView { ItemHeight = 25, EnableScrollAnchoring = true };
        List<UiListItem> items = Enumerable.Range(0, 50).Select(i => new UiListItem($"item-{i}", $"Item {i}")).ToList();
        listView.SetItems(items);
        using UiSession session = AttachAndRender(listView, new BSize(200, 250), out _);

        // item-10 at the top, scrolled 10 DIP into it, so item-11 is 15 DIP down the view.
        listView.ScrollIntoView("item-19");
        Assert.True(listView.MakeVisible(new BRect(0, 255, 10, 5)));
        Assert.Equal(260, listView.VerticalOffset);
        double item11Top = (11 * 25) - listView.VerticalOffset;

        listView.SetItems(items.Where(item => item.Id != "item-10"));
        listView.Arrange(new BRect(0, 0, 200, 250));

        // item-11 did not move; the row before the removed one slides in above it.
        Assert.Equal(235, listView.VerticalOffset);
        Assert.Equal(item11Top, (IndexOf(listView, "item-11") * 25) - listView.VerticalOffset);
        Assert.Equal("item-9", listView.Items[listView.FirstVisibleIndex].Id);

        // Now item-9 is the anchor. When it and every row after it that was on screen go, and rows above go
        // too, the nearest survivor is the row before it, item-8, and that row keeps its place.
        Assert.Equal(-35, (IndexOf(listView, "item-8") * 25) - listView.VerticalOffset);
        var removed = new HashSet<string>(StringComparer.Ordinal) { "item-0", "item-1", "item-2", "item-9" };
        for (int i = 11; i <= 20; i++)
            removed.Add($"item-{i}");
        listView.SetItems(listView.Items.Where(item => !removed.Contains(item.Id)).ToList());
        listView.Arrange(new BRect(0, 0, 200, 250));

        Assert.Equal(5, IndexOf(listView, "item-8"));
        Assert.Equal(160, listView.VerticalOffset);
        Assert.Equal(-35, (IndexOf(listView, "item-8") * 25) - listView.VerticalOffset);
    }

    [Fact]
    public void Scroll_Anchoring_Keeps_The_Nearest_Row_When_The_Anchor_Falls_Off_A_Newer_Page()
    {
        // A mail list shows the newest 50 messages. 25 new ones push the row at the top of the view, and
        // every row below it, off the page.
        var listView = new StandardListView { ItemHeight = 25, EnableScrollAnchoring = true };
        List<UiListItem> page = Enumerable.Range(0, 50).Select(i => new UiListItem($"item-{i}", $"Item {i}")).ToList();
        listView.SetItems(page);
        using UiSession session = AttachAndRender(listView, new BSize(200, 250), out _);
        listView.ScrollIntoView("item-39");
        Assert.Equal(750, listView.VerticalOffset);
        Assert.Equal("item-30", listView.Items[listView.FirstVisibleIndex].Id);

        List<UiListItem> newer = Enumerable.Range(0, 25).Select(i => new UiListItem($"new-{i}", $"New {i}")).Concat(page.Take(25)).ToList();
        listView.SetItems(newer);
        listView.Arrange(new BRect(0, 0, 200, 250));

        // item-24, the nearest survivor, is pulled as close to where it was as the list allows: the view
        // ends with it instead of showing unrelated rows from the middle of the new page.
        Assert.Equal(1000, listView.VerticalOffset);
        Assert.Equal("item-24", listView.Items[listView.FirstVisibleIndex + listView.VisibleItemCount - 1].Id);
    }

    [Fact]
    public void Scroll_Anchoring_Keeps_The_Offset_When_No_Row_Survives()
    {
        var listView = new StandardListView { ItemHeight = 25, EnableScrollAnchoring = true };
        listView.SetItems(Enumerable.Range(0, 50).Select(i => new UiListItem($"item-{i}", $"Item {i}")));
        using UiSession session = AttachAndRender(listView, new BSize(200, 250), out _);
        listView.ScrollIntoView("item-19");

        listView.SetItems(Enumerable.Range(0, 50).Select(i => new UiListItem($"other-{i}", $"Other {i}")));

        Assert.Equal(250, listView.VerticalOffset);
    }

    [Fact]
    public void Scroll_Anchoring_Disabled_Does_Not_Shift_Offset()
    {
        var listView = new StandardListView
        {
            ItemHeight = 25,
            EnableScrollAnchoring = false,
        };

        var items = Enumerable.Range(0, 50).Select(i => new UiListItem($"item-{i}", $"Item {i}")).ToList();
        listView.SetItems(items);

        using UiSession session = AttachAndRender(listView, new BSize(200, 250), out _);
        listView.ScrollIntoView("item-19");
        Assert.Equal(250, listView.VerticalOffset);

        // Prepend 5 items
        var newItems = Enumerable.Range(0, 5).Select(i => new UiListItem($"new-{i}", $"New {i}")).Concat(items).ToList();
        listView.SetItems(newItems);
        listView.Arrange(new BRect(0, 0, 200, 250));

        // Offset stays unchanged
        Assert.Equal(250, listView.VerticalOffset);
    }

    [Fact]
    public void EnsureSelectedVisible_And_ScrollIntoView_And_MakeVisible()
    {
        var listView = new StandardListView
        {
            ItemHeight = 20,
        };

        var items = Enumerable.Range(0, 100).Select(i => new UiListItem($"id-{i}", $"Item {i}")).ToList();
        listView.SetItems(items);

        using UiSession session = AttachAndRender(listView, new BSize(200, 100), out _);

        // Scroll to item 45
        listView.ScrollIntoView("id-45");
        Assert.InRange(listView.VerticalOffset, 45 * 20 - 100, 45 * 20);

        // Scroll to item 0
        listView.ScrollIntoView("id-0");
        Assert.Equal(0, listView.VerticalOffset);

        // Select item 60 and call EnsureSelectedVisible
        listView.SelectedItemId = "id-60";
        listView.EnsureSelectedVisible();
        Assert.InRange(listView.VerticalOffset, 60 * 20 - 100, 60 * 20);

        // IUiScrollable.MakeVisible
        BRect targetBelow = new(listView.ContentBounds.Left, listView.ContentBounds.Top + 80 * listView.EffectiveItemHeight - listView.VerticalOffset, listView.ContentBounds.Width, listView.EffectiveItemHeight);
        bool scrolled = listView.MakeVisible(targetBelow);
        Assert.True(scrolled);
        Assert.InRange(listView.VerticalOffset, 80 * 20 - 100, 80 * 20);
    }

    [Fact]
    public void Keyboard_Navigation_Selection_And_Activation()
    {
        var listView = new StandardListView
        {
            ItemHeight = 25,
            SelectionMode = UiListSelectionMode.Single,
        };

        var items = Enumerable.Range(0, 20).Select(i => new UiListItem($"k-{i}", $"Key Item {i}")).ToList();
        listView.SetItems(items);

        using UiSession session = AttachAndRender(listView, new BSize(200, 100), out _);
        session.SetFocus(listView);

        // Arrow down selects first item
        Assert.True(session.DispatchInput(KeyDown("Down")));
        Assert.Equal("k-0", listView.SelectedItemId);

        // Arrow down moves to next
        Assert.True(session.DispatchInput(KeyDown("Down")));
        Assert.Equal("k-1", listView.SelectedItemId);

        // End key moves to last item
        Assert.True(session.DispatchInput(KeyDown("End")));
        Assert.Equal("k-19", listView.SelectedItemId);

        // Home key moves to first item
        Assert.True(session.DispatchInput(KeyDown("Home")));
        Assert.Equal("k-0", listView.SelectedItemId);

        // PageDown jumps by page
        Assert.True(session.DispatchInput(KeyDown("PageDown")));
        Assert.Equal("k-4", listView.SelectedItemId);

        // Enter key activates item
        string? activatedId = null;
        listView.ItemActivated += (_, e) => activatedId = e.Item.Id;

        Assert.True(session.DispatchInput(KeyDown("Enter")));
        Assert.Equal("k-4", activatedId);
    }

    [Fact]
    public void Keyboard_Multiple_Selection_And_Space_Toggle()
    {
        var listView = new StandardListView
        {
            ItemHeight = 25,
            SelectionMode = UiListSelectionMode.Multiple,
        };

        var items = Enumerable.Range(0, 10).Select(i => new UiListItem($"m-{i}", $"Item {i}")).ToList();
        listView.SetItems(items);

        using UiSession session = AttachAndRender(listView, new BSize(200, 100), out _);
        session.SetFocus(listView);

        // Select first item
        Assert.True(session.DispatchInput(KeyDown("Down")));
        Assert.Equal("m-0", listView.SelectedItemId);
        Assert.Single(listView.SelectedItemIds);

        // Shift+Down extends selection range
        Assert.True(session.DispatchInput(KeyDownWithShift("Down")));
        Assert.Equal(2, listView.SelectedItemIds.Count);
        Assert.Contains("m-0", listView.SelectedItemIds);
        Assert.Contains("m-1", listView.SelectedItemIds);

        // Down without shift replaces selection with m-1 (anchor stayed at m-0)
        Assert.True(session.DispatchInput(KeyDown("Down")));
        Assert.Equal("m-1", listView.SelectedItemId);
        Assert.Single(listView.SelectedItemIds);

        // Space toggles m-1 selection off
        Assert.True(session.DispatchInput(KeyDown("Space")));
        Assert.Empty(listView.SelectedItemIds);

        // Space again toggles it back on
        Assert.True(session.DispatchInput(KeyDown("Space")));
        Assert.Single(listView.SelectedItemIds);
        Assert.Equal("m-1", listView.SelectedItemId);
    }

    [Fact]
    public void TypeAhead_Jumps_To_Matching_Prefix()
    {
        var listView = new StandardListView
        {
            ItemHeight = 25,
        };

        listView.SetItems(
        [
            new UiListItem("a1", "Apple"),
            new UiListItem("b1", "Banana"),
            new UiListItem("b2", "Blueberry"),
            new UiListItem("c1", "Cherry"),
        ]);

        using UiSession session = AttachAndRender(listView, new BSize(200, 100), out _);
        session.SetFocus(listView);

        // Type 'B' jumps to Banana
        Assert.True(session.DispatchInput(KeyChar("B")));
        Assert.Equal("b1", listView.SelectedItemId);

        // Type 'B' again cycles to Blueberry
        Assert.True(session.DispatchInput(KeyChar("B")));
        Assert.Equal("b2", listView.SelectedItemId);

        // Type 'C' jumps to Cherry
        Assert.True(session.DispatchInput(KeyChar("C")));
        Assert.Equal("c1", listView.SelectedItemId);
    }

    [Theory]
    [InlineData("VirtualKey:66", 66, true)] // StandardLegacyGraphicsInputAdapter
    [InlineData("KeyB", 66, true)] // Broiler.Input.Keyboard.Windows
    [InlineData("KeyB", 30, true)] // Broiler.Hosting.Android
    [InlineData("B", 66, true)] // Broiler.Hosting.Linux
    [InlineData("b", 66, false)] // A browser sends no text to a list.
    public void Typing_A_Letter_Jumps_Once_Whichever_Host_Sends_It(string name, int code, bool isFollowedByText)
    {
        var listView = new StandardListView { ItemHeight = 25 };
        listView.SetItems([new UiListItem("a1", "Apple"), new UiListItem("b1", "Banana"), new UiListItem("b2", "Blueberry"), new UiListItem("c1", "Cherry")]);
        using UiSession session = AttachAndRender(listView, new BSize(200, 100), out _);
        session.SetFocus(listView);

        foreach (string expected in new[] { "b1", "b2" })
        {
            session.DispatchInput(KeyDown(name, code));
            if (isFollowedByText)
                session.DispatchInput(UiInputEvent.FromTextInput(new TextInputEvent(Header("keyboard", 3), "b", InputEventSource.Synthetic)));
            Assert.Equal(expected, listView.SelectedItemId);
        }
    }

    [Fact]
    public void A_Shortcut_Is_Not_Typing()
    {
        var listView = new StandardListView { ItemHeight = 25 };
        listView.SetItems([new UiListItem("a1", "Apple"), new UiListItem("c1", "Cherry")]);
        using UiSession session = AttachAndRender(listView, new BSize(200, 100), out _);
        session.SetFocus(listView);

        Assert.False(session.DispatchInput(KeyDown("C", 67, KeyboardModifierState.Control)));
        Assert.Null(listView.SelectedItemId);
    }

    [Fact]
    public void DoubleClick_Activates_Item()
    {
        var listView = new StandardListView
        {
            ItemHeight = 25,
        };

        listView.SetItems(
        [
            new UiListItem("row-0", "Zero"),
            new UiListItem("row-1", "One"),
        ]);

        using UiSession session = AttachAndRender(listView, new BSize(200, 100), out _);

        string? activatedId = null;
        listView.ItemActivated += (_, e) => activatedId = e.Item.Id;

        // Click 1 on row-1 (y = 35)
        Assert.True(session.DispatchInput(PointerDown(20, 35, 100)));
        session.DispatchInput(PointerUp(20, 35, 101));
        Assert.Null(activatedId);

        // Click 2 within 400ms window on row-1 activates
        Assert.True(session.DispatchInput(PointerDown(20, 35, 200)));
        session.DispatchInput(PointerUp(20, 35, 201));
        Assert.Equal("row-1", activatedId);
    }

    [Fact]
    public void Native_Accessibility_Offscreen_Item_Realization()
    {
        var listView = new StandardListView
        {
            ItemHeight = 25,
        };

        var items = Enumerable.Range(0, 100).Select(i => new UiListItem($"off-{i}", $"Item {i}")).ToList();
        listView.SetItems(items);

        using UiSession session = AttachAndRender(listView, new BSize(200, 100), out _);

        // Only ~5 items visible on screen (indices 0..4)
        Assert.Equal(0, listView.FirstVisibleIndex);
        Assert.InRange(listView.VisibleItemCount, 4, 6);

        // Query semantic node for off-screen item at index 85 without scrolling
        UiSemanticNode? offscreenNode = listView.GetItemSemanticNode(85);
        Assert.NotNull(offscreenNode);
        Assert.Equal(UiSemanticRole.ListItem, offscreenNode.Role);
        Assert.Equal("Item 85", offscreenNode.Name);
        Assert.Equal(85 * 25, offscreenNode.Bounds.Top);
        Assert.Equal(25, offscreenNode.Bounds.Height);
        Assert.Equal(0, listView.VerticalOffset);

        // Realize off-screen item at index 85 by scrolling it into view
        bool realized = listView.RealizeItem(85);
        Assert.True(realized);
        Assert.True(listView.VerticalOffset > 0);
    }

    [Fact]
    public void HighContrast_And_200Percent_Scale_Rendering()
    {
        static StandardListView Create()
        {
            var listView = new StandardListView
            {
                ItemPresenter = StandardTwoLineListItemPresenter.Instance,
                Font = new BFontStyle("sans-serif", 32, BFontWeight.Normal, BFontSlant.Normal), // 200% scale
            };

            listView.SetItems(
            [
                new UiListItem("hc-1", "High Contrast Subject", "Preview description", "12:00 PM", isRead: false),
            ]);

            listView.ApplyTheme(StandardThemeTokens.HighContrastDark);
            return listView;
        }

        using UiSession session = AttachAndRender(Create(), new BSize(320, 200), out BRenderList renderList);

        // Renders without errors and emits DrawText commands
        var texts = renderList.Commands.OfType<BRenderCommand.DrawText>().ToList();
        Assert.NotEmpty(texts);
        Assert.Contains(texts, t => t.Text.Text.Contains("12:00 PM", StringComparison.Ordinal));
        Assert.Contains(texts, t => t.Text.Text.StartsWith("Hig", StringComparison.Ordinal) && t.Text.Text.EndsWith("...", StringComparison.Ordinal));

        // In a narrower list the subject keeps its first characters, whether or not the time still fits beside it.
        using UiSession narrow = AttachAndRender(Create(), new BSize(200, 200), out renderList);
        texts = renderList.Commands.OfType<BRenderCommand.DrawText>().ToList();
        Assert.Contains(texts, t => t.Text.Text.StartsWith("Hig", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, t => t.Text.Text.StartsWith("12:", StringComparison.Ordinal) && t.Text.Text != "12:00 PM");
    }

    private static BRenderList RenderTwoLineRow(BRect bounds, UiListItem item)
    {
        var renderList = new BRenderList();
        StandardTwoLineListItemPresenter.Instance.Render(new UiListItemRenderContext
        {
            RenderList = renderList,
            Bounds = bounds,
            Item = item,
            State = new UiListItemState(false, false, item.IsRead, 0),
            Font = BFontStyle.Default,
            Foreground = StandardThemeTokens.Light.Text,
            SecondaryForeground = StandardThemeTokens.Light.TextMuted,
            Background = StandardThemeTokens.Light.Surface,
            SelectedBackground = StandardThemeTokens.Light.AccentSoft,
            FocusRing = StandardThemeTokens.Light.FocusRing,
            Accent = StandardThemeTokens.Light.Accent,
        });
        return renderList;
    }

    private static List<BRenderCommand.DrawText> DrawnTexts(BRenderList renderList) =>
        renderList.Commands.OfType<BRenderCommand.DrawText>().ToList();

    private static double RightEdge(BRenderCommand.DrawText text) =>
        text.Origin.X + BTextMeasurer.MeasureAdvance(text.Text.Text, text.Text.Font);

    private static int IndexOf(UiListView listView, string id)
    {
        for (int index = 0; index < listView.Items.Count; index++)
        {
            if (listView.Items[index].Id == id)
                return index;
        }

        return -1;
    }

    private static UiSession AttachAndRender(UiElement element, BSize size, out BRenderList renderList)
    {
        var host = new TestHost(size);
        UiSession session = new StandardUiSessionBuilder().Build(host);
        session.AddRoot(element);
        element.Measure(size);
        element.Arrange(new BRect(0, 0, size.Width, size.Height));
        renderList = StandardRenderTraversal.Render(session);
        return session;
    }

    private static UiInputEvent PointerDown(double x, double y, long ms = 100) =>
        UiInputEvent.FromMouseButton(
            new MouseButtonEvent(
                Header("mouse", ms * TimeSpan.TicksPerMillisecond),
                InputPoint.ClientDeviceIndependentPixels(x, y),
                MouseButtons.Left,
                MouseButton.Left,
                MouseButtonTransition.Down,
                InputEventSource.Synthetic));

    private static UiInputEvent PointerUp(double x, double y, long ms = 101) =>
        UiInputEvent.FromMouseButton(
            new MouseButtonEvent(
                Header("mouse", ms * TimeSpan.TicksPerMillisecond),
                InputPoint.ClientDeviceIndependentPixels(x, y),
                MouseButtons.None,
                MouseButton.Left,
                MouseButtonTransition.Up,
                InputEventSource.Synthetic));

    private static UiInputEvent KeyDown(string name) =>
        UiInputEvent.FromKeyboardKey(
            new KeyboardKeyEvent(
                Header("keyboard", 2),
                KeyboardKey.FromName(name),
                KeyboardKeyTransition.Down,
                KeyboardModifierState.None,
                0,
                0,
                0,
                false,
                false,
                Source: InputEventSource.Synthetic));

    private static UiInputEvent KeyDownWithShift(string name) =>
        UiInputEvent.FromKeyboardKey(
            new KeyboardKeyEvent(
                Header("keyboard", 2),
                KeyboardKey.FromName(name),
                KeyboardKeyTransition.Down,
                KeyboardModifierState.Shift,
                0,
                0,
                0,
                false,
                false,
                Source: InputEventSource.Synthetic));

    private static UiInputEvent KeyChar(string character) => KeyDown(character, 0);

    private static UiInputEvent KeyDown(string name, int code, KeyboardModifierState modifiers = KeyboardModifierState.None) =>
        UiInputEvent.FromKeyboardKey(
            new KeyboardKeyEvent(
                Header("keyboard", 2),
                KeyboardKey.FromName(name),
                KeyboardKeyTransition.Down,
                modifiers,
                code,
                0,
                0,
                false,
                false,
                Source: InputEventSource.Synthetic));

    private static InputEventHeader Header(string id, long timestampTicks) =>
        new(
            InputDeviceId.FromOpaqueValue(id),
            new InputTimestamp(timestampTicks, TimeSpan.TicksPerSecond, "listview-test"),
            timestampTicks);

    private sealed class TestHost(BSize viewportSize) : IUiHost
    {
        public BSize ViewportSize => viewportSize;
        public double Scale => 1.0;
        public List<UiInvalidation> Invalidations { get; } = [];
        public List<BRenderList> Presented { get; } = [];
        public BRenderList CreateRenderList(int capacity = 0) => new(capacity);
        public void Invalidate(UiInvalidation invalidation) => Invalidations.Add(invalidation);
        public void Present(BRenderList renderList) => Presented.Add(renderList);
    }
}
