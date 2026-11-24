namespace Broiler.UI.Stage;

/// <summary>
/// Implemented by Stage controls so live theme changes re-apply tokens cleanly across a session or subtree.
/// </summary>
public interface IStageThemedControl
{
    void ApplyStageTheme(StageThemeTokens theme);
}
