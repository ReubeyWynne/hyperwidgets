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

    // Shape tokens. Each theme sets its own corners, line weights, shadow depth, type face and motion.
    public static readonly LengthToken Round = new("dh-round");
    public static readonly LengthToken RoundBig = new("dh-round-big");
    public static readonly LengthToken Heavy = new("dh-line-heavy");
    public static readonly LengthToken Firm = new("dh-line-firm");
    public static readonly LengthToken Light = new("dh-line-light");
    public static readonly LengthToken Lift = new("dh-lift");
    public static readonly LengthToken Blur = new("dh-blur");
    public static readonly LengthToken Tracking = new("dh-tracking");
    public static readonly FontToken Face = new("dh-font");
    public static readonly ColorToken Shadow = new("dh-shadow");
    public static readonly ColorToken ShadowSoft = new("dh-shadow-soft");
    public static readonly ColorToken Grain = new("dh-grain");
    public static readonly ImageToken Tile = new("dh-tile");
    public static readonly NumberToken PopFrom = new("dh-pop-from");
    public static readonly NumberToken PopTiltFrom = new("dh-pop-tilt-from");
    public static readonly NumberToken PopScale = new("dh-pop-scale");
    public static readonly NumberToken PopTilt = new("dh-pop-tilt");
    public static readonly LengthToken PopRise = new("dh-pop-rise");
    public static readonly DurationToken SnapTime = new("dh-snap-time");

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

    // 96px tiles, URL-encoded for a CSS url(). Each theme draws its own paper.
    private const string TILE_SCRAP = "url(\"data:image/svg+xml,%3Csvg xmlns=%27http://www.w3.org/2000/svg%27 viewBox=%270 0 96 96%27 fill=%27none%27%3E%3Cpath d=%27M24 0V96M48 0V96M72 0V96M0 24H96M0 48H96M0 72H96%27 stroke=%27%23547c9e%27 stroke-opacity=%270.18%27/%3E%3Cpath d=%27M96 0V96M0 96H96M0 0H96M0 0V96%27 stroke=%27%23547c9e%27 stroke-opacity=%270.28%27/%3E%3C/svg%3E\")";
    private const string TILE_BLUE = "url(\"data:image/svg+xml,%3Csvg xmlns=%27http://www.w3.org/2000/svg%27 viewBox=%270 0 96 96%27 fill=%27none%27%3E%3Cpath d=%27M12 0V96M24 0V96M36 0V96M48 0V96M60 0V96M72 0V96M84 0V96M0 12H96M0 24H96M0 36H96M0 48H96M0 60H96M0 72H96M0 84H96%27 stroke=%27%23ffffff%27 stroke-opacity=%270.07%27/%3E%3Cpath d=%27M0 0V96M0 0H96%27 stroke=%27%23ffffff%27 stroke-opacity=%270.26%27 stroke-width=%271.5%27/%3E%3Cpath d=%27M-4 0H4M0 -4V4%27 stroke=%27%23ffffff%27 stroke-opacity=%270.5%27/%3E%3C/svg%3E\")";
    private const string TILE_ARCADE = "url(\"data:image/svg+xml,%3Csvg xmlns=%27http://www.w3.org/2000/svg%27 viewBox=%270 0 96 96%27 fill=%27none%27%3E%3Cpath d=%27M0 0V96M0 0H96%27 stroke=%27%23ff3df5%27 stroke-opacity=%270.22%27/%3E%3Cpath d=%27M48 0V96M0 48H96%27 stroke=%27%2322d3ee%27 stroke-opacity=%270.14%27/%3E%3C/svg%3E\")";
    private const string TILE_GREEN = "url(\"data:image/svg+xml,%3Csvg xmlns=%27http://www.w3.org/2000/svg%27 viewBox=%270 0 96 96%27 fill=%27none%27%3E%3Ccircle cx=%2712%27 cy=%2712%27 r=%271.6%27 fill=%27%232f6b45%27 fill-opacity=%270.22%27/%3E%3Ccircle cx=%2760%27 cy=%2736%27 r=%271.6%27 fill=%27%232f6b45%27 fill-opacity=%270.22%27/%3E%3Ccircle cx=%2736%27 cy=%2780%27 r=%271.6%27 fill=%27%232f6b45%27 fill-opacity=%270.22%27/%3E%3Ccircle cx=%2784%27 cy=%2764%27 r=%271.6%27 fill=%27%232f6b45%27 fill-opacity=%270.22%27/%3E%3C/svg%3E\")";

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
        .With(PartBase, "#f4e7c8")
        .With(Shadow, "#1a1612")
        .With(ShadowSoft, "#1a16123d")
        .With(Grain, "#9e6b3424")
        .With(Round, Length.Px(4))
        .With(RoundBig, Length.Px(6))
        .With(Heavy, Length.Px(3))
        .With(Firm, Length.Px(2.5))
        .With(Light, Length.Px(2))
        .With(Lift, Length.Px(4))
        .With(Blur, Length.Zero)
        .With(Tracking, Length.Zero)
        .With(Face, "'Trebuchet MS', 'Segoe UI', system-ui, sans-serif")
        .With(Tile, TILE_SCRAP)
        .With(PopFrom, 0.35)
        .With(PopTiltFrom, -8)
        .With(PopScale, 1.16)
        .With(PopTilt, 4)
        .With(PopRise, Length.Px(-14))
        .With(SnapTime, TimeSpan.FromMilliseconds(90));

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
        .With(PartBase, "#d8e8fa")
        .With(Shadow, "#0000")
        .With(ShadowSoft, "#0000")
        .With(Grain, "#0000")
        .With(Round, Length.Zero)
        .With(RoundBig, Length.Zero)
        .With(Heavy, Length.Px(2))
        .With(Firm, Length.Px(1.5))
        .With(Light, Length.Px(1))
        .With(Lift, Length.Zero)
        .With(Tracking, Length.Em(0.05))
        .With(Face, "'Cascadia Mono', 'SF Mono', ui-monospace, Menlo, Consolas, 'Liberation Mono', monospace")
        .With(Tile, TILE_BLUE)
        .With(PopFrom, 1)
        .With(PopTiltFrom, 0)
        .With(PopScale, 1)
        .With(PopTilt, 0)
        .With(PopRise, Length.Zero)
        .With(SnapTime, TimeSpan.Zero);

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
        .With(PartBase, "#e8e0ff")
        .With(Shadow, "#ff3df5cc")
        .With(ShadowSoft, "#22d3ee99")
        .With(Grain, "#0000")
        .With(Round, Length.Px(2))
        .With(RoundBig, Length.Px(3))
        .With(Heavy, Length.Px(2))
        .With(Firm, Length.Px(2))
        .With(Light, Length.Px(1.5))
        .With(Lift, Length.Zero)
        .With(Blur, Length.Px(12))
        .With(Tracking, Length.Em(0.08))
        .With(Face, "Verdana, 'DejaVu Sans', system-ui, sans-serif")
        .With(Tile, TILE_ARCADE)
        .With(PopFrom, 0.15)
        .With(PopTiltFrom, -20)
        .With(PopScale, 1.5)
        .With(PopTilt, 12)
        .With(PopRise, Length.Px(-30))
        .With(SnapTime, TimeSpan.FromMilliseconds(50));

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
        .With(PartBase, "#f2ead9")
        .With(Shadow, "#15281c3d")
        .With(ShadowSoft, "#15281c29")
        .With(Grain, "#0000")
        .With(Round, Length.Px(14))
        .With(RoundBig, Length.Px(22))
        .With(Heavy, Length.Px(1.5))
        .With(Firm, Length.Px(1.5))
        .With(Light, Length.Px(1))
        .With(Lift, Length.Px(6))
        .With(Blur, Length.Px(16))
        .With(Tracking, Length.Em(0.01))
        .With(Face, "Georgia, 'Iowan Old Style', 'Palatino Linotype', serif")
        .With(Tile, TILE_GREEN)
        .With(PopFrom, 0.6)
        .With(PopTiltFrom, 0)
        .With(PopScale, 1.06)
        .With(PopTilt, 0)
        .With(PopRise, Length.Px(-24))
        .With(SnapTime, TimeSpan.FromMilliseconds(220));

    public static readonly ThemeData[] Themes = [Blueprint, Arcade, Greenhouse];

    /// <summary>
    /// The page behind the house is an ancestor of every theme scope, so it can't read the theme's tokens.
    /// This writes one rule per theme from the same paper colours, so the colours live in one place.
    /// </summary>
    public static string CanvasCss()
    {
        var rules = new List<string> { "html:has(#dh-house){background-color:var(--dh-paper)}" };
        foreach (var theme in Themes)
            rules.Add($"html:has(#dh-house.hw-t-{theme.Name}){{background-color:{theme.Colors[Paper].Light}}}");
        return string.Join("\n", rules);
    }
}
