using Hyper;

namespace Site.Pages;

/// <summary>Drop House's hand-drawn Flash scrapbook colours as typed Hyper tokens.</summary>
public static class DropHousePalette
{
    public static readonly ColorToken Paper = new("dh-paper");
    public static readonly ColorToken Ink = new("dh-ink");
    public static readonly ColorToken InkSoft = new("dh-ink-soft");
    public static readonly ColorToken Wood = new("dh-wood");
    public static readonly ColorToken WoodDark = new("dh-wood-dark");
    public static readonly ColorToken WoodLight = new("dh-wood-light");
    public static readonly ColorToken Tape = new("dh-tape");
    public static readonly ColorToken TapeHover = new("dh-tape-hover");
    public static readonly ColorToken Red = new("dh-red");
    public static readonly ColorToken RedHover = new("dh-red-hover");
    public static readonly ColorToken Yellow = new("dh-yellow");
    public static readonly ColorToken Cyan = new("dh-cyan");
    public static readonly ColorToken LedBg = new("dh-led-bg");
    public static readonly ColorToken LedGreen = new("dh-led-green");
    public static readonly ColorToken FlipBg = new("dh-flip-bg");
    public static readonly ColorToken FlipInk = new("dh-flip-ink");
    public static readonly ColorToken FocusBlue = new("dh-focus-blue");
    public static readonly ColorToken CardBg = new("dh-card-bg");
    public static readonly ColorToken ScrapTop = new("dh-scrap-top");
    public static readonly ColorToken ScrapBottom = new("dh-scrap-bottom");
    public static readonly ColorToken OnRed = new("dh-on-red");

    public static ThemeData AddTo(ThemeData theme) => theme
        .With(Paper, "#f4ebd4")
        .With(Ink, "#1a1612")
        .With(InkSoft, "#43372c")
        .With(Wood, "#c89456")
        .With(WoodDark, "#9e6b34")
        .With(WoodLight, "#e2b87e")
        .With(Tape, "#f5e6ba")
        .With(TapeHover, "#fff5d6")
        .With(Red, "#b83223")
        .With(RedHover, "#9c281b")
        .With(Yellow, "#f4c438")
        .With(Cyan, "#3ca9b8")
        .With(LedBg, "#172318")
        .With(LedGreen, "#7dff6b")
        .With(FlipBg, "#241c16")
        .With(FlipInk, "#f8f0dc")
        .With(FocusBlue, "#145da0")
        .With(CardBg, "#fbf4e4")
        .With(ScrapTop, "#dfbe8e")
        .With(ScrapBottom, "#cda36a")
        .With(OnRed, "#fffaf0");
}
