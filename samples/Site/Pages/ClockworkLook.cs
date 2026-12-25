using Hyper;
using static Hyper.Length;

namespace Site.Pages;

/// <summary>Clockwork House's brass plates, buttons and panels, as typed styles that Hyper writes into the stylesheet.</summary>
internal static class ClockworkLook
{
    private static Color Hex(string value) => Color.Hex(value);
    private static BorderSide Line(string colour, Length? width = null) => new(Hex(colour), width ?? Px(1));
    private static BoxShadow Drop(string colour, double y, double blur) => new(Hex(colour), y: y, blur: blur);
    private static BoxShadow Glint(string colour, double y = 1) => new(Hex(colour), y: y, inset: true);
    private static Paint Fade(string from, string to) => Paint.Linear(180, new(Hex(from)), new(Hex(to)));
    private static Paint Jewel(string light, string dark) =>
        Paint.Radial(Percent(100), Percent(100), Percent(38), Percent(35), new(Hex(light)), new(Hex(dark)));
    private static ColorStop Speck(string colour) => new(Hex(colour), Percent(60));
    private static Paint Star(double size, double x, double y, string colour = "#dbeafe") =>
        Paint.Radial(Px(size), Px(size), Percent(x), Percent(y), Speck(colour), new(Color.Transparent, Percent(62)));

    // ---------------------------------------------------------------- the night behind the house

    public static readonly StyleClass House = new("cw-look-house", new()
    {
        Background = Paint.Layers(
            Star(1.5, 9, 14), Star(1, 21, 6, "#fef3c7"), Star(1.5, 34, 21), Star(1, 48, 9), Star(1.5, 63, 17, "#fef3c7"),
            Star(1, 77, 5), Star(1.5, 91, 19), Star(1, 14, 33), Star(1, 86, 38, "#fef3c7"),
            Paint.Linear(180, new(Hex("#02040b"), Percent(0)), new(Hex("#050814"), Percent(34)),
                new(Hex("#050814"), Percent(70)), new(Hex("#0a1122"), Percent(100)))),
        Color = Hex("#f3e5c5"),
        FontFamily = "Georgia, 'Palatino Linotype', 'Book Antiqua', serif",
    });

    // ---------------------------------------------------------------- plates inside the house, sized with the world

