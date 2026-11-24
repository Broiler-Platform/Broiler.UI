namespace Broiler.UI.Stage;

/// <summary>
/// Marks a container (such as a horizontal media rail or toolbar row) whose last focused descendant
/// should be remembered by <see cref="StageSpatialNavigator"/> when focus leaves and later re-enters it.
/// </summary>
public interface IStageFocusMemoryScope
{
    bool RememberFocus => true;
}
