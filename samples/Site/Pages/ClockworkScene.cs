using Clockwork;

namespace Site.Pages;

internal static partial class ClockworkScene
{
    public const string ViewId = "cw-view";
    public const string HouseId = "cw-house";
    public const double WorldWidth = 1440;
    public const double WorldHeight = 900;

    public static readonly CoordinateSpace World = new(WorldWidth, WorldHeight);

    public static readonly Signal<bool> Muted = new("_cwMuted");
    public static readonly Signal<double> Zoom = new("_cwZoom");
    public static readonly Signal<string> BlackoutSignal = new("_cwState.blackout");
    public static readonly Signal<string> StarDraft = new("cwStarNote");

    public static readonly PathGeometry TubePath = PathGeometry.Begin(1045, 255)
        .LineTo(1118, 255)
        .QuadraticTo(1148, 255, 1148, 285)
        .LineTo(1148, 294)
        .QuadraticTo(1148, 314, 1122, 314)
        .LineTo(324, 314)
        .QuadraticTo(286, 314, 286, 352)
        .LineTo(286, 536)
        .QuadraticTo(286, 574, 324, 574)
        .LineTo(1018, 574)
        .QuadraticTo(1055, 574, 1055, 612)
        .LineTo(1055, 728);

    private static readonly SvgNode Backdrop = SvgNode.Freeze(BuildBackdrop());
    private static readonly Motion Glide = Motion.Position(220, Curve.Linear);
    private static readonly Motion FlyGlide = Motion.Position(420, Curve.EaseOut);
    private static readonly Motion Pivot = Motion.Transform(360, Curve.EaseInOut);
    private static readonly Motion Snap = Motion.Transform(180, Curve.EaseOut);
    private static readonly string[] VoiceNames = ["Chime", "Tick", "Hum"];
    private static readonly string[] VoiceClasses = ["cw-v-chime", "cw-v-tick", "cw-v-hum"];

    public static Key CapsuleKey(int id) => $"cw-cap-{id}";
    public static Key FireflyKey(string id) => $"cw-fly-{id}";

    public static Widget ViewerStage(HouseSnapshot state, string visitorId) =>
        InteractiveViewer(ViewId, "No. 7 Clockwork House cutaway. Pan, zoom, or click contraptions.",
            World.Scene([Backdrop], [
                StarsLayer(state, visitorId),
                AtticRoom(state, visitorId),
                RadioRoom(state, visitorId),
                GreenhouseRoom(state, visitorId),
                BasementRoom(state, visitorId),
                CapsulesLayer(state),
                FirefliesLayer(state),
            ], key: "cw-world").Class("cw-world"),
            minScale: 1, maxScale: 4)
            .Class("cw-viewer")
            .On(Viewer.Changed, e => Zoom.Value = e.Scale);

    public static Widget AudioCueNode(AudioCue cue) =>
        Container(SizedBox(width: 0, height: 0), key: "cw-audio-cue")
            .Class("cw-sr-only")
            .Attr("data-cw-cue", $"{cue.Seq}:{cue.Tokens}");

    public static Widget Ticker(AudioCue cue) =>
        Text(cue.Caption, key: "cw-ticker").Class("cw-ticker").AsStatus();

    public static Widget RideButton(HouseSnapshot state, string visitorId)
    {
        if (state.Capsules.Length > 0)
        {
            var targetId = CapsuleKey(state.Capsules[0].Id).Value;
            return RawButton(Text("Follow mail"), Js(() => Viewer.Follow(ViewId, targetId, 2.5)), key: "cw-ride-btn")
                .Class("cw-rail-btn cw-rail-accent")
                .Attr("data-cw-sfx", "focus")
                .Attr("aria-label", "Follow moving pneumatic capsule");
        }
        return RawButton(Text("Send mail"), Call(new ClockworkPage.SendCapsule(visitorId)), key: "cw-ride-btn")
            .Class("cw-rail-btn cw-rail-accent")
            .Attr("data-cw-sfx", "capsule")
            .Attr("aria-label", "Send pneumatic capsule from the attic");
    }

    public static Widget StarsLayer(HouseSnapshot state, string visitorId) =>
        World.Place(0, 0,
            World.Scene([], [.. state.Stars.Select((star, i) => StarSpot(star, i, visitorId))]),
            Alignment.TopLeft, key: "cw-stars").Class("cw-layer-full");

