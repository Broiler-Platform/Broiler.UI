using Broiler.Graphics.Geometry;

namespace Broiler.UI.Tests;

public sealed class PropertySetterTests
{
    [Fact]
    public void A_Property_Asks_For_What_Depends_On_It_Only_When_Its_Value_Changes()
    {
        var host = new RecordingUiHost(new BSize(100, 100));
        using var session = new UiSession(host, new InlineUiDispatcher(), new ManualUiClock());
        var element = new Element();
        session.AddRoot(element);
        host.Invalidations.Clear();

        element.Caption = "text";
        UiInvalidation asked = Assert.Single(host.Invalidations);
        Assert.Equal((element, UiInvalidationKind.Measure | UiInvalidationKind.Render), (asked.Element, asked.Kind));
        Assert.Equal(("text", 1), (element.Caption, element.Changes));

        // The same characters are the same value, whichever object holds them.
        element.Caption = new string(['t', 'e', 'x', 't']);
        Assert.Single(host.Invalidations);
        Assert.Equal(1, element.Changes);

        element.Caption = null;
        Assert.Equal(2, host.Invalidations.Count);
        Assert.Equal((null, 2), (element.Caption, element.Changes));
    }

    [Fact]
    public void A_Value_That_Is_No_Number_Equals_Itself()
    {
        var host = new RecordingUiHost(new BSize(100, 100));
        using var session = new UiSession(host, new InlineUiDispatcher(), new ManualUiClock());
        var element = new Element();
        session.AddRoot(element);
        host.Invalidations.Clear();

        element.Radius = double.NaN;
        element.Radius = double.NaN;

        Assert.Single(host.Invalidations);
    }

    private sealed class Element : UiElement
    {
        private string? _caption;
        private double _radius;

        public int Changes { get; private set; }

        public string? Caption
        {
            get => _caption;
            set
            {
                if (SetAndInvalidate(ref _caption, value, UiInvalidationKind.Measure | UiInvalidationKind.Render))
                    Changes++;
            }
        }

        public double Radius
        {
            get => _radius;
            set => SetAndInvalidate(ref _radius, value, UiInvalidationKind.Render);
        }
    }
}
