using Hyper;
using static Hyper.Length;
using static Site.Pages.ClockworkPalette;

namespace Site.Pages;

/// <summary>Where Clockwork House's frame, contraptions and phone controls sit, as typed styles.</summary>
internal static class ClockworkLayout
{
    private static Color Faded(ColorToken colour, int percent) => Color.Mix(colour, Color.Transparent, percent);
    private static Transition Ease(Eased property, int milliseconds, Curve? curve = null) =>
        new(property, TimeSpan.FromMilliseconds(milliseconds), curve);

    private static readonly BoxStyle PassThrough = new() { HitTest = false };
    private static readonly Length Full = Percent(100);
    private static readonly Length Screen = ViewportHeight(100);
    private static readonly BoxStyle PhoneFill = new() { Width = Full, Height = Screen, Padding = EdgeInsets.All(0), Overflow = BoxOverflow.Hidden };
    private static readonly BoxStyle Hidden = new() { Display = BoxDisplay.None };
    private static readonly BorderSide NoBorder = new(Color.Transparent, Px(0));

    // ---------------------------------------------------------------- the frame around the house

    public static readonly StyleClass House = new("cw-house", new()
    {
        Position = BoxPosition.Relative, Width = Full, MinHeight = Screen, Overflow = BoxOverflow.Hidden,
        Display = BoxDisplay.Grid, PlaceCentre = true,
    }) { Narrow = PhoneFill };

    public static readonly StyleClass Stage = new("cw-stage", new()
    {
        Position = BoxPosition.Relative, Width = Full, Height = Screen, Padding = EdgeInsets.Only(bottom: 88),
        Display = BoxDisplay.Grid, PlaceCentre = true,
    }) { Narrow = PhoneFill };

    public static readonly StyleClass Frame = new("cw-frame", new()
    {
        Display = BoxDisplay.Grid, PlaceCentre = true, Width = Full,
    }) { Narrow = PhoneFill };

    public static readonly StyleClass Viewer = new("cw-viewer", new()
    {
        Position = BoxPosition.Relative,
        Width = Min(ViewportWidth(100), (ViewportHeight(100) + Px(-88)) * 1.6),
        AspectRatio = 1.6,
    })
    {
        After = new()
        {
            Position = BoxPosition.Absolute, Top = Px(0), Right = Px(0), Bottom = Px(0), Left = Px(0), HitTest = false,
            Background = Paint.Radial(Percent(71), Percent(76), Percent(50), Percent(46),
                new(Color.Transparent, Percent(56)), new(Faded(Shade, 50), Percent(100))),
        },
        Focused = new() { Outline = new(Gilt, Px(2)), OutlineOffset = -2 },
        Narrow = PhoneFill with { MaxWidth = ViewportWidth(100), AspectRatio = null },
        NarrowParts = [(Part.Children, new() { Height = Full, Display = BoxDisplay.Grid, PlaceCentre = true })],
    };

    private static readonly BoxStyle Backdrop = new()
    {
        Position = BoxPosition.Absolute, Left = Px(0), Right = Px(0), Height = Percent(120), HitTest = false,
    };

    private static Paint Speck(double size, double x, double y, ColorToken colour) =>
        Paint.Radial(Px(size), Px(size), Percent(x), Percent(y), new(colour, Percent(60)), new(Color.Transparent, Percent(62)));

