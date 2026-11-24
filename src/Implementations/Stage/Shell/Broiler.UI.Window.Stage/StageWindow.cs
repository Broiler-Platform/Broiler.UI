using System;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.UI.Stage;

namespace Broiler.UI.Window.Stage;

/// <summary>
/// Chromeless, overscan-aware ten-foot / media root window that keeps owned overlays in-stage
/// and optionally routes unhandled directional / <c>Back</c> keys through a <see cref="StageSpatialNavigator"/>.
/// </summary>
public class StageWindow : UiWindow, IStageThemedControl
{
    private BColor _backdrop = StageControlPaint.Theme.Backdrop;
    private UiViewportInsets _safeInsets = UiViewportInsets.Empty;
    private bool _fillBackdrop = true;
    private UiElement? _content;

    public StageWindow()
    {
        Chrome = UiWindowChrome.None;
        BreakOutMode = UiWindowBreakOutMode.Manual;
    }

    public StageSpatialNavigator? Navigator { get; set; }

    public BColor Backdrop
    {
        get => _backdrop;
        set
        {
            if (_backdrop == value)
                return;
            _backdrop = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public bool FillBackdrop
    {
        get => _fillBackdrop;
        set
        {
            if (_fillBackdrop == value)
                return;
            _fillBackdrop = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    /// <summary>
    /// Additional safe-area / overscan insets combined with any host <see cref="IUiViewportInsetsHost"/> insets.
    /// </summary>
    public UiViewportInsets SafeInsets
    {
        get => _safeInsets;
        set
        {
            if (_safeInsets == value)
                return;
            _safeInsets = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public UiElement? Content
    {
        get => _content;
        set
        {
            ThrowIfDisposed();
            if (ReferenceEquals(_content, value))
                return;

            if (_content is not null)
                RemoveChild(_content);

            _content = value;
            if (_content is not null)
                InsertChild(0, _content);
        }
    }

    public virtual void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        Backdrop = theme.Backdrop;
    }

    protected UiViewportInsets ResolveEffectiveInsets()
    {
        UiViewportInsets hostInsets = Session?.Host is IUiViewportInsetsHost insetsHost
            ? insetsHost.ViewportInsets
            : UiViewportInsets.Empty;

        return new UiViewportInsets(
            Math.Max(hostInsets.Left, _safeInsets.Left),
            Math.Max(hostInsets.Top, _safeInsets.Top),
            Math.Max(hostInsets.Right, _safeInsets.Right),
            Math.Max(hostInsets.Bottom, _safeInsets.Bottom));
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        BSize resolved = new(
            double.IsFinite(availableSize.Width) ? availableSize.Width : 1280,
            double.IsFinite(availableSize.Height) ? availableSize.Height : 720);

        UiViewportInsets insets = ResolveEffectiveInsets();
        BSize safeSize = new(
            Math.Max(0, resolved.Width - insets.Horizontal),
            Math.Max(0, resolved.Height - insets.Vertical));

        foreach (UiElement child in Children)
        {
            if (child is UiWindow owned && ReferenceEquals(owned.Owner, this))
                owned.Measure(resolved);
            else
                child.Measure(safeSize);
        }

        return resolved;
    }

    protected override void ArrangeCore(BRect finalRect)
    {
        BRect safeRect = ResolveEffectiveInsets().Deflate(finalRect);
        foreach (UiElement child in Children)
        {
            if (child is UiWindow owned && ReferenceEquals(owned.Owner, this))
            {
                BRect placement = owned.Placement;
                if (placement.IsEmpty)
                {
                    BSize desired = owned.DesiredSize;
                    double w = desired.Width > 0 ? Math.Min(finalRect.Width, desired.Width) : finalRect.Width;
                    double h = desired.Height > 0 ? Math.Min(finalRect.Height, desired.Height) : finalRect.Height;
                    owned.Arrange(new BRect(
                        finalRect.Left + ((finalRect.Width - w) * 0.5),
                        finalRect.Top + ((finalRect.Height - h) * 0.5),
                        w,
                        h));
                }
                else
                {
                    owned.Arrange(new BRect(
                        finalRect.Left + placement.X,
                        finalRect.Top + placement.Y,
                        placement.Width,
                        placement.Height));
                }
            }
            else
            {
                child.Arrange(safeRect);
            }
        }
    }

    protected override void RenderCore(UiRenderContext context)
    {
        if (_fillBackdrop && !Bounds.IsEmpty)
            context.RenderList.FillRect(Bounds, _backdrop);

        base.RenderCore(context);
    }

    protected override bool OnInput(UiInputEvent input)
    {
        bool handled = base.OnInput(input);
        if (!handled && Navigator is not null)
            return Navigator.RouteInput(input, this);
        return handled;
    }
}

public sealed class StageWindowFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiWindow);

    public UiElement Create(UiElementFactoryContext context) => new StageWindow();
}
