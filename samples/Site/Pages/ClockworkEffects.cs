using Hyper;
using static Hyper.Length;
using static Site.Pages.ClockworkPalette;

namespace Site.Pages;

/// <summary>Clockwork House's lamps, weather and drawn details, as typed styles for widgets and SVG shapes.</summary>
internal static class ClockworkEffects
{
    private static Transition Ease(Eased property, int milliseconds, Curve? curve = null) =>
        new(property, TimeSpan.FromMilliseconds(milliseconds), curve);
    private static BoxStyle Fades(int milliseconds) => new() { Transitions = [Ease(Eased.Opacity, milliseconds)] };

    // ---------------------------------------------------------------- lamps, heat and fog

    public static readonly StyleClass Layer = new("cw-fx", new()
    {
        Position = BoxPosition.Absolute, Top = Px(0), Right = Px(0), Bottom = Px(0), Left = Px(0),
        Width = Percent(100), Height = Percent(100), HitTest = false, Overflow = BoxOverflow.Visible,
    });

    /// <summary>A lamp's colour. A room's mood overrides the variable, and the colour fades to it.</summary>
    public static readonly StyleClass LampStop = new("cw-cs", new()
    {
        StopColor = Lamplight, Transitions = [Ease(Eased.StopColor, 600, Curve.EaseOut)],
    });

    public static readonly StyleClass Lamps = new("cw-lamplight", Fades(360));
    public static readonly StyleClass Mist = new("cw-mist", Fades(2400));
    public static readonly StyleClass Glow = new("cw-glow", Fades(700));
    public static readonly StyleClass Emergency = new("cw-emerg", Fades(240));

    // ---------------------------------------------------------------- the radio's tubes

    private static (string, BoxStyle) Lit(string ancestor, double opacity) => (ancestor, new() { Opacity = opacity });

    // Tube n glows fully once n voices play. The first one is always warm. Later rules win.
    private static StyleClass Tube(int index) => new($"cw-tube-{index}", new()
    {
        Opacity = 0.12, Transitions = [Ease(Eased.Opacity, 180)],
    })
    {
        Inside =
        [
            Lit("cw-blackout", 0.72),
            .. index == 0 ? [Lit("cw-fx-radio", 0.4)] : Array.Empty<(string, BoxStyle)>(),
            .. Enumerable.Range(Math.Max(index, 1), 4 - Math.Max(index, 1)).Select(vu => Lit($"cw-vu-{vu}", 0.95)),
        ],
    };

    public static readonly StyleClass[] Tubes = [Tube(0), Tube(1), Tube(2), Tube(3)];

    // ---------------------------------------------------------------- the sky

    // These are the resting looks, which a viewer who asks for less motion keeps.
    public static readonly StyleClass Twinkle = new("cw-twinkle", new() { Opacity = 0.8 });
    public static readonly StyleClass Puff = new("cw-puff", new() { Opacity = 0.4 });
    public static readonly StyleClass Shoot = new("cw-shoot", new() { Opacity = 0 });
    public static readonly StyleClass Sky = new("cw-atmos-svg", new() { Overflow = BoxOverflow.Visible });

    private const string NearDrops =
        "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 88 248' fill='none' stroke='%239fc7e6' stroke-width='1.2' stroke-linecap='round'%3E%3Cline x1='70' y1='8' x2='48' y2='70'/%3E%3Cline x1='26' y1='92' x2='4' y2='154'/%3E%3Cline x1='82' y1='120' x2='60' y2='182'/%3E%3Cline x1='44' y1='176' x2='22' y2='238'/%3E%3C/svg%3E";

    private const string FarDrops =
        "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 132 372' fill='none' stroke='%239fc7e6' stroke-width='1.2' stroke-linecap='round'%3E%3Cline x1='110' y1='14' x2='88' y2='76'/%3E%3Cline x1='40' y1='130' x2='18' y2='192'/%3E%3Cline x1='122' y1='210' x2='100' y2='272'/%3E%3Cline x1='70' y1='282' x2='48' y2='344'/%3E%3Cline x1='20' y1='40' x2='0' y2='96'/%3E%3C/svg%3E";

    private static StyleClass Sheet(string name, string drops, LengthToken width, LengthToken height, double opacity) =>
        new(name, new()
        {
            Position = BoxPosition.Absolute, Left = Px(0), Top = -(Length)height,
            Width = Percent(100) + width, Height = Percent(100) + height,
            Background = Paint.Image(drops, width, height), Opacity = opacity, HitTest = false,
        });

    public static readonly StyleClass NearRain = Sheet("cw-rain-near", NearDrops, RainNearX, RainNearY, 0.42);
    public static readonly StyleClass FarRain = Sheet("cw-rain-far", FarDrops, RainFarX, RainFarY, 0.3);

    // ---------------------------------------------------------------- the muted speaker

    public static readonly StyleClass SoundSlash = new("cw-sound-slash", new() { Opacity = 0 })
    {
        Inside = [("cw-muted", new() { Opacity = 1 })],
    };

    public static readonly StyleClass SoundWave = new("cw-sound-wave", new())
    {
        Inside = [("cw-muted", new() { Opacity = 0.25 })],
    };

    public static StyleClass[] All =>
    [
        Layer, LampStop, Lamps, Mist, Glow, Emergency, .. Tubes, Twinkle, Puff, Shoot, Sky, NearRain, FarRain,
        SoundSlash, SoundWave,
    ];
}
