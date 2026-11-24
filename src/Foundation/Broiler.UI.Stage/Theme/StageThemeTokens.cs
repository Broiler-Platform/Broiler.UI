using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;

namespace Broiler.UI.Stage;

/// <summary>
/// Semantic color, typography, focus-halo, and overscan metric tokens for ten-foot and media stage UIs.
/// </summary>
public sealed record StageThemeTokens
{
    // Surfaces
    public required BColor Backdrop { get; init; }
    public required BColor Surface { get; init; }
    public required BColor SurfaceElevated { get; init; }
    public required BColor SurfaceDisabled { get; init; }

    // Ambient overlays and scrims
    public required BColor ScrimTop { get; init; }
    public required BColor ScrimBottom { get; init; }
    public required BColor ModalDim { get; init; }

    // Borders
    public required BColor Border { get; init; }
    public required BColor BorderStrong { get; init; }

    // Text
    public required BColor Text { get; init; }
    public required BColor TextMuted { get; init; }
    public required BColor TextDisabled { get; init; }

    // Accent & Selection
    public required BColor Accent { get; init; }
    public required BColor AccentHover { get; init; }
    public required BColor AccentPressed { get; init; }
    public required BColor AccentSoft { get; init; }
    public required BColor OnAccent { get; init; }
    public required BColor AccentText { get; init; }

    // Focus presence (distance-legible outer halo + optional motion-safe scale)
    public required BColor FocusHalo { get; init; }
    public double FocusHaloThickness { get; init; } = 3.5;
    public double FocusHaloOffset { get; init; } = 3.0;
    public double FocusScale { get; init; } = 1.05;

    public double EffectiveFocusScale => ReducedMotion ? 1.0 : Math.Max(1.0, FocusScale);

    // Status
    public required BColor Success { get; init; }
    public required BColor Warning { get; init; }
    public required BColor Danger { get; init; }
    public required BColor Info { get; init; }

    // Geometry & ten-foot spacing
    public double CardRadius { get; init; } = 14;
    public double ControlRadius { get; init; } = 12;
    public double PillRadius { get; init; } = 999;
    public double MinTargetHeight { get; init; } = 56;
    public double DefaultSafeInset { get; init; } = 40;
    public double PeekPadding { get; init; } = 96;

    public double SpacingXs { get; init; } = 6;
    public double SpacingSm { get; init; } = 12;
    public double SpacingMd { get; init; } = 18;
    public double SpacingLg { get; init; } = 24;
    public double SpacingXl { get; init; } = 36;
    public double SpacingXxl { get; init; } = 48;

    // Distance-calibrated typography
    public string FontFamily { get; init; } = BFontStyle.Default.FamilyName;
    public BFontStyle FontHero { get; init; } = BFontStyle.Default with { Size = 44, Weight = BFontWeight.SemiBold };
    public BFontStyle FontTitle { get; init; } = BFontStyle.Default with { Size = 30, Weight = BFontWeight.SemiBold };
    public BFontStyle FontSubtitle { get; init; } = BFontStyle.Default with { Size = 22, Weight = BFontWeight.Medium };
    public BFontStyle FontBody { get; init; } = BFontStyle.Default with { Size = 20 };
    public BFontStyle FontCaption { get; init; } = BFontStyle.Default with { Size = 16 };
    public BFontStyle FontClock { get; init; } = BFontStyle.Default with { Size = 18, Weight = BFontWeight.SemiBold };

    public double TextScale { get; init; } = 1.0;

    public StageThemeTokens WithTextScale(double scale)
    {
        if (!double.IsFinite(scale) || scale <= 0)
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "Text scale must be a positive finite number.");

        double factor = scale / TextScale;
        if (Math.Abs(factor - 1.0) < 1e-9)
            return this;