    private static Widget StarSpot(StarNote star, int index, string visitorId)
    {
        var (x, y) = ClockworkWorld.StarPositions[index];
        bool etched = star.Text.Length > 0;
        var popKey = $"cw-star-pop-{index}";
        var starArt = Svg(36, 36, [
            SvgNode.Circle(18, 18, etched ? 13 : 9, ("fill", etched ? "rgba(253,224,71,0.18)" : "rgba(186,230,253,0.12)")),
            SvgNode.Path("M18 4 L20.8 14.2 L31 17 L20.8 19.8 L18 30 L15.2 19.8 L5 17 L15.2 14.2 Z",
                ("fill", etched ? "#fde68a" : "#e0f2fe"),
                ("stroke", etched ? "#b45309" : "#38bdf8"),
                ("stroke-width", "1")),
        ], viewBox: "0 0 36 36").Class("cw-star-svg").AriaHidden();

        var trigger = RawButton(
            Stack([
                starArt,
                etched ? Container(SizedBox(width: 6, height: 6)).Class("cw-star-dot").AriaHidden() : SizedBox(width: 0, height: 0),
            ], Alignment.Center),
            command: Command.TogglePopover(popKey))
            .Class("cw-star-btn")
            .Attr("data-cw-sfx", "star")
            .Attr("aria-label", etched ? $"Star {index + 1}: {star.Text}" : $"Star {index + 1}: empty, click to etch a note");

        var noteText = etched ? star.Text : "Unclaimed star. Inscribe a short note in the sky.";
        var popover = Container(
            width: 248,
            child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Text($"Star {index + 1} glass plate").Class("cw-pop-title"),
                Text(noteText).Class(etched ? "cw-pop-note" : "cw-pop-empty"),
                SizedBox(width: 224, child:
                    TextField(StarDraft, placeholder: "Up to 48 chars...",
                        onSubmit: Call(new ClockworkPage.SetStar(index, visitorId)))
                    .Class("cw-pop-input")),
                Row(spacing: 8, children: [
                    Expanded(RawButton(Text("Etch note"), Call(new ClockworkPage.SetStar(index, visitorId)))
                        .Class("cw-pop-btn cw-pop-primary")
                        .Attr("data-cw-sfx", "star")),
                    RawButton(Text("Close"), command: Command.HidePopover(popKey))
                        .Class("cw-pop-btn"),
                ]),
            ]), key: popKey)
            .Popover(PopoverMode.Auto)
            .Class("cw-star-popover");

        return World.Place(x, y,
            Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                trigger,
                popover,
            ]),
            Alignment.Center);
    }

    public static Widget AtticRoom(HouseSnapshot state, string visitorId)
    {
        var mood = MoodToken(state.AtticMood);
        var scopeAngle = state.Telescope switch
        {
            SkyTarget.Moon => -30.0,
            SkyTarget.Saturn => -10.0,
            _ => 12.0,
        };
        var domeSlideX = state.DomeOpen ? 92.0 : 0.0;
        var domeRotate = state.DomeOpen ? 24.0 : 0.0;
        var sendLabel = state.Capsules.Length >= ClockworkWorld.MaxCapsules
            ? "Tubes full"
            : state.Capsules.Length == 0 ? "Send mail" : $"Send ({state.Capsules.Length}/{ClockworkWorld.MaxCapsules})";

        return World.Place(260, 128,
            Stack([
                Container(SizedBox(width: 0, height: 0)).Class("cw-room-wash cw-wash-attic").Attr("data-cw-mood", mood).AriaHidden(),
                // Starbeam cone visible when observatory dome opens
                state.DomeOpen
                    ? Svg(360, 180, [
                        SvgNode.Polygon([(165, 0), (265, 0), (310, 180), (90, 180)], ("fill", "rgba(186,230,253,0.12)")),
                        SvgNode.Circle(214, 18, 2.2, ("fill", "#fef08a")),
                        SvgNode.Circle(192, 42, 1.5, ("fill", "#e0f2fe")),
                        SvgNode.Circle(238, 34, 1.8, ("fill", "#e0f2fe")),
                    ], viewBox: "0 0 360 180").Class("cw-starbeam").AriaHidden()
                    : SizedBox(width: 0, height: 0),
                // Clickable dome shutter arc (offset within attic: local x=60..340)
                RawButton(
                    Svg(240, 88, [
                        SvgNode.Path("M14 78 Q120 -6 226 78 L210 82 Q120 12 30 82 Z",
                            ("fill", "#2f6f6d"), ("stroke", "#d4a656"), ("stroke-width", "3")),
                        SvgNode.Path("M48 64 Q120 14 192 64",
                            ("fill", "none"), ("stroke", "#8fd3cc"), ("stroke-width", "1.5"), ("stroke-dasharray", "6 4")),
                        SvgNode.Circle(120, 44, 6, ("fill", "#e5b963"), ("stroke", "#1d1610"), ("stroke-width", "1.5")),
                    ], viewBox: "0 0 240 88").Class("cw-dome-svg").AriaHidden(),
                    Call(new ClockworkPage.ToggleDome(visitorId)))
                    .Class("cw-dome-btn")
                    .Transform(x: domeSlideX, rotation: domeRotate)
                    .Animate(Pivot)
                    .Attr("data-cw-sfx", "dome")
                    .Attr("aria-label", state.DomeOpen ? "Close observatory dome" : "Open observatory dome"),
                // Brass telescope on tripod
                RawButton(
                    Svg(124, 92, [
                        // Tripod legs
                        SvgNode.Line(62, 54, 34, 88, new Stroke(Color.Rgb(0x6b4728), 5, StrokeCap.Round)),
                        SvgNode.Line(62, 54, 90, 88, new Stroke(Color.Rgb(0x6b4728), 5, StrokeCap.Round)),
                        SvgNode.Line(62, 54, 62, 89, new Stroke(Color.Rgb(0x9a6d3f), 4, StrokeCap.Round)),
                        SvgNode.Circle(62, 54, 7, ("fill", "#d4a656"), ("stroke", "#241910"), ("stroke-width", "1.5")),
                        // Rotating optical tube
                        SvgNode.Group([
                            SvgNode.Rect(24, 46, 72, 14, ("rx", "3"), ("fill", "#d4a656"), ("stroke", "#2b1d12"), ("stroke-width", "2")),
                            SvgNode.Rect(88, 43, 18, 20, ("rx", "2"), ("fill", "#b47d34"), ("stroke", "#2b1d12"), ("stroke-width", "2")),
                            SvgNode.Rect(14, 48, 12, 10, ("rx", "2"), ("fill", "#2a3545"), ("stroke", "#d4a656"), ("stroke-width", "1.5")),
                            SvgNode.Rect(48, 47, 8, 12, ("fill", "#f3d58c")),
                        ], ("transform", $"rotate({Num(scopeAngle)} 62 53)")),
                    ], viewBox: "0 0 124 92").Class("cw-scope-svg").AriaHidden(),
                    Call(new ClockworkPage.SlewTelescope(visitorId)))
                    .Class("cw-scope-btn")
                    .Attr("data-cw-sfx", "lever")
                    .Attr("aria-label", $"Slew telescope, currently aimed at {state.Telescope}"),
                // Telescope plaque
                Text(state.Telescope.ToString()).Class("cw-plaque cw-scope-plaque").AriaHidden(),
                // Room title plaque
                Text("Observatory").Class("cw-room-label cw-label-attic").AriaHidden(),
                // Pull-cord lamp
                LampPull(RoomId.Attic, state.AtticMood, visitorId, "cw-lamp-attic", "Attic"),
                // Pneumatic send plunger
                RawButton(
                    Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 2, children: [
                        Svg(48, 52, [
                            SvgNode.Rect(10, 22, 28, 26, ("rx", "4"), ("fill", "#b47d34"), ("stroke", "#241910"), ("stroke-width", "2")),
                            SvgNode.Rect(18, 8, 12, 16, ("fill", "#d4a656"), ("stroke", "#241910"), ("stroke-width", "2")),
                            SvgNode.Rect(6, 4, 36, 9, ("rx", "4"), ("fill", "#b91c1c"), ("stroke", "#fde68a"), ("stroke-width", "1.5")),
                            SvgNode.Circle(24, 35, 6, ("fill", "#fde68a"), ("stroke", "#78350f"), ("stroke-width", "1.5")),
                        ], viewBox: "0 0 48 52").Class("cw-plunger-svg").AriaHidden(),
                        Text(sendLabel).Class("cw-ctrl-tag"),
                    ]),
                    Call(new ClockworkPage.SendCapsule(visitorId)))
                    .Class("cw-plunger-btn")
                    .Attr("data-cw-sfx", "capsule")
                    .Attr("aria-label", "Send pneumatic mail capsule"),
            ]).Class("cw-room-inner"),
            Alignment.TopLeft, key: "cw-room-attic").Class("cw-room cw-room-attic");
    }

    public static Widget RadioRoom(HouseSnapshot state, string visitorId)
    {
        var mood = MoodToken(state.RadioMood);
        var reelClass = state.DeckPlaying && !state.Blackout ? "cw-reel cw-reel-spin" : "cw-reel";
        return World.Place(260, 318,
            Stack([
                Container(SizedBox(width: 0, height: 0)).Class("cw-room-wash cw-wash-radio").Attr("data-cw-mood", mood).AriaHidden(),
                Text("Radio Booth").Class("cw-room-label cw-label-radio").AriaHidden(),
                LampPull(RoomId.Radio, state.RadioMood, visitorId, "cw-lamp-radio", "Radio booth"),
                // Tape deck reels & play/pause toggle
                RawButton(
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
                        TapeReel(reelClass),
                        Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 2, children: [
                            Text(state.DeckPlaying ? "Playing" : "Paused").Class("cw-ctrl-tag"),
                            Container(SizedBox(width: 10, height: 10)).Class(state.DeckPlaying ? "cw-led cw-led-on" : "cw-led").AriaHidden(),
                        ]),
                        TapeReel(reelClass),
                    ]),
                    Call(new ClockworkPage.ToggleDeck(visitorId)))
                    .Class("cw-deck-transport")
                    .Attr("data-cw-sfx", "switch")
                    .Attr("aria-pressed", state.DeckPlaying ? "true" : "false")
                    .Attr("aria-label", state.DeckPlaying ? "Pause tape deck" : "Play tape deck"),
                DeckVu(state),
                DeckSteps(state, visitorId),
            ]).Class("cw-room-inner"),
            Alignment.TopLeft, key: "cw-room-radio").Class("cw-room cw-room-radio");
    }

    public static Widget DeckVu(HouseSnapshot state)
    {
        double angle = -40.0 + Math.Clamp(state.VuLevel, 0, 3) * 26.0;
        return Container(
            Svg(92, 54, [
                SvgNode.Rect(2, 2, 88, 50, ("rx", "6"), ("fill", "#11181c"), ("stroke", "#d4a656"), ("stroke-width", "2.5")),
                SvgNode.Path("M14 40 A34 34 0 0 1 78 40", ("fill", "none"), ("stroke", "#a3e635"), ("stroke-width", "3")),
                SvgNode.Path("M58 18 A34 34 0 0 1 78 40", ("fill", "none"), ("stroke", "#f87171"), ("stroke-width", "3.5")),
                SvgNode.Group([
                    SvgNode.Line(46, 44, 46, 13, new Stroke(Color.Rgb(0xfef08a), 2.5, StrokeCap.Round)),
                ], ("transform", $"rotate({Num(angle)} 46 44)")),
                SvgNode.Circle(46, 44, 5, ("fill", "#d4a656")),
            ], viewBox: "0 0 92 54").Class("cw-vu-svg").AriaHidden(),
            key: "cw-deck-vu").Class("cw-vu-meter");
    }

    public static Widget DeckSteps(HouseSnapshot state, string visitorId)
    {
        List<Widget> rows = [];
        for (int v = 0; v < ClockworkWorld.VoiceCount; v++)
        {
            int voice = v;
            List<Widget> cells = [Text(VoiceNames[voice]).Class("cw-seq-label").AriaHidden()];
            for (int s = 0; s < ClockworkWorld.StepCount; s++)
            {
                int step = s;
                bool active = state.StepActive(voice, step);
                bool current = state.DeckPlaying && !state.Blackout && state.DeckStep == step;
                string cls = "cw-step " + VoiceClasses[voice]
                    + (active ? " cw-step-on" : "")
                    + (current ? " cw-step-now" : "");
                cells.Add(RawButton(
                    SizedBox(width: 1, height: 1),
                    Call(new ClockworkPage.ToggleStep(voice, step, visitorId)))
                    .Class(cls)
                    .Attr("data-cw-sfx", "step")
                    .Attr("aria-pressed", active ? "true" : "false")
                    .Attr("aria-label", $"{VoiceNames[voice]} step {step + 1}"));
            }
            rows.Add(Row(crossAxisAlignment: CrossAxisAlignment.Center, spacing: 5, children: cells).Class("cw-seq-row"));
        }
        return Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 6, children: rows),
            key: "cw-deck-steps").Class("cw-deck-grid");
    }

    public static Widget GreenhouseRoom(HouseSnapshot state, string visitorId)
    {
        var mood = MoodToken(state.GreenhouseMood);
        var tailAngle = state.CatAwake ? 34.0 : -4.0;
        return World.Place(725, 318,
            Stack([
                Container(SizedBox(width: 0, height: 0)).Class("cw-room-wash cw-wash-greenhouse").Attr("data-cw-mood", mood).AriaHidden(),
                // Rain streaks across glasshouse glazing
                state.RainOn
                    ? Svg(410, 178, [
                        .. RainStreaks(),
                    ], viewBox: "0 0 410 178").Class("cw-rain-layer").AriaHidden()
                    : SizedBox(width: 0, height: 0),
                Text("Greenhouse").Class("cw-room-label cw-label-greenhouse").AriaHidden(),
                LampPull(RoomId.Greenhouse, state.GreenhouseMood, visitorId, "cw-lamp-greenhouse", "Greenhouse"),
                // Glowing ferns (shine brightly in blackout mode)
                Svg(190, 128, [
                    SvgNode.Path("M30 122 C24 88 10 68 4 56 C22 64 34 84 40 122 Z", ("fill", "#2dd4bf"), ("stroke", "#0f766e"), ("stroke-width", "1.5")),
                    SvgNode.Path("M38 122 C42 82 54 46 68 28 C58 58 50 88 46 122 Z", ("fill", "#5eead4"), ("stroke", "#0f766e"), ("stroke-width", "1.5")),
                    SvgNode.Path("M44 122 C56 96 76 76 92 70 C74 86 58 104 52 122 Z", ("fill", "#34d399"), ("stroke", "#065f46"), ("stroke-width", "1.5")),
                    SvgNode.Path("M18 118 L58 118 L52 128 L24 128 Z", ("fill", "#b45309"), ("stroke", "#241910"), ("stroke-width", "1.5")),
                    SvgNode.Circle(132, 82, 5, ("fill", "#a7f3d0")),
                    SvgNode.Circle(154, 62, 4, ("fill", "#5eead4")),
                    SvgNode.Circle(118, 98, 3.5, ("fill", "#fde68a")),
                ], viewBox: "0 0 190 128").Class("cw-ferns-svg").AriaHidden(),
                // Rain brass lever
                RawButton(
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                        Container(SizedBox(width: 8, height: 8)).Class(state.RainOn ? "cw-led cw-led-cool" : "cw-led").AriaHidden(),
                        Text(state.RainOn ? "Rain on" : "Rain off").Class("cw-ctrl-tag"),
                    ]),
                    Call(new ClockworkPage.ToggleRain(visitorId)))
                    .Class("cw-rain-btn")
                    .Attr("data-cw-sfx", "lever")
                    .Attr("aria-pressed", state.RainOn ? "true" : "false")
                    .Attr("aria-label", state.RainOn ? "Stop rain on glasshouse" : "Start rain on glasshouse"),
                // Windowsill cat
                RawButton(
                    Stack([
                        Svg(108, 76, [
                            // Animated tail
                            SvgNode.Group([
                                SvgNode.Path("M76 58 Q96 42 92 22 Q90 14 84 18",
                                    new Stroke(Color.Rgb(0x1f2937), 8, StrokeCap.Round)),
                                SvgNode.Path("M76 58 Q96 42 92 22 Q90 14 84 18",
                                    new Stroke(Color.Rgb(0x374151), 5, StrokeCap.Round)),
                            ], ("transform", $"rotate({Num(tailAngle)} 76 58)")),
                            // Body & ears
                            SvgNode.El("ellipse", [("cx", "54"), ("cy", "54"), ("rx", "26"), ("ry", "15"), ("fill", "#1f2937"), ("stroke", "#0b0f19"), ("stroke-width", "2")]),
                            SvgNode.Circle(34, 42, 13, ("fill", "#1f2937"), ("stroke", "#0b0f19"), ("stroke-width", "2")),
                            SvgNode.Polygon([(23, 35), (27, 20), (35, 31)], ("fill", "#1f2937")),
                            SvgNode.Polygon([(36, 31), (44, 20), (47, 35)], ("fill", "#1f2937")),
                            // Eyes (open bright amber when awake, closed arcs when sleeping)
                            state.CatAwake
                                ? SvgNode.Group([
                                    SvgNode.Circle(29, 41, 3.2, ("fill", "#fbbf24")),
                                    SvgNode.Circle(39, 41, 3.2, ("fill", "#fbbf24")),
                                    SvgNode.Circle(29, 41, 1.3, ("fill", "#111827")),
                                    SvgNode.Circle(39, 41, 1.3, ("fill", "#111827")),
                                ])
                                : SvgNode.Group([
                                    SvgNode.Path("M26 42 Q29 45 32 42", new Stroke(Color.Rgb(0xd1d5db), 1.6, StrokeCap.Round)),
                                    SvgNode.Path("M36 42 Q39 45 42 42", new Stroke(Color.Rgb(0xd1d5db), 1.6, StrokeCap.Round)),
                                ]),
                            // Little pink nose
                            SvgNode.Circle(34, 46, 1.5, ("fill", "#f472b6")),
                        ], viewBox: "0 0 108 76").Class("cw-cat-svg").AriaHidden(),
                        state.CatAwake
                            ? Text(state.CatLine).Class("cw-cat-bubble").AriaHidden()
                            : SizedBox(width: 0, height: 0),
                    ], Alignment.TopCenter),
                    Call(new ClockworkPage.PetCat(visitorId)))
                    .Class("cw-cat-btn")
                    .Attr("data-cw-sfx", "cat")
                    .Attr("aria-label", state.CatAwake ? $"Window cat says {state.CatLine}" : "Wake the sleeping window cat"),
            ]).Class("cw-room-inner"),
            Alignment.TopLeft, key: "cw-room-greenhouse").Class("cw-room cw-room-greenhouse");
    }

    public static Widget BasementRoom(HouseSnapshot state, string visitorId)
    {
        var mood = MoodToken(state.BasementMood);
        double needleAngle = -115.0 + (state.BoilerPressure - ClockworkWorld.MinPressure) / (double)(ClockworkWorld.MaxPressure - ClockworkWorld.MinPressure) * 230.0;
        double breakerAngle = state.Blackout ? 50.0 : -38.0;
        bool hot = state.BoilerPressure >= 74 || state.SteamBurst;

        return World.Place(260, 578,
            Stack([
                Container(SizedBox(width: 0, height: 0)).Class("cw-room-wash cw-wash-basement").Attr("data-cw-mood", mood).AriaHidden(),
                Text("Boiler Cellar").Class("cw-room-label cw-label-basement").AriaHidden(),
                LampPull(RoomId.Basement, state.BasementMood, visitorId, "cw-lamp-basement", "Basement"),
                // Main fuse knife-switch breaker
                RawButton(
                    Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 2, children: [
                        Svg(78, 92, [
                            SvgNode.Rect(10, 6, 58, 76, ("rx", "5"), ("fill", "#1e293b"), ("stroke", "#d4a656"), ("stroke-width", "2.5")),
                            SvgNode.Circle(39, 20, 7, ("fill", state.Blackout ? "#ef4444" : "#22c55e"), ("stroke", "#0f172a"), ("stroke-width", "1.5")),
                            SvgNode.Rect(30, 34, 18, 36, ("rx", "3"), ("fill", "#0f172a")),
                            SvgNode.Group([
                                SvgNode.Line(39, 52, 39, 24, new Stroke(Color.Rgb(0xe5b963), 6, StrokeCap.Round)),
                                SvgNode.Rect(27, 20, 24, 9, ("rx", "3"), ("fill", "#b91c1c"), ("stroke", "#fde68a"), ("stroke-width", "1.5")),
                            ], ("transform", $"rotate({Num(breakerAngle)} 39 52)")),
                        ], viewBox: "0 0 78 92").Class("cw-breaker-svg").AriaHidden(),
                        Text(state.Blackout ? "Power off" : "Power on").Class("cw-ctrl-tag"),
                    ]),
                    Call(new ClockworkPage.ToggleBreaker(visitorId)))
                    .Class("cw-breaker-btn")
                    .Attr("data-cw-sfx", "breaker")
                    .Attr("aria-pressed", state.Blackout ? "true" : "false")
                    .Attr("aria-label", state.Blackout ? "Restore house power" : "Pull main breaker for blackout"),
                // Steam relief plume when blowoff triggers
                state.SteamBurst
                    ? Svg(150, 120, [
                        SvgNode.Circle(72, 86, 20, ("fill", "rgba(241,245,249,0.75)")),
                        SvgNode.Circle(52, 62, 24, ("fill", "rgba(226,232,240,0.68)")),
                        SvgNode.Circle(88, 52, 26, ("fill", "rgba(248,250,252,0.72)")),
                        SvgNode.Circle(72, 28, 22, ("fill", "rgba(241,245,249,0.52)")),
                    ], viewBox: "0 0 150 120").Class("cw-steam-plume").AriaHidden()
                    : SizedBox(width: 0, height: 0),
                // Boiler pressure gauge
                Container(
                    Svg(68, 68, [
                        SvgNode.Circle(34, 34, 31, ("fill", "#0f172a"), ("stroke", "#d4a656"), ("stroke-width", "3.5")),
                        SvgNode.Path("M14 48 A24 24 0 1 1 54 48", ("fill", "none"), ("stroke", "#cbd5e1"), ("stroke-width", "2.5")),
                        SvgNode.Path("M49 18 A24 24 0 0 1 54 48", ("fill", "none"), ("stroke", "#ef4444"), ("stroke-width", "4")),
                        SvgNode.Group([
                            SvgNode.Line(34, 34, 34, 12, new Stroke(hot ? Color.Rgb(0xf87171) : Color.Rgb(0xfde68a), 2.5, StrokeCap.Round)),
                        ], ("transform", $"rotate({Num(needleAngle)} 34 34)")),
                        SvgNode.Circle(34, 34, 4.5, ("fill", "#d4a656")),
                    ], viewBox: "0 0 68 68").Class("cw-gauge-svg").AriaHidden()).Class("cw-gauge"),
                // Red spoked boiler handwheel
                RawButton(
                    Svg(74, 74, [
                        SvgNode.Circle(37, 37, 29, ("fill", "none"), ("stroke", "#dc2626"), ("stroke-width", "8")),
                        SvgNode.Circle(37, 37, 29, ("fill", "none"), ("stroke", "#fca5a5"), ("stroke-width", "1.5")),
                        SvgNode.Line(37, 8, 37, 66, new Stroke(Color.Rgb(0xb91c1c), 6)),
                        SvgNode.Line(8, 37, 66, 37, new Stroke(Color.Rgb(0xb91c1c), 6)),
                        SvgNode.Circle(37, 37, 9, ("fill", "#e5b963"), ("stroke", "#1f140d"), ("stroke-width", "2")),
                    ], viewBox: "0 0 74 74").Class("cw-wheel-svg").AriaHidden(),
                    Call(new ClockworkPage.CrankBoiler(visitorId)))
                    .Class("cw-wheel-btn")
                    .Transform(rotation: state.ValveAngle)
                    .Animate(Pivot)
                    .Attr("data-cw-sfx", "valve")
                    .Attr("aria-label", $"Crank boiler valve, pressure {state.BoilerPressure} PSI"),
                // Boiler tally plate
                Text($"{state.BoilerPressure} PSI · {state.Blowoffs} pop{(state.Blowoffs == 1 ? "" : "s")}")
                    .Class(hot ? "cw-plaque cw-boiler-plaque cw-hot" : "cw-plaque cw-boiler-plaque"),
                CatchBasket(state),
            ]).Class("cw-room-inner"),
            Alignment.TopLeft, key: "cw-room-basement").Class("cw-room cw-room-basement");
    }

    public static Widget CatchBasket(HouseSnapshot state) =>
        Container(
            Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 2, children: [
                Text("Mail basket").Class("cw-basket-title"),
                Text($"{state.DeliveredCount} delivered").Class("cw-basket-count"),
            ]),
            key: "cw-catch-basket").Class("cw-catch-basket");

    public static Widget CapsulesLayer(HouseSnapshot state) =>
        World.Place(0, 0,
            World.Scene([], [.. state.Capsules.Select(CapsuleMarker)]),
            Alignment.TopLeft, key: "cw-capsules").Class("cw-layer-full");

    public static Widget CapsuleMarker(Capsule capsule)
    {
        var (x, y, angle) = TubePath.Sample(Math.Clamp(capsule.Progress, 0, 1));
        var left = new Signal<string>($"_cwPos.x{capsule.Id}");
        var top = new Signal<string>($"_cwPos.y{capsule.Id}");
        var pos = new Dictionary<string, string?>
        {
            [$"x{capsule.Id}"] = PercentX(x),
            [$"y{capsule.Id}"] = PercentY(y),
        };
        var body = Svg(34, 22, [
            SvgNode.Rect(2, 4, 30, 14, ("rx", "7"), ("fill", "#e5b963"), ("stroke", "#241910"), ("stroke-width", "2")),
            SvgNode.Rect(10, 4, 14, 14, ("fill", "#b45309")),
            SvgNode.Circle(17, 11, 3.2, ("fill", "#fef08a")),
        ], viewBox: "0 0 34 22").Transform(rotation: Math.Round(angle / 15) * 15).AriaHidden();
        var btn = RawButton(body, Js(() => Viewer.Follow(ViewId, CapsuleKey(capsule.Id).Value, 2.5)))
            .Class("cw-capsule-btn")
            .Attr("data-cw-sfx", "focus")
            .Attr("aria-label", $"Follow mail capsule {capsule.Id}");
        return World.Place(x, y, btn, Alignment.Center, key: CapsuleKey(capsule.Id))
            .Signals("_cwPos", pos)
            .Style(() => new() { Left = left.Value, Top = top.Value })
            .Animate(Glide);
    }

    public static Widget FirefliesLayer(HouseSnapshot state) =>
        World.Place(0, 0,
            World.Scene([], [.. state.Fireflies.Select(FireflyMarker)]),
            Alignment.TopLeft, key: "cw-fireflies").Class("cw-layer-full");

    public static Widget FireflyMarker(Firefly fly)
    {
        var left = new Signal<string>($"_cwFly.x{fly.Id}");
        var top = new Signal<string>($"_cwFly.y{fly.Id}");
        var pos = new Dictionary<string, string?>
        {
            [$"x{fly.Id}"] = PercentX(fly.X),
            [$"y{fly.Id}"] = PercentY(fly.Y),
        };
        var spark = Container(SizedBox(width: 10, height: 10))
            .Class("cw-firefly")
            .Var("--cw-hue", fly.Hue.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .AriaHidden();
        return World.Place(fly.X, fly.Y, spark, Alignment.Center, key: FireflyKey(fly.Id))
            .Signals("_cwFly", pos)
            .Style(() => new() { Left = left.Value, Top = top.Value })
            .Animate(FlyGlide);
    }

    public static Patch DiffCapsules(HouseSnapshot? previous, HouseSnapshot next)
    {
        if (previous is null) return Patch.Widgets(CapsulesLayer(next));
        var before = previous.Capsules.ToDictionary(c => c.Id);
        List<Widget> added = [];
        Dictionary<string, string?> coords = [];
        foreach (var cap in next.Capsules)
        {
            var (x, y, _) = TubePath.Sample(Math.Clamp(cap.Progress, 0, 1));
            if (!before.Remove(cap.Id, out var old))
            {
                added.Add(CapsuleMarker(cap));
            }
            else if (Math.Abs(old.Progress - cap.Progress) > 0.002)
            {
                coords[$"x{cap.Id}"] = PercentX(x);
                coords[$"y{cap.Id}"] = PercentY(y);
            }
        }
        foreach (var id in before.Keys)
            coords[$"x{id}"] = coords[$"y{id}"] = null;
        var patch = Patch.None;
        if (before.Count > 0) patch += Patch.Remove(before.Keys.Select(CapsuleKey));
        if (added.Count > 0) patch += Patch.Append("cw-capsules", added);
        if (coords.Count > 0) patch += Patch.Signals("_cwPos", coords);
        return patch;
    }

    public static Patch DiffFireflies(HouseSnapshot? previous, HouseSnapshot next)
    {
        if (previous is null) return Patch.Widgets(FirefliesLayer(next));
        var before = previous.Fireflies.ToDictionary(f => f.Id, StringComparer.Ordinal);
        List<Widget> added = [];
        Dictionary<string, string?> coords = [];
        foreach (var fly in next.Fireflies)
        {
            if (!before.Remove(fly.Id, out var old))
            {
                added.Add(FireflyMarker(fly));
            }
            else if (Math.Abs(old.X - fly.X) > 1 || Math.Abs(old.Y - fly.Y) > 1)
            {
                coords[$"x{fly.Id}"] = PercentX(fly.X);
                coords[$"y{fly.Id}"] = PercentY(fly.Y);
            }
        }
        foreach (var id in before.Keys)
            coords[$"x{id}"] = coords[$"y{id}"] = null;
        var patch = Patch.None;
        if (before.Count > 0) patch += Patch.Remove(before.Keys.Select(FireflyKey));
        if (added.Count > 0) patch += Patch.Append("cw-fireflies", added);
        if (coords.Count > 0) patch += Patch.Signals("_cwFly", coords);
        return patch;
    }

    public static Dictionary<string, string?> StateSignals(HouseSnapshot state) =>
        new() { ["blackout"] = state.Blackout ? "1" : "0" };

    private static Widget LampPull(RoomId room, RoomMood mood, string visitorId, string cls, string roomLabel)
    {
        var shadeColor = mood switch
        {
            RoomMood.Off => "#334155",
            RoomMood.Alt => room switch
            {
                RoomId.Attic => "#67e8f9",
                RoomId.Radio => "#f87171",
                RoomId.Greenhouse => "#fbbf24",
                _ => "#fb923c",
            },
            _ => "#fde68a",
        };
        return RawButton(
            Svg(30, 56, [
                SvgNode.Line(15, 0, 15, 22, new Stroke(Color.Rgb(0xd4a656), 2)),
                SvgNode.Polygon([(4, 34), (26, 34), (21, 20), (9, 20)],
                    ("fill", shadeColor), ("stroke", "#241910"), ("stroke-width", "1.5")),
                SvgNode.Line(15, 34, 15, 48, new Stroke(Color.Rgb(0xfde68a), 1.5)),
                SvgNode.Circle(15, 50, 3.8, ("fill", "#e5b963"), ("stroke", "#241910"), ("stroke-width", "1")),
            ], viewBox: "0 0 30 56").Class("cw-lamp-svg").AriaHidden(),
            Call(new ClockworkPage.CycleLamp(room, visitorId)))
            .Class("cw-lamp-btn " + cls)
            .Attr("data-cw-sfx", "switch")
            .Attr("aria-label", $"Cycle {roomLabel} lamp mood (currently {mood})");
    }

    private static Widget TapeReel(string cls) =>
        Svg(46, 46, [
            SvgNode.Circle(23, 23, 20, ("fill", "#1e1b18"), ("stroke", "#d4a656"), ("stroke-width", "3")),
            SvgNode.Circle(23, 23, 14, ("fill", "#332c24"), ("stroke", "#b47d34"), ("stroke-width", "1.5")),
            SvgNode.Line(23, 7, 23, 39, new Stroke(Color.Rgb(0xe5b963), 3)),
            SvgNode.Line(9, 31, 37, 15, new Stroke(Color.Rgb(0xe5b963), 3)),
            SvgNode.Line(9, 15, 37, 31, new Stroke(Color.Rgb(0xe5b963), 3)),
            SvgNode.Circle(23, 23, 5, ("fill", "#0b1120"), ("stroke", "#fde68a"), ("stroke-width", "1.5")),
        ], viewBox: "0 0 46 46").Class(cls).AriaHidden();

    private static string MoodToken(RoomMood mood) => mood switch
    {
        RoomMood.Alt => "alt",
        RoomMood.Off => "off",
        _ => "warm",
    };

    private static string Num(double value) =>
        Math.Round(value, 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static string PercentX(double x) => Length.Percent(Math.Round(x / WorldWidth * 100, 3)).Css;
    private static string PercentY(double y) => Length.Percent(Math.Round(y / WorldHeight * 100, 3)).Css;

    private static IEnumerable<SvgNode> RainStreaks()
    {
        var stroke = new Stroke(Color.Rgb(0x7dd3fc), 1.6, StrokeCap.Round);
        for (int i = 0; i < 16; i++)
        {
            double x = 24 + i * 24;
            double y = (i % 3) * 34;
            yield return SvgNode.Line(x, y, x - 16, y + 66, stroke);
            yield return SvgNode.Line(x - 10, y + 84, x - 26, y + 148, stroke);
        }
    }

    private static SvgNode[] BuildBackdrop()
    {
        List<SvgNode> nodes = [];

        // Sky gradient bands (deep indigo midnight to warm twilight horizon)
        nodes.Add(SvgNode.Rect(0, 0, WorldWidth, 320, ("fill", "#070c1a")));
        nodes.Add(SvgNode.Rect(0, 320, WorldWidth, 240, ("fill", "#0d1630")));
        nodes.Add(SvgNode.Rect(0, 560, WorldWidth, 250, ("fill", "#13203d")));
        nodes.Add(SvgNode.Rect(0, 800, WorldWidth, 100, ("fill", "#0c121e")));

        // Ambient decorative twinkling specks in sky
        (double X, double Y, double R)[] specks =
        [
            (74, 62, 1.8), (112, 152, 1.2), (195, 290, 1.5), (310, 42, 1.2),
            (540, 36, 1.8), (820, 48, 1.4), (960, 74, 1.9), (1085, 38, 1.3),
            (1265, 118, 1.6), (1345, 76, 1.8), (1375, 265, 1.4), (82, 345, 1.4),
            (142, 468, 1.2), (1325, 388, 1.7), (1368, 492, 1.2), (65, 622, 1.5),
        ];
        foreach (var (sx, sy, sr) in specks)
            nodes.Add(SvgNode.Circle(sx, sy, sr, ("fill", "#cbd5e1"), ("opacity", "0.75")));

        // Crescent moon with soft atmospheric halo
        nodes.Add(SvgNode.Circle(138, 112, 74, ("fill", "rgba(254,240,138,0.06)")));
        nodes.Add(SvgNode.Circle(138, 112, 46, ("fill", "rgba(254,240,138,0.09)")));
        nodes.Add(SvgNode.Circle(138, 112, 29, ("fill", "#fef08a")));
        nodes.Add(SvgNode.Circle(150, 104, 25, ("fill", "#070c1a")));

        // Distant rolling hill silhouettes
        nodes.Add(SvgNode.Path("M0 800 L0 690 Q175 615 360 710 Q600 660 860 725 Q1160 635 1440 700 L1440 800 Z", ("fill", "#0f1a2e")));
        nodes.Add(SvgNode.Path("M0 805 L0 742 Q220 712 460 770 Q840 725 1190 765 Q1340 738 1440 755 L1440 805 Z", ("fill", "#0a101d")));

        // Chimney on right side of roof
        nodes.Add(SvgNode.Rect(1082, 48, 44, 82, ("fill", "#3c2621"), ("stroke", "#1a110d"), ("stroke-width", "2")));
        nodes.Add(SvgNode.Rect(1076, 42, 56, 12, ("rx", "2"), ("fill", "#52352c"), ("stroke", "#1a110d"), ("stroke-width", "2")));
        nodes.Add(SvgNode.Circle(1108, 28, 9, ("fill", "rgba(203,213,225,0.2)")));
        nodes.Add(SvgNode.Circle(1126, 16, 12, ("fill", "rgba(203,213,225,0.14)")));

        // Roof silhouette & copper eaves
        nodes.Add(SvgNode.Polygon([(218, 134), (275, 96), (1168, 96), (1222, 134)],
            ("fill", "#1f3d3e"), ("stroke", "#d4a656"), ("stroke-width", "3")));
        // Decorative roof ridge cresting
        for (int rx = 290; rx <= 1150; rx += 40)
            nodes.Add(SvgNode.Line(rx, 96, rx + 20, 96, new Stroke(Color.Rgb(0xe5b963), 3)));

        // Attic observatory copper cupola opening frame
        nodes.Add(SvgNode.Path("M295 128 Q440 30 585 128 Z", ("fill", "#0a1326"), ("stroke", "#d4a656"), ("stroke-width", "4")));
        nodes.Add(SvgNode.Path("M320 128 Q440 50 560 128", ("fill", "none"), ("stroke", "#3d7a76"), ("stroke-width", "2")));

        // Main brick exterior shell & foundation stone plinth
        nodes.Add(SvgNode.Rect(236, 122, 968, 686, ("rx", "4"), ("fill", "#231a16"), ("stroke", "#b47d34"), ("stroke-width", "4")));
        nodes.Add(SvgNode.Rect(216, 800, 1008, 36, ("rx", "3"), ("fill", "#2a2e38"), ("stroke", "#64748b"), ("stroke-width", "2")));
        // Masonry quoins on outer edges
        for (int qy = 136; qy < 792; qy += 38)
        {
            nodes.Add(SvgNode.Rect(236, qy, 20, 22, ("fill", "#342720"), ("stroke", "#18110e"), ("stroke-width", "1")));
            nodes.Add(SvgNode.Rect(1184, qy, 20, 22, ("fill", "#342720"), ("stroke", "#18110e"), ("stroke-width", "1")));
        }

        // Brass address plaque on outer plinth
        nodes.Add(SvgNode.Rect(596, 806, 248, 24, ("rx", "3"), ("fill", "#1e1610"), ("stroke", "#d4a656"), ("stroke-width", "1.5")));
        nodes.Add(SvgNode.Text(720, 822, "NO. 7 CLOCKWORK HOUSE",
            ("fill", "#f5e6c8"), ("font-size", "12"), ("font-weight", "700"), ("letter-spacing", "1.4"), ("text-anchor", "middle")));

        // Room interior recesses
        // 1. Attic Observatory (260, 128, 920, 180)
        nodes.Add(SvgNode.Rect(260, 128, 920, 180, ("fill", "#1e2738")));
        // Celestial wall chart on right wall of attic
        nodes.Add(SvgNode.Rect(652, 162, 128, 84, ("rx", "3"), ("fill", "#0e1d36"), ("stroke", "#d4a656"), ("stroke-width", "2")));
        nodes.Add(SvgNode.Circle(716, 204, 28, ("fill", "none"), ("stroke", "#67e8f9"), ("stroke-width", "1"), ("stroke-dasharray", "3 3")));
        nodes.Add(SvgNode.Circle(704, 194, 2.5, ("fill", "#fde68a")));
        nodes.Add(SvgNode.Circle(730, 212, 2, ("fill", "#e0f2fe")));
        nodes.Add(SvgNode.Line(704, 194, 730, 212, new Stroke(Color.Rgb(0x93c5fd), 1)));
        // Attic wooden desk under pneumatic plunger
        nodes.Add(SvgNode.Rect(838, 266, 290, 42, ("fill", "#3b2416"), ("stroke", "#1c110b"), ("stroke-width", "2")));

        // 2. Radio & Tape Booth (260, 318, 455, 250)
        nodes.Add(SvgNode.Rect(260, 318, 455, 250, ("fill", "#2c1e16")));
        // Acoustic walnut wall slats
        for (int wx = 278; wx < 704; wx += 22)
            nodes.Add(SvgNode.Line(wx, 326, wx, 558, new Stroke(Color.Rgb(0x3a281d), 6)));
        // Console chassis desk
        nodes.Add(SvgNode.Rect(284, 428, 412, 126, ("rx", "6"), ("fill", "#1a1411"), ("stroke", "#b47d34"), ("stroke-width", "2.5")));

        // 3. Midnight Greenhouse (725, 318, 455, 250)
        nodes.Add(SvgNode.Rect(725, 318, 455, 250, ("fill", "#10232b")));
        // Arched conservatory glass window showing night sky
        nodes.Add(SvgNode.Path("M752 486 L752 384 Q952 318 1152 384 L1152 486 Z",
            ("fill", "#0b1a2e"), ("stroke", "#52797a"), ("stroke-width", "3")));
        for (int gx = 808; gx <= 1096; gx += 72)
            nodes.Add(SvgNode.Line(gx, 355, gx, 486, new Stroke(Color.Rgb(0x36595b), 2.5)));
        nodes.Add(SvgNode.Line(752, 428, 1152, 428, new Stroke(Color.Rgb(0x36595b), 2.5)));
        // Terracotta potting floor & wooden windowsill for cat
        nodes.Add(SvgNode.Rect(725, 486, 455, 82, ("fill", "#2a1f1c")));
        nodes.Add(SvgNode.Rect(746, 484, 414, 14, ("rx", "2"), ("fill", "#5c3b28"), ("stroke", "#241710"), ("stroke-width", "2")));

        // 4. Basement Boiler & Fuse Box (260, 578, 920, 214)
        nodes.Add(SvgNode.Rect(260, 578, 920, 214, ("fill", "#1a1d24")));
        // Vaulted cellar stone arches
        nodes.Add(SvgNode.Path("M260 792 L260 638 Q420 578 580 638 Q720 578 860 638 Q1020 578 1180 638 L1180 792 Z",
            ("fill", "#222630"), ("opacity", "0.75")));
        // Riveted cast-iron boiler tank in center
        nodes.Add(SvgNode.Rect(584, 616, 206, 174, ("rx", "42"), ("fill", "#343b46"), ("stroke", "#111318"), ("stroke-width", "4")));
        nodes.Add(SvgNode.Rect(610, 738, 154, 34, ("rx", "6"), ("fill", "#1f120b"), ("stroke", "#d4a656"), ("stroke-width", "2")));
        // Glowing firebox embers
        nodes.Add(SvgNode.Rect(622, 746, 130, 18, ("rx", "4"), ("fill", "#f97316"), ("opacity", "0.85")));
        nodes.Add(SvgNode.Rect(640, 750, 94, 10, ("rx", "3"), ("fill", "#fde047"), ("opacity", "0.85")));
        // Brass relief whistle pipe rising from top of boiler
        nodes.Add(SvgNode.Rect(674, 588, 22, 32, ("fill", "#b47d34"), ("stroke", "#1a1410"), ("stroke-width", "2")));
        // Catch basket frame on right
        nodes.Add(SvgNode.Rect(988, 718, 134, 68, ("rx", "8"), ("fill", "#2d2118"), ("stroke", "#d4a656"), ("stroke-width", "3")));

        // Timber floor beams separating floors
        nodes.Add(SvgNode.Rect(256, 308, 928, 10, ("fill", "#4d321f"), ("stroke", "#1a110b"), ("stroke-width", "1.5")));
        nodes.Add(SvgNode.Rect(256, 568, 928, 10, ("fill", "#4d321f"), ("stroke", "#1a110b"), ("stroke-width", "1.5")));
        nodes.Add(SvgNode.Rect(715, 318, 10, 250, ("fill", "#4d321f"), ("stroke", "#1a110b"), ("stroke-width", "1.5")));

        // Pneumatic glass-and-copper tube from shared PathGeometry
        nodes.Add(TubePath.Draw(new Stroke(Color.Rgb(0xb47d34), 22, StrokeCap.Round, StrokeJoin.Round)));
        nodes.Add(TubePath.Draw(new Stroke(Color.Rgb(0x132b38), 16, StrokeCap.Round, StrokeJoin.Round)));
        nodes.Add(TubePath.Draw(new Stroke(Color.Rgb(0x67e8f9), 5, StrokeCap.Round, StrokeJoin.Round, 14, 24)));
        // Riveted brass collar rings along tube
        for (int i = 1; i < 10; i++)
        {
            var (tx, ty, tang) = TubePath.Sample(i / 10.0);
            nodes.Add(SvgNode.Group([
                SvgNode.Line(0, -11, 0, 11, new Stroke(Color.Rgb(0xe5b963), 4, StrokeCap.Round)),
            ], ("transform", $"translate({Num(tx)} {Num(ty)}) rotate({Num(tang)})")));
        }

        // Attic decorative spire finials on left and right
        nodes.Add(SvgNode.Line(228, 134, 228, 104, new Stroke(Color.Rgb(0xd4a656), 3, StrokeCap.Round)));
        nodes.Add(SvgNode.Circle(228, 100, 4.5, ("fill", "#e5b963")));
        nodes.Add(SvgNode.Line(1212, 134, 1212, 104, new Stroke(Color.Rgb(0xd4a656), 3, StrokeCap.Round)));
        nodes.Add(SvgNode.Circle(1212, 100, 4.5, ("fill", "#e5b963")));

        return [.. nodes];
    }
}
