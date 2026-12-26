using Hyper;
using static Hyper.Length;
using static Site.Pages.ClockworkPalette;

namespace Site.Pages;

/// <summary>Clockwork House's brass plates, buttons and panels, as typed styles that Hyper writes into the stylesheet.</summary>
internal static class ClockworkLook
{
    /// <summary>A palette colour at a percentage of its strength.</summary>
    private static Color Faded(ColorToken colour, int percent) => Color.Mix(colour, Color.Transparent, percent);
    private static BorderSide Line(Color colour, Length? width = null) => new(colour, width ?? Px(1));
    private static BoxShadow Drop(Color colour, double y, double blur) => new(colour, y: y, blur: blur);
    private static BoxShadow Glint(Color colour, double y = 1) => new(colour, y: y, inset: true);
    private static Paint Fade(Color from, Color to) => Paint.Linear(180, new(from), new(to));
    private static Paint Jewel(Color light, Color dark) =>
        Paint.Radial(Percent(100), Percent(100), Percent(38), Percent(35), new(light), new(dark));
    private static ColorStop Speck(Color colour) => new(colour, Percent(60));
    private static Paint Star(double size, double x, double y, Color? colour = null) =>
        Paint.Radial(Px(size), Px(size), Percent(x), Percent(y), Speck(colour ?? Starlight), new(Color.Transparent, Percent(62)));

    private static BoxStyle Press => new()
    {
        Transitions =
        [
            new(Eased.Background, TimeSpan.FromMilliseconds(140)), new(Eased.BorderColor, TimeSpan.FromMilliseconds(140)),
            new(Eased.Color, TimeSpan.FromMilliseconds(140)), new(Eased.Scale, TimeSpan.FromMilliseconds(140)),
        ],
    };

    // ---------------------------------------------------------------- the night behind the house

    public static readonly StyleClass House = new("cw-look-house", new()
    {
        Background = Paint.Layers(
            Star(1.5, 9, 14), Star(1, 21, 6, Candle), Star(1.5, 34, 21), Star(1, 48, 9), Star(1.5, 63, 17, Candle),
            Star(1, 77, 5), Star(1.5, 91, 19), Star(1, 14, 33), Star(1, 86, 38, Candle),
            Paint.Linear(180, new(Night, Percent(0)), new(Night, Percent(34)),
                new(Night, Percent(70)), new(Dusk, Percent(100)))),
        Color = Parchment,
        FontFamily = "var(--cw-serif)",
    });

    // ---------------------------------------------------------------- plates inside the house, sized with the world

