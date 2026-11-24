using System.Reflection;
using System.Xml.Linq;
using Broiler.UI.Button.Stage;
using Broiler.UI.ComboBox.Stage;
using Broiler.UI.Dialog.Stage;
using Broiler.UI.Edit.Stage;
using Broiler.UI.ImageView.Stage;
using Broiler.UI.Label.Stage;
using Broiler.UI.ListView.Stage;
using Broiler.UI.Menu.Stage;
using Broiler.UI.Panel.Stage;
using Broiler.UI.ProgressBar.Stage;
using Broiler.UI.ScrollView.Stage;
using Broiler.UI.Slider.Stage;
using Broiler.UI.ToggleButton.Stage;
using Broiler.UI.Window.Stage;

namespace Broiler.UI.Stage.Tests;

public sealed class StageArchitectureTests
{
    [Fact]
    public void Stage_Foundation_Targets_Net10_And_References_Only_Ui_And_Graphics()
    {
        string projectPath = Path.Combine(FindComponentRoot(), "src", "Foundation", "Broiler.UI.Stage", "Broiler.UI.Stage.csproj");
        XDocument project = XDocument.Load(projectPath);

        Assert.Equal("net10.0", project.Descendants("TargetFramework").Single().Value);
        Assert.Equal(
            new[] { "Broiler.Graphics" },
            project.Descendants("PackageReference")
                .Select(static r => (string?)r.Attribute("Include"))
                .OrderBy(static r => r, StringComparer.Ordinal));

        string[] projectRefs = project.Descendants("ProjectReference")
            .Select(static r => ((string?)r.Attribute("Include"))?.Replace('\\', '/'))
            .Where(static r => r is not null)
            .Cast<string>()
            .OrderBy(static r => r, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(new[] { "../Broiler.UI/Broiler.UI.csproj" }, projectRefs);
    }

    [Fact]
    public void Stage_Foundation_Contains_No_Public_Concrete_Controls()
    {
        Type[] publicUiElements = typeof(StageThemeTokens).Assembly
            .GetExportedTypes()
            .Where(static t => typeof(UiElement).IsAssignableFrom(t))
            .ToArray();

        Assert.Empty(publicUiElements);
    }

    [Fact]
    public void Stage_Assemblies_Do_Not_Expose_Native_Handles_Or_Platform_Types()
    {
        Assembly[] stageAssemblies =
        [
            typeof(StageThemeTokens).Assembly,
            typeof(StageButton).Assembly,
            typeof(StageToggleButton).Assembly,
            typeof(StageMenu).Assembly,
            typeof(StageLabel).Assembly,
            typeof(StageImageView).Assembly,
            typeof(StageProgressBar).Assembly,
            typeof(StagePanel).Assembly,
            typeof(StageScrollView).Assembly,
            typeof(StageWindow).Assembly,
            typeof(StageDialog).Assembly,
            typeof(StageEdit).Assembly,
            typeof(StageComboBox).Assembly,
            typeof(StageListView).Assembly,
            typeof(StageSlider).Assembly,
        ];

        foreach (Assembly assembly in stageAssemblies)
            Assert.Empty(FindForbiddenSurface(assembly.GetExportedTypes()));
    }

    private static string[] FindForbiddenSurface(IEnumerable<Type> types)
    {
        var violations = new List<string>();
        foreach (Type type in types)
        {
            foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                if (member.Name.Contains("NativeHandle", StringComparison.Ordinal) ||
                    member.Name.Contains("Hwnd", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{type.FullName}.{member.Name}: forbidden native handle name");
                }

                foreach (Type memberType in GetMemberTypes(member))
                {
                    if (memberType == typeof(IntPtr) ||
                        memberType.FullName?.StartsWith("System.Windows", StringComparison.Ordinal) == true ||
                        memberType.Namespace?.Contains(".Windows", StringComparison.Ordinal) == true)
                    {
                        violations.Add($"{type.FullName}.{member.Name}: {memberType.FullName}");
                    }
                }
            }
        }

        return violations.ToArray();
    }

    private static IEnumerable<Type> GetMemberTypes(MemberInfo member) => member switch
    {
        MethodInfo method => [method.ReturnType, .. method.GetParameters().Select(static p => p.ParameterType)],
        PropertyInfo property => [property.PropertyType],
        FieldInfo field => [field.FieldType],
        EventInfo eventInfo when eventInfo.EventHandlerType is not null => [eventInfo.EventHandlerType],
        _ => [],
    };

    private static string FindComponentRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Broiler.UI.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Broiler.UI component root not found.");
    }
}
