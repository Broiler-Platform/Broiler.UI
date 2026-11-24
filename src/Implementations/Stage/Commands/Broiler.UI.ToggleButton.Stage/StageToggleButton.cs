using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Mouse;
using Broiler.UI.Button;
using Broiler.UI.Stage;

namespace Broiler.UI.ToggleButton.Stage;

/// <summary>
/// Ten-foot toggle pill button with an explicit state indicator badge (for color-independent high-contrast clarity)
/// and distance-legible focus halo.
/// </summary>
public sealed class StageToggleButton : UiToggleButton, IStageThemedControl
{
    private BFontStyle _font;
    private BFontStyle _themeFont;
    private bool _isHovering;
    private bool _isPressed;

    public StageToggleButton()
    {
        StageThemeTokens theme = StageControlPaint.Theme;
        _themeFont = theme.FontBody with { Weight = BFontWeight.SemiBold };
        _font = _themeFont;
        PreferredSize = new BSize(156, theme.MinTargetHeight);
    }

    public BFontStyle Font
    {
        get => _font;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _font = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        BFontStyle next = theme.FontBody with { Weight = BFontWeight.SemiBold };
        _font = StageThemeFonts.Follow(_font, _themeFont, next);
        _themeFont = next;
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        double textW = string.IsNullOrEmpty(Text) ? 0 : BTextMeasurer.Measure(Text, _font).Size.Width;
        double width = Math.Max(PreferredSize.Width, textW + 72);
        double height = Math.Max(PreferredSize.Height, theme.MinTargetHeight);
        return new BSize(
            double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, width) : width,
            double.IsFinite(availableSize.Height) ? Math.Min(availableSize.Height, height) : height);
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        bool focused = IsFocused && (Session?.IsFocusVisible ?? true);
        BRect visual = focused && IsEnabled
            ? StageControlPaint.ScaleAroundCenter(Bounds, theme.EffectiveFocusScale)
            : Bounds;

        bool isOn = ToggleState == UiToggleState.On;
        bool isIndeterminate = ToggleState == UiToggleState.Indeterminate;

        BColor fill = !IsEnabled
            ? theme.SurfaceDisabled
            : isOn
                ? (_isPressed ? theme.AccentPressed : theme.AccentSoft)
                : (_isPressed ? theme.AccentPressed : (_isHovering || focused ? theme.SurfaceElevated : theme.Surface));

        BColor stroke = !IsEnabled
            ? theme.Border
            : isOn || isIndeterminate
                ? theme.AccentText
                : (focused || _isHovering ? theme.BorderStrong : theme.Border);

        BColor fg = !IsEnabled
            ? theme.TextDisabled
            : isOn
                ? theme.AccentText
                : theme.Text;

        StageControlPaint.FillRounded(context.RenderList, visual, fill, theme.PillRadius);
        StageControlPaint.StrokeRounded(context.RenderList, visual, stroke, theme.PillRadius, isOn ? 2.0 : 1.5);

        // Explicit non-color state indicator dot/bar on the left side of the pill.
        BRect indicator = new(visual.Left + 18, visual.Top + ((visual.Height - 12) * 0.5), 12, 12);
        if (isOn)
            StageControlPaint.FillRounded(context.RenderList, indicator, fg, theme.PillRadius);
        else if (isIndeterminate)
            StageControlPaint.FillRounded(context.RenderList, new BRect(indicator.Left, indicator.Top + 4, 12, 4), fg, theme.PillRadius);
        else
            StageControlPaint.StrokeRounded(context.RenderList, indicator, fg, theme.PillRadius, 1.5);

        BRect labelRect = new(indicator.Right + 10, visual.Top, Math.Max(0, visual.Right - indicator.Right - 24), visual.Height);
        StageControlPaint.DrawText(context.RenderList, Text, _font, fg, labelRect);

        if (focused)
            StageControlPaint.DrawFocusHalo(context.RenderList, visual, theme.PillRadius, theme);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsEnabled)
            return false;

        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action) && action == UiNavigationAction.Select)
        {
            Click(UiButtonActivationReason.Keyboard);
            return true;
        }

        if (input.Kind == UiInputEventKind.PointerMove)
        {
            bool inside = Bounds.Contains(input.Position);
            if (_isHovering != inside)
            {
                _isHovering = inside;
                Invalidate(UiInvalidationKind.Render);
            }
            return false;
        }

        if (input.Kind == UiInputEventKind.PointerButton && input.MouseButton == MouseButton.Left)
        {
            if (input.MouseButtonTransition == MouseButtonTransition.Down && Bounds.Contains(input.Position))
            {
                Focus();
                Session?.CaptureInput(this);
                _isPressed = true;
                Invalidate(UiInvalidationKind.Render);
                return true;
            }

            if (input.MouseButtonTransition == MouseButtonTransition.Up && _isPressed)
            {
                _isPressed = false;
                Session?.ReleaseInputCapture(this);
                if (Bounds.Contains(input.Position))
                    Click(UiButtonActivationReason.Pointer);
                else
                    Invalidate(UiInvalidationKind.Render);
                return true;
            }
        }

        return base.OnInput(input);
    }
}

public sealed class StageToggleButtonFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiToggleButton);

    public UiElement Create(UiElementFactoryContext context) => new StageToggleButton();
}
