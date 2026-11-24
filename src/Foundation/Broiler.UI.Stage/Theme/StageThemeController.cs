using System;
using System.Collections.Generic;

namespace Broiler.UI.Stage;

/// <summary>
/// Applies <see cref="StageThemeTokens"/> to a live <see cref="UiSession"/> or element subtree.
/// </summary>
public static class StageThemeController
{
    public static int Apply(UiSession session, StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(theme);

        session.FocusVisibilityPolicy = UiFocusVisibilityPolicy.Always;
        StageControlPaint.SetSessionTheme(session, theme);
        StageControlPaint.ApplyTheme(theme);

        int count = 0;
        foreach (UiElement root in session.Roots)
            count += ApplyToSubtree(root, theme);

        return count;
    }

    public static int Apply(UiSession session, UiSystemSettings settings, bool preferCinemaDark = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(settings);
        return Apply(session, StageThemeTokens.Select(settings, preferCinemaDark));
    }

    public static int ApplyToSubtree(UiElement root, StageThemeTokens? theme = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        StageThemeTokens resolved = theme ?? StageControlPaint.GetTheme(root);

        int count = 0;
        foreach (UiElement element in PreOrder(root))
        {
            if (element is IStageThemedControl control)
            {
                control.ApplyStageTheme(resolved);
                count++;
            }

            element.Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render | UiInvalidationKind.Semantic);
        }

        return count;
    }

    internal static IEnumerable<UiElement> PreOrder(UiElement root)
    {
        yield return root;
        foreach (UiElement child in root.Children)
        {
            foreach (UiElement descendant in PreOrder(child))
                yield return descendant;
        }
    }
}
