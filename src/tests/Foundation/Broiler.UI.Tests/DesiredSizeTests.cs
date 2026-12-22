using Broiler.Graphics.Geometry;

namespace Broiler.UI.Tests;

public sealed class DesiredSizeTests
{
    [Theory]
    [InlineData(100, 100, 60, 40)]
    [InlineData(50, 100, 50, 40)]
    [InlineData(100, 30, 60, 30)]
    [InlineData(double.PositiveInfinity, 30, 60, 30)]
    [InlineData(50, double.PositiveInfinity, 50, 40)]
    [InlineData(-10, 0, 0, 0)]
    public void An_Element_Gets_The_Size_It_Wants_Unless_There_Is_Less(double width, double height, double expectedWidth, double expectedHeight)
    {
        var element = new Element();

        Assert.Equal(new BSize(expectedWidth, expectedHeight), element.Measure(new BSize(width, height)));
    }

    private sealed class Element : UiElement
    {
        protected override BSize MeasureCore(BSize availableSize) => ConstrainSize(new BSize(60, 40), availableSize);
    }
}
