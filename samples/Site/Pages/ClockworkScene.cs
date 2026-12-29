using System.Globalization;
using Clockwork;

namespace Site.Pages;

public static partial class ClockworkScene
{
    public const string ViewId = "cw-view";
    public const string HouseId = "cw-house";
    public const double WorldWidth = 1440;
    public const double WorldHeight = 900;

    public static readonly CoordinateSpace World = new(WorldWidth, WorldHeight);

    public static readonly Signal<bool> Muted = new("_cwMuted");
    public static readonly Signal<double> Zoom = new("_cwZoom");
    public static readonly Signal<string> BlackoutSignal = new("_cwState.blackout");
    public static readonly Signal<string> MobileTab = new("_cwTab");
    public static readonly Signal<string> StarDraft = new("cwStarNote");

    // What Clockwork.js sees in the browser: the camera and the sequencer.
    public static readonly Signal<bool> Overview = new("_cwOverview");
    public static readonly Signal<bool> Moving = new("_cwMoving");
    public static readonly Signal<int> Voices = new("_cwVoices");

    // Shared blown-glass pneumatic tube routed cleanly along floor joists and the left shaft.
    public static readonly PathGeometry TubePath = PathGeometry.Begin(1048, 250)
        .LineTo(1118, 250)
        .QuadraticTo(1152, 250, 1152, 282)
        .LineTo(1152, 290)
        .QuadraticTo(1152, 314, 1126, 314)
        .LineTo(324, 314)
        .QuadraticTo(282, 314, 282, 356)
        .LineTo(282, 534)
        .QuadraticTo(282, 574, 322, 574)
        .LineTo(1018, 574)
        .QuadraticTo(1056, 574, 1056, 614)
        .LineTo(1056, 722);

    private static readonly SvgNode Backdrop = SvgNode.Freeze(BuildBackdrop());
    private static readonly string[] VoiceNames = ["Chime", "Tick", "Hum"];

    // Each room lays out its contraptions in percentages of its own width and height.
    private static readonly CoordinateSpace Room = new(100, 100);

    private static Widget At(this Widget child, double x, double y, double? width = null, double? height = null,
        Alignment? anchor = null, Key? key = null) =>
        Room.Place(x, y, child, anchor ?? Alignment.TopLeft, key, width, height);

    public static Key CapsuleKey(int id) => $"cw-cap-{id}";
    public static Key FireflyKey(string id) => $"cw-fly-{id}";

    public static Widget ViewerStage(HouseSnapshot state, string visitorId) =>
        InteractiveViewer(ViewId, "No. 7 Clockwork House cutaway. Pan, zoom, or click contraptions.",
            World.Scene([Backdrop], [
                World.Place(720, 460, SizedBox(width: 1, height: 1), Alignment.Center, key: "cw-house-center")
                    .Class("cw-anchor").Styled(ClockworkLayout.PointLike).AriaHidden(),
                World.Place(720, 480, SizedBox(width: 1, height: 1), Alignment.Center, key: "cw-attic-center")
                    .Class("cw-anchor").Styled(ClockworkLayout.PointLike).AriaHidden(),
                Atmosphere(state),
                SkyRain(state),
                StarsLayer(state, visitorId),
                AtticRoom(state, visitorId),
                RadioRoom(state, visitorId),
                GreenhouseRoom(state, visitorId),
                BasementRoom(state, visitorId),
                CapsulesLayer(state),
                FirefliesLayer(state),
            ], key: "cw-world").Class("cw-world").Styled(ClockworkLayout.World),
            minScale: 1, maxScale: 5, panFromControls: true, glide: TimeSpan.FromMilliseconds(380))
            .Class("cw-viewer").Styled(ClockworkLayout.Viewer)
            .On(Viewer.Settled, e => Zoom.Value = e.Scale);

    public static Widget AudioCueNode(HouseSnapshot state) =>
        Container(SizedBox(width: 0, height: 0), key: "cw-audio-cue")
            .Class("cw-sr-only").Styled(ClockworkLayout.ScreenReaderOnly)
            .Attr("data-cw-cue", $"{state.LastCue.Seq}:{state.LastCue.Tokens}")
            .Attr("data-cw-amb", AmbienceFor(state));

    public static Widget Ticker(AudioCue cue) =>
        Text(cue.Caption, key: "cw-ticker").Class("cw-ticker").Styled(ClockworkLook.Ticker).AsStatus();

    /// <summary>
    /// The phone's thumb actions. Only the button for the room in view shows, chosen by the tab signal,
    /// so the server renders every label.
    /// </summary>
    public static Widget ThumbActions(HouseSnapshot state, string visitorId)
    {
        Widget Pill(string room, string label, string sfx, Expr action) =>
            RawButton(Text(label), action)
                .Class("cw-thumb-btn").Styled(ClockworkLook.ThumbButton).Tints()
                .ClassWhen("cw-overview", () => Overview.Value)
                .Show(() => MobileTab.Value == room)
                .Attr("data-cw-sfx", sfx);

        return Column(crossAxisAlignment: CrossAxisAlignment.End, spacing: 8, children: [
            Pill("attic", state.DomeOpen ? "Shut dome" : "Open dome", "dome", Call(new ClockworkPage.ToggleDome(visitorId))),
            Pill("radio", state.DeckPlaying ? "Pause tape" : "Play tape", "switch", Call(new ClockworkPage.ToggleDeck(visitorId))),
            Pill("greenhouse", state.RainOn ? "Stop rain" : "Start rain", "lever", Call(new ClockworkPage.ToggleRain(visitorId))),
            Pill("basement", "Crank boiler", "valve", Call(new ClockworkPage.CrankBoiler(visitorId))),
        ], key: "cw-thumb").Class("cw-thumb").Styled(ClockworkLook.Thumb);
    }

