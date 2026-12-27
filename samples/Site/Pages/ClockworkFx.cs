using System.Globalization;
using Clockwork;

using static Site.Pages.ClockworkMotion;

namespace Site.Pages;

/// <summary>
/// Lighting and weather for No. 7 Clockwork House. Every effect here is server-rendered SVG that a
/// room (or the atmosphere layer) re-renders when the state behind it changes. ClockworkEffects and ClockworkMotion style and animate it.
/// </summary>
public static partial class ClockworkScene
{
    public const string AtmosKey = "cw-atmos";

    private static string F(double value) => Num(value);

    private static SvgNode Ell(double cx, double cy, double rx, double ry, params (string Name, string Value)[] attrs) =>
        SvgNode.El("ellipse", [("cx", F(cx)), ("cy", F(cy)), ("rx", F(rx)), ("ry", F(ry)), .. attrs]);

    private static (string, string) Cls(string value) => ("class", value);

    private static (string, string) Opacity(double value) => ("opacity", F(value));

    /// <summary>Picks the value for a heat or fog level from 0 to 3.</summary>
    private static double Level(int level, params ReadOnlySpan<double> values) => values[Math.Clamp(level, 0, 3)];

    private static bool Lit(HouseSnapshot state, RoomMood mood) => !state.Blackout && mood != RoomMood.Off;

    /// <summary>A lamp gradient whose colour comes from the room's mood through CSS.</summary>
    private static SvgNode ConeGradient(string id) =>
        SvgNode.El("linearGradient", [("id", id), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
            SvgNode.El("stop", [("offset", "0%"), Cls(ClockworkEffects.LampStop.ClassName), ("stop-opacity", "0.5")]).Eases(Eased.StopColor, 600.Ms(), Curve.EaseOut),
            SvgNode.El("stop", [("offset", "55%"), Cls(ClockworkEffects.LampStop.ClassName), ("stop-opacity", "0.17")]).Eases(Eased.StopColor, 600.Ms(), Curve.EaseOut),
            SvgNode.El("stop", [("offset", "100%"), Cls(ClockworkEffects.LampStop.ClassName), ("stop-opacity", "0.07")]).Eases(Eased.StopColor, 600.Ms(), Curve.EaseOut),
        ]);

    private static SvgNode PoolGradient(string id) =>
        SvgNode.El("radialGradient", [("id", id), ("cx", "50%"), ("cy", "50%"), ("r", "50%")], [
            SvgNode.El("stop", [("offset", "0%"), Cls(ClockworkEffects.LampStop.ClassName), ("stop-opacity", "0.55")]).Eases(Eased.StopColor, 600.Ms(), Curve.EaseOut),
            SvgNode.El("stop", [("offset", "100%"), Cls(ClockworkEffects.LampStop.ClassName), ("stop-opacity", "0")]).Eases(Eased.StopColor, 600.Ms(), Curve.EaseOut),
        ]);

    /// <summary>A soft lamp cone, a brighter core and a pool of light on the furniture beneath it.</summary>
    private static IEnumerable<SvgNode> LampLight(string room, bool lit, double lampX, double topY, double floorY, double spread, double poolRx)
    {
        string cone = $"cw-cone-{room}", pool = $"cw-pool-{room}";
        yield return SvgNode.El("defs", [], [
            ConeGradient(cone),
            PoolGradient(pool),
            SvgNode.El("filter", [("id", $"cw-soft-{room}"), ("x", "-20%"), ("y", "-20%"), ("width", "140%"), ("height", "140%")], [
                SvgNode.El("feGaussianBlur", [("stdDeviation", "2.6")]),
            ]),
        ]);
        yield return SvgNode.Group([
            SvgNode.Group([
                SvgNode.Polygon([(lampX - 7, topY), (lampX + 7, topY), (lampX + spread, floorY), (lampX - spread, floorY)],
                    ("fill", $"url(#{cone})"), Cls("cw-cone-wide")),
                SvgNode.Polygon([(lampX - 5, topY), (lampX + 5, topY), (lampX + spread * 0.55, floorY), (lampX - spread * 0.55, floorY)],
                    ("fill", $"url(#{cone})"), ("opacity", "0.85")),
            ], ("filter", $"url(#cw-soft-{room})")),
            Ell(lampX, floorY + 1, poolRx, 8, ("fill", $"url(#{pool})")),
            .. Motes(lampX, topY, floorY, spread),
        ], Opacity(lit ? 1 : 0)).Eases(Eased.Opacity, 360.Ms());
    }

