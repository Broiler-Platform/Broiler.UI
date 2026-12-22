using System.Reflection;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Resources;
using Broiler.Graphics.Text;
using Broiler.UI.Window;

namespace Broiler.UI.Standard.Tests;

/// <summary>
/// Whatever changes what a control shows has to ask for a repaint, and for a new layout where a size depends on
/// it. So after any property has changed, the next frame has to look like one that is drawn from scratch.
/// </summary>
[Collection(GlobalThemeCollection.Name)]
public sealed class PropertyRepaintTests
{
    private static readonly BImageHandle Image = new(new BResourceHandle(BResourceKind.Image, 7), new BSize(20, 20));

    public static TheoryData<string, ControlState> Cases
    {
        get
        {
            var cases = new TheoryData<string, ControlState>();
            foreach (string control in ControlScene.Controls.Keys)
            {
                foreach (ControlState state in Enum.GetValues<ControlState>())
                {
                    if (ControlScene.Show(control, state) is { } scene)
                    {
                        scene.Dispose();
                        cases.Add(control, state);
                    }
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_Next_Frame_After_A_Change_Looks_Like_One_Drawn_From_Scratch(string control, ControlState state)
    {
        var stale = new List<string>();
        foreach (PropertyInfo property in ControlScene.Controls[control]().GetType().GetProperties().Where(property => property.SetMethod is { IsPublic: true }))
        {
            foreach (object value in OtherValues(property.PropertyType, property.GetValue(ControlScene.Controls[control]())))
            {
                using ControlScene scene = ControlScene.Show(control, state)!;
                try
                {
                    property.SetValue(scene.Control, value);
                }
                catch (TargetInvocationException)
                {
                    continue; // The control does not take this value.
                }

                BRenderCommand[] next = scene.NextFrame();
                if (!next.SequenceEqual(scene.FrameFromScratch()))
                    stale.Add($"{property.Name} = {value}");
            }
        }

        Assert.Empty(stale);
    }

    [Fact]
    public void Every_Standard_Control_Takes_Part()
    {
        IEnumerable<Type> all = Directory.EnumerateFiles(AppContext.BaseDirectory, "Broiler.UI.*.Standard.dll")
            .SelectMany(file => Assembly.LoadFrom(file).GetExportedTypes())
            .Where(type => type.IsSubclassOf(typeof(UiElement)) && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) is not null);

        Assert.Empty(all.Except(ControlScene.Controls.Values.Select(create => create().GetType())));
    }

    private static IEnumerable<object> OtherValues(Type type, object? current)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(bool))
            return [!(current is true)];
        if (type == typeof(double))
            return [(current as double? ?? 0) + 3, ((current as double? ?? 0) / 2) + 1];
        if (type == typeof(int))
            return current is int.MaxValue ? [1] : [(current as int? ?? 0) + 1];
        if (type == typeof(string))
            return ["A much longer text", string.Empty];
        if (type == typeof(BColor))
            return [BColor.FromArgb(0xFF, 0x12, 0x34, 0x56)];
        if (type == typeof(BFontStyle))
            return [BFontStyle.Default with { Size = 23 }];
        if (type == typeof(BSize))
            return [new BSize(90, 70)];
        if (type == typeof(BRect))
            return [new BRect(70, 50, 30, 40)];
        if (type == typeof(BImageHandle))
            return [Image];
        if (type == typeof(UiWindowIcon))
            return [new UiWindowIcon(Image)];
        return type.IsEnum ? Enum.GetValues(type).Cast<object>().Where(value => !value.Equals(current)) : [];
    }
}
