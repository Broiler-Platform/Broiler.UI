using System;
using System.Linq;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;

namespace Broiler.UI.Edit.Stage;

/// <summary>
/// Ten-foot text field that keeps directional keys free for 2D spatial focus traversal until activated
/// (<c>Enter</c>/click/typing enters <see cref="IsEditing"/> mode; <c>Enter</c> submits, <c>Escape</c> exits edit lock).
/// </summary>
public sealed class StageEdit : UiEdit, IStageThemedControl
{
    private const int VkBack = 0x08;
    private const int VkReturn = 0x0D;
    private const int VkEscape = 0x1B;
    private const int VkEnd = 0x23;
    private const int VkHome = 0x24;
    private const int VkLeft = 0x25;
    private const int VkRight = 0x27;
    private const int VkDelete = 0x2E;

    private BFontStyle _font;
    private BFontStyle _themeFont;
    private bool _isEditing;

    public StageEdit()
    {
        StageThemeTokens theme = StageControlPaint.Theme;
        _themeFont = theme.FontBody;
        _font = _themeFont;
        PreferredSize = new BSize(340, theme.MinTargetHeight);
    }

    public bool IsEditing => _isEditing && IsFocused && IsEnabled;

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

    public void BeginEditing()
    {
        if (!IsEnabled || IsReadOnly)
            return;
        Focus();
        if (!_isEditing)
        {
            _isEditing = true;
            SetCaretIndex(Text.Length);
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public void EndEditing()
    {
        if (!_isEditing)
            return;
        _isEditing = false;
        Invalidate(UiInvalidationKind.Render);
    }

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _font = StageThemeFonts.Follow(_font, _themeFont, theme.FontBody);
        _themeFont = theme.FontBody;
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        double height = Math.Max(PreferredSize.Height, theme.MinTargetHeight);
        return new BSize(
            double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, PreferredSize.Width) : PreferredSize.Width,
            double.IsFinite(availableSize.Height) ? Math.Min(availableSize.Height, height) : height);
    }

    // Editing ends in the first frame after focus has left, also when the edit has scrolled away by then.
    protected override bool RenderWhenOutOfView => _isEditing;

    protected override void RenderCore(UiRenderContext context)
    {
        if (Bounds.IsEmpty)
            return;

        if (!IsFocused && _isEditing)
            _isEditing = false;

        StageThemeTokens theme = StageControlPaint.GetTheme(this);
        bool focused = IsFocused && (Session?.IsFocusVisible ?? true);
        bool editing = IsEditing;

        BColor fill = !IsEnabled ? theme.SurfaceDisabled : (editing ? theme.SurfaceElevated : theme.Surface);
        BColor stroke = editing ? theme.Accent : (focused ? theme.BorderStrong : theme.Border);
        StageControlPaint.FillRounded(context.RenderList, Bounds, fill, theme.ControlRadius);
        StageControlPaint.StrokeRounded(context.RenderList, Bounds, stroke, theme.ControlRadius, editing ? 2.5 : 1.5);

        string shown = IsPassword ? new string('•', Text.Length) : Text;
        bool isPlaceholder = shown.Length == 0 && !string.IsNullOrEmpty(PlaceholderText);
        string rendered = isPlaceholder ? PlaceholderText : shown;
        BColor textColor = !IsEnabled ? theme.TextDisabled : (isPlaceholder ? theme.TextMuted : theme.Text);

        BRect textBox = new(Bounds.Left + 20, Bounds.Top, Math.Max(0, Bounds.Width - 40), Bounds.Height);
        StageControlPaint.DrawText(context.RenderList, rendered, _font, textColor, textBox);

        if (editing && !IsReadOnly)
        {
            string beforeCaret = shown[..Math.Clamp(CaretIndex, 0, shown.Length)];
            double caretX = Math.Min(textBox.Right - 2, textBox.Left + BTextMeasurer.Measure(beforeCaret, _font).Size.Width);
            double lineH = BTextMeasurer.GetLineHeight(_font);
            context.RenderList.FillRect(
                new BRect(caretX, Bounds.Top + ((Bounds.Height - lineH) * 0.5), 2.5, lineH),
                theme.FocusHalo);
        }

        if (focused)
            StageControlPaint.DrawFocusHalo(context.RenderList, Bounds, theme.ControlRadius, theme);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (!IsEnabled)
            return false;

        if (input.Kind == UiInputEventKind.PointerButton &&
            input.MouseButton == MouseButton.Left &&
            input.MouseButtonTransition == MouseButtonTransition.Down &&
            Bounds.Contains(input.Position))
        {
            BeginEditing();
            return true;
        }

        if (input.Kind == UiInputEventKind.TextInput && !string.IsNullOrEmpty(input.Text) && !IsReadOnly)
        {
            _isEditing = true;
            // Filter control characters such as CR/LF/BS arriving through TextInput.
            string clean = string.Concat(input.Text.Where(static ch => !char.IsControl(ch)));
            if (clean.Length > 0)
                ReplaceSelection(clean);
            return true;
        }

        if (input.Kind == UiInputEventKind.KeyboardKey && input.KeyTransition == KeyboardKeyTransition.Down)
        {
            bool isEnter = input.NativeKeyCode == VkReturn || input.KeyName is "Enter" or "Return" or "DPAD_CENTER";
            bool isEscape = input.NativeKeyCode == VkEscape || input.KeyName is "Escape" or "Back" or "BUTTON_B";

            if (!_isEditing)
            {
                if (isEnter)
                {
                    if (IsReadOnly)
                        Submit();
                    else
                        BeginEditing();
                    return true;
                }

                // Leave arrows and Back to StageSpatialNavigator while not actively editing text.
                return false;
            }

            if (isEnter)
            {
                EndEditing();
                Submit();
                return true;
            }

            if (isEscape)
            {
                EndEditing();
                return true;
            }

            bool shift = (input.KeyModifiers & (KeyboardModifierState.Shift | KeyboardModifierState.LeftShift | KeyboardModifierState.RightShift)) != KeyboardModifierState.None;
            if (input.NativeKeyCode == VkLeft || input.KeyName is "Left" or "ArrowLeft")
            {
                MoveCaret(PreviousCaretIndex, shift);
                return true;
            }
            if (input.NativeKeyCode == VkRight || input.KeyName is "Right" or "ArrowRight")
            {
                MoveCaret(NextCaretIndex, shift);
                return true;
            }
            if (input.NativeKeyCode == VkHome || input.KeyName == "Home")
            {
                MoveCaret(0, shift);
                return true;
            }
            if (input.NativeKeyCode == VkEnd || input.KeyName == "End")
            {
                MoveCaret(Text.Length, shift);
                return true;
            }
            if (!IsReadOnly && (input.NativeKeyCode == VkBack || input.KeyName == "Backspace"))
            {
                if (HasSelection)
                    DeleteRange(SelectionStart, SelectionLength);
                else if (CaretIndex > 0)
                    DeleteRange(PreviousCaretIndex, CaretIndex - PreviousCaretIndex);
                return true;
            }
            if (!IsReadOnly && (input.NativeKeyCode == VkDelete || input.KeyName == "Delete"))
            {
                if (HasSelection)
                    DeleteRange(SelectionStart, SelectionLength);
                else if (CaretIndex < Text.Length)
                    DeleteRange(CaretIndex, NextCaretIndex - CaretIndex);
                return true;
            }
        }

        return base.OnInput(input);
    }
}

public sealed class StageEditFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiEdit);

    public UiElement Create(UiElementFactoryContext context) => new StageEdit();
}
