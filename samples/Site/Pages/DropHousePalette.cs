using Hyper;

namespace Site.Pages;

/// <summary>Drop House's swappable themes as typed Hyper tokens.</summary>
public static class DropHousePalette
{
    // Marbles keep one set of colours in every theme, so these tokens have a value only at the root.
    private static readonly List<(ColorToken Token, string Value)> Marbles = [];

    private static ColorToken Marble(string name, string value)
    {
        var token = new ColorToken(name);
        Marbles.Add((token, value));
        return token;
    }

    public static readonly ColorToken Paper = new("dh-paper");
    public static readonly ColorToken Ink = new("dh-ink");
    public static readonly ColorToken InkSoft = new("dh-ink-soft");
    public static readonly ColorToken Wood = new("dh-wood");
    public static readonly ColorToken WoodDark = new("dh-wood-dark");
    public static readonly ColorToken WoodLight = new("dh-wood-light");
    public static readonly ColorToken WoodHighlight = new("dh-wood-highlight");
    public static readonly ColorToken Tape = new("dh-tape");
    public static readonly ColorToken TapeHover = new("dh-tape-hover");
    public static readonly ColorToken Red = new("dh-red");
    public static readonly ColorToken RedHover = new("dh-red-hover");
    public static readonly ColorToken Yellow = new("dh-yellow");
    public static readonly ColorToken OnYellow = new("dh-on-yellow");
    public static readonly ColorToken Cyan = new("dh-cyan");
    public static readonly ColorToken FanInner = new("dh-fan-inner");
    public static readonly ColorToken FanBlade = new("dh-fan-blade");
    public static readonly ColorToken LedBg = new("dh-led-bg");
    public static readonly ColorToken LedGreen = new("dh-led-green");
    public static readonly ColorToken FlipBg = new("dh-flip-bg");
    public static readonly ColorToken FlipInk = new("dh-flip-ink");
    public static readonly ColorToken FocusBlue = new("dh-focus-blue");
    public static readonly ColorToken CardBg = new("dh-card-bg");
    public static readonly ColorToken ScrapTop = new("dh-scrap-top");
    public static readonly ColorToken ScrapBottom = new("dh-scrap-bottom");
    public static readonly ColorToken OnRed = new("dh-on-red");
    public static readonly ColorToken Room0 = new("dh-room-0");
    public static readonly ColorToken Room1 = new("dh-room-1");
    public static readonly ColorToken Room2 = new("dh-room-2");
    public static readonly ColorToken Room3 = new("dh-room-3");
    public static readonly ColorToken GridCross = new("dh-grid-cross");
    public static readonly ColorToken BurstBg = new("dh-burst-bg");
    public static readonly ColorToken BurstInk = new("dh-burst-ink");
    public static readonly ColorToken BellLit = new("dh-bell-lit");
    public static readonly ColorToken TiredCap = new("dh-tired-cap");
    public static readonly ColorToken PartBase = new("dh-part-base");

    public static readonly ColorToken Glint = Marble("dh-glint", "#ffffff");
    public static readonly ColorToken MarbleRed = Marble("dh-marble-red", "#e04f3e");
    public static readonly ColorToken MarbleRedStripe = Marble("dh-marble-red-stripe", "#fff3cf");
    public static readonly ColorToken MarbleBlue = Marble("dh-marble-blue", "#2f6fde");
    public static readonly ColorToken MarbleBlueStripe = Marble("dh-marble-blue-stripe", "#a9e2ff");
    public static readonly ColorToken MarbleGreen = Marble("dh-marble-green", "#2d9e5f");
    public static readonly ColorToken MarbleGreenStripe = Marble("dh-marble-green-stripe", "#d6ffd6");
    public static readonly ColorToken MarbleAmber = Marble("dh-marble-amber", "#f2a922");
    public static readonly ColorToken MarbleAmberStripe = Marble("dh-marble-amber-stripe", "#fff6cc");
    public static readonly ColorToken MarblePurple = Marble("dh-marble-purple", "#7c4fd6");
    public static readonly ColorToken MarblePurpleStripe = Marble("dh-marble-purple-stripe", "#eedbff");
    public static readonly ColorToken MarblePink = Marble("dh-marble-pink", "#e86c9a");
    public static readonly ColorToken MarblePinkStripe = Marble("dh-marble-pink-stripe", "#ffe6f0");
    public static readonly ColorToken MarbleTeal = Marble("dh-marble-teal", "#2697a8");
    public static readonly ColorToken MarbleTealStripe = Marble("dh-marble-teal-stripe", "#e0fbff");
    public static readonly ColorToken MarbleCoal = Marble("dh-marble-coal", "#2e2a27");
    public static readonly ColorToken MarbleGold = Marble("dh-marble-gold", "#f7c93e");

