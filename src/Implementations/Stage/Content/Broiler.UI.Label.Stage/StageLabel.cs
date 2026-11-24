using System;
using System.Collections.Generic;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.UI.Stage;

namespace Broiler.UI.Label.Stage;

/// <summary>
/// Distance-calibrated Stage label supporting semantic <see cref="StageTextRole"/> typography,
/// single-line ellipsis, and multi-line word wrapping.
/// </summary>
public sealed class StageLabel : UiLabel, IStageThemedControl
{
    private StageTextRole _role = StageTextRole.Body;
    private BFontStyle _themeFont;
    private bool _muted;
    private bool _centerHorizontally;

    public StageLabel()
    {
        StageThemeTokens theme = StageControlPaint.Theme;
        _themeFont = StageThemeFonts.For(theme, _role);
        Font = _themeFont;
        Foreground = theme.Text;
        Trimming = UiTextTrimming.CharacterEllipsis;
        UseMnemonic = false;
    }

    public StageTextRole Role
    {
        get => _role;
        set
        {
            if (_role == value)
                return;
            StageThemeTokens theme = StageControlPaint.GetTheme(this);
            BFontStyle nextFont = StageThemeFonts.For(theme, value);
            Font = StageThemeFonts.Follow(Font, _themeFont, nextFont);
            _themeFont = nextFont;
            _role = value;
            Invalidate(UiInvalidationKind.Measure | UiInvalidationKind.Arrange | UiInvalidationKind.Render);
        }
    }

    public bool IsMuted
    {
        get => _muted;
        set
        {
            if (_muted == value)
                return;
            _muted = value;
            StageThemeTokens theme = StageControlPaint.GetTheme(this);
            Foreground = value ? theme.TextMuted : theme.Text;
        }
    }

    public bool CenterHorizontally
    {
        get => _centerHorizontally;
        set
        {
            if (_centerHorizontally == value)
                return;
            _centerHorizontally = value;
            Invalidate(UiInvalidationKind.Render);
        }
    }

    public void ApplyStageTheme(StageThemeTokens theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        BFontStyle nextFont = StageThemeFonts.For(theme, _role);
        Font = StageThemeFonts.Follow(Font, _themeFont, nextFont);
        _themeFont = nextFont;
        Foreground = _muted ? theme.TextMuted : theme.Text;
    }

    protected override BSize MeasureCore(BSize availableSize)
    {
        string content = DisplayText;
        double lineHeight = BTextMeasurer.GetLineHeight(Font);
        if (string.IsNullOrEmpty(content))
            return new BSize(0, lineHeight);

        if (Wrapping != UiTextWrapping.NoWrap && double.IsFinite(availableSize.Width) && availableSize.Width > 0)
        {
            List<string> lines = WrapLines(content, Font, availableSize.Width);
            double maxW = 0;
            foreach (string line in lines)
                maxW = Math.Max(maxW, BTextMeasurer.Measure(line, Font).Size.Width);
            return new BSize(Math.Min(availableSize.Width, maxW), Math.Max(lineHeight, lines.Count * lineHeight));
        }

        BSize measured = BTextMeasurer.Measure(content, Font).Size;
        double width = double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, measured.Width) : measured.Width;
        return new BSize(width, Math.Max(lineHeight, measured.Height));
    }

    protected override void RenderCore(UiRenderContext context)
    {
        string content = DisplayText;
        if (string.IsNullOrEmpty(content) || Bounds.IsEmpty)
            return;

        if (Wrapping == UiTextWrapping.NoWrap)
        {
            StageControlPaint.DrawText(
                context.RenderList,
                content,
                Font,
                Foreground,
                Bounds,
                _centerHorizontally,
                Trimming != UiTextTrimming.None);
            return;
        }

        double lineHeight = BTextMeasurer.GetLineHeight(Font);
        List<string> lines = WrapLines(content, Font, Bounds.Width);
        int maxLines = Math.Max(1, (int)Math.Floor((Bounds.Height + 2) / Math.Max(1, lineHeight)));
        int count = Math.Min(lines.Count, maxLines);
        for (int i = 0; i < count; i++)
        {
            string line = i == count - 1 && lines.Count > count ? lines[i] + "…" : lines[i];
            BRect lineBox = new(Bounds.Left, Bounds.Top + (i * lineHeight), Bounds.Width, lineHeight);
            StageControlPaint.DrawText(context.RenderList, line, Font, Foreground, lineBox, _centerHorizontally, ellipsis: true);
        }
    }

    private static List<string> WrapLines(string text, BFontStyle font, double maxWidth)
    {
        List<string> lines = [];
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            lines.Add(string.Empty);
            return lines;
        }

        string current = words[0];
        for (int i = 1; i < words.Length; i++)
        {
            string candidate = current + " " + words[i];
            if (BTextMeasurer.Measure(candidate, font).Size.Width <= maxWidth)
            {
                current = candidate;
            }
            else
            {
                lines.Add(current);
                current = words[i];
            }
        }

        lines.Add(current);
        return lines;
    }
}

public sealed class StageLabelFactory : IUiElementFactory
{
    public Type ContractType => typeof(UiLabel);

    public UiElement Create(UiElementFactoryContext context) => new StageLabel();
}
