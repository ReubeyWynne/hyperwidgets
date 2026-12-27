using Hyper;

namespace Site.Pages;

/// <summary>Drop House's hand-drawn Flash scrapbook colours as typed Hyper tokens.</summary>
public static class DropHousePalette
{
    // Colours that only the drawings use. Each one becomes a token, so the SVG holds var(--dh-…) and no hex values.
    private static readonly List<(ColorToken Token, string Value)> Drawn = [];

    private static ColorToken Add(string name, string value)
    {
        var token = new ColorToken(name);
        Drawn.Add((token, value));
        return token;
    }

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

    public static readonly ColorToken FanBlade = Add("dh-fan-blade", "#1d5d66");
    public static readonly ColorToken WindLine = Add("dh-wind-line", "#2c8c9c");
    public static readonly ColorToken Cream = Add("dh-cream", "#f4e7c8");
    public static readonly ColorToken Rivet = Add("dh-rivet", "#f2c94c");
    public static readonly ColorToken Brass = Add("dh-brass", "#e8b948");
    public static readonly ColorToken RampWood = Add("dh-ramp-wood", "#d99a4e");
    public static readonly ColorToken Berry = Add("dh-berry", "#d94635");
    public static readonly ColorToken TiredCap = Add("dh-tired-cap", "#c9b896");
    public static readonly ColorToken BellLit = Add("dh-bell-lit", "#ffe875");
    public static readonly ColorToken Slab = Add("dh-slab", "#a67139");
    public static readonly ColorToken RedDeep = Add("dh-red-deep", "#8d2216");
    public static readonly ColorToken Walnut = Add("dh-walnut", "#8c5b28");
    public static readonly ColorToken Sweat = Add("dh-sweat", "#5bc0eb");
    public static readonly ColorToken Teal = Add("dh-teal", "#2697a8");
    public static readonly ColorToken Glint = Add("dh-glint", "#ffffff");
    public static readonly ColorToken BellShine = Add("dh-bell-shine", "#fff4bd");
    public static readonly ColorToken BurstYellow = Add("dh-burst-yellow", "#ffe46b");
    public static readonly ColorToken FlipperShine = Add("dh-flipper-shine", "#ff9b8e");
    public static readonly ColorToken Bell = Add("dh-bell", "#f2b938");
    public static readonly ColorToken RampShine = Add("dh-ramp-shine", "#ecc07c");
    public static readonly ColorToken Pencil = Add("dh-pencil", "#c7bea8");
    public static readonly ColorToken Clapper = Add("dh-clapper", "#b87a1c");
    public static readonly ColorToken FanFace = Add("dh-fan-face", "#8adce6");
    public static readonly ColorToken ArrowGrey = Add("dh-arrow-grey", "#7d6f5d");
    public static readonly ColorToken Spring = Add("dh-spring", "#4f5659");
    public static readonly ColorToken GoalGreen = Add("dh-goal-green", "#175e2c");
    public static readonly ColorToken MarbleGold = Add("dh-marble-gold", "#f7c93e");
    public static readonly ColorToken MarbleRed = Add("dh-marble-red", "#e04f3e");
    public static readonly ColorToken MarbleRedStripe = Add("dh-marble-red-stripe", "#fff3cf");
    public static readonly ColorToken MarbleBlue = Add("dh-marble-blue", "#2f6fde");
    public static readonly ColorToken MarbleBlueStripe = Add("dh-marble-blue-stripe", "#a9e2ff");
    public static readonly ColorToken MarbleGreen = Add("dh-marble-green", "#2d9e5f");
    public static readonly ColorToken MarbleGreenStripe = Add("dh-marble-green-stripe", "#d6ffd6");
    public static readonly ColorToken MarbleAmber = Add("dh-marble-amber", "#f2a922");
    public static readonly ColorToken MarbleAmberStripe = Add("dh-marble-amber-stripe", "#fff6cc");
    public static readonly ColorToken MarblePurple = Add("dh-marble-purple", "#7c4fd6");
    public static readonly ColorToken MarblePurpleStripe = Add("dh-marble-purple-stripe", "#eedbff");
    public static readonly ColorToken MarblePink = Add("dh-marble-pink", "#e86c9a");
    public static readonly ColorToken MarblePinkStripe = Add("dh-marble-pink-stripe", "#ffe6f0");
    public static readonly ColorToken MarbleTealStripe = Add("dh-marble-teal-stripe", "#e0fbff");
    public static readonly ColorToken MarbleCoal = Add("dh-marble-coal", "#2e2a27");
    public static readonly ColorToken RoomYellow = Add("dh-room-yellow", "#faf0d2");
    public static readonly ColorToken RoomGreen = Add("dh-room-green", "#e9f1e4");
    public static readonly ColorToken RoomBlue = Add("dh-room-blue", "#e6eff4");

    public static ThemeData AddTo(ThemeData theme)
    {
        theme = Base(theme);
        foreach (var (token, value) in Drawn) theme = theme.With(token, value);
        return theme;
    }

    private static ThemeData Base(ThemeData theme) => theme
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
