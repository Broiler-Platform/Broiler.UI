using System;
using Broiler.Graphics.Text;

namespace Broiler.UI.Stage;

/// <summary>
/// Distance-calibrated typography roles for Stage and ten-foot surfaces.
/// </summary>
public enum StageTextRole
{
    Body = 0,
    Hero = 1,
    Title = 2,
    Subtitle = 3,
    Caption = 4,
    Clock = 5,
}

/// <summary>
/// Resolves and tracks theme-managed fonts for Stage controls while preserving explicit caller overrides.
/// </summary>
public static class StageThemeFonts
{
    public static BFontStyle For(StageThemeTokens theme, StageTextRole role)
    {
        ArgumentNullException.ThrowIfNull(theme);
        return role switch
        {
            StageTextRole.Hero => theme.FontHero,
            StageTextRole.Title => theme.FontTitle,
            StageTextRole.Subtitle => theme.FontSubtitle,
            StageTextRole.Caption => theme.FontCaption,
            StageTextRole.Clock => theme.FontClock,
            _ => theme.FontBody,
        };
    }

    public static BFontStyle Follow(BFontStyle current, BFontStyle previousThemeFont, BFontStyle nextThemeFont) =>
        current == previousThemeFont ? nextThemeFont : current;
}
