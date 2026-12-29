using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.UI.Standard;

namespace Broiler.UI.Edit.Standard.Tests;

/// <summary>A change to how the edit looks is on screen in the next frame, without anything else changing.</summary>
public sealed class StandardEditAppearanceTests
{
    private static readonly Dictionary<string, (Action<StandardEdit> Change, bool AffectsLayout)> Changes = new()
    {
        [nameof(StandardEdit.Background)] = (edit => edit.Background = BColor.Red, false),
        [nameof(StandardEdit.Foreground)] = (edit => edit.Foreground = BColor.Red, false),
        [nameof(StandardEdit.PlaceholderForeground)] = (edit => edit.PlaceholderForeground = BColor.Red, false),
        [nameof(StandardEdit.BorderColor)] = (edit => edit.BorderColor = BColor.Red, false),
        [nameof(StandardEdit.FocusRing)] = (edit => edit.FocusRing = BColor.Red, false),
        [nameof(StandardEdit.SelectionBackground)] = (edit => edit.SelectionBackground = BColor.Red, false),
        [nameof(StandardEdit.SelectionForeground)] = (edit => edit.SelectionForeground = BColor.Red, false),
        [nameof(StandardEdit.CaretColor)] = (edit => edit.CaretColor = BColor.Red, false),
        [nameof(StandardEdit.CornerRadius)] = (edit => edit.CornerRadius = 1, false),
        [nameof(StandardEdit.Font)] = (edit => edit.Font = edit.Font with { Size = 40 }, true),
        [nameof(StandardEdit.PaddingX)] = (edit => edit.PaddingX = 20, true),
        [nameof(StandardEdit.PaddingY)] = (edit => edit.PaddingY = 20, true),
    };

    public static TheoryData<string> Properties => [.. Changes.Keys];

    [Theory]
    [MemberData(nameof(Properties))]
    public void A_Change_Asks_For_A_New_Frame_And_The_Same_Value_Again_Does_Not(string property)
    {
        (Action<StandardEdit> change, bool affectsLayout) = Changes[property];
        var host = new RecordingUiHost(new BSize(300, 100));
        using UiSession session = new StandardUiSessionBuilder().Build(host);
        var edit = new StandardEdit { Text = "Text" };
        session.AddRoot(edit);
        session.RenderFrame();
        host.Invalidations.Clear();

        change(edit);
        UiInvalidationKind kind = Assert.Single(host.Invalidations).Kind;
        Assert.True(kind.HasFlag(UiInvalidationKind.Render));
        Assert.Equal(affectsLayout, kind.HasFlag(UiInvalidationKind.Measure));

        change(edit);
        Assert.Single(host.Invalidations);
    }
}
