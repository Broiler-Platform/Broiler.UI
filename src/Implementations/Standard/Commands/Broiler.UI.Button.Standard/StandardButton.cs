using System;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Text;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Standard;

namespace Broiler.UI.Button.Standard;

public sealed class StandardButton : UiButton, IStandardThemedControl
{
    public void ApplyTheme(StandardThemeTokens theme)
    {
        // Follow the theme's body font, including a text-scaled theme, unless the application set its own.
        BFontStyle themeFont = StandardThemeFonts.For(theme, StandardTextStyle.Body);
        BFontStyle followed = StandardThemeFonts.Follow(Font, _themeFont, themeFont);
        _themeFont = themeFont;
        if (followed != Font)
        {
            Font = followed;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
        Background = theme.Surface;
        Foreground = theme.Text;
        BorderColor = theme.Border;
        DisabledForeground = theme.TextDisabled;
        PressedBackground = theme.AccentPressed;
        HoverBackground = theme.AccentHover;
        FocusRing = theme.FocusRing;
        PrimaryBackground = theme.Accent;
        PrimaryForeground = theme.OnAccent;
        SecondaryHoverBackground = theme.StateFill;
        SecondaryPressedBackground = theme.SurfaceDisabled;

        BColor? hoverForeground = HoverLabel(theme);
        if (_secondaryHoverForeground != hoverForeground)
        {
            _secondaryHoverForeground = hoverForeground;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    private bool _isPressed;
    private bool _isHovering;
    private BColor _background = StandardControlPaint.Surface;
    private BColor _foreground = StandardControlPaint.Text;
    private BColor _borderColor = StandardControlPaint.Border;
    private BColor _disabledForeground = StandardControlPaint.TextDisabled;
    private BColor _pressedBackground = StandardControlPaint.AccentPressed;
    private BColor _hoverBackground = StandardControlPaint.AccentHover;
    private BColor _focusRing = StandardControlPaint.Focus;
    private BColor _primaryBackground = StandardControlPaint.Accent;
    private BColor _primaryForeground = BColor.White;
    private BColor _secondaryHoverBackground = StandardControlPaint.StateFill;
    private BColor? _secondaryHoverForeground = HoverLabel(StandardControlPaint.Theme);
    private BColor _secondaryPressedBackground = StandardControlPaint.SurfaceDisabled;
    private BFontStyle _font = StandardControlPaint.Theme.FontBody;
    private BFontStyle _themeFont = StandardControlPaint.Theme.FontBody;
    private double _paddingX = 14;
    private double _paddingY = 7;
    private double _cornerRadius = StandardControlPaint.ControlRadius;
    private Action<BRenderList, BRect, BColor>? _iconPainter;
    private double _iconExtent = 16;

    public BColor Background
    {
        get => _background;
        set
        {
            if (_background == value) return;
            _background = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor Foreground
    {
        get => _foreground;
        set
        {
            if (_foreground == value) return;
            _foreground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor BorderColor
    {
        get => _borderColor;
        set
        {
            if (_borderColor == value) return;
            _borderColor = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor DisabledForeground
    {
        get => _disabledForeground;
        set
        {
            if (_disabledForeground == value) return;
            _disabledForeground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor PressedBackground
    {
        get => _pressedBackground;
        set
        {
            if (_pressedBackground == value) return;
            _pressedBackground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor HoverBackground
    {
        get => _hoverBackground;
        set
        {
            if (_hoverBackground == value) return;
            _hoverBackground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    /// <summary>
    /// The color of the keyboard focus ring, drawn inside the button's fill. Where it does not stand out from the
    /// fill the button draws in its current state (3:1), the ring is drawn in that state's label color instead
    /// (<see cref="StandardControlPaint.FocusRingColor"/>): on a default button's accent fill, and on a hovered
    /// secondary button's state fill, when the palette uses one color for both.
    /// </summary>
    public BColor FocusRing
    {
        get => _focusRing;
        set
        {
            if (_focusRing == value) return;
            _focusRing = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor PrimaryBackground
    {
        get => _primaryBackground;
        set
        {
            if (_primaryBackground == value) return;
            _primaryBackground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor PrimaryForeground
    {
        get => _primaryForeground;
        set
        {
            if (_primaryForeground == value) return;
            _primaryForeground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BColor SecondaryHoverBackground
    {
        get => _secondaryHoverBackground;
        set
        {
            if (_secondaryHoverBackground == value) return;
            _secondaryHoverBackground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    /// <summary>
    /// The color of the label and icon of a hovered secondary button, drawn on
    /// <see cref="SecondaryHoverBackground"/>. Until it is set it is <see cref="Foreground"/>.
    /// <see cref="ApplyTheme"/> sets it to the theme's <see cref="StandardThemeTokens.StateText"/> when that
    /// differs from the theme's text color, and otherwise lets it follow <see cref="Foreground"/> again. A
    /// button that is never themed takes it from the shared palette in the same way, as it takes its fill.
    /// </summary>
    public BColor SecondaryHoverForeground
    {
        get => _secondaryHoverForeground ?? _foreground;
        set
        {
            if (_secondaryHoverForeground == value) return;
            _secondaryHoverForeground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    /// <summary>
    /// The hovered label a theme gives: its state text, or null to follow <see cref="Foreground"/>, the theme's
    /// text color, while the state text is that color.
    /// </summary>
    private static BColor? HoverLabel(StandardThemeTokens theme) => theme.StateText == theme.Text ? null : theme.StateText;

    public BColor SecondaryPressedBackground
    {
        get => _secondaryPressedBackground;
        set
        {
            if (_secondaryPressedBackground == value) return;
            _secondaryPressedBackground = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public BFontStyle Font
    {
        get => _font;
        set
        {
            if (_font == value) return;
            _font = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public double PaddingX
    {
        get => _paddingX;
        set
        {
            if (_paddingX == value) return;
            _paddingX = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public double PaddingY
    {
        get => _paddingY;
        set
        {
            if (_paddingY == value) return;
            _paddingY = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public double CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (_cornerRadius == value) return;
            _cornerRadius = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public StandardCommandDispatcher? CommandDispatcher { get; set; }

    public bool IsPressed => _isPressed;

    /// <summary>
    /// Draws the button's icon into the square box it is given, in the colour the button has
    /// already resolved for its current state - so hover, pressed and disabled recolour the icon
    /// without it knowing anything about them.
    /// </summary>
    /// <remarks>
    /// A delegate rather than an icon type, because Broiler.UI has no opinion about what an icon
    /// is: the toolkit owns where the icon goes and what colour it is, and the application owns
    /// what it looks like. When this is null the control behaves exactly as it did before icons
    /// existed. <see cref="UiButton.Text"/> is still the accessible name when an icon replaces it
    /// on screen, which is what keeps an icon-only bar reachable by screen reader and by name.
    /// </remarks>
    public Action<BRenderList, BRect, BColor>? IconPainter
    {
        get => _iconPainter;
        set
        {
            if (ReferenceEquals(_iconPainter, value)) return;
            _iconPainter = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    /// <summary>The side of the square box <see cref="IconPainter"/> draws into.</summary>
    public double IconExtent
    {
        get => _iconExtent;
        set
        {
            if (_iconExtent == value) return;
            _iconExtent = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        // An icon button is sized by its icon, not by the caption it still carries as its name.
        BSize content = IconPainter is null
            ? BTextMeasurer.Measure(Text, Font).Size
            : new BSize(IconExtent, IconExtent);
        double width = Math.Max(PreferredSize.Width, content.Width + (PaddingX * 2));
        double height = Math.Max(PreferredSize.Height, content.Height + (PaddingY * 2));
        return new BSize(ClampDesired(width, availableSize.Width), ClampDesired(height, availableSize.Height));
    }

    protected override void RenderCore(UiRenderContext context)
    {
        BColor background = ResolveBackground();
        BColor foreground = ResolveForeground();
        BColor border = IsDefault && IsEnabled ? background : BorderColor;
        StandardControlPaint.FillRounded(context.RenderList, Bounds, background, CornerRadius);
        StandardControlPaint.StrokeRounded(context.RenderList, Bounds, border, CornerRadius, 1);

        if (IconPainter is { } painter)
        {
            // The icon replaces the caption rather than joining it: a bar of icon buttons that
            // also drew their text would be neither.
            BRect box = IconBox();
            if (!box.IsEmpty)
                painter(context.RenderList, box, foreground);
        }
        else if (!string.IsNullOrEmpty(Text))
        {
            BSize textSize = BTextMeasurer.Measure(Text, Font).Size;
            double x = Bounds.Left + Math.Max(0, (Bounds.Width - textSize.Width) / 2);
            double y = Bounds.Top + Math.Max(0, (Bounds.Height - textSize.Height) / 2);

            // A label wider than the button it names is cut off at the button's own edge rather
            // than painted out across its neighbours — a button in a resizable dialog can end up
            // narrower than the caption it was sized for.
            context.RenderList.PushClip(Bounds);
            StandardControlPaint.DrawText(context.RenderList, Text, Font, foreground, new BPoint(x, y), context.Host.Scale);
            context.RenderList.PopClip();
        }

        // Only under keyboard navigation: a bar whose buttons ring themselves on click reads as
        // a page of boxes, and the user already knows which one they clicked. The ring is drawn on the
        // fill, so it takes the label's color where the ring's own would not show on it (ADR 0032).
        if (Session?.FocusedElement == this && Session.IsFocusVisible)
            StandardControlPaint.StrokeRounded(context.RenderList, StandardControlPaint.Inset(Bounds, 2), StandardControlPaint.FocusRingColor(FocusRing, background, foreground), Math.Max(0, CornerRadius - 2), 1);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsEnabled)
            return false;

        switch (input.Kind)
        {
            case UiInputEventKind.PointerMove:
                if (_isHovering != Bounds.Contains(input.Position))
                {
                    _isHovering = !_isHovering;
                    Invalidate(UiInvalidationKind.Render);
                }

                return _isPressed;

            case UiInputEventKind.PointerButton:
                return HandlePointerButton(input);

            case UiInputEventKind.KeyboardKey:
                return HandleKeyboard(input);

            default:
                return false;
        }
    }

    protected override bool OnClicking(UiButtonActivationReason reason)
    {
        if (!string.IsNullOrWhiteSpace(CommandName) && CommandDispatcher is not null)
            return CommandDispatcher.TryExecute(CommandName);

        return true;
    }

    private bool HandlePointerButton(UiInputEvent input)
    {
        if (input.MouseButton != MouseButton.Left)
            return false;

        if (input.MouseButtonTransition == MouseButtonTransition.Down)
        {
            Session?.SetFocus(this);
            Session?.CaptureInput(this);
            _isPressed = true;
            _isHovering = true;
            Invalidate(UiInvalidationKind.Render);
            return true;
        }

        if (input.MouseButtonTransition == MouseButtonTransition.Up)
        {
            bool shouldClick = _isPressed && Bounds.Contains(input.Position);
            _isPressed = false;
            _isHovering = Bounds.Contains(input.Position);
            Session?.ReleaseInputCapture(this);
            Invalidate(UiInvalidationKind.Render);
            if (shouldClick)
                Click(UiButtonActivationReason.Pointer);
            return true;
        }

        return false;
    }

    private bool HandleKeyboard(UiInputEvent input)
    {
        if (input.KeyTransition != KeyboardKeyTransition.Down && input.KeyTransition != KeyboardKeyTransition.Up)
            return false;

        bool isEnter = IsKey(input, 0x0D, "Enter");
        bool isSpace = IsKey(input, 0x20, "Space");
        bool isEscape = IsKey(input, 0x1B, "Escape");

        if (input.KeyTransition == KeyboardKeyTransition.Down)
        {
            if (isSpace)
            {
                _isPressed = true;
                Invalidate(UiInvalidationKind.Render);
                return true;
            }

            if (isEnter || (IsDefault && isEnter) || (IsCancel && isEscape))
            {
                Click(UiButtonActivationReason.Keyboard);
                return true;
            }
        }

        if (input.KeyTransition == KeyboardKeyTransition.Up && isSpace)
        {
            bool wasPressed = _isPressed;
            _isPressed = false;
            Invalidate(UiInvalidationKind.Render);
            if (wasPressed)
                Click(UiButtonActivationReason.Keyboard);
            return true;
        }

        return false;
    }

    private BColor ResolveBackground()
    {
        if (!IsEnabled)
            return StandardControlPaint.GetTheme(this).SurfaceDisabled;
        if (IsDefault)
        {
            if (_isPressed)
                return PressedBackground;
            if (_isHovering)
                return HoverBackground;
            return PrimaryBackground;
        }

        if (_isPressed)
            return SecondaryPressedBackground;
        if (_isHovering)
            return SecondaryHoverBackground;
        return Background;
    }

    private BColor ResolveForeground()
    {
        if (!IsEnabled)
            return DisabledForeground;
        if (IsDefault)
            return PrimaryForeground;

        // The label goes with the fill ResolveBackground draws: the hover fill only while not pressed.
        return _isHovering && !_isPressed ? SecondaryHoverForeground : Foreground;
    }

    private static bool IsKey(UiInputEvent input, int nativeKeyCode, string name) =>
        input.NativeKeyCode == nativeKeyCode ||
        string.Equals(input.KeyName, name, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(input.KeyName, "VirtualKey:" + nativeKeyCode.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private static double ClampDesired(double desired, double available) =>
        double.IsInfinity(available) ? desired : Math.Min(desired, Math.Max(0, available));

    /// <summary>
    /// The square the icon is drawn in: centred, and never larger than the control it sits in.
    /// </summary>
    private BRect IconBox()
    {
        double extent = Math.Min(IconExtent, Math.Min(Bounds.Width, Bounds.Height));
        if (!(extent > 0))
            return BRect.Empty;

        return new BRect(
            Bounds.Left + ((Bounds.Width - extent) / 2),
            Bounds.Top + ((Bounds.Height - extent) / 2),
            extent,
            extent);
    }
}