        BFontStyle Scale(BFontStyle font) => font with { Size = Math.Round(font.Size * factor * 100) / 100 };
        return this with
        {
            TextScale = scale,
            FontHero = Scale(FontHero),
            FontTitle = Scale(FontTitle),
            FontSubtitle = Scale(FontSubtitle),
            FontBody = Scale(FontBody),
            FontCaption = Scale(FontCaption),
            FontClock = Scale(FontClock),
        };
    }

    // Motion & OSD timing
    public bool ReducedMotion { get; init; }
    public TimeSpan IdleConcealDelay { get; init; } = TimeSpan.FromMilliseconds(3500);
    public TimeSpan AnimationDurationFast => ReducedMotion ? TimeSpan.Zero : TimeSpan.FromMilliseconds(120);
    public TimeSpan AnimationDurationNormal => ReducedMotion ? TimeSpan.Zero : TimeSpan.FromMilliseconds(220);

    // Contrast diagnostics
    public double TextOnBackdropContrast => StageContrast.Ratio(Text, Backdrop);
    public double TextOnSurfaceContrast => StageContrast.Ratio(Text, Surface);
    public double TextMutedOnSurfaceContrast => StageContrast.Ratio(TextMuted, Surface);
    public double AccentContrast => StageContrast.Ratio(OnAccent, Accent);
    public double FocusHaloOnBackdropContrast => StageContrast.Ratio(FocusHalo, Backdrop);
    public double FocusHaloOnSurfaceContrast => StageContrast.Ratio(FocusHalo, Surface);

    public bool IsDark { get; init; } = true;
    public bool IsHighContrast { get; init; }
    public string Name { get; init; } = "CinemaDark";

    private StageThemeTokens()
    {
    }

    public static StageThemeTokens Default => CinemaDark;

    /// <summary>
    /// Cinema-dark default palette tuned for dark rooms, OLED/TV viewing distance, and unintrusive video letterboxes.
    /// </summary>
    public static StageThemeTokens CinemaDark { get; } = new()
    {
        Backdrop = BColor.FromArgb(0xFF, 0x0B, 0x0D, 0x12),
        Surface = BColor.FromArgb(0xFF, 0x15, 0x1A, 0x24),
        SurfaceElevated = BColor.FromArgb(0xFF, 0x1F, 0x26, 0x35),
        SurfaceDisabled = BColor.FromArgb(0xFF, 0x18, 0x1D, 0x27),
        ScrimTop = BColor.FromArgb(0xD8, 0x0B, 0x0D, 0x12),
        ScrimBottom = BColor.FromArgb(0xEB, 0x0B, 0x0D, 0x12),
        ModalDim = BColor.FromArgb(0xCC, 0x05, 0x07, 0x0B),
        Border = BColor.FromArgb(0xFF, 0x2C, 0x36, 0x4A),
        BorderStrong = BColor.FromArgb(0xFF, 0x5B, 0x6B, 0x88),
        Text = BColor.FromArgb(0xFF, 0xF4, 0xF7, 0xFC),
        TextMuted = BColor.FromArgb(0xFF, 0xA9, 0xB6, 0xCC),
        TextDisabled = BColor.FromArgb(0xFF, 0x67, 0x73, 0x89),
        Accent = BColor.FromArgb(0xFF, 0x1E, 0x6F, 0xD9),
        AccentHover = BColor.FromArgb(0xFF, 0x35, 0x84, 0xEC),
        AccentPressed = BColor.FromArgb(0xFF, 0x16, 0x57, 0xB0),
        AccentSoft = BColor.FromArgb(0xFF, 0x18, 0x33, 0x58),
        OnAccent = BColor.White,
        AccentText = BColor.FromArgb(0xFF, 0x86, 0xBE, 0xFF),
        FocusHalo = BColor.FromArgb(0xFF, 0x86, 0xBE, 0xFF),
        Success = BColor.FromArgb(0xFF, 0x56, 0xCF, 0x7B),
        Warning = BColor.FromArgb(0xFF, 0xF2, 0xB6, 0x3D),
        Danger = BColor.FromArgb(0xFF, 0xF4, 0x72, 0x7C),
        Info = BColor.FromArgb(0xFF, 0x86, 0xBE, 0xFF),
        IsDark = true,
        IsHighContrast = false,
        Name = "CinemaDark",
    };

    /// <summary>
    /// Daylight / bright-room Stage palette for kiosks, tablets, and sunlit living rooms.
    /// </summary>
    public static StageThemeTokens AmbientLight { get; } = new()
    {
        Backdrop = BColor.FromArgb(0xFF, 0xEC, 0xF0, 0xF6),
        Surface = BColor.FromArgb(0xFF, 0xFA, 0xFC, 0xFF),
        SurfaceElevated = BColor.White,
        SurfaceDisabled = BColor.FromArgb(0xFF, 0xE2, 0xE8, 0xF0),
        ScrimTop = BColor.FromArgb(0xDF, 0xF4, 0xF7, 0xFB),
        ScrimBottom = BColor.FromArgb(0xEE, 0xF4, 0xF7, 0xFB),
        ModalDim = BColor.FromArgb(0x99, 0x0F, 0x17, 0x2A),
        Border = BColor.FromArgb(0xFF, 0xC4, 0xD0, 0xE0),
        BorderStrong = BColor.FromArgb(0xFF, 0x64, 0x74, 0x8B),
        Text = BColor.FromArgb(0xFF, 0x0F, 0x1C, 0x2E),
        TextMuted = BColor.FromArgb(0xFF, 0x47, 0x55, 0x69),
        TextDisabled = BColor.FromArgb(0xFF, 0x8A, 0x97, 0xAA),
        Accent = BColor.FromArgb(0xFF, 0x0B, 0x65, 0xD4),
        AccentHover = BColor.FromArgb(0xFF, 0x09, 0x56, 0xB6),
        AccentPressed = BColor.FromArgb(0xFF, 0x07, 0x45, 0x94),
        AccentSoft = BColor.FromArgb(0xFF, 0xDF, 0xEC, 0xFF),
        OnAccent = BColor.White,
        AccentText = BColor.FromArgb(0xFF, 0x09, 0x56, 0xB6),
        FocusHalo = BColor.FromArgb(0xFF, 0x0B, 0x65, 0xD4),
        Success = BColor.FromArgb(0xFF, 0x0F, 0x7B, 0x2D),
        Warning = BColor.FromArgb(0xFF, 0x8A, 0x56, 0x00),
        Danger = BColor.FromArgb(0xFF, 0xB4, 0x23, 0x1A),
        Info = BColor.FromArgb(0xFF, 0x0B, 0x65, 0xD4),
        IsDark = false,
        IsHighContrast = false,
        Name = "AmbientLight",
    };

    /// <summary>
    /// High-contrast ten-foot palette with opaque scrims and vivid yellow `4px` focus halos.
    /// </summary>
    public static StageThemeTokens HighContrast { get; } = new()
    {
        Backdrop = BColor.Black,
        Surface = BColor.Black,
        SurfaceElevated = BColor.FromArgb(0xFF, 0x10, 0x10, 0x10),
        SurfaceDisabled = BColor.Black,
        ScrimTop = BColor.Black,
        ScrimBottom = BColor.Black,
        ModalDim = BColor.FromArgb(0xE6, 0x00, 0x00, 0x00),
        Border = BColor.White,
        BorderStrong = BColor.White,
        Text = BColor.White,
        TextMuted = BColor.White,
        TextDisabled = BColor.FromArgb(0xFF, 0x9E, 0x9E, 0x9E),
        Accent = BColor.FromArgb(0xFF, 0x00, 0xE5, 0xFF),
        AccentHover = BColor.FromArgb(0xFF, 0x6E, 0xF0, 0xFF),
        AccentPressed = BColor.FromArgb(0xFF, 0x00, 0xB8, 0xD4),
        AccentSoft = BColor.FromArgb(0xFF, 0x00, 0x33, 0x3D),
        OnAccent = BColor.Black,
        AccentText = BColor.FromArgb(0xFF, 0x00, 0xE5, 0xFF),
        FocusHalo = BColor.FromArgb(0xFF, 0xFF, 0xEA, 0x00),
        FocusHaloThickness = 4.5,
        FocusHaloOffset = 4.0,
        FocusScale = 1.0,
        Success = BColor.FromArgb(0xFF, 0x4C, 0xFF, 0x50),
        Warning = BColor.FromArgb(0xFF, 0xFF, 0xEA, 0x00),
        Danger = BColor.FromArgb(0xFF, 0xFF, 0x6E, 0x6E),
        Info = BColor.FromArgb(0xFF, 0x00, 0xE5, 0xFF),
        IsDark = true,
        IsHighContrast = true,
        Name = "HighContrastStage",
    };

    public static StageThemeTokens Select(UiContrastPreference contrast, bool preferLight = false, bool reducedMotion = false)
    {
        StageThemeTokens preset = contrast == UiContrastPreference.More
            ? HighContrast
            : (preferLight ? AmbientLight : CinemaDark);

        return preset with { ReducedMotion = reducedMotion };
    }

    public static StageThemeTokens Select(UiSystemSettings settings, bool preferCinemaDark = true)
    {
        ArgumentNullException.ThrowIfNull(settings);
        bool preferLight = !preferCinemaDark && settings.ColorScheme == UiColorScheme.Light;
        double scale = double.IsFinite(settings.TextScale) && settings.TextScale > 0 ? settings.TextScale : 1.0;
        return Select(settings.ContrastPreference, preferLight, settings.ReducedMotion).WithTextScale(scale);
    }
}