    // The night above the roof and the earth below the foundation pan and zoom with the house.
    public static readonly StyleClass World = new("cw-world", new()
    {
        Position = BoxPosition.Relative, Width = Full, AspectRatio = 1.6, SizeContainer = true,
    })
    {
        Before = Backdrop with
        {
            Bottom = Percent(100) + Px(-1),
            Background = Paint.Layers(
                Speck(1.5, 14, 82, Starlight), Speck(1, 33, 58, Candle), Speck(1.5, 52, 71, Starlight),
                Speck(1, 71, 44, Starlight), Speck(1.5, 88, 66, Candle), Speck(1, 22, 31, Starlight),
                Speck(1, 61, 18, Starlight), Speck(1.5, 93, 12, Starlight),
                Paint.Linear(0, new(Night), new(Night))),
        },
        After = Backdrop with
        {
            Top = Percent(100) + Px(-1),
            Background = Paint.Layers(
                Paint.Radial(Percent(48), Percent(22), Percent(50), Percent(12),
                    new(Faded(Ember, 11)), new(Color.Transparent, Percent(72))),
                Paint.RepeatingLinear(177,
                    new(Color.Transparent, Px(0), Cqi(5.2)), new(Faded(Shade, 22), Cqi(5.2), Cqi(5.5)),
                    new(Color.Transparent, Cqi(5.5), Cqi(10.4)), new(Faded(Clay, 7), Cqi(10.4), Cqi(10.7))),
                Paint.Linear(180, new(Night, Percent(0)), new(Night, Percent(5)), new(Ink, Percent(20)),
                    new(Loam, Percent(52)), new(Soot, Percent(100)))),
        },
    };

    public static readonly StyleClass PointLike = new("cw-anchor", new() { Width = Px(1), Height = Px(1), HitTest = false });

    public static readonly StyleClass Overlay = new("cw-overlay", new()
    {
        Top = Px(0), Right = Px(0), Bottom = Px(0), Left = Px(0), Width = Full, Height = Full, HitTest = false,
    });

    public static readonly StyleClass ScreenReaderOnly = new("cw-sr", new()
    {
        Position = BoxPosition.Absolute, Width = Px(1), Height = Px(1), Overflow = BoxOverflow.Hidden, Opacity = 0, HitTest = false,
    });

    // ---------------------------------------------------------------- the rooms and what stands in them

    private static readonly Transition[] PressMotion = [Ease(Eased.Scale, 90, Curve.EaseOut), Ease(Eased.Filter, 140, Curve.EaseOut)];
    private static readonly BoxStyle Bare = new()
    {
        HitTest = true, Background = Color.Transparent, Border = NoBorder, Padding = EdgeInsets.All(0), Clickable = true,
        Transitions = PressMotion,
    };
    private static readonly BoxStyle Ring = new() { Outline = new(Gold, Px(2)), OutlineOffset = 2, Radius = 2 };
    private static readonly BoxStyle Down = new() { Scale = 0.94, Brightness = 1.3 };
    private static readonly BoxStyle Fit = new() { Display = BoxDisplay.Block, Width = Full, Height = Auto };

    // Rooms come before the contraptions in <see cref="All"/>, so a contraption's own style wins over these.
    public static readonly StyleClass Room = new("cw-room", PassThrough)
    {
        Parts = [(Part.Buttons, Bare), (Part.FocusedButtons, Ring), (Part.PressedButtons, Down), (Part.ButtonDrawings, Fit)],
    };

    public static readonly StyleClass RoomBody = new("cw-room-body", new() { Display = BoxDisplay.Block });
    public static readonly StyleClass AtticLabel = new("cw-attic-label", new() { HitTest = false, Layer = 3 });
    public static readonly StyleClass Drawing = new("cw-drawing", new()) { Parts = [(Part.Drawings, Fit)] };
    public static readonly StyleClass Inert = new("cw-inert", PassThrough);

    public static readonly StyleClass Ferns = new("cw-ferns", Fit with
    {
        HitTest = false, Transitions = [Ease(Eased.Filter, 280)],
    })
    {
        Inside = [("cw-blackout", new() { Glow = [new(Faded(Fern, 85), blur: 11)] })],
    };

    public static readonly StyleClass Gauge = new("cw-gauge", PassThrough)
    {
        Parts = [(Part.Drawings, Fit)],
        Inside = [("cw-blackout", new() { Glow = [new(Faded(Gold, 82), blur: 9)] })],
    };