    public static readonly (string Id, string Label)[] ThemeChoices =
    [
        ("scrapbook", "Scrapbook"),
        ("blueprint", "Blueprint"),
        ("arcade", "Arcade"),
        ("greenhouse", "Greenhouse"),
    ];

    public static ThemeData AddTo(ThemeData theme)
    {
        theme = Base(theme);
        foreach (var (token, value) in Marbles) theme = theme.With(token, value);
        return theme;
    }

    private static ThemeData Base(ThemeData theme) => theme
        .With(Paper, "#f4ebd4")
        .With(Ink, "#1a1612")
        .With(InkSoft, "#43372c")
        .With(Wood, "#c89456")
        .With(WoodDark, "#9e6b34")
        .With(WoodLight, "#e2b87e")
        .With(WoodHighlight, "#ecc07c")
        .With(Tape, "#f5e6ba")
        .With(TapeHover, "#fff5d6")
        .With(Red, "#b83223")
        .With(RedHover, "#9c281b")
        .With(Yellow, "#f4c438")
        .With(OnYellow, "#1a1612")
        .With(Cyan, "#3ca9b8")
        .With(FanInner, "#8adce6")
        .With(FanBlade, "#1d5d66")
        .With(LedBg, "#172318")
        .With(LedGreen, "#7dff6b")
        .With(FlipBg, "#241c16")
        .With(FlipInk, "#f8f0dc")
        .With(FocusBlue, "#145da0")
        .With(CardBg, "#fbf4e4")
        .With(ScrapTop, "#dfbe8e")
        .With(ScrapBottom, "#cda36a")
        .With(OnRed, "#fffaf0")
        .With(Room0, "#fbf4e4")
        .With(Room1, "#e9f1e4")
        .With(Room2, "#faf0d2")
        .With(Room3, "#e6eff4")
        .With(GridCross, "#c7bea8")
        .With(BurstBg, "#ffe46b")
        .With(BurstInk, "#1a1612")
        .With(BellLit, "#ffe875")
        .With(TiredCap, "#c9b896")
        .With(PartBase, "#f4e7c8");

    public static readonly ThemeData Blueprint = ThemeData.Default.Named("dh-blueprint")
        .With(Paper, "#0e2747")
        .With(Ink, "#edf5ff")
        .With(InkSoft, "#b8d4f4")
        .With(Wood, "#1b4578")
        .With(WoodDark, "#13345c")
        .With(WoodLight, "#255994")
        .With(WoodHighlight, "#6ea4de")
        .With(Tape, "#15365e")
        .With(TapeHover, "#1f4a7e")
        .With(Red, "#c9382b")
        .With(RedHover, "#a82d22")
        .With(Yellow, "#ffcb47")
        .With(OnYellow, "#0b1c33")
        .With(Cyan, "#4dd8e6")
        .With(FanInner, "#9ef0f7")
        .With(FanBlade, "#0b3d4a")
        .With(LedBg, "#071629")
        .With(LedGreen, "#6fffe9")
        .With(FlipBg, "#0b1c33")
        .With(FlipInk, "#edf5ff")
        .With(FocusBlue, "#7cc4ff")
        .With(CardBg, "#112b4d")
        .With(ScrapTop, "#1d4678")
        .With(ScrapBottom, "#163761")
        .With(OnRed, "#fff8f5")
        .With(Room0, "#133158")
        .With(Room1, "#163863")
        .With(Room2, "#102c4f")
        .With(Room3, "#1a406e")
        .With(GridCross, "#5c8ec4")
        .With(BurstBg, "#ffcb47")
        .With(BurstInk, "#0b1c33")
        .With(BellLit, "#fff0a6")
        .With(TiredCap, "#4e6785")
        .With(PartBase, "#d8e8fa");

