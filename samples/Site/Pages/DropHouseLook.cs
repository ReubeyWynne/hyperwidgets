using Hyper;
using static Hyper.Length;
using static Site.Pages.DropHousePalette;

namespace Site.Pages;

/// <summary>Drop House's cream graph paper, timber beams, masking tape and chunky ink buttons as typed Hyper styles.</summary>
internal static class DropHouseLook
{
    private static Length LiftLength => Lift;
    private static BorderSide Line(Color colour, Length width) => new(colour, width);
    private static BorderSide Line(Color colour, double px = 2.5) => new(colour, px switch { >= 3 => Heavy, >= 2.5 => Firm, _ => Light });

    // The offset scales with the theme's lift and the blur comes from the theme, so one theme sets a hard print shadow,
    // another a neon glow and another a soft blur.
    private static BoxShadow Hard(double y, double x = 0) => new(Shadow, LiftLength * (x / 4), LiftLength * (y / 4), (Length)Blur);
    private static BoxShadow Soft(double x, double y) => new(ShadowSoft, LiftLength * (x / 4), LiftLength * (y / 4), (Length)Blur);
    private static (Length, Length) Press(double y) => (Px(0), LiftLength * (y / 4));
    private static BoxStyle FocusRing => new() { Outline = Line(FocusBlue, 3), OutlineOffset = 2 };