    public static readonly StyleClass BeamPlate = new("cw-look-beam", new()
    {
        Padding = EdgeInsets.Symmetric(Cqi(0.5), Cqi(0.1)),
        Radius = Cqi(0.15),
        Background = Hex("#100b08d1"),
        Border = Line("#b88b438c", Cqi(0.08)),
        Color = Hex("#ebd9b4"),
        FontSize = Cqi(0.78),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.09),
        Uppercase = true,
        NoWrap = true,
    });

    private static BoxStyle Tag(double size) => new()
    {
        Padding = EdgeInsets.Symmetric(Cqi(0.45), Cqi(0.08)),
        Radius = Cqi(0.15),
        Background = Hex("#120c09e6"),
        Border = Line("#b88b43a6", Cqi(0.08)),
        Color = Hex("#f3e5c5"),
        FontSize = Cqi(size),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.04),
        Tabular = true,
        NoWrap = true,
    };

    private static readonly (string, BoxStyle)[] Hot =
        [("cw-hot", new() { Border = Line("#d9534f", Cqi(0.08)), Color = Hex("#fecaca") })];

    public static readonly StyleClass BrassTag = new("cw-look-tag", Tag(0.72)) { When = Hot };
    public static readonly StyleClass SmallTag = new("cw-look-tag-small", Tag(0.65)) { When = Hot };

    public static readonly StyleClass DeckGrid = new("cw-look-deck", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Justify = Hyper.Justify.Center,
        Padding = EdgeInsets.Symmetric(Cqi(0.68), Cqi(0.42)),
        Radius = Cqi(0.22),
        Background = Hex("#0a0705e0"),
        Border = Line("#b88b436b", Cqi(0.08)),
        MinWidth = Px(0),
    });

    public static readonly StyleClass SeqLabel = new("cw-look-seq", new()
    {
        Color = Hex("#e6d4b0"),
        FontSize = Cqi(0.68),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.05),
        Uppercase = true,
        NoWrap = true,
    });

    private static StyleClass Cell(string name, string light, string dark) => new(name, new()
    {
        Width = Percent(100),
        Radius = Cqi(0.22),
        Shadows = [new BoxShadow(Hex("#000000bf"), y: 1, blur: 2, inset: true)],
    })
    {
        When =
        [
            ("cw-step-on", new() { Background = Jewel(light, dark) }),
            ("cw-step-now", new() { Outline = Line("#f2d28a", Cqi(0.11)) }),
        ],
    };

    public static readonly StyleClass[] Cells =
    [
        Cell("cw-look-chime", "#f7d98b", "#b8741e"),
        Cell("cw-look-tick", "#86dfd0", "#23786d"),
        Cell("cw-look-hum", "#ee9692", "#9b2a2a"),
    ];

    public static readonly StyleClass CatBubble = new("cw-look-bubble", new()
    {
        Padding = EdgeInsets.Symmetric(Cqi(0.52), Cqi(0.14)),
        Radius = Cqi(0.15),
        Background = Hex("#f5ebd3"),
        Border = Line("#9f7533", Cqi(0.08)),
        Color = Hex("#1c140e"),
        FontSize = Cqi(0.78),
        Italic = true,
        Weight = FontWeight.Bold,
        NoWrap = true,
        Shadows = [Drop("#00000073", 4, 10)],
    });

    public static readonly StyleClass Basket = new("cw-look-basket", new()
    {
        Padding = EdgeInsets.Symmetric(Cqi(0.42), Cqi(0.26)),
        Radius = Cqi(0.15),
        Background = Hex("#120c09eb"),
        Border = Line("#b88b43", Cqi(0.08)),
    });

    public static readonly StyleClass BasketTitle = new("cw-look-basket-title", new()
    {
        Color = Hex("#dfc082"),
        FontSize = Cqi(0.64),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.06),
        Uppercase = true,
    });

    public static readonly StyleClass BasketCount = new("cw-look-basket-count", new()
    {
        Color = Hex("#f3e5c5"),
        FontSize = Cqi(0.78),
        Weight = FontWeight.Bold,
        Tabular = true,
    });

    public static readonly StyleClass Etching = new("cw-look-etching", new()
    {
        Padding = EdgeInsets.Symmetric(Cqi(0.55), Cqi(0.14)),
        Radius = Cqi(0.15),
        Background = Hex("#0e0a07e6"),
        Border = Line("#f6d486bf", Cqi(0.08)),
        Color = Hex("#fbe6b0"),
        FontSize = Cqi(0.8),
        Italic = true,
        Weight = FontWeight.Bold,
        NoWrap = true,
    });

    // ---------------------------------------------------------------- the star's glass plate and the guide

    public static readonly StyleClass GlassPlate = new("cw-look-glass", new()
    {
        MaxWidth = FromViewport(296),
        Padding = EdgeInsets.Symmetric(14, 12),
        Radius = 3,
        Background = Hex("#0f0d0b"),
        Border = Line("#b88b43"),
        Color = Hex("#f3e5c5"),
        Shadows = [Drop("#000000bf", 20, 48)],
    });

    public static readonly StyleClass PlateTitle = new("cw-look-title", new()
    {
        FontSize = Rem(0.85),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.05),
        Color = Hex("#f2d28a"),
    });

    public static readonly StyleClass PlateNote = new("cw-look-note", new()
    {
        FontSize = Rem(0.88),
        LineHeight = 1.38,
        Color = Hex("#f5ecda"),
    });

    public static readonly StyleClass PlateEmpty = new("cw-look-empty", new()
    {
        FontSize = Rem(0.82),
        LineHeight = 1.38,
        Color = Hex("#cfc4b0"),
    });

    private static BoxStyle PopBase(string background, string colour, string border) => new()
    {
        Padding = EdgeInsets.Symmetric(12, 6),
        Radius = 2,
        Background = Hex(background),
        Border = Line(border),
        Color = Hex(colour),
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        LetterSpacing = Em(0.04),
        Clickable = true,
    };

    public static readonly StyleClass PopButton = new("cw-look-pop", PopBase("#1b1611", "#f3e5c5", "#a88242"))
    {
        Pressed = new() { Scale = 0.96 },
    };

    public static readonly StyleClass PopPrimary = new("cw-look-pop-primary", PopBase("#d4a24c", "#14100b", "#f2d28a"))
    {
        Pressed = new() { Scale = 0.96 },
    };

    public static readonly StyleClass Guide = new("cw-look-guide", new()
    {
        MaxWidth = FromViewport(460),
        Background = Hex("#110e0b"),
        Color = Hex("#f3e5c5"),
        Border = Line("#b88b43"),
        Radius = 3,
    });

    public static readonly StyleClass GuideBody = new("cw-look-guide-body", new()
    {
        FontSize = Rem(0.875),
        LineHeight = 1.5,
        Color = Hex("#e6dac2"),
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
        Color = Hex("#f3e5c5"),
        FontSize = Rem(0.8125),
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
        Background = Hex("#0e0b089e"),
        Border = Line("#c99b4f6b"),
        BackdropBlur = 10,
        Shadows = [Drop("#0000008c", 6, 18), Glint("#f2d28a38")],
    };

    private static BoxStyle TagRest => Button() with
    {
        Padding = EdgeInsets.Symmetric(12),
        Background = Hex("#100c09eb"),
        Border = Line("#b88b43a6"),
        LetterSpacing = Em(0.05),
    };

    private static readonly BoxStyle TagHover = new() { Background = Hex("#241b13"), Border = Line("#e8c474") };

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
        Background = Hex("#1c1611"),
        Border = Line("#b88b438c"),
        LetterSpacing = Em(0.06),
        NoWrap = true,
    };

    private static readonly BoxStyle RailHover = new() { Background = Hex("#2b2118"), Border = Line("#e8c474") };

    public static readonly StyleClass RailButton = new("cw-look-rail-button", RailRest)
    {
        Hover = RailHover,
        Pressed = new() { Scale = 0.96 },
        When = [("cw-rail-active", new() { Background = Hex("#332515"), Border = Line("#f2d28a"), Color = Hex("#fdf3d4") })],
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
        Color = Hex("#d8c7a6"),
        LetterSpacing = Em(0.01),
    })
    {
        Pressed = new() { Scale = 0.96 },
        When =
        [
            ("cw-rail-active", new()
            {
                Background = Fade("#3a2a16", "#261b0e"),
                Color = Hex("#fdf3d4"),
                Shadows = [new BoxShadow(Hex("#f2d28a8c"), spread: 1, inset: true), Drop("#00000073", 2, 8)],
            }),
        ],
    };

    private static readonly BoxStyle AccentRest = RailRest with
    {
        Background = Hex("#d4a24c"),
        Color = Hex("#14100b"),
        Border = Line("#f2d28a"),
    };

    private static readonly BoxStyle AccentHover = new() { Background = Hex("#e5b864"), Color = Hex("#14100b") };

    /// <summary>The floating pill above the phone's dock.</summary>
    private static readonly BoxStyle Pill = new()
    {
        MinHeight = Px(40),
        Padding = EdgeInsets.Symmetric(14),
        Radius = Radius.Full,
        Background = Hex("#0e0b08c7"),
        Color = Hex("#f2d28a"),
        Border = Line("#f2d28a99"),
        LetterSpacing = Em(0.03),
        BackdropBlur = 8,
        Shadows = [Drop("#00000080", 6, 18)],
    };

    private static readonly BoxStyle PillHover = new() { Background = Hex("#281e12e0"), Color = Hex("#fdf3d4") };

    public static readonly StyleClass RideButton = new("cw-look-ride", AccentRest)
    {
        Hover = AccentHover,
        Pressed = new() { Scale = 0.96 },
        Narrow = Pill,
    };

    public static readonly StyleClass ThumbButton = new("cw-look-thumb", AccentRest)
    {
        Hover = AccentHover,
        Pressed = new() { Scale = 0.96, Background = Hex("#281e12e0") },
        Narrow = Pill,
        NarrowInside = [("cw-overview", new() { Display = BoxDisplay.None })],
    };

    public static readonly StyleClass Thumb = new("cw-look-thumbs", new() { Display = BoxDisplay.None })
    {
        Narrow = new() { Display = BoxDisplay.Flex },
    };

    public static readonly StyleClass TopBar = new("cw-look-top", new()
    {
        Position = BoxPosition.Fixed,
        Top = Px(12),
        Left = Px(14),
        Layer = 20,
    })
    {
        Narrow = new()
        {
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
        Position = BoxPosition.Fixed,
        Bottom = Px(0),
        Left = Px(0),
        Right = Px(0),
        Layer = 20,
        Width = Percent(100),
        MinHeight = Px(0),
        Padding = EdgeInsets.Only(left: 18, top: 9, right: 18, bottom: 10),
        Background = Fade("#16110d", "#0d0a08"),
        BorderTop = Line("#b88b43b8"),
        Shadows = [Drop("#000000a6", -10, 30)],
    })
    {
        Narrow = new()
        {
            Left = Px(10),
            Right = Px(10),
            Bottom = SafeArea("bottom", 12),
            Width = Auto,
            MaxWidth = Px(400),
            Padding = EdgeInsets.All(0),
            Radius = 20,
            Background = Hex("#0e0b08c7"),
            BackdropBlur = 14,
            Border = Line("#c99b4f85"),
            Shadows = [Drop("#000000b3", 12, 34), Glint("#f2d28a33")],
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
        BorderTop = Line("#b88b4338"),
    })
    {
        Narrow = new()
        {
            Padding = EdgeInsets.Only(left: 14, top: 7, right: 14, bottom: 6),
            BorderTop = new BorderSide(Color.Transparent, Px(0)),
            BorderBottom = Line("#b88b4338"),
        },
    };

    public static readonly StyleClass Ticker = new("cw-look-ticker", new()
    {
        MinWidth = Px(0),
        Color = Hex("#e4d5b6"),
        FontSize = Rem(0.8125),
        Italic = true,
        NoWrap = true,
    })
    {
        Narrow = new() { NoWrap = false, LineHeight = 1.3, MinHeight = Em(2.6) },
    };

    public static readonly StyleClass ZoomReadout = new("cw-look-zoom", new()
    {
        Color = Hex("#e8c474"),
        FontSize = Rem(0.8125),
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
            Background = Hex("#0e0b08b3"),
            Border = Line("#c99b4f66"),
            Color = Hex("#efdfba"),
            FontSize = Rem(0.8125),
            Italic = true,
            LetterSpacing = Em(0.02),
            NoWrap = true,
            Opacity = 0,
        },
        NarrowInside = [("cw-overview", new() { Opacity = 1 })],
    };

    public static StyleClass[] All =>
    [
        House, BeamPlate, BrassTag, SmallTag, DeckGrid, SeqLabel, .. Cells, CatBubble, Basket, BasketTitle,
        BasketCount, Etching, GlassPlate, PlateTitle, PlateNote, PlateEmpty, PopButton, PopPrimary, Guide, GuideBody,
        TagButton, PhoneButton, RailButton, SoundButton, PhoneTab, RideButton, ThumbButton, Thumb, TopBar, Rail, RailBody,
        TickerRow, Ticker, ZoomReadout, Hint,
    ];
}