    public static Widget RideButton(HouseSnapshot state, string visitorId)
    {
        var icon = Svg(18, 11, [
            SvgNode.Rect(1, 2, 26, 12, ("rx", "6"), ("fill", "currentColor"), ("fill-opacity", "0.18"), ("stroke", "currentColor"), ("stroke-width", "1.8")),
            SvgNode.Line(8, 2, 8, 14, new Stroke(Color.Rgb(0x14100b), 2.2)),
            SvgNode.Line(20, 2, 20, 14, new Stroke(Color.Rgb(0x14100b), 2.2)),
            SvgNode.Line(11.5, 5.5, 16.5, 5.5, new Stroke(Color.Rgb(0x14100b), 1.4, StrokeCap.Round)),
        ], viewBox: "0 0 28 16").Class("cw-ride-icon").Styled(ClockworkLayout.RideIcon).AriaHidden();

        if (state.Capsules.Length > 0)
        {
            var targetId = CapsuleKey(state.Capsules[0].Id).Value;
            return RawButton(
                Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                    icon,
                    Text("Follow mail"),
                ]),
                Js(() => Viewer.Follow(ViewId, targetId, 2.5)), key: "cw-ride-btn")
                .Class("cw-ride-follow").Styled(ClockworkLook.RideButton).Tints()
                .ClassWhen("cw-overview", () => Overview.Value)
                .Attr("data-cw-sfx", "focus")
                .Attr("aria-label", "Follow moving pneumatic capsule");
        }
        return RawButton(
            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                icon,
                Text("Send mail"),
            ]),
            Call(new ClockworkPage.SendCapsule(visitorId)), key: "cw-ride-btn")
            .Class("cw-ride-send").Styled(ClockworkLook.RideButton).Tints()
                .ClassWhen("cw-overview", () => Overview.Value)
                .ClassWhen("cw-away", () => MobileTab.Value == "radio" || MobileTab.Value == "greenhouse"
                    || MobileTab.Value == "basement")
            .Attr("data-cw-sfx", "capsule")
            .Attr("aria-label", "Send pneumatic capsule from the attic");
    }

    public static Widget StarsLayer(HouseSnapshot state, string visitorId) =>
        World.Place(0, 0,
            World.Scene([], [
                SightLine(state),
                .. state.Stars.Select((star, i) => StarSpot(star, i, visitorId, state.ScopedStar == i)),
            ]),
            Alignment.TopLeft, key: "cw-stars").Class("cw-layer-full").Styled(ClockworkLayout.Overlay);

    /// <summary>A dashed brass sight line from the observatory dome to the star that the telescope is aimed at.</summary>
    private static Widget SightLine(HouseSnapshot state)
    {
        if (state.ScopedStar < 0) return SizedBox(width: 0, height: 0);
        var (sx, sy) = ClockworkWorld.StarPositions[state.ScopedStar];
        return World.Place(0, 0,
            Svg(WorldWidth, WorldHeight, [
                SvgNode.Line(ClockworkWorld.DomeX, ClockworkWorld.DomeY - 20, sx, sy,
                    ("stroke", "#f2d28a"), ("stroke-width", "1.4"), ("stroke-dasharray", "2 7"), ("stroke-linecap", "round"), ("class", "cw-sight")).Plays(ClockworkMotion.Sight, TimeSpan.FromSeconds(1.4)),
            ], viewBox: $"0 0 {Num(WorldWidth)} {Num(WorldHeight)}").Class("cw-sight-svg").Styled(ClockworkLayout.Inert).AriaHidden(),
            Alignment.TopLeft, key: "cw-sightline").Class("cw-layer-full").Styled(ClockworkLayout.Overlay);
    }

    private static Widget StarSpot(StarNote star, int index, string visitorId, bool scoped)
    {
        var (x, y) = ClockworkWorld.StarPositions[index];
        bool etched = star.Text.Length > 0;
        var popKey = $"cw-star-pop-{index}";
        var starArt = Svg(36, 36, [
            SvgNode.Circle(18, 18, etched ? 14 : 10, ("fill", etched ? "rgba(246,204,118,0.18)" : "rgba(196,226,255,0.13)")),
            SvgNode.Path("M18 5 L20.4 15.2 L30 18 L20.4 20.8 L18 31 L15.6 20.8 L6 18 L15.6 15.2 Z",
                ("fill", etched ? "#f7d486" : "#dceeff"),
                ("stroke", etched ? "#9f6e2b" : "#6ca5cf"),
                ("stroke-width", "0.9")),
            SvgNode.Circle(18, 18, 2.2, ("fill", "#fffdf5")),
        ], viewBox: "0 0 36 36").Class("cw-star-svg").AriaHidden();

        var trigger = RawButton(
            Stack([
                starArt,
                etched ? Container(SizedBox(width: 5, height: 5)).Class("cw-star-dot").Styled(ClockworkLayout.StarDot).AriaHidden() : SizedBox(width: 0, height: 0),
            ], Alignment.Center),
            command: Command.TogglePopover(popKey))
            .Class(scoped ? "cw-star-btn cw-star-scoped" : "cw-star-btn").Styled(ClockworkLayout.Star).TouchTarget(46)
            .Eases(Eased.Scale, 90.Ms(), Curve.EaseOut)
            .Eases(Eased.Filter, 240.Ms())
            .Anchor(popKey)
            .Attr("data-cw-sfx", "star")
            .Attr("aria-label", etched ? $"Star {index + 1}: {star.Text}" : $"Star {index + 1}: empty, click to etch a note");

        var noteText = etched ? star.Text : "Unclaimed star. Inscribe a short note in the sky.";
        var popover = Container(
            width: 256,
            child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Text($"Star {index + 1} · Glass Plate").Styled(ClockworkLook.PlateTitle),
                Text(noteText).Styled(etched ? ClockworkLook.PlateNote : ClockworkLook.PlateEmpty),
                SizedBox(width: 224, child:
                    TextField(StarDraft, placeholder: "Up to 48 chars...",
                        onSubmit: Call(new ClockworkPage.SetStar(index, visitorId), SignalFilter.Only(StarDraft)))
                    .Class("cw-pop-input").Styled(ClockworkLayout.PopInput)),
                Row(spacing: 8, children: [
                    Expanded(RawButton(Text("Etch note"), Call(new ClockworkPage.SetStar(index, visitorId), SignalFilter.Only(StarDraft)))
                        .Styled(ClockworkLook.PopPrimary)
                        .Attr("data-cw-sfx", "star")),
                    RawButton(Text("Close"), command: Command.HidePopover(popKey))
                        .Styled(ClockworkLook.PopButton),
                ]),
            ]), key: popKey)
            .Popover(PopoverMode.Auto)
            .Enters(new Frame(Opacity: 0, Scale: 0.94), 180.Ms(), Curve.EaseOut)
            .Leaves(new Frame(Opacity: 0, Scale: 0.96), 120.Ms(), Curve.EaseIn)
            .Class("cw-star-popover").Styled(ClockworkLook.GlassPlate)
            .AnchoredTo(popKey, gap: 12);

        // The telescope reads an etched note aloud: the plate appears beside the star it is aimed at.
        Widget etching = scoped && etched
            ? Text(star.Text).Class(x < 400 ? "cw-star-etching cw-etch-left" : x > 1040 ? "cw-star-etching cw-etch-right" : "cw-star-etching").Styled(ClockworkLook.Etching).AriaHidden()
            : SizedBox(width: 0, height: 0);

        return World.Place(x, y,
            Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                trigger,
                etching,
                popover,
            ]),
            Alignment.Center);
    }

    public static Widget AtticRoom(HouseSnapshot state, string visitorId)
    {
        var scopeAngle = state.Telescope switch
        {
            SkyTarget.Moon => -32.0,
            SkyTarget.Saturn => -12.0,
            _ => 8.0,
        };
        // The shell rolls sideways along the roof like a real sliding dome, leaving a clear slot over the telescope.
        var domeSlideX = state.DomeOpen ? 128.0 : 0.0;
        var domeRotate = 0.0;
        var sendLabel = state.Capsules.Length >= ClockworkWorld.MaxCapsules
            ? "Tubes full"
            : state.Capsules.Length == 0 ? "Send mail" : $"Send {state.Capsules.Length}/{ClockworkWorld.MaxCapsules}";

        return World.Place(260, 128,
            Stack([
                Wash(state, state.AtticMood, Color.Rgb(0x7dd3fc), 0.12),
                AtticFx(state),
                // Riveted copper observatory cupola shutter
                RawButton(
                    Svg(248, 92, [
                        SvgNode.El("defs", [], [
                            SvgNode.El("linearGradient", [("id", "cw-dome-copper"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#4c8a82")]),
                                SvgNode.El("stop", [("offset", "55%"), ("stop-color", "#2d605b")]),
                                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#1c3c3a")]),
                            ]),
                        ]),
                        SvgNode.Path("M12 80 Q124 -8 236 80 L220 84 Q124 12 28 84 Z",
                            ("fill", "url(#cw-dome-copper)"), ("stroke", "#c99b4f"), ("stroke-width", "2.6")),
                        SvgNode.Path("M36 72 Q124 6 212 72",
                            ("fill", "none"), ("stroke", "#7db8af"), ("stroke-width", "1.3"), ("opacity", "0.65")),
                        // Rivet dots along curved arch
                        SvgNode.Circle(52, 62, 1.6, ("fill", "#e5c176")),
                        SvgNode.Circle(84, 44, 1.6, ("fill", "#e5c176")),
                        SvgNode.Circle(124, 34, 1.8, ("fill", "#e5c176")),
                        SvgNode.Circle(164, 44, 1.6, ("fill", "#e5c176")),
                        SvgNode.Circle(196, 62, 1.6, ("fill", "#e5c176")),
                        SvgNode.Circle(124, 47, 5.5, ("fill", "#d4a656"), ("stroke", "#1c130c"), ("stroke-width", "1.4")),
                        SvgNode.Circle(122.5, 45.5, 1.6, ("fill", "#f8e3ab")),
                    ], viewBox: "0 0 248 92").Class("cw-dome-svg").AriaHidden(),
                    Call(new ClockworkPage.ToggleDome(visitorId)))
                    .Class("cw-dome-btn").TouchTarget(46)
                    .Transform(x: domeSlideX, rotation: domeRotate)
                    .Presses()
                    .Eases(Eased.Transform, 380.Ms(), Curve.EaseInOut)
                    .Attr("data-cw-sfx", "dome")
                    .Attr("aria-label", state.DomeOpen ? "Close observatory dome" : "Open observatory dome").At(5.5, -28, 28.5),
                // Sculpted brass refractor telescope on turned mahogany tripod
                RawButton(
                    Svg(138, 98, [
                        SvgNode.El("defs", [], [
                            SvgNode.El("linearGradient", [("id", "cw-brass-tube"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#f2d28a")]),
                                SvgNode.El("stop", [("offset", "45%"), ("stop-color", "#c48c3e")]),
                                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#6e481a")]),
                            ]),
                        ]),
                        // Soft tripod floor shadow
                        SvgNode.El("ellipse", [("cx", "68"), ("cy", "93"), ("rx", "34"), ("ry", "4"), ("fill", "rgba(0,0,0,0.42)")]),
                        // Mahogany tripod legs
                        SvgNode.Line(68, 56, 36, 92, new Stroke(Color.Rgb(0x4a2c17), 5.5, StrokeCap.Round)),
                        SvgNode.Line(68, 56, 100, 92, new Stroke(Color.Rgb(0x3a2110), 5.5, StrokeCap.Round)),
                        SvgNode.Line(68, 56, 68, 93, new Stroke(Color.Rgb(0x7c4f2c), 4.2, StrokeCap.Round)),
                        SvgNode.Line(48, 78, 88, 78, new Stroke(Color.Rgb(0xb88b43), 2)),
                        // Brass yoke mount
                        SvgNode.Circle(68, 55, 7.5, ("fill", "#c99b4f"), ("stroke", "#22150c"), ("stroke-width", "1.5")),
                        SvgNode.Circle(68, 55, 3, ("fill", "#f8e3ab")),
                        // Rotating refractor tube
                        SvgNode.Group([
                            SvgNode.Rect(24, 46, 80, 14, ("rx", "3"), ("fill", "url(#cw-brass-tube)"), ("stroke", "#22150c"), ("stroke-width", "1.8")),
                            SvgNode.Rect(98, 42, 18, 22, ("rx", "2"), ("fill", "url(#cw-brass-tube)"), ("stroke", "#22150c"), ("stroke-width", "1.8")),
                            SvgNode.Rect(114, 45, 5, 16, ("rx", "1"), ("fill", "#7cc5ed"), ("opacity", "0.75")),
                            SvgNode.Rect(12, 49, 14, 8, ("rx", "1.5"), ("fill", "#1f2736"), ("stroke", "#c99b4f"), ("stroke-width", "1.4")),
                            SvgNode.Rect(48, 45, 6, 16, ("fill", "#8c5c22")),
                            SvgNode.Rect(78, 45, 5, 16, ("fill", "#8c5c22")),
                            // Finder scope on top
                            SvgNode.Rect(40, 39, 32, 4.5, ("rx", "2"), ("fill", "#d4a656"), ("stroke", "#22150c"), ("stroke-width", "1")),
                        ], ("transform", $"rotate({Num(scopeAngle)} 68 53)")),
                    ], viewBox: "0 0 138 98").Class("cw-scope-svg").AriaHidden(),
                    Call(new ClockworkPage.SlewTelescope(visitorId)))
                    .Class(state.DomeOpen && state.RainOn ? "cw-scope-btn cw-scope-wet" : "cw-scope-btn").Styled(ClockworkLayout.Scope).TouchTarget(46).Presses()
                    .Attr("data-cw-sfx", "lever")
                    .Attr("aria-label", $"Slew telescope, currently aimed at {state.Telescope}").At(12.5, 38, 17),
                Text(state.DomeOpen ? "Dome open" : "Dome shut").Class("cw-dome-tag").Styled(ClockworkLayout.Inert).Styled(ClockworkLook.BrassTag).AriaHidden().At(9, 9),
                Text(state.ScopedStar >= 0 ? $"{state.Telescope} · star {state.ScopedStar + 1}" : state.Telescope.ToString()).Class("cw-scope-plaque").Styled(ClockworkLayout.Inert).Styled(ClockworkLook.BrassTag).AriaHidden().At(29, 78),
                Text("Observatory").Class("cw-label-attic").Styled(ClockworkLayout.AtticLabel).Styled(ClockworkLook.BeamPlate).AriaHidden().At(42.5, 3),
                LampPull(RoomId.Attic, state.AtticMood, visitorId, 56.5, 3.4, "Attic"),
                // Pneumatic despatch plunger mounted into oak desk
                RawButton(
                    Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 2, children: [
                        Svg(52, 56, [
                            SvgNode.El("linearGradient", [("id", "cw-plunger-brass"), ("x1", "0"), ("y1", "0"), ("x2", "1"), ("y2", "0")], [
                                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#7a511c")]),
                                SvgNode.El("stop", [("offset", "45%"), ("stop-color", "#e8c474")]),
                                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#6e4718")]),
                            ]),
                            SvgNode.Rect(8, 22, 36, 30, ("rx", "4"), ("fill", "url(#cw-plunger-brass)"), ("stroke", "#1c120b"), ("stroke-width", "1.8")),
                            SvgNode.Rect(19, 8, 14, 15, ("fill", "url(#cw-plunger-brass)"), ("stroke", "#1c120b"), ("stroke-width", "1.6")),
                            SvgNode.Rect(4, 3, 44, 10, ("rx", "4"), ("fill", "#9b2226"), ("stroke", "#e5c176"), ("stroke-width", "1.4")),
                            SvgNode.Line(10, 6, 42, 6, new Stroke(Color.Rgb(0xe07a7a), 1.4, StrokeCap.Round)),
                            SvgNode.Circle(26, 37, 7, ("fill", "#261a12"), ("stroke", "#e5c176"), ("stroke-width", "1.4")),
                            SvgNode.Circle(26, 37, 3, ("fill", "#d4a656")),
                        ], viewBox: "0 0 52 56").Class("cw-plunger-svg").Styled(ClockworkLayout.Plunger).AriaHidden(),
                        Text(sendLabel).Styled(ClockworkLook.BrassTag),
                        Text($"Tubes ×{state.TubeSpeed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}").Class(state.TubeSpeed >= 1.5 ? "cw-tube-speed cw-hot" : "cw-tube-speed").Styled(ClockworkLayout.TubeSpeed).Styled(ClockworkLook.SmallTag),
                    ]),
                    Call(new ClockworkPage.SendCapsule(visitorId)))
                    .Class("cw-plunger-btn").TouchTarget(46).Presses()
                    .Attr("data-cw-sfx", "capsule")
                    .Attr("aria-label", "Send pneumatic mail capsule").At(80.5, 37, 8),
            ]).Class("cw-room-inner").Styled(ClockworkLayout.RoomBody),
            Alignment.TopLeft, key: "cw-room-attic", width: 920, height: 180).Class("cw-room cw-room-attic").Styled(ClockworkLayout.Room);
    }

    public static Widget RadioRoom(HouseSnapshot state, string visitorId)
    {
        var spinning = state.DeckPlaying && !state.Blackout;
        return World.Place(260, 318,
            Stack([
                Wash(state, state.RadioMood, Color.Rgb(0xdc443c), 0.16),
                RadioFx(state),
                Text("Radio Booth").Styled(ClockworkLook.BeamPlate).AriaHidden().At(9.5, 4),
                LampPull(RoomId.Radio, state.RadioMood, visitorId, 84, 6.8, "Radio booth"),
                // Reel-to-reel brass tape transport with magnetic tape thread
                RawButton(
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        TapeReel(spinning),
                        Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                            Text(state.DeckPlaying ? "Playing" : "Paused").Styled(ClockworkLook.SmallTag),
                            Container(SizedBox(width: 9, height: 9)).Class(state.DeckPlaying ? "cw-led cw-led-on" : "cw-led").Styled(ClockworkLayout.Led).AriaHidden(),
                        ]).Class("cw-transport-col").Styled(ClockworkLayout.TransportColumn),
                        TapeReel(spinning),
                    ]).Class("cw-transport-row").Styled(ClockworkLayout.TransportRow),
                    Call(new ClockworkPage.ToggleDeck(visitorId)))
                    .Class("cw-deck-transport").TouchTarget(46).Presses()
                    .Attr("data-cw-sfx", "switch")
                    .Attr("aria-pressed", state.DeckPlaying ? "true" : "false")
                    .Attr("aria-label", state.DeckPlaying ? "Pause tape deck" : "Play tape deck").At(13.5, 20),
                DeckVu(state),
                DeckSteps(state, visitorId),
            ]).Class("cw-room-inner").Styled(ClockworkLayout.RoomBody),
            Alignment.TopLeft, key: "cw-room-radio", width: 455, height: 250).Class("cw-room cw-room-radio").Styled(ClockworkLayout.Room);
    }

    public static Widget DeckVu(HouseSnapshot state)
    {
        // Clockwork.js swings the needle from here as the steps sound.
        const double angle = -42.0;
        return Container(
            Svg(100, 58, [
                SvgNode.El("defs", [], [
                    SvgNode.El("radialGradient", [("id", "cw-vu-glow"), ("cx", "50%"), ("cy", "75%"), ("r", "70%")], [
                        SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#fdf2d0")]),
                        SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#cbb382")]),
                    ]),
                ]),
                // Bevelled brass bezel frame
                SvgNode.Rect(2, 2, 96, 54, ("rx", "5"), ("fill", "#1d140d"), ("stroke", "#c99b4f"), ("stroke-width", "2.6")),
                SvgNode.Rect(7, 7, 86, 44, ("rx", "3"), ("fill", "url(#cw-vu-glow)"), ("stroke", "#5a4220"), ("stroke-width", "1.2")),
                // Scale arcs & ticks
                SvgNode.Path("M17 42 A36 36 0 0 1 83 42", ("fill", "none"), ("stroke", "#3d2d18"), ("stroke-width", "1.8")),
                SvgNode.Path("M64 18 A36 36 0 0 1 83 42", ("fill", "none"), ("stroke", "#b32d2e"), ("stroke-width", "3.2")),
                SvgNode.Line(24, 34, 28, 36, new Stroke(Color.Rgb(0x3d2d18), 1.4)),
                SvgNode.Line(37, 23, 39, 27, new Stroke(Color.Rgb(0x3d2d18), 1.4)),
                SvgNode.Line(50, 18, 50, 23, new Stroke(Color.Rgb(0x3d2d18), 1.4)),
                SvgNode.Line(64, 23, 62, 27, new Stroke(Color.Rgb(0xb32d2e), 1.4)),
                SvgNode.Text(50, 39, "VU", ("fill", "#4e391d"), ("font-size", "9"), ("font-family", "Georgia, serif"), ("font-weight", "700"), ("text-anchor", "middle")),
                // Pivoting dark needle
                SvgNode.Group([
                    SvgNode.Line(50, 48, 50, 13, new Stroke(Color.Rgb(0x2a180d), 2.2, StrokeCap.Round)),
                ], ("class", "cw-vu-needle"), ("transform", $"rotate({Num(angle)} 50 48)")),
                SvgNode.Circle(50, 48, 5.5, ("fill", "#1f150d"), ("stroke", "#c99b4f"), ("stroke-width", "1.2")),
                // Subtle diagonal glass reflection
                SvgNode.Polygon([(8, 7), (34, 7), (14, 51), (7, 51)], ("fill", "rgba(255,255,255,0.22)")),
            ], viewBox: "0 0 100 58").Class("cw-vu-svg").AriaHidden()
            ).Class("cw-vu-meter").Styled(ClockworkLayout.VuMeter).ClassWhen("cw-blackout", () => BlackoutSignal.Value == "1").At(63.5, 18, 21, key: "cw-deck-vu");
    }

    public static Widget DeckSteps(HouseSnapshot state, string visitorId)
    {
        List<Widget> rows = [];
        for (int v = 0; v < ClockworkWorld.VoiceCount; v++)
        {
            int voice = v;
            List<Widget> cells = [Text(VoiceNames[voice]).Styled(ClockworkLook.SeqLabel).AriaHidden()];
            for (int s = 0; s < ClockworkWorld.StepCount; s++)
            {
                int step = s;
                bool active = state.StepActive(voice, step);
                string cls = active ? "cw-step cw-step-on" : "cw-step";
                cells.Add(RawButton(
                    SizedBox(width: 1, height: 1),
                    Call(new ClockworkPage.ToggleStep(voice, step, visitorId)))
                    .Class(cls).Styled(ClockworkLayout.Step, ClockworkLook.Cells[voice])
                    .Eases(Eased.Background, 140.Ms())
                    .Eases(Eased.BorderColor, 140.Ms())
                    .Eases(Eased.Shadows, 140.Ms())
                    .Attr("data-cw-sfx", "step")
                    .Attr("data-voice", voice.ToString(CultureInfo.InvariantCulture))
                    .Attr("data-step", step.ToString(CultureInfo.InvariantCulture))
                    .Attr("aria-pressed", active ? "true" : "false")
                    .Attr("aria-label", $"{VoiceNames[voice]} step {step + 1}"));
            }
            rows.Add(Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: cells).Class("cw-seq-row").Styled(ClockworkLayout.SeqRow));
        }
        return Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Start, children: rows).Class("cw-deck-rows").Styled(ClockworkLayout.DeckRows)
            ).Class("cw-deck-grid").Styled(ClockworkLook.DeckGrid).Attr("data-cw-clock", state.Deck.Wire).At(11.5, 49, 79, 41, key: "cw-deck-steps");
    }

    public static Widget GreenhouseRoom(HouseSnapshot state, string visitorId)
    {
        var tailAngle = state.CatAwake ? 30.0 : -6.0;
        return World.Place(725, 318,
            Stack([
                Wash(state, state.GreenhouseMood, Color.Rgb(0xeab308), 0.14),
                GreenhouseFx(state),
                // Delicate rain streaks clipped neatly to conservatory arch
                state.RainOn
                    ? Svg(410, 178, [
                        SvgNode.El("defs", [], [
                            SvgNode.El("clipPath", [("id", "cw-rain-clip")], [
                                SvgNode.Path("M4 176 L4 66 Q205 -6 406 66 L406 176 Z"),
                            ]),
                        ]),
                        SvgNode.Group([.. RainStreaks()], ("clip-path", "url(#cw-rain-clip)")),
                    ], viewBox: "0 0 410 178").Class("cw-rain-layer").Styled(ClockworkLayout.RainOnGlass).AriaHidden().Plays(ClockworkMotion.Rain, TimeSpan.FromSeconds(0.58)).At(5, 6, 90, 62)
                    : SizedBox(width: 0, height: 0),
                Text("Conservatory").Styled(ClockworkLook.BeamPlate).AriaHidden().At(6, 4),
                LampPull(RoomId.Greenhouse, state.GreenhouseMood, visitorId, 72, 6.8, "Greenhouse"),
                // Lush layered botanical ferns, terracotta pots, watering can & bioluminescent spores
                Svg(232, 146, [
                    SvgNode.El("defs", [], [
                        SvgNode.El("linearGradient", [("id", "cw-pot-clay"), ("x1", "0"), ("y1", "0"), ("x2", "1"), ("y2", "0")], [
                            SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#7b3f25")]),
                            SvgNode.El("stop", [("offset", "40%"), ("stop-color", "#b8643a")]),
                            SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#5f2e19")]),
                        ]),
                        SvgNode.El("linearGradient", [("id", "cw-leaf-deep"), ("x1", "0"), ("y1", "1"), ("x2", "0"), ("y2", "0")], [
                            SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#144743")]),
                            SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#2f8578")]),
                        ]),
                        SvgNode.El("linearGradient", [("id", "cw-leaf-glow"), ("x1", "0"), ("y1", "1"), ("x2", "0"), ("y2", "0")], [
                            SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#1e6e63")]),
                            SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#62d4be")]),
                        ]),
                    ]),
                    // Left tall fern cluster
                    SvgNode.Path("M42 126 C28 92 14 70 6 52 C28 64 42 88 48 126 Z", ("fill", "url(#cw-leaf-deep)")),
                    SvgNode.Path("M48 126 C38 80 44 40 60 16 C58 52 58 88 54 126 Z", ("fill", "url(#cw-leaf-glow)")),
                    SvgNode.Path("M54 126 C64 88 82 54 102 36 C82 68 68 96 60 126 Z", ("fill", "url(#cw-leaf-glow)")),
                    SvgNode.Path("M58 126 C74 100 96 84 114 76 C92 92 72 108 64 126 Z", ("fill", "url(#cw-leaf-deep)")),
                    SvgNode.Path("M38 126 C22 104 12 96 4 92 C20 98 32 108 42 126 Z", ("fill", "#276e64")),
                    // Mid-size pot & broad leaf plant
                    SvgNode.Path("M118 128 C108 102 100 84 108 66 C118 82 124 102 124 128 Z", ("fill", "url(#cw-leaf-deep)")),
                    SvgNode.Path("M126 128 C134 94 148 76 164 68 C148 88 136 108 130 128 Z", ("fill", "url(#cw-leaf-glow)")),
                    SvgNode.Path("M106 126 L142 126 L136 144 L112 144 Z", ("fill", "url(#cw-pot-clay)"), ("stroke", "#2b160c"), ("stroke-width", "1.4")),
                    SvgNode.Rect(102, 121, 44, 7, ("rx", "2"), ("fill", "#a45632"), ("stroke", "#2b160c"), ("stroke-width", "1.2")),
                    // Hero terracotta pot
                    SvgNode.Path("M28 118 L76 118 L68 144 L36 144 Z", ("fill", "url(#cw-pot-clay)"), ("stroke", "#2b160c"), ("stroke-width", "1.5")),
                    SvgNode.Rect(24, 112, 56, 8, ("rx", "2"), ("fill", "#bd6a40"), ("stroke", "#2b160c"), ("stroke-width", "1.4")),
                    // Tiny vintage brass watering can on right
                    SvgNode.Rect(172, 124, 24, 18, ("rx", "3"), ("fill", "#b4823b"), ("stroke", "#24160b"), ("stroke-width", "1.3")),
                    SvgNode.Line(196, 134, 212, 120, new Stroke(Color.Rgb(0xc99b4f), 3, StrokeCap.Round)),
                    SvgNode.Path("M172 127 Q162 127 162 134 Q162 140 172 140", new Stroke(Color.Rgb(0xc99b4f), 2.5)),
                    // Glowing botanical spores
                    SvgNode.Circle(84, 58, 3.6, ("fill", "#a7f3d0"), ("opacity", "0.9")),
                    SvgNode.Circle(148, 50, 3.0, ("fill", "#f7d486"), ("opacity", "0.85")),
                    SvgNode.Circle(104, 42, 2.5, ("fill", "#6ee7b7"), ("opacity", "0.8")),
                    SvgNode.Circle(164, 92, 2.2, ("fill", "#fde68a"), ("opacity", "0.75")),
                ], viewBox: "0 0 232 146").Class("cw-ferns-svg").Styled(ClockworkLayout.Ferns).AriaHidden().Eases(Eased.Filter, 280.Ms()).ClassWhen("cw-blackout", () => BlackoutSignal.Value == "1").At(5, 82, 50, anchor: Alignment.BottomLeft),
                // Tactile brass storm toggle on the left conservatory mullion
                RawButton(
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                        Container(SizedBox(width: 7, height: 7)).Class(state.RainOn ? "cw-led cw-led-cool" : "cw-led").Styled(ClockworkLayout.Led).AriaHidden(),
                        Text(state.RainOn ? "Rain on" : "Rain off").Styled(ClockworkLook.BrassTag),
                    ]),
                    Call(new ClockworkPage.ToggleRain(visitorId)))
                    .Class("cw-rain-btn").TouchTarget(46).Presses()
                    .Attr("data-cw-sfx", "lever")
                    .Attr("aria-pressed", state.RainOn ? "true" : "false")
                    .Attr("aria-label", state.RainOn ? "Stop rain on glasshouse" : "Start rain on glasshouse").At(8, 22),
                // Graceful illustrated window cat
                RawButton(
                    Stack([
                        Svg(118, 82, [
                            // Curved sweeping tail
                            SvgNode.Group([
                                SvgNode.Path("M82 62 Q108 46 102 22 Q99 13 92 18",
                                    new Stroke(Color.Rgb(0x131722), 9, StrokeCap.Round)),
                                SvgNode.Path("M82 62 Q108 46 102 22 Q99 13 92 18",
                                    new Stroke(Color.Rgb(0x283145), 5, StrokeCap.Round)),
                            ], ("transform", $"rotate({Num(tailAngle)} 82 62)")),
                            // Soft windowsill shadow
                            SvgNode.El("ellipse", [("cx", "56"), ("cy", "72"), ("rx", "32"), ("ry", "4.5"), ("fill", "rgba(0,0,0,0.45)")]),
                            // Arched sleeping body & paws
                            SvgNode.El("ellipse", [("cx", "58"), ("cy", "58"), ("rx", "29"), ("ry", "16"), ("fill", "#1a202e"), ("stroke", "#0b0e15"), ("stroke-width", "1.8")]),
                            SvgNode.El("ellipse", [("cx", "38"), ("cy", "69"), ("rx", "9"), ("ry", "4.5"), ("fill", "#232b3d")]),
                            // Head & perked ears
                            SvgNode.Circle(34, 44, 14, ("fill", "#1e2536"), ("stroke", "#0b0e15"), ("stroke-width", "1.8")),
                            SvgNode.Polygon([(22, 37), (25, 19), (34, 32)], ("fill", "#1e2536"), ("stroke", "#0b0e15"), ("stroke-width", "1.3")),
                            SvgNode.Polygon([(25, 34), (27, 24), (32, 32)], ("fill", "#5a4249"), ("opacity", "0.65")),
                            SvgNode.Polygon([(36, 32), (45, 19), (48, 37)], ("fill", "#1e2536"), ("stroke", "#0b0e15"), ("stroke-width", "1.3")),
                            SvgNode.Polygon([(38, 32), (43, 24), (45, 34)], ("fill", "#5a4249"), ("opacity", "0.65")),
                            // Eyes
                            state.CatAwake
                                ? SvgNode.Group([
                                    SvgNode.Circle(29, 43, 3.6, ("fill", "#f5be48")),
                                    SvgNode.Circle(40, 43, 3.6, ("fill", "#f5be48")),
                                    SvgNode.El("ellipse", [("cx", "29"), ("cy", "43"), ("rx", "1.2"), ("ry", "2.6"), ("fill", "#111621")]),
                                    SvgNode.El("ellipse", [("cx", "40"), ("cy", "43"), ("rx", "1.2"), ("ry", "2.6"), ("fill", "#111621")]),
                                    SvgNode.Circle(30.2, 41.8, 0.9, ("fill", "#fffbeb")),
                                    SvgNode.Circle(41.2, 41.8, 0.9, ("fill", "#fffbeb")),
                                ])
                                : SvgNode.Group([
                                    SvgNode.Path("M25 44 Q29 47 33 44", new Stroke(Color.Rgb(0xcbd5e1), 1.5, StrokeCap.Round)),
                                    SvgNode.Path("M36 44 Q40 47 44 44", new Stroke(Color.Rgb(0xcbd5e1), 1.5, StrokeCap.Round)),
                                ]),
                            // Delicate pink nose & whiskers
                            SvgNode.Polygon([(33, 47), (36, 47), (34.5, 49.5)], ("fill", "#d48b99")),
                            SvgNode.Line(12, 46, 25, 47, new Stroke(Color.Rgb(0x94a3b8), 0.9)),
                            SvgNode.Line(13, 50, 25, 49, new Stroke(Color.Rgb(0x94a3b8), 0.9)),
                            SvgNode.Line(44, 47, 56, 46, new Stroke(Color.Rgb(0x94a3b8), 0.9)),
                            SvgNode.Line(44, 49, 55, 50, new Stroke(Color.Rgb(0x94a3b8), 0.9)),
                        ], viewBox: "0 0 118 82").Class("cw-cat-svg").AriaHidden(),
                        state.CatAwake
                            ? Text(state.CatLine).Class("cw-cat-bubble").Styled(ClockworkLook.CatBubble).AriaHidden()
                                .Enters(new Frame(Opacity: 0), 200.Ms(), Curve.EaseOut)
                            : SizedBox(width: 0, height: 0),
                    ], Alignment.TopCenter),
                    Call(new ClockworkPage.PetCat(visitorId)))
                    .Class("cw-cat-btn").Styled(ClockworkLayout.Cat).TouchTarget(46)
                    .ClassWhen("cw-blackout", () => BlackoutSignal.Value == "1")
                    .Eases(Eased.Filter, 280.Ms())
                    .Eases(Eased.Scale, 90.Ms())
                    .Attr("data-cw-sfx", "cat")
                    .Attr("aria-label", state.CatAwake ? $"Window cat says {state.CatLine}" : "Wake the sleeping window cat").At(92, 76, 26, anchor: Alignment.BottomRight),
            ]).Class("cw-room-inner").Styled(ClockworkLayout.RoomBody),
            Alignment.TopLeft, key: "cw-room-greenhouse", width: 455, height: 250).Class("cw-room cw-room-greenhouse").Styled(ClockworkLayout.Room);
    }

    public static Widget BasementRoom(HouseSnapshot state, string visitorId)
    {
        double needleAngle = -115.0 + (state.BoilerPressure - ClockworkWorld.MinPressure) / (double)(ClockworkWorld.MaxPressure - ClockworkWorld.MinPressure) * 230.0;
        double breakerAngle = state.Blackout ? 48.0 : -36.0;
        bool hot = state.BoilerPressure >= 74 || state.SteamBurst;

        return World.Place(260, 578,
            Stack([
                Wash(state, state.BasementMood, Color.Rgb(0xf07832), 0.17),
                BasementFx(state),
                Text("Boiler Cellar").Styled(ClockworkLook.BeamPlate).AriaHidden().At(6.5, 4),
                LampPull(RoomId.Basement, state.BasementMood, visitorId, 64, 3.4, "Basement"),
                // Slate fuse box & copper knife-switch breaker
                RawButton(
                    Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 3, children: [
                        Svg(84, 96, [
                            SvgNode.Rect(10, 6, 64, 80, ("rx", "4"), ("fill", "#19202a"), ("stroke", "#b88b43"), ("stroke-width", "2.2")),
                            SvgNode.Rect(15, 11, 54, 70, ("rx", "2"), ("fill", "#232c38"), ("stroke", "#475569"), ("stroke-width", "1")),
                            // Porcelain insulators
                            SvgNode.Rect(27, 29, 8, 9, ("rx", "2"), ("fill", "#e2dfd5")),
                            SvgNode.Rect(49, 29, 8, 9, ("rx", "2"), ("fill", "#e2dfd5")),
                            SvgNode.Rect(27, 63, 8, 9, ("rx", "2"), ("fill", "#e2dfd5")),
                            SvgNode.Rect(49, 63, 8, 9, ("rx", "2"), ("fill", "#e2dfd5")),
                            // Status glass pilot dome
                            SvgNode.Circle(42, 20, 6.5, ("fill", state.Blackout ? "#dc2626" : "#34d399"), ("stroke", "#0b0f17"), ("stroke-width", "1.5")),
                            SvgNode.Circle(40.2, 18.2, 1.8, ("fill", "#ffffff"), ("opacity", "0.65")),
                            SvgNode.Rect(34, 38, 16, 26, ("rx", "2"), ("fill", "#0c1118")),
                            SvgNode.Group([
                                SvgNode.Line(42, 54, 42, 26, new Stroke(Color.Rgb(0xdca854), 5.5, StrokeCap.Round)),
                                SvgNode.Rect(29, 21, 26, 9, ("rx", "3"), ("fill", "#9b2226"), ("stroke", "#e8c474"), ("stroke-width", "1.4")),
                            ], ("transform", $"rotate({Num(breakerAngle)} 42 54)")),
                        ], viewBox: "0 0 84 96").Class("cw-breaker-svg").AriaHidden(),
                        Text(state.Blackout ? "Power off" : "Power on").Styled(ClockworkLook.BrassTag),
                    ]),
                    Call(new ClockworkPage.ToggleBreaker(visitorId)))
                    .Class("cw-breaker-btn").Styled(ClockworkLayout.Breaker).TouchTarget(46).Presses()
                    .ClassWhen("cw-blackout", () => BlackoutSignal.Value == "1")
                    .Attr("data-cw-sfx", "breaker")
                    .Attr("aria-pressed", state.Blackout ? "true" : "false")
                    .Attr("aria-label", state.Blackout ? "Restore house power" : "Pull main breaker for blackout").At(6.5, 32, 9.5),
                // Soft blurred relief steam cloud
                state.SteamBurst
                    ? Svg(160, 128, [
                        SvgNode.El("defs", [], [
                            SvgNode.El("filter", [("id", "cw-steam-blur")], [
                                SvgNode.El("feGaussianBlur", [("stdDeviation", "4")]),
                            ]),
                        ]),
                        SvgNode.Group([
                            SvgNode.Circle(78, 92, 22, ("fill", "rgba(241,245,249,0.75)")),
                            SvgNode.Circle(56, 68, 25, ("fill", "rgba(226,232,240,0.68)")),
                            SvgNode.Circle(94, 58, 28, ("fill", "rgba(248,250,252,0.70)")),
                            SvgNode.Circle(76, 30, 24, ("fill", "rgba(241,245,249,0.48)")),
                        ], ("filter", "url(#cw-steam-blur)")),
                    ], viewBox: "0 0 160 128").Class("cw-steam-plume").Styled(ClockworkLayout.Inert).AriaHidden().Plays(ClockworkMotion.Steam, TimeSpan.FromSeconds(1.15), Curve.EaseOut).At(38.5, -20, 18)
                    : SizedBox(width: 0, height: 0),
                // Cream backlit vintage pressure gauge
                Container(
                    Svg(74, 74, [
                        SvgNode.El("defs", [], [
                            SvgNode.El("radialGradient", [("id", "cw-gauge-face"), ("cx", "45%"), ("cy", "40%"), ("r", "65%")], [
                                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#fdf4dc")]),
                                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#c9b180")]),
                            ]),
                        ]),
                        SvgNode.Circle(37, 37, 33, ("fill", "#1b140e"), ("stroke", "#c99b4f"), ("stroke-width", "3.2")),
                        SvgNode.Circle(37, 37, 27, ("fill", "url(#cw-gauge-face)")),
                        SvgNode.Path("M16 51 A24 24 0 1 1 58 51", ("fill", "none"), ("stroke", "#4e3a1f"), ("stroke-width", "1.8")),
                        SvgNode.Path("M52 20 A24 24 0 0 1 58 51", ("fill", "none"), ("stroke", "#b32d2e"), ("stroke-width", "3.8")),
                        SvgNode.Text(37, 52, "PSI", ("fill", "#4e3a1f"), ("font-size", "8"), ("font-family", "Georgia, serif"), ("font-weight", "700"), ("text-anchor", "middle")),
                        SvgNode.Group([
                            SvgNode.Line(37, 37, 37, 13, new Stroke(hot ? Color.Rgb(0xb32d2e) : Color.Rgb(0x2b190d), 2.4, StrokeCap.Round)),
                        ], ("transform", $"rotate({Num(needleAngle)} 37 37)")),
                        SvgNode.Circle(37, 37, 4.5, ("fill", "#26190e"), ("stroke", "#c99b4f"), ("stroke-width", "1.2")),
                    ], viewBox: "0 0 74 74").Class("cw-gauge-svg").AriaHidden()).Class("cw-gauge").Styled(ClockworkLayout.Gauge).ClassWhen("cw-blackout", () => BlackoutSignal.Value == "1").At(36.2, 24, 8.2),
                // Sculpted 6-spoke crimson cast-iron handwheel
                RawButton(
                    Svg(78, 78, [
                        SvgNode.Circle(39, 39, 30, ("fill", "none"), ("stroke", "#631819"), ("stroke-width", "10")),
                        SvgNode.Circle(39, 39, 30, ("fill", "none"), ("stroke", "#b83333"), ("stroke-width", "6.5")),
                        SvgNode.Circle(39, 39, 30, ("fill", "none"), ("stroke", "#e58888"), ("stroke-width", "1.1"), ("opacity", "0.65")),
                        SvgNode.Line(39, 9, 39, 69, new Stroke(Color.Rgb(0x8e2424), 5.5)),
                        SvgNode.Line(13, 24, 65, 54, new Stroke(Color.Rgb(0x8e2424), 5.5)),
                        SvgNode.Line(13, 54, 65, 24, new Stroke(Color.Rgb(0x8e2424), 5.5)),
                        SvgNode.Circle(39, 39, 9.5, ("fill", "#c99b4f"), ("stroke", "#1c120b"), ("stroke-width", "1.8")),
                        SvgNode.Circle(39, 39, 3.8, ("fill", "#f2d68d")),
                    ], viewBox: "0 0 78 78").Class("cw-wheel-svg").AriaHidden(),
                    Call(new ClockworkPage.CrankBoiler(visitorId)))
                    .Class("cw-wheel-btn").TouchTarget(46)
                    .Transform(rotation: state.ValveAngle)
                    .Presses()
                    .Eases(Eased.Transform, 380.Ms(), Curve.EaseInOut)
                    .Attr("data-cw-sfx", "valve")
                    .Attr("aria-label", $"Crank boiler valve, pressure {state.BoilerPressure} PSI").At(46.2, 39, 8.6),
                // Riveted brass pressure tally mounted cleanly below the firebox
                Text($"{state.BoilerPressure} PSI · {state.Blowoffs} pop{(state.Blowoffs == 1 ? "" : "s")}")
                    .Class(hot ? "cw-boiler-plaque cw-hot" : "cw-boiler-plaque").Styled(ClockworkLook.BrassTag).At(41.2, 89),
                CatchBasket(state),
            ]).Class("cw-room-inner").Styled(ClockworkLayout.RoomBody)
                .Plays(ClockworkMotion.Rumble, TimeSpan.FromSeconds(0.12), times: 14, when: state.SteamBurst),
            Alignment.TopLeft, key: "cw-room-basement", width: 920, height: 214).Class("cw-room cw-room-basement").Styled(ClockworkLayout.Room);
    }

    public static Widget CatchBasket(HouseSnapshot state) =>
        Container(
            Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 1, children: [
                Text("Mail basket").Styled(ClockworkLook.BasketTitle),
                Text($"{state.DeliveredCount} delivered").Styled(ClockworkLook.BasketCount),
            ])
            ).Class("cw-catch-basket").Styled(ClockworkLook.Basket).At(92.6, 92, 13.6, anchor: Alignment.BottomRight, key: "cw-catch-basket");

    public static Widget CapsulesLayer(HouseSnapshot state) =>
        World.Place(0, 0,
            World.Scene([], [.. state.Capsules.Select(CapsuleMarker)]),
            Alignment.TopLeft, key: "cw-capsules").Class("cw-layer-full").Styled(ClockworkLayout.Overlay);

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
        var body = Svg(36, 22, [
            SvgNode.El("defs", [], [
                SvgNode.El("linearGradient", [("id", $"cw-cap-g-{capsule.Id}"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                    SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#f7dc94")]),
                    SvgNode.El("stop", [("offset", "55%"), ("stop-color", "#c48a34")]),
                    SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#6e4618")]),
                ]),
            ]),
            SvgNode.Rect(2, 4, 32, 14, ("rx", "7"), ("fill", $"url(#cw-cap-g-{capsule.Id})"), ("stroke", "#1e130b"), ("stroke-width", "1.6")),
            SvgNode.Rect(9, 4, 5, 14, ("fill", "#4f2c15")),
            SvgNode.Rect(22, 4, 5, 14, ("fill", "#4f2c15")),
            SvgNode.Line(15, 7.5, 21, 7.5, new Stroke(Color.Rgb(0xfffbeb), 1.6, StrokeCap.Round)),
        ], viewBox: "0 0 36 22").Class("cw-capsule-svg").Transform(rotation: Math.Round(angle / 15) * 15).AriaHidden();
        var btn = RawButton(body, Js(() => Viewer.Follow(ViewId, CapsuleKey(capsule.Id).Value, 2.5)))
            .Class("cw-capsule-btn").Styled(ClockworkLayout.Capsule).TouchTarget(46)
            .Eases(Eased.Scale, 150.Ms())
            .Eases(Eased.Filter, 140.Ms())
            .Attr("data-cw-sfx", "focus")
            .Attr("aria-label", $"Follow mail capsule {capsule.Id}");
        return World.Place(x, y, btn, Alignment.Center, key: CapsuleKey(capsule.Id))
            .Signals("_cwPos", pos)
            .Style(() => new() { Left = left.Value, Top = top.Value })
            .Eases(Eased.Position, 220.Ms(), Curve.Linear);
    }

    public static Widget FirefliesLayer(HouseSnapshot state) =>
        World.Place(0, 0,
            World.Scene([], [.. state.Fireflies.Select(FireflyMarker)]),
            Alignment.TopLeft, key: "cw-fireflies").Class("cw-layer-full").Styled(ClockworkLayout.Overlay);

    public static Widget FireflyMarker(Firefly fly)
    {
        var left = new Signal<string>($"_cwFly.x{fly.Id}");
        var top = new Signal<string>($"_cwFly.y{fly.Id}");
        var pos = new Dictionary<string, string?>
        {
            [$"x{fly.Id}"] = PercentX(fly.X),
            [$"y{fly.Id}"] = PercentY(fly.Y),
        };
        var spark = Container(SizedBox(width: 9, height: 9))
            .Class("cw-firefly").Styled(ClockworkLayout.Firefly)
            .Var("--cw-hue", fly.Hue.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .AriaHidden();
        return World.Place(fly.X, fly.Y, spark, Alignment.Center, key: FireflyKey(fly.Id))
            .Signals("_cwFly", pos)
            .Style(() => new() { Left = left.Value, Top = top.Value })
            .Eases(Eased.Position, 420.Ms(), Curve.EaseOut);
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

    private static Widget LampPull(RoomId room, RoomMood mood, string visitorId, double left, double width, string roomLabel)
    {
        var shadeColor = mood switch
        {
            RoomMood.Off => "#2a3342",
            RoomMood.Alt => room switch
            {
                RoomId.Attic => "#7dd3fc",
                RoomId.Radio => "#e06c65",
                RoomId.Greenhouse => "#eab308",
                _ => "#f08c4b",
            },
            _ => "#f7d98b",
        };
        var glowOpacity = mood == RoomMood.Off ? "0" : "0.28";
        return RawButton(
            Svg(36, 58, [
                SvgNode.Circle(18, 30, 17, ("fill", shadeColor), ("opacity", glowOpacity)),
                SvgNode.Line(18, 0, 18, 20, new Stroke(Color.Rgb(0xb88b43), 1.6)),
                SvgNode.Polygon([(6, 33), (30, 33), (24, 19), (12, 19)],
                    ("fill", shadeColor), ("stroke", "#24160b"), ("stroke-width", "1.4")),
                SvgNode.Line(18, 33, 18, 49, new Stroke(Color.Rgb(0xdca854), 1.2)),
                SvgNode.Circle(18, 51, 3.2, ("fill", "#d4a656"), ("stroke", "#1f140b"), ("stroke-width", "1")),
            ], viewBox: "0 0 36 58").Class("cw-lamp-svg").AriaHidden(),
            Call(new ClockworkPage.CycleLamp(room, visitorId)))
            .Class("cw-lamp-btn").TouchTarget(46).Presses()
            .Attr("data-cw-sfx", "switch")
            .Attr("aria-label", $"Cycle {roomLabel} lamp mood (currently {mood})").At(left, 0, width);
    }

    private static Widget TapeReel(bool spinning) =>
        Svg(48, 48, [
            SvgNode.Circle(24, 24, 21, ("fill", "#1a1410"), ("stroke", "#c99b4f"), ("stroke-width", "2.8")),
            SvgNode.Circle(24, 24, 16, ("fill", "#2c221b"), ("stroke", "#78582d"), ("stroke-width", "1.2")),
            // 3 wide brushed-brass cutouts evoking classic 10-inch studio reels
            SvgNode.Line(24, 6, 24, 42, new Stroke(Color.Rgb(0xc99b4f), 3.4)),
            SvgNode.Line(9, 32, 39, 16, new Stroke(Color.Rgb(0xc99b4f), 3.4)),
            SvgNode.Line(9, 16, 39, 32, new Stroke(Color.Rgb(0xc99b4f), 3.4)),
            SvgNode.Circle(24, 24, 6, ("fill", "#14100d"), ("stroke", "#e8c474"), ("stroke-width", "1.4")),
            SvgNode.Circle(24, 24, 2, ("fill", "#c99b4f")),
        ], viewBox: "0 0 48 48").Class("cw-reel").Styled(ClockworkLayout.Reel).AriaHidden()
            .Plays(ClockworkMotion.Spin, TimeSpan.FromSeconds(3.4), steps: 48, when: spinning);

    /// <summary>The room's ambient light: faint and warm, the room's own colour, or dark.</summary>
    private static Widget Wash(HouseSnapshot state, RoomMood mood, Color alt, double strength)
    {
        var (colour, alpha) = state.Blackout ? (Color.Rgb(0x020510), 0.74) : mood switch
        {
            RoomMood.Alt => (alt, strength),
            RoomMood.Off => (Color.Rgb(0x020612), 0.62),
            _ => (Color.Rgb(0xffce73), 0.05),
        };
        return Container(SizedBox(width: 0, height: 0)).Class("cw-room-wash").Styled(ClockworkLayout.Wash)
            .Decorate(new BoxDecoration { Color = Color.WithAlpha(colour, alpha) }).AriaHidden()
            .Eases(Eased.Background, 340.Ms());
    }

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
        var stroke = new Stroke(Color.Rgb(0xaad6f2), 1.15, StrokeCap.Round);
        for (int i = 0; i < 20; i++)
        {
            double x = 14 + i * 20;
            double y = (i % 4) * 28;
            yield return SvgNode.Line(x, y, x - 14, y + 54, stroke);
            yield return SvgNode.Line(x - 8, y + 76, x - 22, y + 132, stroke);
        }
    }

    private static SvgNode[] BuildBackdrop()
    {
        List<SvgNode> nodes = [];

        // Gradient, lighting, glow, and blur definitions for painterly depth.
        nodes.Add(SvgNode.El("defs", [], [
            SvgNode.El("linearGradient", [("id", "cw-sky"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#050814")]),
                SvgNode.El("stop", [("offset", "45%"), ("stop-color", "#0b152c")]),
                SvgNode.El("stop", [("offset", "76%"), ("stop-color", "#172542")]),
                SvgNode.El("stop", [("offset", "92%"), ("stop-color", "#1d263d")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#050814")]),
            ]),
            SvgNode.El("radialGradient", [("id", "cw-moon-halo"), ("cx", "50%"), ("cy", "50%"), ("r", "50%")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#fef3c7"), ("stop-opacity", "0.28")]),
                SvgNode.El("stop", [("offset", "38%"), ("stop-color", "#c7daf5"), ("stop-opacity", "0.10")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#0b152c"), ("stop-opacity", "0")]),
            ]),
            SvgNode.El("radialGradient", [("id", "cw-streetlamp-glow"), ("cx", "50%"), ("cy", "50%"), ("r", "50%")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#ffdf8c"), ("stop-opacity", "0.52")]),
                SvgNode.El("stop", [("offset", "45%"), ("stop-color", "#d49a42"), ("stop-opacity", "0.16")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#090f1e"), ("stop-opacity", "0")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-slate-roof"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#2b4d52")]),
                SvgNode.El("stop", [("offset", "55%"), ("stop-color", "#1c3339")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#122126")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-wall-attic"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#152136")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#252f42")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-wall-radio"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#2b1b12")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#3b2518")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-wall-conservatory"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#0c1f29")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#163038")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-wall-cellar"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#18181f")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#262223")]),
            ]),
            SvgNode.El("radialGradient", [("id", "cw-room-warm"), ("cx", "50%"), ("cy", "15%"), ("r", "75%")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#ffce73"), ("stop-opacity", "0.20")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#000000"), ("stop-opacity", "0")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-boiler-iron"), ("x1", "0"), ("y1", "0"), ("x2", "1"), ("y2", "0")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#1b2029")]),
                SvgNode.El("stop", [("offset", "28%"), ("stop-color", "#454f5e")]),
                SvgNode.El("stop", [("offset", "65%"), ("stop-color", "#2c333f")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#171b22")]),
            ]),
            SvgNode.El("radialGradient", [("id", "cw-fire-glow"), ("cx", "50%"), ("cy", "50%"), ("r", "50%")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#ffae42"), ("stop-opacity", "0.45")]),
                SvgNode.El("stop", [("offset", "55%"), ("stop-color", "#d94f1e"), ("stop-opacity", "0.14")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#1a1310"), ("stop-opacity", "0")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-oak-desk"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#6e4628")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#362012")]),
            ]),
            // Surface textures: oak grain, brickwork and room shading.
            SvgNode.El("pattern", [("id", "cw-grain"), ("width", "72"), ("height", "12"), ("patternUnits", "userSpaceOnUse")], [
                SvgNode.Path("M0 2.5 Q18 0.5 36 2.5 T72 2.5", ("fill", "none"), ("stroke", "rgba(0,0,0,0.34)"), ("stroke-width", "0.8")),
                SvgNode.Path("M0 6.5 Q22 9 44 6.5 T72 6.5", ("fill", "none"), ("stroke", "rgba(255,226,170,0.09)"), ("stroke-width", "0.9")),
                SvgNode.Path("M0 10.5 Q14 8.5 30 10.5 T72 10.5", ("fill", "none"), ("stroke", "rgba(0,0,0,0.26)"), ("stroke-width", "0.7")),
            ]),
            SvgNode.El("pattern", [("id", "cw-grain-v"), ("width", "12"), ("height", "72"), ("patternUnits", "userSpaceOnUse")], [
                SvgNode.Path("M2.5 0 Q0.5 18 2.5 36 T2.5 72", ("fill", "none"), ("stroke", "rgba(0,0,0,0.3)"), ("stroke-width", "0.8")),
                SvgNode.Path("M8.5 0 Q10.5 22 8.5 44 T8.5 72", ("fill", "none"), ("stroke", "rgba(255,214,150,0.07)"), ("stroke-width", "0.8")),
            ]),
            SvgNode.El("pattern", [("id", "cw-brick"), ("width", "46"), ("height", "20"), ("patternUnits", "userSpaceOnUse")], [
                SvgNode.Path("M0 0.5 H46 M0 10.5 H46 M11.5 0.5 V10.5 M34.5 10.5 V20.5", ("fill", "none"), ("stroke", "rgba(0,0,0,0.42)"), ("stroke-width", "0.9")),
                SvgNode.Path("M0 1.5 H46 M0 11.5 H46", ("fill", "none"), ("stroke", "rgba(255,200,140,0.06)"), ("stroke-width", "0.7")),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-ao"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#000"), ("stop-opacity", "0.46")]),
                SvgNode.El("stop", [("offset", "24%"), ("stop-color", "#000"), ("stop-opacity", "0.04")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#000"), ("stop-opacity", "0.32")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-brass-plate"), ("x1", "0"), ("y1", "0"), ("x2", "0"), ("y2", "1")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#3a2a18")]),
                SvgNode.El("stop", [("offset", "50%"), ("stop-color", "#17110d")]),
                SvgNode.El("stop", [("offset", "100%"), ("stop-color", "#241a10")]),
            ]),
            SvgNode.El("linearGradient", [("id", "cw-boiler-sheen"), ("x1", "0"), ("y1", "0"), ("x2", "1"), ("y2", "0")], [
                SvgNode.El("stop", [("offset", "0%"), ("stop-color", "#fff"), ("stop-opacity", "0")]),
                SvgNode.El("stop", [("offset", "30%"), ("stop-color", "#fff"), ("stop-opacity", "0.16")]),
                SvgNode.El("stop", [("offset", "46%"), ("stop-color", "#fff"), ("stop-opacity", "0")]),
            ]),
            SvgNode.El("filter", [("id", "cw-smoke-blur")], [
                SvgNode.El("feGaussianBlur", [("stdDeviation", "5")]),
            ]),
        ]));

        // Full-bleed smooth midnight sky gradient (zero banding!)
        nodes.Add(SvgNode.Rect(0, 0, WorldWidth, WorldHeight, ("fill", "url(#cw-sky)")));

        // Scattered varied starfield dust
        (double X, double Y, double R, double O)[] specks =
        [
            (62, 54, 1.5, 0.72), (104, 148, 1.0, 0.55), (186, 268, 1.2, 0.6), (294, 34, 1.1, 0.65),
            (412, 26, 1.3, 0.5), (546, 32, 1.6, 0.8), (642, 48, 1.0, 0.55), (788, 36, 1.4, 0.75),
            (892, 62, 1.1, 0.6), (984, 32, 1.7, 0.7), (1062, 28, 1.0, 0.5), (1244, 114, 1.5, 0.75),
            (1322, 66, 1.7, 0.82), (1388, 142, 1.1, 0.58), (1362, 264, 1.4, 0.65), (74, 342, 1.2, 0.6),
            (136, 442, 1.0, 0.45), (1316, 384, 1.5, 0.65), (1378, 468, 1.1, 0.5), (58, 560, 1.3, 0.55),
            (196, 512, 1.0, 0.42), (1266, 540, 1.2, 0.55), (1392, 326, 1.0, 0.45), (34, 210, 1.1, 0.48),
        ];
        foreach (var (sx, sy, sr, so) in specks)
            nodes.Add(SvgNode.Circle(sx, sy, sr, ("fill", sr > 1.4 ? "#fef3c7" : "#dbeafe"), ("opacity", Num(so)),
                ("class", "cw-twinkle"))
                .Plays(ClockworkMotion.Twinkle, TimeSpan.FromSeconds(2.8 + (sx + sy) % 23 / 10.0), Curve.EaseInOut, delay: TimeSpan.FromSeconds(-((sx * 7 + sy * 3) % 37) / 10.0)));

        // Crescent moon with radial glow and soft drifting cloud wisps
        nodes.Add(SvgNode.Circle(138, 112, 108, ("fill", "url(#cw-moon-halo)"), ("class", "cw-moon-halo")).Plays(ClockworkMotion.Breathe, TimeSpan.FromSeconds(8), Curve.EaseInOut));
        nodes.Add(SvgNode.Circle(138, 112, 31, ("fill", "#f8e8b0")));
        nodes.Add(SvgNode.Circle(151, 103, 27, ("fill", "#080f22")));
        nodes.Add(SvgNode.Group([
            SvgNode.El("ellipse", [("cx", "146"), ("cy", "142"), ("rx", "64"), ("ry", "10"), ("fill", "#1d2d4e"), ("opacity", "0.52")]),
            SvgNode.El("ellipse", [("cx", "196"), ("cy", "134"), ("rx", "48"), ("ry", "8"), ("fill", "#1a2846"), ("opacity", "0.42")]),
        ], ("filter", "url(#cw-smoke-blur)"), ("class", "cw-cloud")).Plays(ClockworkMotion.Drift, TimeSpan.FromSeconds(52), steps: 150, alternate: true));
        // A second, slower bank of cloud crosses the upper right.
        nodes.Add(SvgNode.Group([
            SvgNode.El("ellipse", [("cx", "1270"), ("cy", "172"), ("rx", "82"), ("ry", "9"), ("fill", "#1b2a4a"), ("opacity", "0.4")]),
            SvgNode.El("ellipse", [("cx", "1318"), ("cy", "184"), ("rx", "54"), ("ry", "7"), ("fill", "#18264a"), ("opacity", "0.32")]),
        ], ("filter", "url(#cw-smoke-blur)"), ("class", "cw-cloud")).Plays(ClockworkMotion.Drift, TimeSpan.FromSeconds(64), steps: 150, delay: TimeSpan.FromSeconds(-19), alternate: true));

        // Layered twilight hills & pine silhouettes
        nodes.Add(SvgNode.Path("M0 820 L0 688 Q160 604 340 698 Q580 652 840 712 Q1120 622 1440 692 L1440 820 Z", ("fill", "#111b33")));
        nodes.Add(SvgNode.Path("M0 826 L0 726 Q220 684 440 744 Q820 698 1180 752 Q1320 716 1440 738 L1440 826 Z", ("fill", "#0c1528")));
        // Subtle pine tree clusters on left and right slopes
        foreach (var (tx, ty, th) in new[] { (78.0, 718.0, 34.0), (104.0, 712.0, 42.0), (128.0, 720.0, 28.0), (1304.0, 722.0, 36.0), (1332.0, 714.0, 46.0), (1362.0, 726.0, 30.0) })
            nodes.Add(SvgNode.Polygon([(tx - th * 0.3, ty), (tx, ty - th), (tx + th * 0.3, ty)], ("fill", "#081020")));
        nodes.Add(SvgNode.Path("M0 900 L0 786 Q260 766 560 794 Q920 778 1440 788 L1440 900 Z", ("fill", "#050814")));

        // Victorian iron streetlamp glowing gently outside the left wall
        nodes.Add(SvgNode.Circle(156, 650, 72, ("fill", "url(#cw-streetlamp-glow)"), ("class", "cw-street-glow")).Plays(ClockworkMotion.Gas, TimeSpan.FromSeconds(5.3), Curve.Hold));
        nodes.Add(SvgNode.Line(156, 788, 156, 658, new Stroke(Color.Rgb(0x1f2530), 4.5, StrokeCap.Round)));
        nodes.Add(SvgNode.Rect(148, 646, 16, 16, ("rx", "2"), ("fill", "#f8d882"), ("stroke", "#1f2530"), ("stroke-width", "1.6")));
        nodes.Add(SvgNode.Polygon([(144, 646), (156, 636), (168, 646)], ("fill", "#1f2530")));

        // Crooked brick chimney with iron pot
        nodes.Add(SvgNode.Rect(1080, 48, 46, 86, ("fill", "#402620"), ("stroke", "#180e0a"), ("stroke-width", "2")));
        nodes.Add(SvgNode.Rect(1073, 42, 60, 12, ("rx", "2"), ("fill", "#5a372d"), ("stroke", "#180e0a"), ("stroke-width", "2")));
        nodes.Add(SvgNode.Rect(1090, 32, 10, 12, ("fill", "#6e4235")));
        nodes.Add(SvgNode.Rect(1106, 34, 10, 10, ("fill", "#6e4235")));

        // Steep Victorian Mansard slate roof with tile courses & wrought-iron cresting
        nodes.Add(SvgNode.Polygon([(206, 136), (274, 82), (1168, 82), (1236, 136)],
            ("fill", "url(#cw-slate-roof)"), ("stroke", "#b88b43"), ("stroke-width", "2.8")));
        for (int ry = 96; ry <= 124; ry += 14)
            nodes.Add(SvgNode.Line(246 - (ry - 96) * 0.8, ry, 1196 + (ry - 96) * 0.8, ry, new Stroke(Color.Rgb(0x3a6469), 1, StrokeCap.Butt)));
        // Wrought-iron ridge cresting finials
        nodes.Add(SvgNode.Line(274, 82, 1168, 82, new Stroke(Color.Rgb(0xc99b4f), 2.8)));
        for (int rx = 310; rx <= 1130; rx += 54)
        {
            nodes.Add(SvgNode.Line(rx, 82, rx, 73, new Stroke(Color.Rgb(0xc99b4f), 1.6)));
            nodes.Add(SvgNode.Circle(rx, 72, 2.0, ("fill", "#e8c474")));
        }

        // Ribbed copper observatory cupola framing the dome opening
        nodes.Add(SvgNode.Path("M290 128 Q440 22 590 128 Z", ("fill", "#081224"), ("stroke", "#c99b4f"), ("stroke-width", "3.8")));
        nodes.Add(SvgNode.Path("M316 128 Q440 44 564 128", ("fill", "none"), ("stroke", "#396e6a"), ("stroke-width", "2")));

        // Subtle curved glasshouse bay roof crowning the right-side Conservatory
        nodes.Add(SvgNode.Path("M1196 320 Q1222 332 1218 498 L1196 498 Z", ("fill", "#10232e"), ("stroke", "#5e8788"), ("stroke-width", "2")));

        // Main shaded masonry exterior cutaway shell
        nodes.Add(SvgNode.Rect(236, 122, 968, 686, ("rx", "3"), ("fill", "#211713"), ("stroke", "#a87e3c"), ("stroke-width", "3.5")));
        nodes.Add(SvgNode.Rect(236, 122, 968, 686, ("rx", "3"), ("fill", "url(#cw-brick)"), ("opacity", "0.55")));
        // Soft masonry stone quoins along left and right edges
        for (int qy = 136; qy < 792; qy += 38)
        {
            nodes.Add(SvgNode.Rect(237, qy, 19, 24, ("fill", qy % 76 == 22 ? "#35261f" : "#2c201a"), ("stroke", "#160f0c"), ("stroke-width", "1")));
            nodes.Add(SvgNode.Rect(1184, qy, 19, 24, ("fill", qy % 76 == 22 ? "#35261f" : "#2c201a"), ("stroke", "#160f0c"), ("stroke-width", "1")));
        }

        // Chamfered stone cellar foundation plinth
        nodes.Add(SvgNode.Rect(212, 800, 1016, 40, ("rx", "3"), ("fill", "#262b35"), ("stroke", "#5c677a"), ("stroke-width", "1.8")));
        nodes.Add(SvgNode.Rect(212, 800, 1016, 40, ("rx", "3"), ("fill", "url(#cw-brick)"), ("opacity", "0.4")));
        nodes.Add(SvgNode.Line(214, 805, 1226, 805, new Stroke(Color.Rgb(0x475266), 2)));
        // Engraved serif brass house address plate
        nodes.Add(SvgNode.Rect(584, 808, 272, 25, ("rx", "2"), ("fill", "url(#cw-brass-plate)"), ("stroke", "#c99b4f"), ("stroke-width", "1.6")));
        nodes.Add(SvgNode.Line(586, 810, 854, 810, new Stroke(Color.Rgb(0xf2d28a), 0.8)));
        nodes.Add(SvgNode.Line(586, 831, 854, 831, new Stroke(Color.Rgb(0x6e4a1c), 0.8)));
        nodes.Add(SvgNode.Circle(593, 820.5, 1.8, ("fill", "#c99b4f")));
        nodes.Add(SvgNode.Circle(847, 820.5, 1.8, ("fill", "#c99b4f")));
        nodes.Add(SvgNode.Text(720, 825, "NO. 7 CLOCKWORK HOUSE",
            ("fill", "#f3e5c5"), ("font-size", "12.5"), ("font-family", "Georgia, serif"), ("font-weight", "700"), ("letter-spacing", "1.8"), ("text-anchor", "middle")));

        // 1. Attic Observatory interior (260, 128, 920, 180)
        nodes.Add(SvgNode.Rect(260, 128, 920, 180, ("fill", "url(#cw-wall-attic)")));
        nodes.Add(SvgNode.Rect(260, 128, 920, 180, ("fill", "url(#cw-room-warm)")));
        // Vaulted wooden rafters
        for (int rx = 310; rx <= 1140; rx += 138)
            nodes.Add(SvgNode.Line(rx, 128, rx, 308, new Stroke(Color.Rgb(0x1f2839), 4)));
        // Detailed parchment & brass celestial orrery wall chart
        nodes.Add(SvgNode.Rect(638, 156, 152, 92, ("rx", "3"), ("fill", "#132138"), ("stroke", "#c99b4f"), ("stroke-width", "2.2")));
        nodes.Add(SvgNode.Circle(714, 202, 34, ("fill", "none"), ("stroke", "#8ebae0"), ("stroke-width", "0.9"), ("stroke-dasharray", "3 3")));
        nodes.Add(SvgNode.Circle(714, 202, 20, ("fill", "none"), ("stroke", "#c99b4f"), ("stroke-width", "0.8")));
        nodes.Add(SvgNode.Circle(714, 202, 4.5, ("fill", "#f7d486")));
        nodes.Add(SvgNode.Circle(692, 184, 3.0, ("fill", "#dbeafe")));
        nodes.Add(SvgNode.El("ellipse", [("cx", "738"), ("cy", "218"), ("rx", "8"), ("ry", "2.5"), ("fill", "none"), ("stroke", "#e8c474"), ("stroke-width", "1.1"), ("transform", "rotate(-22 738 218)")]));
        nodes.Add(SvgNode.Circle(738, 218, 3.2, ("fill", "#e8c474")));
        // Astronomer's bookshelf with leather books
        nodes.Add(SvgNode.Rect(816, 198, 94, 8, ("fill", "#4f311d")));
        nodes.Add(SvgNode.Rect(822, 174, 9, 24, ("fill", "#7c2d26")));
        nodes.Add(SvgNode.Rect(833, 170, 11, 28, ("fill", "#2a4e47")));
        nodes.Add(SvgNode.Rect(846, 178, 8, 20, ("fill", "#8c6129")));
        nodes.Add(SvgNode.Rect(856, 172, 10, 26, ("fill", "#4e3455")));
        nodes.Add(SvgNode.Circle(886, 184, 11, ("fill", "none"), ("stroke", "#d4a656"), ("stroke-width", "1.6")));
        nodes.Add(SvgNode.Line(886, 173, 886, 198, new Stroke(Color.Rgb(0xd4a656), 1.4)));
        // Attic oak despatch workbench
        nodes.Add(SvgNode.Rect(832, 264, 300, 44, ("fill", "url(#cw-oak-desk)"), ("stroke", "#1c110a"), ("stroke-width", "1.8")));
        nodes.Add(SvgNode.Rect(832, 264, 300, 44, ("fill", "url(#cw-grain)"), ("opacity", "0.7")));
        nodes.Add(SvgNode.Rect(832, 264, 300, 5, ("fill", "#8c5c36")));
        nodes.Add(SvgNode.Line(832, 269.5, 1132, 269.5, new Stroke(Color.Rgb(0xd9a566), 0.9)));

        // 2. Radio & Tape Booth interior (260, 318, 455, 250)
        nodes.Add(SvgNode.Rect(260, 318, 455, 250, ("fill", "url(#cw-wall-radio)")));
        nodes.Add(SvgNode.Rect(260, 318, 455, 250, ("fill", "url(#cw-room-warm)")));
        // Subtle walnut acoustic panelling
        for (int wx = 278; wx < 706; wx += 20)
            nodes.Add(SvgNode.Line(wx, 326, wx, 558, new Stroke(Color.Rgb(0x3a2417), 5)));
        nodes.Add(SvgNode.Rect(270, 326, 436, 232, ("fill", "url(#cw-grain-v)"), ("opacity", "0.55")));
        // Top shelf with glowing glass vacuum tubes
        nodes.Add(SvgNode.Rect(424, 356, 128, 7, ("fill", "#5a3822")));
        foreach (var tx in new[] { 446.0, 474.0, 502.0, 530.0 })
        {
            nodes.Add(SvgNode.Circle(tx, 344, 11, ("fill", "rgba(255,190,92,0.18)")));
            nodes.Add(SvgNode.Rect(tx - 5.5, 336, 11, 20, ("rx", "5"), ("fill", "rgba(215,230,245,0.22)"), ("stroke", "#b88b43"), ("stroke-width", "1")));
            nodes.Add(SvgNode.Line(tx, 352, tx, 342, new Stroke(Color.Rgb(0xffc966), 2, StrokeCap.Round)));
        }
        // Bevelled mahogany console desk housing tape deck & cabochon switchboard
        nodes.Add(SvgNode.Rect(298, 424, 392, 132, ("rx", "6"), ("fill", "#1a120d"), ("stroke", "#b88b43"), ("stroke-width", "2.2")));
        nodes.Add(SvgNode.Rect(298, 424, 392, 132, ("rx", "6"), ("fill", "url(#cw-grain)"), ("opacity", "0.5")));
        nodes.Add(SvgNode.Line(302, 426.5, 686, 426.5, new Stroke(Color.Rgb(0xf2d28a), 0.9)));
        nodes.Add(SvgNode.Rect(306, 432, 376, 116, ("rx", "4"), ("fill", "#120d0a"), ("stroke", "#5a4220"), ("stroke-width", "1")));

        // 3. Midnight Conservatory interior (725, 318, 455, 250)
        nodes.Add(SvgNode.Rect(725, 318, 455, 250, ("fill", "url(#cw-wall-conservatory)")));
        // Grand arched wrought-iron conservatory glazing showing misty sky
        nodes.Add(SvgNode.Path("M748 486 L748 380 Q952 316 1156 380 L1156 486 Z",
            ("fill", "#0c1b2f"), ("stroke", "#557d7d"), ("stroke-width", "3")));
        for (int gx = 800; gx <= 1104; gx += 76)
            nodes.Add(SvgNode.Line(gx, 348, gx, 486, new Stroke(Color.Rgb(0x3a5d5f), 2.2)));
        nodes.Add(SvgNode.Line(748, 426, 1156, 426, new Stroke(Color.Rgb(0x3a5d5f), 2.2)));
        // Hanging trailing ivy basket from iron arch
        nodes.Add(SvgNode.Line(952, 326, 952, 356, new Stroke(Color.Rgb(0xb88b43), 1.4)));
        nodes.Add(SvgNode.Path("M936 356 Q952 372 968 356 Z", ("fill", "#8c5132"), ("stroke", "#24140b"), ("stroke-width", "1.2")));
        nodes.Add(SvgNode.Path("M942 362 Q934 388 940 406", new Stroke(Color.Rgb(0x388477), 2.4, StrokeCap.Round)));
        nodes.Add(SvgNode.Path("M960 362 Q970 384 964 402", new Stroke(Color.Rgb(0x4aa392), 2.2, StrokeCap.Round)));
        // Chequered terracotta & slate floor
        nodes.Add(SvgNode.Rect(725, 486, 455, 82, ("fill", "#271c19")));
        for (int fx = 725; fx < 1180; fx += 38)
            nodes.Add(SvgNode.Rect(fx, 502, 19, 66, ("fill", "#34241f"), ("opacity", "0.55")));
        // Warm timber windowsill for the cat
        nodes.Add(SvgNode.Rect(740, 484, 424, 14, ("rx", "2"), ("fill", "url(#cw-oak-desk)"), ("stroke", "#20130c"), ("stroke-width", "1.6")));

        // 4. Boiler Cellar interior (260, 578, 920, 214)
        nodes.Add(SvgNode.Rect(260, 578, 920, 214, ("fill", "url(#cw-wall-cellar)")));
        // Vaulted brick stone arches with keystones
        nodes.Add(SvgNode.Path("M260 792 L260 640 Q416 576 572 640 Q720 576 868 640 Q1024 576 1180 640 L1180 792 Z",
            ("fill", "#242228"), ("opacity", "0.78")));
        nodes.Add(SvgNode.Rect(560, 610, 24, 18, ("fill", "#38343d")));
        nodes.Add(SvgNode.Rect(856, 610, 24, 18, ("fill", "#38343d")));
        // Ambient orange firebox bounce glow on stone floor
        nodes.Add(SvgNode.El("ellipse", [("cx", "686"), ("cy", "774"), ("rx", "156"), ("ry", "24"), ("fill", "url(#cw-fire-glow)")]));
        // Twin copper steam riser pipes leading into boiler top
        nodes.Add(SvgNode.Rect(640, 588, 12, 34, ("fill", "#a87435"), ("stroke", "#18100a"), ("stroke-width", "1.5")));
        nodes.Add(SvgNode.Rect(674, 584, 24, 38, ("fill", "#c99b4f"), ("stroke", "#18100a"), ("stroke-width", "1.8")));
        // Cylindrical riveted iron & copper steam boiler tank
        nodes.Add(SvgNode.Rect(576, 616, 220, 174, ("rx", "44"), ("fill", "url(#cw-boiler-iron)"), ("stroke", "#111318"), ("stroke-width", "3.2")));
        nodes.Add(SvgNode.Rect(576, 616, 220, 174, ("rx", "44"), ("fill", "url(#cw-boiler-sheen)")));
        // Copper horizontal boiler bands with rivets
        nodes.Add(SvgNode.Rect(578, 650, 216, 10, ("fill", "#8c5c22"), ("opacity", "0.65")));
        nodes.Add(SvgNode.Rect(578, 720, 216, 10, ("fill", "#8c5c22"), ("opacity", "0.65")));
        foreach (var rvx in new[] { 596.0, 624.0, 652.0, 680.0, 708.0, 736.0, 764.0, 778.0 })
        {
            nodes.Add(SvgNode.Circle(rvx, 655, 1.8, ("fill", "#e8c474")));
            nodes.Add(SvgNode.Circle(rvx, 725, 1.8, ("fill", "#e8c474")));
        }
        // Arched cast-iron firebox grate with warm coals
        nodes.Add(SvgNode.Rect(614, 736, 144, 30, ("rx", "8"), ("fill", "#1a0f0a"), ("stroke", "#c99b4f"), ("stroke-width", "1.8")));
        nodes.Add(SvgNode.Rect(624, 743, 124, 16, ("rx", "4"), ("fill", "#d9561f"), ("opacity", "0.9")));
        nodes.Add(SvgNode.Rect(642, 747, 88, 9, ("rx", "3"), ("fill", "#fde074"), ("opacity", "0.92")));
        // Vertical grate bars across coals
        for (int b = 640; b <= 732; b += 18)
            nodes.Add(SvgNode.Line(b, 742, b, 760, new Stroke(Color.Rgb(0x281811), 2.5)));

        // Woven brass-wire catch basket terminal directly under flared bell-mouth
        nodes.Add(SvgNode.Polygon([(1036, 712), (1076, 712), (1066, 728), (1046, 728)], ("fill", "#b88b43"), ("stroke", "#1e130b"), ("stroke-width", "1.6")));
        nodes.Add(SvgNode.Rect(990, 726, 132, 62, ("rx", "6"), ("fill", "#271b13"), ("stroke", "#c99b4f"), ("stroke-width", "2.6")));
        for (int bx = 1008; bx <= 1104; bx += 16)
            nodes.Add(SvgNode.Line(bx, 728, bx, 786, new Stroke(Color.Rgb(0x6e5128), 1.1)));
        for (int by = 742; by <= 776; by += 14)
            nodes.Add(SvgNode.Line(992, by, 1120, by, new Stroke(Color.Rgb(0x6e5128), 1.1)));

        // Heavy timber floor beams & partition wall separating rooms
        nodes.Add(SvgNode.Rect(256, 308, 928, 11, ("fill", "#472c1a"), ("stroke", "#1a0f08"), ("stroke-width", "1.5")));
        nodes.Add(SvgNode.Rect(256, 568, 928, 11, ("fill", "#472c1a"), ("stroke", "#1a0f08"), ("stroke-width", "1.5")));
        nodes.Add(SvgNode.Rect(715, 319, 11, 249, ("fill", "#472c1a"), ("stroke", "#1a0f08"), ("stroke-width", "1.5")));

        foreach (var (rx, ry, rw, rh) in new[] { (260.0, 128.0, 920.0, 180.0), (260.0, 318.0, 455.0, 250.0), (725.0, 318.0, 455.0, 250.0), (260.0, 578.0, 920.0, 214.0) })
            nodes.Add(SvgNode.Rect(rx, ry, rw, rh, ("fill", "url(#cw-ao)")));
        foreach (var (bx, by, bw, bh) in new[] { (256.0, 308.0, 928.0, 11.0), (256.0, 568.0, 928.0, 11.0) })
            nodes.Add(SvgNode.Rect(bx, by, bw, bh, ("fill", "url(#cw-grain)"), ("opacity", "0.8")));

        // Translucent blown-glass pneumatic tube (subtle drop shadow, smoky bore, frosted glass, crisp highlight)
        nodes.Add(TubePath.Draw(new Stroke(Color.Rgb(0x0b0e14), 22, StrokeCap.Round, StrokeJoin.Round)));
        nodes.Add(TubePath.Draw(new Stroke(Color.Rgb(0x9a7338), 19, StrokeCap.Round, StrokeJoin.Round)));
        nodes.Add(TubePath.Draw(new Stroke(Color.Rgb(0x162b3b), 14, StrokeCap.Round, StrokeJoin.Round)));
        nodes.Add(TubePath.Draw(new Stroke(Color.Rgb(0xc6e2f5), 3.2, StrokeCap.Round, StrokeJoin.Round)));
        // Burnished brass mounting flanges along the tube
        for (int i = 1; i < 11; i++)
        {
            var (tx, ty, tang) = TubePath.Sample(i / 11.0);
            nodes.Add(SvgNode.Group([
                SvgNode.Line(0, -10.5, 0, 10.5, new Stroke(Color.Rgb(0xdca854), 4.5, StrokeCap.Round)),
                SvgNode.Line(0, -10.5, 0, 10.5, new Stroke(Color.Rgb(0x6e4a1c), 1.4, StrokeCap.Round)),
            ], ("transform", $"translate({Num(tx)} {Num(ty)}) rotate({Num(tang)})")));
        }

        // Brass corner spire finials crowning the eaves
        nodes.Add(SvgNode.Line(216, 136, 216, 102, new Stroke(Color.Rgb(0xc99b4f), 2.8, StrokeCap.Round)));
        nodes.Add(SvgNode.Circle(216, 98, 4.2, ("fill", "#e8c474")));
        nodes.Add(SvgNode.Line(1224, 136, 1224, 102, new Stroke(Color.Rgb(0xc99b4f), 2.8, StrokeCap.Round)));
        nodes.Add(SvgNode.Circle(1224, 98, 4.2, ("fill", "#e8c474")));

        return [.. nodes];
    }
}