    public static readonly StyleClass House = new("dh-house", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        CenterItems = true,
        Width = Percent(100),
        Height = Length.Auto,
        MinHeight = ViewportHeight(100),
        Padding = EdgeInsets.Only(bottom: 48),
        Color = Ink,
        Background = Paint.Layers(Paint.Image(Tile, Px(96), Px(96)), Paper),
        FontFamily = Face.Var,
        LetterSpacing = Tracking,
    });

    public static readonly StyleClass Column = new("dh-column", new()
    {
        Width = Min(Percent(100), Px(430)),
        Padding = EdgeInsets.Only(left: 10, top: 12, right: 10),
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Gap = Px(10),
    });

    public static readonly StyleClass ScreenReaderOnly = new("dh-sr", new()
    {
        Position = BoxPosition.Absolute,
        Width = Px(1),
        Height = Px(1),
        Overflow = BoxOverflow.Hidden,
        Opacity = 0,
        HitTest = false,
    });

    // ---------------------------------------------------------------- Top timber header beam

    public static readonly StyleClass Beam = new("dh-beam", new()
    {
        Background = Paint.Layers(
            Paint.RepeatingLinear(90,
                new(Grain, Px(0), Px(18)),
                new(Color.Transparent, Px(18), Px(46))),
            Wood),
        Border = Line(Ink, 3),
        Radius = RoundBig,
        Shadows = [Hard(4)],
        Padding = EdgeInsets.All(10),
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Gap = Px(8),
    });

    public static readonly StyleClass BackLink = new("dh-back", new()
    {
        Display = BoxDisplay.InlineFlex,
        CenterItems = true,
        Justify = Justify.Center,
        MinHeight = Px(36),
        Padding = EdgeInsets.Symmetric(horizontal: 8, vertical: 4),
        FontSize = Rem(0.8125),
        Weight = FontWeight.W700,
        Color = Ink,
        Background = Tape,
        Border = Line(Ink, 2.5),
        Radius = Round,
        Shadows = [Hard(2)],
        NoWrap = true,
    })
    {
        Hover = new() { Background = TapeHover },
        Pressed = new() { Translate = Press(2), Shadows = [Hard(0)] },
        Focused = FocusRing,
    };

    public static readonly StyleClass Title = new("dh-title", new()
    {
        FontSize = Rem(1.18),
        LineHeight = 1.1,
        Weight = FontWeight.Bold,
        Color = Ink,
        NoWrap = true,
    });

    public static readonly StyleClass Odometer = new("dh-odometer", new()
    {
        Display = BoxDisplay.InlineFlex,
        CenterItems = true,
        Gap = Px(4),
        Padding = EdgeInsets.Symmetric(horizontal: 8, vertical: 4),
        Background = LedBg,
        Border = Line(Ink, 2.5),
        Radius = Round,
        Color = LedGreen,
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        Tabular = true,
        LetterSpacing = Em(0.04),
        LineHeight = 1.2,
    });

    public static readonly StyleClass FlipStat = new("dh-flip", new()
    {
        Display = BoxDisplay.InlineFlex,
        CenterItems = true,
        Gap = Px(4),
        Padding = EdgeInsets.Symmetric(horizontal: 8, vertical: 4),
        Background = FlipBg,
        Border = Line(Ink, 2.5),
        Radius = Round,
        Color = FlipInk,
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        Tabular = true,
        LineHeight = 1.2,
    });

    public static readonly StyleClass WoodBtn = new("dh-wood-btn", new()
    {
        Display = BoxDisplay.InlineFlex,
        CenterItems = true,
        Justify = Justify.Center,
        Gap = Px(5),
        MinHeight = Px(36),
        Padding = EdgeInsets.Symmetric(horizontal: 10, vertical: 4),
        Background = Tape,
        Color = Ink,
        Border = Line(Ink, 2.5),
        Radius = Round,
        Shadows = [Hard(2)],
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        Clickable = true,
        NoWrap = true,
    })
    {
        Hover = new() { Background = TapeHover },
        Pressed = new() { Translate = Press(2), Shadows = [Hard(0)] },
        Focused = FocusRing,
        When = [("dh-on", new() { Background = Yellow, Color = OnYellow })],
    };

    public static readonly StyleClass ThemeBtn = new("dh-theme-btn", new()
    {
        Display = BoxDisplay.InlineFlex,
        CenterItems = true,
        Justify = Justify.Center,
        MinHeight = Px(30),
        Padding = EdgeInsets.Symmetric(horizontal: 6, vertical: 3),
        Background = Tape,
        Color = Ink,
        Border = Line(Ink, 2),
        Radius = Round,
        Shadows = [Hard(2)],
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        Clickable = true,
        NoWrap = true,
    })
    {
        Hover = new() { Background = TapeHover },
        Pressed = new() { Translate = Press(2), Shadows = [Hard(0)] },
        Focused = FocusRing,
        When = [("dh-on", new() { Background = Yellow, Color = OnYellow })],
    };

    public static readonly StyleClass DangerBtn = new("dh-danger-btn", new()
    {
        Background = Red,
        Color = OnRed,
    })
    {
        Hover = new() { Background = RedHover },
    };

    // ---------------------------------------------------------------- Floor stack & SVG overlays

    public static readonly StyleClass Floors = new("dh-floors", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Gap = Px(10),
        Width = Percent(100),
    });

    public static readonly StyleClass Floor = new("dh-floor", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Width = Percent(100),
        Position = BoxPosition.Relative,
    });

    public static readonly StyleClass FloorFrame = new("dh-floor-frame", new()
    {
        Position = BoxPosition.Relative,
        Border = Line(Ink, 3),
        Radius = RoundBig,
        Background = CardBg,
        Shadows = [Soft(4, 4)],
        Overflow = BoxOverflow.Hidden,
    });

    public static readonly StyleClass FloorHeader = new("dh-floor-header", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Row,
        CenterItems = true,
        Justify = Justify.SpaceBetween,
        Gap = Px(8),
        Padding = EdgeInsets.Symmetric(horizontal: 10, vertical: 6),
        Background = WoodLight,
        BorderBottom = Line(Ink, 2.5),
    });

    public static readonly StyleClass TapeTag = new("dh-tape-tag", new()
    {
        Display = BoxDisplay.InlineFlex,
        CenterItems = true,
        Padding = EdgeInsets.Symmetric(horizontal: 8, vertical: 2),
        Background = Tape,
        Border = Line(Ink, 2),
        Color = Ink,
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        LineHeight = 1.25,
        Shadows = [Soft(1, 2)],
    })
    {
        When = [("dh-mine", new() { Background = Yellow, Color = OnYellow })],
    };

    public static readonly StyleClass JamChip = new("dh-jam-chip", new()
    {
        Display = BoxDisplay.InlineFlex,
        CenterItems = true,
        Padding = EdgeInsets.Symmetric(horizontal: 7, vertical: 2),
        Background = Red,
        Color = OnRed,
        Border = Line(Ink, 2),
        Radius = Round,
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        Tabular = true,
    });

    public static readonly StyleClass FixBtn = new("dh-fix-btn", new()
    {
        MinHeight = Px(32),
        Padding = EdgeInsets.Symmetric(horizontal: 9, vertical: 3),
        Background = Red,
        Color = OnRed,
        Border = Line(Ink, 2),
        Radius = Round,
        Shadows = [Hard(2)],
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        Clickable = true,
        NoWrap = true,
    })
    {
        Hover = new() { Background = RedHover },
        Focused = FocusRing,
    };

    public static readonly StyleClass PokeHit = new("dh-poke-hit", new()
    {
        Background = Color.Transparent,
        Border = Line(Color.Transparent, 0),
        Padding = EdgeInsets.All(0),
        Radius = 999,
        Clickable = true,
        HitTest = true,
    })
    {
        Focused = FocusRing,
    };

    // ---------------------------------------------------------------- Scrap box under owner's floor

    public static readonly StyleClass ScrapBox = new("dh-scrapbox", new()
    {
        Background = Paint.Linear(180, new(ScrapTop), new(ScrapBottom)),
        Border = Line(Ink, 3),
        BorderTop = Line(Color.Transparent, 0),
        Radius = Round,
        Padding = EdgeInsets.All(10),
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Gap = Px(8),
        Shadows = [Soft(4, 4)],
    });

    public static readonly StyleClass ScrapTitle = new("dh-scrap-title", new()
    {
        FontSize = Rem(0.875),
        Weight = FontWeight.Bold,
        Color = Ink,
    });

    public static readonly StyleClass PartsCount = new("dh-parts-count", new()
    {
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        Tabular = true,
        Color = Ink,
        Background = Tape,
        Border = Line(Ink, 2),
        Padding = EdgeInsets.Symmetric(horizontal: 7, vertical: 1),
        Radius = Round,
    });

    public static readonly StyleClass PartsGrid = new("dh-parts-grid", new()
    {
        Display = BoxDisplay.Grid,
        Columns = 4,
        Gap = Px(6),
    });

    public static readonly StyleClass PartBtn = new("dh-part-btn", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        CenterItems = true,
        Justify = Justify.Center,
        Gap = Px(3),
        MinHeight = Px(54),
        Padding = EdgeInsets.Symmetric(horizontal: 4, vertical: 6),
        Background = CardBg,
        Color = Ink,
        Border = Line(Ink, 2.5),
        Radius = Round,
        Shadows = [Hard(3)],
        FontSize = Rem(0.8125),
        Weight = FontWeight.Bold,
        Clickable = true,
    })
    {
        Hover = new() { Background = TapeHover },
        Pressed = new() { Translate = Press(2), Shadows = [Hard(1)] },
        Focused = FocusRing,
    };

    public static readonly StyleClass SelBar = new("dh-sel-bar", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Row,
        CenterItems = true,
        Justify = Justify.SpaceBetween,
        Gap = Px(6),
        Padding = EdgeInsets.Only(top: 6),
        BorderTop = Line(Color.Mix(Ink, Color.Transparent, 35), 2),
    });

    public static readonly StyleClass HandleInput = new("dh-handle-input", new()
    {
        Grow = true,
        MinWidth = Px(0),
        MinHeight = Px(36),
        Padding = EdgeInsets.Symmetric(horizontal: 8, vertical: 4),
        FontSize = Rem(0.875),
        Weight = FontWeight.W700,
        Color = Ink,
        Background = CardBg,
        Border = Line(Ink, 2.5),
        Radius = Round,
    })
    {
        Focused = FocusRing,
    };

    public static readonly StyleClass HandleRow = new("dh-handle-row", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Row,
        CenterItems = true,
        Gap = Px(6),
        Padding = EdgeInsets.Only(top: 6),
        BorderTop = Line(Color.Mix(Ink, Color.Transparent, 35), 2),
    });

    // ---------------------------------------------------------------- Bottom CTA & Credits

    public static readonly StyleClass CtaBtn = new("dh-cta-btn", new()
    {
        Display = BoxDisplay.InlineFlex,
        CenterItems = true,
        Justify = Justify.Center,
        MinHeight = Px(48),
        Padding = EdgeInsets.Symmetric(horizontal: 16, vertical: 10),
        Background = Red,
        Color = OnRed,
        Border = Line(Ink, 3),
        Radius = RoundBig,
        Shadows = [Hard(4)],
        FontSize = Rem(1),
        Weight = FontWeight.Bold,
        Clickable = true,
    })
    {
        Hover = new() { Background = RedHover },
        Pressed = new() { Translate = Press(3), Shadows = [Hard(1)] },
        Focused = FocusRing,
    };

    public static readonly StyleClass Credits = new("dh-credits", new()
    {
        Background = CardBg,
        Border = Line(Ink, 3),
        Radius = RoundBig,
        Shadows = [Soft(3, 3)],
        Padding = EdgeInsets.All(12),
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Gap = Px(8),
    });

    public static readonly StyleClass CreditsHeading = new("dh-credits-heading", new()
    {
        FontSize = Rem(1),
        Weight = FontWeight.Bold,
        Color = Ink,
    });

    public static readonly StyleClass CreditRow = new("dh-credit-row", new()
    {
        Display = BoxDisplay.Flex,
        Direction = FlexDirection.Column,
        Gap = Px(2),
        Padding = EdgeInsets.Only(top: 8),
        BorderTop = Line(Color.Mix(Ink, Color.Transparent, 30), 1.5),
        FontSize = Rem(0.875),
        LineHeight = 1.4,
        Color = Ink,
        Tabular = true,
    });

    public static readonly StyleClass CreditCast = new("dh-credit-cast", new()
    {
        Color = InkSoft,
        FontSize = Rem(0.8125),
        Weight = FontWeight.W700,
    });

    // ---------------------------------------------------------------- SVG element states

    public static readonly StyleClass SoundWave = new("dh-sound-wave", new() { Opacity = 1 })
    {
        When = [("dh-muted", new() { Opacity = 0 })],
    };

    public static readonly StyleClass SoundSlash = new("dh-sound-slash", new() { Opacity = 0 })
    {
        When = [("dh-muted", new() { Opacity = 1 })],
    };

    public static readonly StyleClass SelRing = new("dh-sel-ring", new() { Opacity = 0 })
    {
        When = [("dh-selected", new() { Opacity = 1 })],
    };

    /// <summary>The drawing in a floor's frame. It fills the frame, keeps vertical swipes for page scroll and never selects shapes.</summary>
    public static readonly StyleClass FloorScene = new("dh-floor-scene", new())
    {
        Parts =
        [
            (Part.Drawings, new()
            {
                Display = BoxDisplay.Block,
                Width = Percent(100),
                Height = Length.Auto,
                TouchAction = BoxTouch.PanY,
                SelectText = false,
            }),
        ],
    };

    /// <summary>A part that its owner can drag. Touch gestures go to the drag, and the hand closes while it is held.</summary>
    public static readonly StyleClass PartOwned = new("dh-part-owned", new()
    {
        Cursor = BoxCursor.Grab,
        TouchAction = BoxTouch.None,
    })
    {
        Pressed = new() { Cursor = BoxCursor.Grabbing },
    };

    /// <summary>A part's turn handle. It brightens under the pointer and while its part is selected.</summary>
    public static readonly StyleClass RotHandle = new("dh-rot-handle", new() { Opacity = 0.35 })
    {
        Hover = new() { Opacity = 1 },
        When = [("dh-selected", new() { Opacity = 1 })],
    };

    // Shapes that react to a part's or floor's state. Each one holds its own default and its own reaction.
    public static readonly StyleClass EyeOpen = new("dh-eye-open", new() { Opacity = 1 })
    {
        When = [("dh-on", new() { Opacity = 0 })],
    };

    public static readonly StyleClass EyeShut = new("dh-eye-shut", new() { Opacity = 0 })
    {
        When = [("dh-on", new() { Opacity = 1 })],
    };

    public static readonly StyleClass BumperBody = new("dh-bumper-body", new() { TransformBox = TransformBox.FillBox, Origin = OriginPoint.CenterBottom })
    {
        When = [("dh-active", new() { ScaleXY = ((Number)1.18, (Number)0.84) })],
    };

    public static readonly StyleClass FlipperArm = new("dh-flipper-arm", new() { OriginXY = (Px(-24), Px(0)) })
    {
        When = [("dh-active", new() { Rotate = -34 })],
    };

    public static readonly StyleClass BumperSweat = new("dh-bumper-sweat", new() { Opacity = 0 })
    {
        When = [("dh-on", new() { Opacity = 1 })],
    };

    public static readonly StyleClass BumperCap = new("dh-bumper-cap", new())
    {
        When = [("dh-tired", new() { Fill = TiredCap })],
    };

    /// <summary>The springboard's pad drops when a marble lands on it, then rebounds.</summary>
    public static readonly StyleClass SpringPad = new("dh-spring-pad", new())
    {
        When = [("dh-active", new() { Translate = (Px(0), Px(4)) })],
    };

    /// <summary>A magnet's field shows faintly at rest and brightly while it pulls a marble.</summary>
    public static readonly StyleClass MagnetField = new("dh-magnet-field", new() { Opacity = 0.3 })
    {
        When = [("dh-active", new() { Opacity = 1 })],
    };

    public static readonly StyleClass BellRays = new("dh-bell-rays", new() { Opacity = 0 })
    {
        When = [("dh-on", new() { Opacity = 1 })],
    };

    public static readonly StyleClass BellDome = new("dh-bell-dome", new())
    {
        When = [("dh-on", new() { Fill = BellLit })],
    };

    public static readonly StyleClass Trapdoor = new("dh-trapdoor", new() { Opacity = 0 })
    {
        When = [("dh-on", new() { Opacity = 1 })],
    };

    public static readonly StyleClass FloorSlab = new("dh-floor-slab-solid", new() { Opacity = 1 })
    {
        When = [("dh-on", new() { Opacity = 0.25 })],
    };
}