    private static IEnumerable<SvgNode> Motes(double lampX, double topY, double floorY, double spread)
    {
        double[] offsets = [-0.55, -0.2, 0.15, 0.5, -0.05, 0.35];
        for (int i = 0; i < offsets.Length; i++)
        {
            double t = 0.35 + i * 0.1;
            double x = lampX + offsets[i] * spread * t;
            double y = topY + (floorY - topY) * t;
            yield return SvgNode.Circle(x, y, 1.1, ("fill", "#fff4d6"), Opacity(0.55)).Plays(Mote, TimeSpan.FromSeconds(7), Curve.EaseInOut, delay: TimeSpan.FromSeconds(-i * 1.7));
        }
    }

    private static Widget FxLayer(string cls, double w, double h, RoomMood mood, IEnumerable<SvgNode> nodes, params (string Name, string Value)[] data)
    {
        var svg = Svg(w, h, [.. nodes], viewBox: $"0 0 {F(w)} {F(h)}", key: cls)
            .Class("cw-fx " + cls).Styled(ClockworkEffects.Layer)
            .AriaHidden();
        if (mood == RoomMood.Alt) svg = svg.Var("--cw-lamp", AltLamp(cls));
        foreach (var (name, value) in data)
            svg = svg.Attr(name, value);
        return svg;
    }

    private static string AltLamp(string cls) => cls switch
    {
        "cw-fx-attic" => "#9fd0ff",
        "cw-fx-radio" => "#ff7e6c",
        "cw-fx-greenhouse" => "#ffc83e",
        _ => "#ff8f4d",
    };

    // ---------------------------------------------------------------- attic (920 x 180)

