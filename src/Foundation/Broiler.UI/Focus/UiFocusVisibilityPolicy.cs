namespace Broiler.UI;

/// <summary>
/// Controls when <see cref="UiSession.IsFocusVisible"/> reports true for focused elements.
/// </summary>
public enum UiFocusVisibilityPolicy
{
    /// <summary>
    /// Shows focus indicators for keyboard/directional input and suppresses them on pointer or touch input.
    /// </summary>
    Auto = 0,

    /// <summary>
    /// Keeps focus indicators visible regardless of pointer or touch activity (for ten-foot and stage UIs).
    /// </summary>
    Always = 1,
}