    public static readonly StyleClass BeamPlate = new("cw-look-beam", new()
    {
        Padding = EdgeInsets.Symmetric(Cqi(0.5), Cqi(0.1)),
        Radius = Corner,
        Background = Faded(Soot, 82),
        Border = Line(Faded(Brass, 55), Hairline),
        Color = Parchment,
        FontSize = Cqi(0.78),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.09),
        Uppercase = true,
        NoWrap = true,
    });

    private static BoxStyle Tag(double size) => new()
    {
        Padding = EdgeInsets.Symmetric(Cqi(0.45), Hairline),
        Radius = Corner,
        Background = Faded(Soot, 90),
        Border = Line(Faded(Brass, 65), Hairline),
        Color = Parchment,
        FontSize = Cqi(size),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.04),
        Tabular = true,
        NoWrap = true,
    };

    private static readonly (string, BoxStyle)[] Hot =
        [("cw-hot", new() { Border = Line(Alarm, Hairline), Color = AlarmText })];

    public static readonly StyleClass BrassTag = new("cw-look-tag", Tag(0.72)) { When = Hot };
    public static readonly StyleClass SmallTag = new("cw-look-tag-small", Tag(0.65)) { When = Hot };

    public static readonly StyleClass DeckGrid = new("cw-look-deck", new()
    {
        HitTest = true,
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Justify = Hyper.Justify.Center,
        Padding = EdgeInsets.Symmetric(Cqi(0.68), Cqi(0.42)),
        Radius = CornerWide,
        Background = Faded(Soot, 88),
        Border = Line(Faded(Brass, 42), Hairline),
        MinWidth = Px(0),
    });

    public static readonly StyleClass SeqLabel = new("cw-look-seq", new()
    {
        Color = Linen,
        FontSize = Cqi(0.68),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.05),
        Uppercase = true,
        NoWrap = true,
    });

    private static StyleClass Cell(string name, Color light, Color dark) => new(name, new()
    {
        Width = Percent(100),
        Radius = CornerWide,
        Shadows = [new BoxShadow(Faded(Shade, 75), y: 1, blur: 2, inset: true)],
    })
    {
        When =
        [
            ("cw-step-on", new() { Background = Jewel(light, dark) }),
            ("cw-step-now", new() { Outline = Line(Gold, Cqi(0.11)) }),
        ],
    };

    public static readonly StyleClass[] Cells =
    [
        Cell("cw-look-chime", Topaz, TopazDeep),
        Cell("cw-look-tick", Jade, JadeDeep),
        Cell("cw-look-hum", Ruby, RubyDeep),
    ];

    public static readonly StyleClass CatBubble = new("cw-look-bubble", new()
    {
        Position = BoxPosition.Absolute,
        Top = Cqi(-1.2),
        Left = Percent(50),
        Translate = (Percent(-50), Px(0)),
        Padding = EdgeInsets.Symmetric(Cqi(0.52), Cqi(0.14)),
        Radius = Corner,
        Background = Cream,
        Border = Line(BrassDim, Hairline),
        Color = Loam,
        FontSize = Cqi(0.78),
        Italic = true,
        Weight = FontWeight.Bold,
        NoWrap = true,
        Shadows = [Drop(Faded(Shade, 45), 4, 10)],
    });

    public static readonly StyleClass Basket = new("cw-look-basket", new()
    {
        CentreText = true,
        HitTest = false,
        Padding = EdgeInsets.Symmetric(Cqi(0.42), Cqi(0.26)),
        Radius = Corner,
        Background = Faded(Soot, 92),
        Border = Line(Brass, Hairline),
    });

    public static readonly StyleClass BasketTitle = new("cw-look-basket-title", new()
    {
        Color = Gilt,
        FontSize = Cqi(0.64),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.06),
        Uppercase = true,
    });

    public static readonly StyleClass BasketCount = new("cw-look-basket-count", new()
    {
        Color = Parchment,
        FontSize = Cqi(0.78),
        Weight = FontWeight.Bold,
        Tabular = true,
    });

    public static readonly StyleClass Etching = new("cw-look-etching", new()
    {
        Position = BoxPosition.Absolute,
        Top = Percent(100),
        Left = Percent(50),
        Translate = (Percent(-50), Px(0)),
        Margin = EdgeInsets.Only(top: Cqi(0.15)),
        HitTest = false,
        Padding = EdgeInsets.Symmetric(Cqi(0.55), Cqi(0.14)),
        Radius = Corner,
        Background = Faded(Soot, 90),
        Border = Line(Faded(Gold, 75), Hairline),
        Color = Parchment,
        FontSize = Cqi(0.8),
        Italic = true,
        Weight = FontWeight.Bold,
        NoWrap = true,
    })
    {
        When =
        [
            ("cw-etch-left", new() { Left = Px(0), Translate = (Px(0), Px(0)) }),
            ("cw-etch-right", new() { Left = Auto, Right = Px(0), Translate = (Px(0), Px(0)) }),
        ],
    };

    // ---------------------------------------------------------------- the star's glass plate and the guide

    public static readonly StyleClass GlassPlate = new("cw-look-glass", new()
    {
        HitTest = true,
        MaxWidth = FromViewport(296),
        Padding = EdgeInsets.Symmetric(14, 12),
        Radius = 3,
        Background = Soot,
        Border = Line(Brass),
        Color = Parchment,
        Shadows = [Drop(Faded(Shade, 75), 20, 48)],
    });

    public static readonly StyleClass PlateTitle = new("cw-look-title", new()
    {
        FontSize = Rem(0.85),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.05),
        Color = Gold,
    });

    public static readonly StyleClass PlateNote = new("cw-look-note", new()
    {
        FontSize = Rem(0.88),
        LineHeight = 1.38,
        Color = Cream,
    });

    public static readonly StyleClass PlateEmpty = new("cw-look-empty", new()
    {
        FontSize = Rem(0.82),
        LineHeight = 1.38,
        Color = Linen,
    });

    private static BoxStyle PopBase(Color background, Color colour, Color border) => new()
    {
        Padding = EdgeInsets.Symmetric(12, 6),
        Radius = 2,
        Background = background,
        Border = Line(border),
        Color = colour,
        FontSize = ChromeText,
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.04),
        Clickable = true,
    };

    public static readonly StyleClass PopButton = new("cw-look-pop", PopBase(Walnut, Parchment, Brass))
    {
        Pressed = new() { Scale = 0.96 },
    };

    public static readonly StyleClass PopPrimary = new("cw-look-pop-primary", PopBase(Amber, Ink, Gold))
    {
        Pressed = new() { Scale = 0.96 },
    };

    public static readonly StyleClass Guide = new("cw-look-guide", new()
    {
        MaxWidth = FromViewport(460),
        Background = Soot,
        Color = Parchment,
        Border = Line(Brass),
        Radius = 3,
    });

    public static readonly StyleClass GuideBody = new("cw-look-guide-body", new()
    {
        FontSize = Rem(0.875),
        LineHeight = 1.5,
        Color = Parchment,
    });

    // ---------------------------------------------------------------- the chrome around the house

    private static BoxStyle Button() => new()
    {
        Display = BoxDisplay.InlineFlex,
        Direction = FlexDirection.Row,
        CenterItems = true,
        Justify = Hyper.Justify.Center,
        MinHeight = Px(32),
        Radius = 2,
        Color = Parchment,
        FontSize = ChromeText,
        Weight = FontWeight.Bold,
        LineHeight = 1,
        Clickable = true,
    };

    /// <summary>The round medallions in the top corners of a phone.</summary>
    private static readonly BoxStyle Medallion = new()
    {
        Width = Px(44),
        Height = Px(44),
        MinHeight = Px(44),
        Padding = EdgeInsets.All(0),
        Radius = Radius.Full,
        Background = Faded(Soot, 62),
        Border = Line(Faded(Amber, 42)),
        BackdropBlur = 10,
        Shadows = [Drop(Faded(Shade, 55), 6, 18), Glint(Faded(Gold, 22))],
    };

    private static BoxStyle TagRest => Button() with
    {
        Padding = EdgeInsets.Symmetric(12),
        Background = Faded(Soot, 92),
        Border = Line(Faded(Brass, 65)),
        LetterSpacing = Em(0.05),
    };

    private static readonly BoxStyle TagHover = new() { Background = Loam, Border = Line(Gilt) };

    public static readonly StyleClass TagButton = new("cw-look-corner", TagRest)
    {
        Hover = TagHover,
        Pressed = new() { Scale = 0.96 },
        Narrow = Medallion,
    };

    /// <summary>A corner button that only a phone shows.</summary>
    public static readonly StyleClass PhoneButton = new("cw-look-phone", TagRest with { Display = BoxDisplay.None })
    {
        Hover = TagHover,
        Pressed = new() { Scale = 0.96 },
        Narrow = Medallion with { Display = BoxDisplay.InlineFlex },
    };

    private static BoxStyle RailRest => Button() with
    {
        Padding = EdgeInsets.Symmetric(13),
        Background = Walnut,
        Border = Line(Faded(Brass, 55)),
        LetterSpacing = Em(0.06),
        NoWrap = true,
    };

    private static readonly BoxStyle RailHover = new() { Background = Oak, Border = Line(Gilt) };

    public static readonly StyleClass RailButton = new("cw-look-rail-button", RailRest)
    {
        Hover = RailHover,
        Pressed = new() { Scale = 0.96 },
        When = [("cw-rail-active", new() { Background = Umber, Border = Line(Gold), Color = Cream })],
    };

    /// <summary>The sound switch on a desktop rail. A phone has its own button in the top corner.</summary>
    public static readonly StyleClass SoundButton = new("cw-look-sound", RailRest)
    {
        Hover = RailHover,
        Pressed = new() { Scale = 0.96 },
        Narrow = new() { Display = BoxDisplay.None },
    };

    public static readonly StyleClass PhoneTab = new("cw-look-tab", RailRest with
    {
        MinHeight = Px(42),
        Padding = EdgeInsets.Symmetric(2),
        Border = new BorderSide(Color.Transparent, Px(0)),
        Radius = 15,
        Background = Color.Transparent,
        Color = Linen,
        LetterSpacing = Em(0.01),
    })
    {
        Pressed = new() { Scale = 0.96 },
        When =
        [
            ("cw-rail-active", new()
            {
                Background = Fade(Umber, Loam),
                Color = Cream,
                Shadows = [new BoxShadow(Faded(Gold, 55), spread: 1, inset: true), Drop(Faded(Shade, 45), 2, 8)],
            }),
        ],
        InsideWhen =
        [
            ("cw-overview", "cw-rail-active", new() { Background = Color.Transparent, Shadows = [], Color = Parchment }),
            ("cw-overview", "cw-home", new()
            {
                Background = Fade(Umber, Loam),
                Color = Cream,
                Shadows = [new BoxShadow(Faded(Gold, 55), spread: 1, inset: true), Drop(Faded(Shade, 45), 2, 8)],
            }),
        ],
    };

    private static readonly BoxStyle AccentRest = RailRest with
    {
        Background = Amber,
        Color = Ink,
        Border = Line(Gold),
    };

    private static readonly BoxStyle AccentHover = new() { Background = AmberLit, Color = Ink };

    /// <summary>The floating pill above the phone's dock.</summary>
    private static readonly BoxStyle Pill = new()
    {
        MinHeight = Px(40),
        Padding = EdgeInsets.Symmetric(14),
        Radius = Radius.Full,
        Background = Faded(Soot, 78),
        Color = Gold,
        Border = Line(Faded(Gold, 60)),
        LetterSpacing = Em(0.03),
        BackdropBlur = 8,
        Shadows = [Drop(Faded(Shade, 50), 6, 18)],
    };

    private static readonly BoxStyle PillHover = new() { Background = Faded(Oak, 88), Color = Cream };

    public static readonly StyleClass RideButton = new("cw-look-ride", AccentRest)
    {
        Hover = AccentHover,
        Pressed = new() { Scale = 0.96 },
        Narrow = Pill,
        NarrowWhen = [("cw-away", new() { Display = BoxDisplay.None })],
        NarrowInside = [("cw-overview", new() { Display = Pill.Display })],
    };

    public static readonly StyleClass ThumbButton = new("cw-look-thumb", AccentRest)
    {
        Hover = AccentHover,
        Pressed = new() { Scale = 0.96, Background = Faded(Oak, 88) },
        Narrow = Pill,
        NarrowInside = [("cw-overview", new() { Display = BoxDisplay.None })],
    };

    public static readonly StyleClass Thumb = new("cw-look-thumbs", new() { Display = BoxDisplay.None })
    {
        Narrow = new() { Display = BoxDisplay.Flex },
    };

    public static readonly StyleClass TopBar = new("cw-look-top", new()
    {
        Transitions = [new(Eased.Opacity, TimeSpan.FromMilliseconds(240))],
        Position = BoxPosition.Fixed,
        Top = Px(12),
        Left = Px(14),
        Layer = 20,
    })
    {
        Parts = [(Part.Links, Press)],
        NarrowParts = [(Part.Buttons, new() { HitTest = true }), (Part.Links, new() { HitTest = true })],
        Narrow = new()
        {
            HitTest = false,
            Top = SafeArea("top", 10),
            Left = Px(12),
            Right = Px(12),
            Display = BoxDisplay.Flex,
            Direction = FlexDirection.Row,
            Justify = Hyper.Justify.SpaceBetween,
            CenterItems = true,
        },
        Inside = [("cw-moving", new() { Opacity = 0.32 })],
    };

    public static readonly StyleClass Rail = new("cw-look-dock", new()
    {
        Transitions = [new(Eased.Opacity, TimeSpan.FromMilliseconds(240))],
        Margin = EdgeInsets.Symmetric(Auto, 0),
        Position = BoxPosition.Fixed,
        Bottom = Px(0),
        Left = Px(0),
        Right = Px(0),
        Layer = 20,
        Width = Percent(100),
        MinHeight = Px(0),
        Padding = EdgeInsets.Only(left: 18, top: 9, right: 18, bottom: 10),
        Background = Fade(Ink, Soot),
        BorderTop = Line(Faded(Brass, 72)),
        Shadows = [Drop(Faded(Shade, 65), -10, 30)],
    })
    {
        Parts = [(Part.Buttons, Press), (Part.Children, new() { Margin = EdgeInsets.Symmetric(Auto, 0), Height = Auto, Grow = false })],
        Narrow = new()
        {
            Left = Px(10),
            Right = Px(10),
            Bottom = SafeArea("bottom", 12),
            Width = Auto,
            MaxWidth = Px(400),
            Padding = EdgeInsets.All(0),
            Radius = 20,
            Background = Faded(Soot, 78),
            BackdropBlur = 14,
            Border = Line(Faded(Amber, 52)),
            Shadows = [Drop(Faded(Shade, 70), 12, 34), Glint(Faded(Gold, 20))],
        },
        Inside = [("cw-moving", new() { Opacity = 0.32 })],
    };

    public static readonly StyleClass RailBody = new("cw-look-dock-body", new()
    {
        MaxWidth = Px(960),
        Width = Percent(100),
    })
    {
        Narrow = new()
        {
            MaxWidth = Percent(100),
            Display = BoxDisplay.Flex,
            Direction = FlexDirection.ColumnReverse,
            Gap = Px(0),
        },
    };

    public static readonly StyleClass TickerRow = new("cw-look-ticker-row", new()
    {
        Width = Percent(100),
        Justify = Hyper.Justify.SpaceBetween,
        Padding = EdgeInsets.Only(top: 6),
        BorderTop = Line(Faded(Brass, 22)),
    })
    {
        Narrow = new()
        {
            CenterItems = false,
            Padding = EdgeInsets.Only(left: 14, top: 7, right: 14, bottom: 6),
            BorderTop = new BorderSide(Color.Transparent, Px(0)),
            BorderBottom = Line(Faded(Brass, 22)),
        },
    };

    public static readonly StyleClass Ticker = new("cw-look-ticker", new()
    {
        Grow = true,
        Overflow = BoxOverflow.Hidden,
        Ellipsis = true,
        MinWidth = Px(0),
        Color = Linen,
        FontSize = ChromeText,
        Italic = true,
        NoWrap = true,
    })
    {
        Narrow = new() { NoWrap = false, LineHeight = 1.3, MinHeight = Em(2.6), MaxLines = 2, Ellipsis = false },
    };

    public static readonly StyleClass ZoomReadout = new("cw-look-zoom", new()
    {
        Color = Gilt,
        FontSize = ChromeText,
        Weight = FontWeight.Bold,
        Tabular = true,
        NoWrap = true,
    })
    {
        Narrow = new() { LineHeight = 1.3 },
    };

    public static readonly StyleClass Hint = new("cw-look-hint", new() { Display = BoxDisplay.None })
    {
        Narrow = new()
        {
            Display = BoxDisplay.Block,
            Position = BoxPosition.Fixed,
            Top = SafeArea("top", 10) + Px(54),
            Left = Percent(50),
            Layer = 19,
            Padding = EdgeInsets.Symmetric(14, 6),
            Radius = Radius.Full,
            Background = Faded(Soot, 70),
            Border = Line(Faded(Amber, 40)),
            Color = Parchment,
            FontSize = ChromeText,
            Italic = true,
            LetterSpacing = Em(0.02),
            NoWrap = true,
            Opacity = 0,
            HitTest = false,
            Translate = (Percent(-50), Px(0)),
            Transitions = [new(Eased.Opacity, TimeSpan.FromMilliseconds(360))],
        },
        NarrowInside = [("cw-overview", new() { Opacity = 1 }), ("cw-moving", new() { Opacity = 0 })],
    };

    public static StyleClass[] All =>
    [
        House, BeamPlate, BrassTag, SmallTag, DeckGrid, SeqLabel, .. Cells, CatBubble, Basket, BasketTitle,
        BasketCount, Etching, GlassPlate, PlateTitle, PlateNote, PlateEmpty, PopButton, PopPrimary, Guide, GuideBody,
        TagButton, PhoneButton, RailButton, SoundButton, PhoneTab, RideButton, ThumbButton, Thumb, TopBar, Rail, RailBody,
        TickerRow, Ticker, ZoomReadout, Hint,
    ];
}