    public static Widget AtticFx(HouseSnapshot state)
    {
        var nodes = new List<SvgNode>();
        nodes.AddRange(LampLight("attic", Lit(state, state.AtticMood), 528, 30, 138, 112, 120));

        bool leaking = state.DomeOpen && state.RainOn;
        if (state.DomeOpen && !state.RainOn)
        {
            // Moonlight pours through the dome and sweeps across the telescope.
            nodes.Add(SvgNode.El("defs", [], [
                SvgNode.El("linearGradient", [("id", "cw-moonshaft"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                    SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#dff0ff"), ("stop-opacity", "0.34")]),
                    SvgNode.El("stop", [("offset", "70%"), ("stop-color", "#9cc8ee"), ("stop-opacity", "0.1")]),
                    SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#9cc8ee"), ("stop-opacity", "0.04")]),
                ]),
            ]));
            nodes.Add(SvgNode.Group([
                SvgNode.Polygon([(120, 4), (282, 4), (352, 176), (52, 176)], ("fill", "url(#cw-moonshaft)"), Cls("cw-shaft")),
                Ell(200, 177, 150, 6, ("fill", "rgba(200,226,255,0.2)")),
                .. Enumerable.Range(0, 7).Select(i => SvgNode.Circle(150 + i * 17, 40 + (i * 37 % 110), 1.2, ("fill", "#eaf4ff"), Opacity(0.55)).Plays(Mote, TimeSpan.FromSeconds(7), Curve.EaseInOut, delay: TimeSpan.FromSeconds(-i * 1.3))),
            ], Cls("cw-moonlit")));
        }

        if (leaking)
        {
            // Rain falls through the open dome and gathers into a puddle on the oak boards.
            nodes.Add(SvgNode.Group([
                .. Enumerable.Range(0, 11).Select(i =>
                {
                    double x = 96 + i * 19 + (i % 2) * 6;
                    return SvgNode.Line(x, 10, x - 7, 52, ("stroke", "#a9d6f4"), ("stroke-width", "1.3"), ("stroke-linecap", "round"), Opacity(0.7)).Plays(Leak, TimeSpan.FromSeconds(0.9), delay: TimeSpan.FromSeconds(-i * 0.13));
                }),
            ], Cls("cw-leakrain")));
        }

        if (state.Puddle > 0)
        {
            double[] widths = [0, 44, 76, 108];
            double rx = widths[Math.Clamp(state.Puddle, 0, 3)];
            nodes.Add(SvgNode.Group([
                Ell(196, 172, rx, 5 + state.Puddle * 1.4, ("fill", "rgba(94,150,196,0.42)"), ("stroke", "rgba(190,226,250,0.5)"), ("stroke-width", "0.8"), Cls("cw-puddle")),
                Ell(172, 170, rx * 0.34, 1.6, ("fill", "rgba(235,246,255,0.45)")),
                leaking ? Ell(196, 172, rx * 0.5, 2.6, ("fill", "none"), ("stroke", "rgba(214,238,255,0.55)"), ("stroke-width", "0.8"), Cls("cw-ripple")).Plays(Ripple, TimeSpan.FromSeconds(1.7), Curve.EaseOut) : SvgNode.Group([]),
            ], Cls("cw-puddle-group"), ("data-cw-puddle", state.Puddle.ToString(CultureInfo.InvariantCulture))));
        }

        return FxLayer("cw-fx-attic", 920, 180, state.AtticMood, nodes,
            ("data-cw-leak", leaking ? "1" : "0"));
    }

    // ---------------------------------------------------------------- radio booth (455 x 250)

    public static Widget RadioFx(HouseSnapshot state)
    {
        var nodes = new List<SvgNode>();
        nodes.AddRange(LampLight("radio", Lit(state, state.RadioMood), 386, 36, 108, 96, 112));

        nodes.Add(SvgNode.El("defs", [], [
            SvgNode.El("radialGradient", [("id", "cw-tube-glow"), ("cx", "50%"), ("cy", "50%"), ("r", "50%")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#ffd27a"), ("stop-opacity", "0.9")]),
                SvgNode.El("stop", [("offset", "45%"), ("stop-color", "#ff9a3c"), ("stop-opacity", "0.3")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#ff7a1c"), ("stop-opacity", "0")]),
            ]),
        ]));
        double[] tubeX = [186, 214, 242, 270];
        for (int i = 0; i < tubeX.Length; i++)
        {
            var lights = Math.Max(i, 1);
            nodes.Add(SvgNode.Group([
                SvgNode.Circle(tubeX[i], 28, 21, ("fill", "url(#cw-tube-glow)"), Cls(ClockworkEffects.Tubes[i].ClassName)).Eases(Eased.Opacity, 180.Ms()).ClassWhen("cw-blackout", () => BlackoutSignal.Value == "1").ClassWhen("cw-lit", () => Voices.Value >= lights),
                SvgNode.Line(tubeX[i], 35, tubeX[i], 22, ("stroke", "#fff0b8"), ("stroke-width", "2.2"), ("stroke-linecap", "round"), Cls(ClockworkEffects.Tubes[i].ClassName)).Eases(Eased.Opacity, 180.Ms()).ClassWhen("cw-blackout", () => BlackoutSignal.Value == "1").ClassWhen("cw-lit", () => Voices.Value >= lights),
                SvgNode.Path($"M{F(tubeX[i] - 3.5)} 22 Q{F(tubeX[i] - 4)} 18 {F(tubeX[i])} 17", ("fill", "none"), ("stroke", "rgba(255,255,255,0.55)"), ("stroke-width", "1.1"), ("stroke-linecap", "round")),
            ], Cls("cw-tube")));
        }

        if (state.Dripping)
        {
            // Water from the flooded attic lands on the valves and sparks.
            nodes.Add(SvgNode.Group([
                .. Enumerable.Range(0, 3).Select(i => SvgNode.El("ellipse", [("cx", F(250 + i * 2)), ("cy", "6"), ("rx", "1.6"), ("ry", "3"), ("fill", "#a9d6f4"), Opacity(0.85)]).Plays(Drip, TimeSpan.FromSeconds(1.1), Curve.EaseIn, delay: TimeSpan.FromSeconds(-i * 0.45))),
                SvgNode.Path("M205 24 L212 19 L208 28 L217 22", ("fill", "none"), ("stroke", "#ffe9a8"), ("stroke-width", "1.5"), ("stroke-linecap", "round"), ("stroke-linejoin", "round"), Cls("cw-spark")).Plays(Spark, TimeSpan.FromSeconds(0.4), steps: 3),
                SvgNode.Path("M262 30 L256 24 L261 33 L252 28", ("fill", "none"), ("stroke", "#ffe9a8"), ("stroke-width", "1.5"), ("stroke-linecap", "round"), ("stroke-linejoin", "round"), Cls("cw-spark")).Plays(Spark, TimeSpan.FromSeconds(0.4), steps: 3, delay: TimeSpan.FromSeconds(-0.25)),
            ], Cls("cw-sputter")));
        }

        return FxLayer("cw-fx-radio", 455, 250, state.RadioMood, nodes,
            ("data-cw-sputter", state.Dripping ? "1" : "0"));
    }

    // ---------------------------------------------------------------- conservatory (455 x 250)

    private const string GlassArch = "M23 168 L23 62 Q227 -2 431 62 L431 168 Z";

    public static Widget GreenhouseFx(HouseSnapshot state)
    {
        var nodes = new List<SvgNode>();
        nodes.AddRange(LampLight("greenhouse", Lit(state, state.GreenhouseMood), 343, 36, 164, 100, 104));

        nodes.Add(SvgNode.El("defs", [], [
            SvgNode.El("clipPath", [("id", "cw-glass-clip")], [SvgNode.Path(GlassArch)]),
            SvgNode.El("linearGradient", [("id", "cw-fog-grad"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#cfe3ea"), ("stop-opacity", "0.7")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#e8f1f2"), ("stop-opacity", "1")]),
            ]),
        ]));

        // Warm boiler steam condenses on the cold glass. More pressure means thicker fog.
        var glass = new List<SvgNode>
        {
            SvgNode.Path(GlassArch, ("fill", "url(#cw-fog-grad)"), Opacity(Level(state.FogLevel, 0, 0.26, 0.46, 0.72))).Eases(Eased.Opacity, 2400.Ms()),
        };
        for (int i = 0; i < 26; i++)
        {
            double x = 40 + (i * 47) % 380;
            double y = 76 + (i * 31) % 86;
            glass.Add(SvgNode.Circle(x, y, 1.1 + (i % 3) * 0.5, ("fill", "rgba(240,248,250,0.9)"), Opacity(Level(state.FogLevel, 0, 0.35, 0.7, 0.7))).Eases(Eased.Opacity, 2400.Ms()));
        }
        if (state.RainOn)
        {
            for (int i = 0; i < 12; i++)
            {
                double x = 52 + i * 31 + (i % 3) * 7;
                double y = 70 + (i * 23) % 40;
                glass.Add(SvgNode.El("ellipse", [("cx", F(x)), ("cy", F(y)), ("rx", "1.7"), ("ry", "2.6"), ("fill", "rgba(188,224,246,0.8)"), ("stroke", "rgba(255,255,255,0.7)"), ("stroke-width", "0.4"), Cls("cw-bead")]).Plays(Bead, TimeSpan.FromSeconds(3.6), Curve.EaseIn, delay: TimeSpan.FromSeconds(-i * 0.55)));
            }
        }
        // Cold diagonal glare across the panes.
        glass.Add(SvgNode.Polygon([(60, 60), (96, 60), (52, 168), (24, 168)], ("fill", "rgba(255,255,255,0.05)")));
        glass.Add(SvgNode.Polygon([(120, 56), (136, 56), (92, 168), (80, 168)], ("fill", "rgba(255,255,255,0.04)")));
        nodes.Add(SvgNode.Group(glass, ("clip-path", "url(#cw-glass-clip)"), Cls("cw-glass")));

        return FxLayer("cw-fx-greenhouse", 455, 250, state.GreenhouseMood, nodes,
            ("data-cw-fog", Math.Clamp(state.FogLevel, 0, 3).ToString(CultureInfo.InvariantCulture)),
            ("data-cw-rain", state.RainOn ? "1" : "0"));
    }

    // ---------------------------------------------------------------- boiler cellar (920 x 214)

    public static Widget BasementFx(HouseSnapshot state)
    {
        var nodes = new List<SvgNode>();
        nodes.AddRange(LampLight("basement", Lit(state, state.BasementMood), 605, 22, 190, 120, 150));

        nodes.Add(SvgNode.El("defs", [], [
            SvgNode.El("radialGradient", [("id", "cw-furnace-pool"), ("cx", "50%"), ("cy", "55%"), ("r", "50%")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#ffb04a"), ("stop-opacity", "0.75")]),
                SvgNode.El("stop", [("offset", "50%"), ("stop-color", "#e2561c"), ("stop-opacity", "0.26")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#e2561c"), ("stop-opacity", "0")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-flame-grad"), ("x1", "0"), ("y1", "1"), ("x2", "0"), ("y2", "0")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#ffe28a")]),
                SvgNode.El("stop", [("offset", "55%"), ("stop-color", "#ff8a2c")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#d2381a"), ("stop-opacity", "0")]),
            ]),
        ]));

        // Firebox: the pool of light, glowing coals and flames all follow boiler pressure.
        var fire = new List<SvgNode>
        {
            Ell(426, 168, 170, 44, ("fill", "url(#cw-furnace-pool)"), Opacity(Level(state.HeatLevel, 0.5, 0.7, 0.88, 1))).Eases(Eased.Opacity, 700.Ms()),
            SvgNode.Rect(364, 165, 124, 16, ("rx", "4"), ("fill", "#ff7a2a"), Opacity(Level(state.HeatLevel, 0.55, 0.75, 0.95, 0.95))).Eases(Eased.Opacity, 700.Ms()),
            SvgNode.Rect(382, 169, 88, 9, ("rx", "3"), ("fill", "#ffe28a"), Opacity(Level(state.HeatLevel, 0.35, 0.6, 0.95, 0.95))).Eases(Eased.Opacity, 700.Ms()).Plays(CoalGlow, TimeSpan.FromSeconds(state.HeatLevel >= 3 ? 0.7 : 1.9), Curve.EaseInOut),
        };
        double[] flameX = [384, 400, 416, 432, 448, 464];
        for (int i = 0; i < flameX.Length; i++)
        {
            double h = 22 + (i % 3) * 8;
            fire.Add(SvgNode.Path($"M{F(flameX[i] - 6)} 168 Q{F(flameX[i] - 5)} {F(168 - h * 0.55)} {F(flameX[i])} {F(168 - h)} Q{F(flameX[i] + 5)} {F(168 - h * 0.55)} {F(flameX[i] + 6)} 168 Z",
                ("fill", "url(#cw-flame-grad)"), Opacity(Level(state.HeatLevel, 0.35, 0.6, 0.85, 1))).Eases(Eased.Opacity, 700.Ms())
                .Plays(Flame, TimeSpan.FromSeconds(state.HeatLevel switch { >= 3 => 0.42, 2 => 0.6, _ => 0.8 }), Curve.Hold, delay: TimeSpan.FromSeconds(-i * 0.31)));
        }
        if (state.HeatLevel >= 2)
        {
            for (int i = 0; i < 6; i++)
                fire.Add(SvgNode.Circle(396 + i * 12, 150, 1.3, ("fill", "#ffc65c"), Cls("cw-ember")).Plays(Ember, TimeSpan.FromSeconds(2.4), Curve.EaseOut, delay: TimeSpan.FromSeconds(-i * 0.5)));
        }
        nodes.Add(SvgNode.Group(fire, Cls("cw-firebox")));

        if (state.HeatLevel >= 3 && !state.SteamBurst)
        {
            // The safety valve starts to leak.
            nodes.Add(SvgNode.Group([
                SvgNode.Circle(390, 6, 6, ("fill", "rgba(226,232,240,0.55)"), Cls("cw-wisp")).Plays(Wisp, TimeSpan.FromSeconds(1.3), Curve.EaseOut),
                SvgNode.Circle(392, -6, 8, ("fill", "rgba(226,232,240,0.4)"), Cls("cw-wisp")).Plays(Wisp, TimeSpan.FromSeconds(1.3), Curve.EaseOut, delay: TimeSpan.FromSeconds(-0.6)),
            ], Cls("cw-valve-wisps")));
        }

        // Emergency beacon above the breaker box.
        nodes.Add(SvgNode.Group([
            SvgNode.Circle(104, 44, 14, ("fill", "rgba(255,60,48,0.34)"), Cls("cw-emerg-halo")).Plays(Emergency, TimeSpan.FromSeconds(1.2), Curve.EaseInOut, when: state.Blackout),
            SvgNode.Circle(104, 44, 3.6, ("fill", "#ff5a4a")),
        ], Opacity(state.Blackout ? 1 : 0)).Eases(Eased.Opacity, 240.Ms()));

        return FxLayer("cw-fx-basement", 920, 214, state.BasementMood, nodes,
            ("data-cw-heat", Math.Clamp(state.HeatLevel, 0, 3).ToString(CultureInfo.InvariantCulture)));
    }

    // ---------------------------------------------------------------- the weather outside

    private static SvgNode ChimneyPuff(int i, int heat)
    {
        double x = 1103 + (i % 3) * 3 - 3;
        double r = 8 + (i % 4) * 2.2;
        var every = heat switch { >= 3 => 3.0, 2 => 3.8, 1 => 4.6, _ => 5.2 };
        return SvgNode.Circle(x, 36, r * 1.5, Cls(ClockworkEffects.Puff.ClassName), ("fill", heat >= 3 ? "url(#cw-puff-hot)" : "url(#cw-puff-cool)"))
            .Plays(Puffs[i % 3], TimeSpan.FromSeconds(every), Curve.EaseOut, delay: TimeSpan.FromSeconds(-i * (3.6 / (4 + heat))));
    }

    public static Widget Atmosphere(HouseSnapshot state)
    {
        var nodes = new List<SvgNode>();
        nodes.Add(SvgNode.El("defs", [], [
            SvgNode.El("radialGradient", [("id", "cw-puff-cool")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#d2deee"), ("stop-opacity", "0.5")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#d2deee"), ("stop-opacity", "0")]),
            ]),
            SvgNode.El("radialGradient", [("id", "cw-puff-hot")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#8f8a92"), ("stop-opacity", "0.66")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#8f8a92"), ("stop-opacity", "0")]),
            ]),
        ]));
        int puffs = 4 + state.HeatLevel * 2;
        for (int i = 0; i < puffs; i++)
            nodes.Add(ChimneyPuff(i, state.HeatLevel));

        // A comet-bright streak crosses the sky now and then.
        nodes.Add(SvgNode.Line(330, 40, 262, 70, ("stroke", "#f6fbff"), ("stroke-width", "1.6"), ("stroke-linecap", "round"), Cls(ClockworkEffects.Shoot.ClassName)).Plays(Shoot, TimeSpan.FromSeconds(21)));

        return World.Place(0, 0,
            Svg(WorldWidth, WorldHeight, nodes, viewBox: $"0 0 {F(WorldWidth)} {F(WorldHeight)}")
                .Class("cw-atmos-svg").Styled(ClockworkEffects.Sky)
                .Attr("data-cw-heat", Math.Clamp(state.HeatLevel, 0, 3).ToString(CultureInfo.InvariantCulture))
                .AriaHidden(),
            Alignment.TopLeft, key: AtmosKey).Class("cw-layer-full cw-atmos").Styled(ClockworkLayout.Overlay);
    }

    /// <summary>Two sheets of falling drops. The browser moves each as one layer, so no drop animates alone.</summary>
    public static Widget SkyRain(HouseSnapshot state) =>
        World.Place(0, 0,
            Stack(children: state.RainOn
                ? [
                    Container(SizedBox(width: 0, height: 0)).Styled(ClockworkEffects.NearRain)
                        .Plays(RainNear, TimeSpan.FromSeconds(0.7)),
                    Container(SizedBox(width: 0, height: 0)).Styled(ClockworkEffects.FarRain)
                        .Plays(RainFar, TimeSpan.FromSeconds(1.05)),
                ]
                : []).AriaHidden(),
            Alignment.TopLeft, key: "cw-skyrain").Class("cw-layer-full cw-skyrain").Styled(ClockworkLayout.Overlay);

    /// <summary>Server-rendered ambience values that Clockwork.js turns into sound. They carry no text.</summary>
    public static string AmbienceFor(HouseSnapshot state) =>
        string.Join(';', new[]
        {
            $"rain={(state.RainOn ? 1 : 0)}",
            $"heat={state.HeatLevel}",
            $"psi={state.BoilerPressure}",
            $"dark={(state.Blackout ? 1 : 0)}",
            $"leak={state.Puddle}",
            $"speed={F(state.TubeSpeed)}",
        });
}