    public static readonly StyleClass VuMeter = new("cw-vu", new())
    {
        Parts = [(Part.Drawings, Fit)],
        Inside = [("cw-blackout", new() { Glow = [new(Faded(Gold, 82), blur: 9)] })],
    };

    public static readonly StyleClass Breaker = new("cw-breaker", new())
    {
        Inside = [("cw-blackout", new() { Glow = [new(Faded(Danger, 90), blur: 12)] })],
    };

    public static readonly StyleClass Cat = new("cw-cat", new() { Transitions = [Ease(Eased.Filter, 280), Ease(Eased.Scale, 90)] })
    {
        Inside = [("cw-blackout", new() { Glow = [new(Faded(AmberLit, 65), blur: 6)] })],
    };

    public static readonly StyleClass TransportRow = new("cw-transport-row", new() { Gap = Cqi(0.65) });
    public static readonly StyleClass TransportColumn = new("cw-transport-col", new() { Gap = Cqi(0.25) });
    public static readonly StyleClass Reel = new("cw-reel", new() { Display = BoxDisplay.Block, Width = Control, Height = Auto });

    public static readonly StyleClass Led = new("cw-led", new()
    {
        Width = Cqi(0.65), Height = Cqi(0.65), Overflow = BoxOverflow.Hidden, Radius = Radius.Full, Background = Steel,
        Border = new(Night, Hairline),
    })
    {
        Parts = [(Part.Children, new() { Width = Full, Height = Full })],
        When =
        [
            ("cw-led-on", new() { Background = Go, Shadows = [new(Faded(Go, 85), blur: 6)] }),
            ("cw-led-cool", new() { Background = Cool, Shadows = [new(Faded(Cool, 85), blur: 6)] }),
        ],
    };

    public static readonly StyleClass DeckRows = new("cw-deck-rows", new() { Width = Full, MinWidth = Px(0), Gap = Cqi(0.38) });

    public static readonly StyleClass SeqRow = new("cw-seq-row", new()
    {
        Width = Full, MinWidth = Px(0), Display = BoxDisplay.Grid, LabelColumn = Cqi(3.15), Columns = 8, Gap = Cqi(0.34),
        CenterItems = true,
    });

    public static readonly StyleClass Step = new("cw-step", new()
    {
        Position = BoxPosition.Relative, AspectRatio = 1, MaxHeight = Cqi(1.55),
        Transitions = [Ease(Eased.Background, 140), Ease(Eased.BorderColor, 140), Ease(Eased.Shadows, 140)],
    })
    {
        TouchAfter = new()
        {
            Position = BoxPosition.Absolute, Top = Cqi(-0.17), Right = Cqi(-0.17), Bottom = Cqi(-0.17), Left = Cqi(-0.17),
        },
    };

    public static readonly StyleClass RainOnGlass = new("cw-rain-layer", new() { HitTest = false, Opacity = 0.58 });

    public static readonly StyleClass Star = new("cw-star", Bare with
    {
        Position = BoxPosition.Relative, Width = Control, Height = Control,
        Transitions = [Ease(Eased.Scale, 90, Curve.EaseOut), Ease(Eased.Filter, 240)],
    })
    {
        Focused = Ring,
        Pressed = Down,
        Parts = [(Part.Drawings, new() { Display = BoxDisplay.Block, Width = Full, Height = Full })],
        When = [("cw-star-scoped", new() { Scale = 1.35, Glow = [new(Faded(Gold, 95), blur: 9)] })],
    };

    public static readonly StyleClass StarDot = new("cw-star-dot", new()
    {
        Position = BoxPosition.Absolute, Right = Cqi(0.22), Top = Cqi(0.22), Width = Cqi(0.38), Height = Cqi(0.38),
        Overflow = BoxOverflow.Hidden, Radius = Radius.Full, Background = Gilt, Border = new(Loam, Hairline),
    });

