using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Input.Mouse;
using Broiler.UI.Stage;
using Broiler.UI.Window;

namespace Broiler.UI.Dialog.Stage;

/// <summary>
/// In-stage modal overlay sheet that dims the active stage backdrop instead of breaking out to a desktop OS window,
/// supporting <c>Back</c>/<c>Escape</c> dismissal and ten-foot card geometry.
/// </summary>
public class StageDialog : UiDialog, IStageThemedControl
{
    private BSize _preferredSize = new(760, 480);
    private BColor _surface = StageControlPaint.Theme.SurfaceElevated;
    private BColor _border = StageControlPaint.Theme.BorderStrong;
    private BColor _scrim = StageControlPaint.Theme.ModalDim;
    private BColor _titleColor = StageControlPaint.Theme.Text;
    private BFontStyle _titleFont = StageControlPaint.Theme.FontTitle;
    private BFontStyle _themeTitleFont = StageControlPaint.Theme.FontTitle;
    private double _cornerRadius = StageControlPaint.Theme.CardRadius;
    private double _padding = 28;
    private BRect _cardBounds;

    public StageDialog()
    {
        Chrome = UiWindowChrome.None;
        BreakOutMode = UiWindowBreakOutMode.Manual;
        Focusable = true;
    }

    public BSize PreferredSize
    {
        get => _preferredSize;
        set
        {
            ThrowIfDisposed();
            if (value.Width < 0 || value.Height < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Preferred dialog size must be non-negative.");
            if (_preferredSize == value)
                return;
            _preferredSize = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public BColor Surface
    {
        get => _surface;
        set { _surface = value; Invalidate(UiInvalidationKind.Render); }
    }

    public BColor BorderColor
    {
        get => _border;
        set { _border = value; Invalidate(UiInvalidationKind.Render); }
    }

    public BColor ScrimColor
    {
        get => _scrim;
        set { _scrim = value; Invalidate(UiInvalidationKind.Render); }
    }

    public BRect CardBounds => _cardBounds;

    public bool DismissOnBackdropTap { get; set; } = true;

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _surface = theme.SurfaceElevated;
        _border = theme.BorderStrong;
        _scrim = theme.ModalDim;
        _titleColor = theme.Text;
        _cornerRadius = theme.CardRadius;
        _titleFont = StageThemeFonts.Follow(_titleFont, _themeTitleFont, theme.FontTitle);
        _themeTitleFont = theme.FontTitle;
        Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        BSize outer = new(
            double.IsFinite(availableSize.Width) ? availableSize.Width : _preferredSize.Width + 96,
            double.IsFinite(availableSize.Height) ? availableSize.Height : _preferredSize.Height + 96);

        double cardWidth = Math.Min(Math.Max(280, outer.Width - 64), _preferredSize.Width);
        double cardHeight = Math.Min(Math.Max(200, outer.Height - 64), _preferredSize.Height);
        double headerHeight = string.IsNullOrWhiteSpace(Title) ? 0 : BTextMeasurer.GetLineHeight(_titleFont) + 16;
        BSize contentSize = new(
            Math.Max(0, cardWidth - (_padding * 2)),
            Math.Max(0, cardHeight - (_padding * 2) - headerHeight));

        foreach (UiElement child in Children)
            child.Measure(contentSize);

        return outer;
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        // When Placement was explicitly supplied inside the owner, Bounds already equals that box;
        // when empty, Bounds spans the owner so we center the dialog card over a full-screen scrim.
        bool fullOverlay = Owner is not null && Placement.IsEmpty &&
            finalRect.Width >= _preferredSize.Width + 32 &&
            finalRect.Height >= _preferredSize.Height + 32;

        if (fullOverlay)
        {
            double cardW = Math.Min(finalRect.Width - 64, _preferredSize.Width);
            double cardH = Math.Min(finalRect.Height - 64, _preferredSize.Height);
            _cardBounds = new BRect(
                finalRect.Left + ((finalRect.Width - cardW) * 0.5),
                finalRect.Top + ((finalRect.Height - cardH) * 0.5),
                cardW,
                cardH);
        }
        else
        {
            _cardBounds = finalRect;
        }

        double headerHeight = string.IsNullOrWhiteSpace(Title) ? 0 : BTextMeasurer.GetLineHeight(_titleFont) + 16;
        BRect contentRect = new(
            _cardBounds.Left + _padding,
            _cardBounds.Top + _padding + headerHeight,
            Math.Max(0, _cardBounds.Width - (_padding * 2)),
            Math.Max(0, _cardBounds.Height - (_padding * 2) - headerHeight));

        foreach (UiElement child in Children)
            child.Arrange(contentRect);
    }

    protected override void RenderCore(UiRenderContext context)
    {
        BRect scrimBounds = Owner is not null && !Owner.Bounds.IsEmpty ? Owner.Bounds : Bounds;
        if (IsModal && !scrimBounds.IsEmpty)
            context.RenderList.FillRect(scrimBounds, _scrim);

        StageControlPaint.FillRounded(context.RenderList, _cardBounds, _surface, _cornerRadius);
        StageControlPaint.StrokeRounded(context.RenderList, _cardBounds, _border, _cornerRadius, 1.5);

        if (!string.IsNullOrWhiteSpace(Title))
        {
            double lineHeight = BTextMeasurer.GetLineHeight(_titleFont);
            BRect titleBox = new(
                _cardBounds.Left + _padding,
                _cardBounds.Top + _padding,
                Math.Max(0, _cardBounds.Width - (_padding * 2)),
                lineHeight);
            StageControlPaint.DrawText(context.RenderList, Title, _titleFont, _titleColor, titleBox);
        }

        foreach (UiElement child in Children)
            child.Render(context);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        if (UiNavigationMapper.TryMap(input, out UiNavigationAction action) && action == UiNavigationAction.Back)
        {
            Cancel();
            return true;
        }

        if (DismissOnBackdropTap &&
            input.Kind == UiInputEventKind.PointerButton &&
            input.MouseButton == MouseButton.Left &&
            input.MouseButtonTransition == MouseButtonTransition.Down &&
            !_cardBounds.Contains(input.Position))
        {
            Cancel();
            return true;
        }

        return base.OnInput(input);
    }
}

public sealed class StageDialogFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiDialog);

    public UiElement Create(UiElementFactoryContext context) => new StageDialog();
}