    public static readonly ThemeData Arcade = ThemeData.Default.Named("dh-arcade")
        .With(Paper, "#121024")
        .With(Ink, "#f7f3ff")
        .With(InkSoft, "#c8bfe6")
        .With(Wood, "#2b224a")
        .With(WoodDark, "#1d1736")
        .With(WoodLight, "#382c61")
        .With(WoodHighlight, "#7c6bb8")
        .With(Tape, "#231b3d")
        .With(TapeHover, "#312654")
        .With(Red, "#c41e56")
        .With(RedHover, "#a31746")
        .With(Yellow, "#ffd43b")
        .With(OnYellow, "#140e24")
        .With(Cyan, "#22d3ee")
        .With(FanInner, "#8be9f7")
        .With(FanBlade, "#12394a")
        .With(LedBg, "#0b0917")
        .With(LedGreen, "#4ade80")
        .With(FlipBg, "#18122b")
        .With(FlipInk, "#f7f3ff")
        .With(FocusBlue, "#a78bfa")
        .With(CardBg, "#191430")
        .With(ScrapTop, "#2e2352")
        .With(ScrapBottom, "#221a3d")
        .With(OnRed, "#ffffff")
        .With(Room0, "#1a1633")
        .With(Room1, "#1e183b")
        .With(Room2, "#171a36")
        .With(Room3, "#22193d")
        .With(GridCross, "#645894")
        .With(BurstBg, "#ffd43b")
        .With(BurstInk, "#140e24")
        .With(BellLit, "#fff3a1")
        .With(TiredCap, "#564d75")
        .With(PartBase, "#e8e0ff");

    public static readonly ThemeData Greenhouse = ThemeData.Default.Named("dh-greenhouse")
        .With(Paper, "#e7efe6")
        .With(Ink, "#15281c")
        .With(InkSoft, "#314d3a")
        .With(Wood, "#c48768")
        .With(WoodDark, "#965c40")
        .With(WoodLight, "#dba386")
        .With(WoodHighlight, "#e8bfa5")
        .With(Tape, "#f6f2e7")
        .With(TapeHover, "#fffcf2")
        .With(Red, "#a82d38")
        .With(RedHover, "#8c222c")
        .With(Yellow, "#f0b92b")
        .With(OnYellow, "#15281c")
        .With(Cyan, "#2a8f85")
        .With(FanInner, "#93dbd3")
        .With(FanBlade, "#144f49")
        .With(LedBg, "#13261a")
        .With(LedGreen, "#7ef29b")
        .With(FlipBg, "#1c2e22")
        .With(FlipInk, "#f2f7f0")
        .With(FocusBlue, "#1a6b5c")
        .With(CardBg, "#f8faf5")
        .With(ScrapTop, "#cfa084")
        .With(ScrapBottom, "#bd896b")
        .With(OnRed, "#fffaf5")
        .With(Room0, "#f5f8f2")
        .With(Room1, "#eef5ec")
        .With(Room2, "#f7f3e8")
        .With(Room3, "#eaf3f0")
        .With(GridCross, "#8fa692")
        .With(BurstBg, "#ffe07d")
        .With(BurstInk, "#15281c")
        .With(BellLit, "#fff0a1")
        .With(TiredCap, "#b5aa98")
        .With(PartBase, "#f2ead9");

    public static readonly ThemeData[] Themes = [Blueprint, Arcade, Greenhouse];
}