    public static readonly StyleClass PopInput = new("cw-pop-input", new()
    {
        Width = Full, Background = Soot, Color = Cream, Border = new(BrassDim, Px(1)), Radius = 2,
        Padding = EdgeInsets.Symmetric(8, 6), FontSize = Rem(0.875),
    });

    public static readonly StyleClass Capsule = new("cw-capsule", Bare with
    {
        Width = Control, Transitions = [Ease(Eased.Scale, 150), Ease(Eased.Filter, 140)],
    })
    {
        Hover = new() { Scale = 1.18 },
        Focused = Ring,
        Pressed = Down,
        Parts = [(Part.Drawings, Fit)],
    };

    public static readonly StyleClass Firefly = new("cw-firefly", new()
    {
        Width = Cqi(0.68), Height = Cqi(0.68), Overflow = BoxOverflow.Hidden, Radius = Radius.Full, HitTest = false, Opacity = 0.92,
    })
    {
        Parts = [(Part.Children, new() { Width = Full, Height = Full })],
    };

    public static readonly StyleClass Wash = new("cw-wash", new()
    {
        Position = BoxPosition.Absolute, Top = Px(0), Right = Px(0), Bottom = Px(0), Left = Px(0), Width = Full, Height = Full,
        HitTest = false, Transitions = [Ease(Eased.Background, 340)],
    });

    public static readonly StyleClass Scope = new("cw-scope", new())
    {
        When = [("cw-scope-wet", new() { Saturation = 0.6, Brightness = 0.82 })],
    };

    public static readonly StyleClass Plunger = new("cw-plunger", new() { Width = Percent(82) });

    public static readonly StyleClass TubeSpeed = new("cw-tube-speed", new()
    {
        Display = BoxDisplay.Block, Margin = EdgeInsets.Only(top: Cqi(0.1)), FontSize = Cqi(0.62),
    });

    // ---------------------------------------------------------------- the top bar and the phone dock

    public static readonly StyleClass DesktopOnly = new("cw-desktop-only", new()) { Narrow = Hidden };
    public static readonly StyleClass PhoneIcon = new("cw-mob-icon", Hidden) { Narrow = new() { Display = BoxDisplay.Block } };
    public static readonly StyleClass DesktopTabs = new("cw-rail-tabs-desktop", new() { Gap = Px(6) }) { Narrow = Hidden };

    public static readonly StyleClass PhoneTabs = new("cw-rail-tabs-mobile", Hidden)
    {
        Narrow = new()
        {
            Display = BoxDisplay.Grid, Columns = 5, Gap = Px(2), Width = Full, Padding = EdgeInsets.All(4),
        },
    };

    public static readonly StyleClass TopRight = new("cw-top-right", new())
    {
        Narrow = new() { Display = BoxDisplay.Flex, Direction = FlexDirection.Row, CenterItems = true, Gap = Px(8) },
    };

    public static readonly StyleClass RailControls = new("cw-rail-controls", new())
    {
        Narrow = new() { Position = BoxPosition.Static, Width = Full, Display = BoxDisplay.Block },
    };

    public static readonly StyleClass RideWrap = new("cw-ride-wrap", new())
    {
        Narrow = new() { Position = BoxPosition.Absolute, Right = Px(2), Bottom = Percent(100) + Px(10), Layer = 21 },
    };

    public static readonly StyleClass RideIcon = new("cw-ride-icon", new() { Width = Px(17), Height = Auto });

    public static StyleClass[] All =>
    [
        House, Stage, Frame, Viewer, World, PointLike, Overlay, ScreenReaderOnly, Room, Drawing, Inert, Ferns, Gauge,
        VuMeter, Breaker, Cat, RoomBody, AtticLabel, TransportRow, TransportColumn, Reel, Led, DeckRows, SeqRow, Step, RainOnGlass, Star, StarDot,
        PopInput, Capsule, Firefly, Wash, Scope, Plunger, TubeSpeed, DesktopOnly, PhoneIcon, DesktopTabs, PhoneTabs, TopRight, RailControls, RideWrap, RideIcon,
    ];
}
