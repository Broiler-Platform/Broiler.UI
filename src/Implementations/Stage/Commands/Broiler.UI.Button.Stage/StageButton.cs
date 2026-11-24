using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.Button.Stage;

/// <summary>
/// Ten-foot pill/card action button with bold outer focus halo, motion-safe focus zoom, and optional vector icon painter.
/// </summary>
public class StageButton : UiButton, IStageThemedControl
{
    private BFontStyle _font;
    private BFontStyle _themeFont;
    private double _paddingX = 24;
    private double _paddingY = 14;
    private double _cornerRadius = StageControlPaint.Theme.PillRadius;
    private Action<BRenderList, BRect, BColor>? _iconPainter;
    private double _iconExtent = 22;
    private bool _showText = true;
    private bool _isHovering;
    private bool _isPressed;

    public StageButton()
    {
        StageThemeTokens theme = StageControlPaint.Theme;
        _themeFont = theme.FontBody with { Weight = BFontWeight.SemiBold };
        _font = _themeFont;
        PreferredSize = new BSize(136, theme.MinTargetHeight);
    }

    public BFontStyle Font
    {
        get => _font;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_font == value)
                return;
            _font = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public double CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (value < 0 || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Corner radius must be finite and non-negative.");
            _cornerRadius = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public Action<BRenderList, BRect, BColor>? IconPainter
    {
        get => _iconPainter;
        set
        {
            _iconPainter = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public double IconExtent
    {
        get => _iconExtent;
        set
        {
            if (value <= 0 || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Icon extent must be positive and finite.");
            _iconExtent = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    /// <summary>
    /// When <see langword="false"/> and an <see cref="IconPainter"/> is set, renders an icon-only circular/pill button
    /// while preserving <see cref="UiButton.Text"/> as the accessible name.
    /// </summary>
    public bool ShowText
    {
        get => _showText;
        set
        {
            if (_showText == value)
                return;
            _showText = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public virtual void ApplyStageTheme(StageThemeTokens theme)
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
        bool hasIcon = _iconPainter is not null;
        bool hasCaption = (_showText || !hasIcon) && !string.IsNullOrEmpty(Text);

        double contentWidth = 0;
        if (hasIcon)
            contentWidth += _iconExtent;
        if (hasIcon && hasCaption)
            contentWidth += 10;
        if (hasCaption)
            contentWidth += BTextMeasurer.Measure(Text, _font).Size.Width;

        double minHeight = Math.Max(PreferredSize.Height, theme.MinTargetHeight);
        double width = hasCaption
            ? Math.Max(PreferredSize.Width, contentWidth + (_paddingX * 2))
            : Math.Max(minHeight, contentWidth + (_paddingY * 2));
        double height = Math.Max(minHeight, BTextMeasurer.GetLineHeight(_font) + (_paddingY * 2));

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
        BRect visualBounds = focused && IsEnabled
            ? StageControlPaint.ScaleAroundCenter(Bounds, theme.EffectiveFocusScale)
            : Bounds;

        (BColor fill, BColor stroke, BColor fg) = ResolveColors(theme, focused, _isHovering, _isPressed);
        StageControlPaint.FillRounded(context.RenderList, visualBounds, fill, _cornerRadius);
        if (stroke.A > 0)
            StageControlPaint.StrokeRounded(context.RenderList, visualBounds, stroke, _cornerRadius, 1.5);

        DrawButtonContent(context.RenderList, visualBounds, fg);

        if (focused)
            StageControlPaint.DrawFocusHalo(context.RenderList, visualBounds, _cornerRadius, theme);
    }

    protected virtual (BColor Fill, BColor Stroke, BColor Foreground) ResolveColors(
        StageThemeTokens theme,
        bool focused,
        bool hovering,
        bool pressed)
    {
        if (!IsEnabled)
            return (theme.SurfaceDisabled, theme.Border, theme.TextDisabled);

        if (IsDefault)
        {
            BColor fill = pressed ? theme.AccentPressed : (hovering || focused ? theme.AccentHover : theme.Accent);
            return (fill, BColor.Transparent, theme.OnAccent);
        }

        if (pressed)
            return (theme.AccentPressed, theme.AccentHover, theme.OnAccent);

        if (focused || hovering)
            return (theme.SurfaceElevated, theme.BorderStrong, theme.Text);

        return (theme.Surface, theme.Border, theme.Text);
    }

    protected void DrawButtonContent(BRenderList renderList, BRect box, BColor foreground)
    {
        bool hasIcon = _iconPainter is not null;
        bool hasCaption = (_showText || !hasIcon) && !string.IsNullOrEmpty(Text);

        if (hasIcon && !hasCaption)
        {
            BRect iconRect = new(
                box.Left + ((box.Width - _iconExtent) * 0.5),
                box.Top + ((box.Height - _iconExtent) * 0.5),
                _iconExtent,
                _iconExtent);
            _iconPainter!(renderList, iconRect, foreground);
            return;
        }

        if (hasIcon && hasCaption)
        {
            double maxTextW = Math.Max(0, box.Width - (_paddingX * 2) - _iconExtent - 10);
            string fitted = StageControlPaint.FitTextWithEllipsis(Text, _font, maxTextW);
            double textW = BTextMeasurer.Measure(fitted, _font).Size.Width;
            double totalW = _iconExtent + 10 + textW;
            double startX = box.Left + Math.Max(12, (box.Width - totalW) * 0.5);

            BRect iconRect = new(startX, box.Top + ((box.Height - _iconExtent) * 0.5), _iconExtent, _iconExtent);
            _iconPainter!(renderList, iconRect, foreground);

            BRect textRect = new(iconRect.Right + 10, box.Top, Math.Max(0, box.Right - iconRect.Right - 16), box.Height);
            StageControlPaint.DrawText(renderList, fitted, _font, foreground, textRect, centerHorizontally: false, ellipsis: false);
            return;
        }

        if (hasCaption)
        {
            BRect inner = new(
                box.Left + 14,
                box.Top,
                Math.Max(0, box.Width - 28),
                box.Height);
            StageControlPaint.DrawText(renderList, Text, _font, foreground, inner, centerHorizontally: true, ellipsis: true);
        }
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsEnabled)
            return false;

        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action) && action == UiNavigationAction.Select)
        {
            _isPressed = true;
            Click(UiButtonActivationReason.Keyboard);
            _isPressed = false;
            return true;
        }

        if (input.Kind == UiInputEventKind.KeyboardKey && input.KeyTransition == KeyboardKeyTransition.Up)
        {
            if (_isPressed)
            {
                _isPressed = false;
                Invalidate(UiInvalidationKind.Render);
            }
            return false;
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
                bool inside = Bounds.Contains(input.Position);
                Invalidate(UiInvalidationKind.Render);
                if (inside)
                    Click(UiButtonActivationReason.Pointer);
                return true;
            }
        }

        return base.OnInput(input);
    }
}

public sealed class StageButtonFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiButton);

    public UiElement Create(UiElementFactoryContext context) => new StageButton();
}
