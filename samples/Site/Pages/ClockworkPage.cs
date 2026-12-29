using Clockwork;
using static Site.Pages.ClockworkScene;

namespace Site.Pages;

public sealed partial record ClockworkPage(SiteOrigin Origin, HouseSnapshot State, string VisitorId) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "No. 7 Clockwork House | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/clockwork",
        "An interactive Victorian clockpunk cutaway house built with Hyper, SVG, PathGeometry, InteractiveViewer, Web Audio and live HTTP/2 streams.");

    protected override Widget Scaffold() =>
        Container(
            Stack([
                Container(ViewerStage(State, VisitorId)).Class("cw-viewer-frame").Styled(ClockworkLayout.Frame),
                RawButton(
                    Text("Focus house"),
                    Js(() => { Viewer.Focus(ViewId, "cw-house-center", 1.32); MobileTab.Value = "house"; }),
                    key: "cw-mob-entry")
                    .Class("cw-sr-only").Styled(ClockworkLayout.ScreenReaderOnly)
                    .Attr("tabindex", "-1")
                    .AriaHidden(),
                TopOverlay(),
                Text("Tap a room to step inside.", key: "cw-overview-hint").Class("cw-overview-hint").Styled(ClockworkLook.Hint).AriaHidden()
                    .Eases(Eased.Opacity, 360.Ms())
                    .ClassWhen("cw-overview", () => Overview.Value)
                    .ClassWhen("cw-moving", () => Moving.Value),
                BottomRail(State, VisitorId),
                GuideDialog(),
                AudioCueNode(State),
                SizedBox(height: 0, key: "cw-subscription")
                    .Init(Listen(new Live(VisitorId), reopen: true)),
            ], Alignment.TopLeft).Class("cw-stage").Styled(ClockworkLayout.Stage),
            key: HouseId)
            .Class("cw-house").Styled(ClockworkLayout.House).Styled(ClockworkLook.House)
            .Signals(Muted, false, ifMissing: true)
            .Signals(Zoom, 1.0, ifMissing: true)
            .Signals(MobileTab, "house", ifMissing: true)
            .Signals(StarDraft, "", ifMissing: true)
            .Signals("_cwState", StateSignals(State), ifMissing: true)
            .Signals(Overview, false, ifMissing: true)
            .Signals(Moving, false, ifMissing: true)
            .Signals(Voices, 0, ifMissing: true)
            .On(ClockworkEvent.CameraMoved, e => Overview.Value = e.Overview)
            .On(ClockworkEvent.CameraBusy, e => Moving.Value = e.Moving)
            .On(ClockworkEvent.Sounded, e => Voices.Value = e.Voices)
            // Clockwork.js reads this class to hold the synth quiet.
            .ClassWhen("cw-muted", () => Muted.Value);

    private static Widget TopOverlay() =>
        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
            Link(
                new ShowcasePage.Show(),
                Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    BackChevronIcon(),
                    Text("‹ hyperwidgets").Class("cw-desk-only-text").Styled(ClockworkLayout.DesktopOnly),
                ]),
                navigation: LinkNavigation.Document)
                .Styled(ClockworkLook.TagButton).Tints()
                .Attr("aria-label", "Back to hyperwidgets Showcase"),
            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
                RawButton(
                    SoundHornIcon(),
                    Js(() => Muted.Value = !Muted.Value))
                    .Styled(ClockworkLook.PhoneButton)
                    .AttrFrom("aria-pressed", () => Muted.Value ? "false" : "true")
                    .Attr("aria-label", "Toggle synthesised Web Audio sound"),
                RawButton(
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        KeyGlyphIcon(),
                        Text("House key").Class("cw-desk-only-text").Styled(ClockworkLayout.DesktopOnly),
                    ]),
                    command: Command.ShowModal("cw-guide"))
                    .Styled(ClockworkLook.TagButton)
                    .Attr("data-cw-sfx", "focus")
                    .Attr("aria-label", "Open House key guide"),
            ]).Class("cw-top-right").Styled(ClockworkLayout.TopRight),
        ]).Class("cw-top-overlay").Styled(ClockworkLook.TopBar)
            .Eases(Eased.Opacity, 240.Ms())
            .ClassWhen("cw-moving", () => Moving.Value);

    private static Widget BackChevronIcon() =>
        Svg(16, 16, [
            SvgNode.Path("M10.5 3.5 L6 8 L10.5 12.5",
                ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.9"),
                ("stroke-linecap", "round"), ("stroke-linejoin", "round")),
        ], viewBox: "0 0 16 16").Class("cw-mob-icon").Styled(ClockworkLayout.PhoneIcon).AriaHidden();

    private static Widget SoundHornIcon() =>
        Svg(18, 18, [
            SvgNode.Path("M3.5 7 L6.5 7 L10.5 3.8 L10.5 14.2 L6.5 11 L3.5 11 Z",
                ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.5"),
                ("stroke-linejoin", "round")),
            SvgNode.Group([
                SvgNode.Path("M13 6.5 Q15.2 9 13 11.5",
                    ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.5"),
                    ("stroke-linecap", "round")),
                SvgNode.Path("M14.8 4.6 Q17.9 9 14.8 13.4",
                    ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.3"),
                    ("stroke-linecap", "round")),
            ], ("class", ClockworkEffects.SoundWave.ClassName)).ClassWhen("cw-muted", () => Muted.Value),
            SvgNode.Line(12.5, 6.2, 16.5, 11.8,
                ("class", ClockworkEffects.SoundSlash.ClassName), ("stroke", "#f87171"), ("stroke-width", "1.8"),
                ("stroke-linecap", "round")).ClassWhen("cw-muted", () => Muted.Value),
            SvgNode.Line(16.5, 6.2, 12.5, 11.8,
                ("class", ClockworkEffects.SoundSlash.ClassName), ("stroke", "#f87171"), ("stroke-width", "1.8"),
                ("stroke-linecap", "round")).ClassWhen("cw-muted", () => Muted.Value),
        ], viewBox: "0 0 18 18").Class("cw-mob-icon").Styled(ClockworkLayout.PhoneIcon).AriaHidden();

    private static Widget KeyGlyphIcon() =>
        Svg(18, 18, [
            SvgNode.Circle(6.2, 9, 3.4, ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.6")),
            SvgNode.Circle(6.2, 9, 1.0, ("fill", "currentColor")),
            SvgNode.Line(9.6, 9, 16, 9, ("stroke", "currentColor"), ("stroke-width", "1.6"), ("stroke-linecap", "round")),
            SvgNode.Line(13.2, 9, 13.2, 12.1, ("stroke", "currentColor"), ("stroke-width", "1.5"), ("stroke-linecap", "round")),
            SvgNode.Line(15.4, 9, 15.4, 11.3, ("stroke", "currentColor"), ("stroke-width", "1.5"), ("stroke-linecap", "round")),
        ], viewBox: "0 0 18 18").Class("cw-mob-icon").Styled(ClockworkLayout.PhoneIcon).AriaHidden();

    private static Widget BottomRail(HouseSnapshot state, string visitorId) =>
        Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
                Wrap(spacing: 6, runSpacing: 6, crossAxisAlignment: CrossAxisAlignment.Center, alignment: MainAxisAlignment.Center, children: [
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        RailTabButton(ClockworkLook.RailButton, "House", "house", Js(() => { Viewer.Fit(ViewId); MobileTab.Value = "house"; })),
                        RailTabButton(ClockworkLook.RailButton, "Attic", "attic", Js(() => { Viewer.Focus(ViewId, "cw-room-attic", 1.85); MobileTab.Value = "attic"; })),
                        RailTabButton(ClockworkLook.RailButton, "Radio", "radio", Js(() => { Viewer.Focus(ViewId, "cw-room-radio", 2.25); MobileTab.Value = "radio"; })),
                        RailTabButton(ClockworkLook.RailButton, "Greenhouse", "greenhouse", Js(() => { Viewer.Focus(ViewId, "cw-room-greenhouse", 2.25); MobileTab.Value = "greenhouse"; })),
                        RailTabButton(ClockworkLook.RailButton, "Basement", "basement", Js(() => { Viewer.Focus(ViewId, "cw-room-basement", 1.85); MobileTab.Value = "basement"; })),
                    ]).Class("cw-rail-tabs cw-rail-tabs-desktop").Styled(ClockworkLayout.DesktopTabs),
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        RailTabButton(ClockworkLook.PhoneTab, "House", "house", Js(() => { Viewer.Focus(ViewId, "cw-house-center", 1.32); MobileTab.Value = "house"; })),
                        RailTabButton(ClockworkLook.PhoneTab, "Attic", "attic", Js(() => { Viewer.Focus(ViewId, "cw-attic-center", 1.8); MobileTab.Value = "attic"; })),
                        RailTabButton(ClockworkLook.PhoneTab, "Radio", "radio", Js(() => { Viewer.Focus(ViewId, "cw-room-radio", 3.15); MobileTab.Value = "radio"; })),
                        RailTabButton(ClockworkLook.PhoneTab, "Garden", "greenhouse", Js(() => { Viewer.Focus(ViewId, "cw-room-greenhouse", 3.15); MobileTab.Value = "greenhouse"; })),
                        RailTabButton(ClockworkLook.PhoneTab, "Cellar", "basement", Js(() => { Viewer.Focus(ViewId, "cw-room-basement", 2.05); MobileTab.Value = "basement"; })),
                    ]).Class("cw-rail-tabs cw-rail-tabs-mobile").Styled(ClockworkLayout.PhoneTabs),
                    Column(crossAxisAlignment: CrossAxisAlignment.End, spacing: 8, children: [ThumbActions(state, visitorId), RideButton(state, visitorId)]).Class("cw-ride-wrap").Styled(ClockworkLayout.RideWrap),
                    RawButton(
                        Text(() => Muted.Value ? "Sound off" : "Sound on"),
                        Js(() => Muted.Value = !Muted.Value))
                        .Class("cw-desktop-only").Styled(ClockworkLayout.DesktopOnly).Styled(ClockworkLook.SoundButton).Tints()
                        .AttrFrom("aria-pressed", () => Muted.Value ? "false" : "true")
                        .Attr("aria-label", "Toggle synthesised Web Audio sound"),
                ]).Class("cw-rail-controls").Styled(ClockworkLayout.RailControls),
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 10, children: [
                    Ticker(state.LastCue),
                    Text(() => $"{Math.Floor(Zoom.Value * 100 + 0.5)}%").Class("cw-zoom-readout").Styled(ClockworkLook.ZoomReadout),
                ]).Class("cw-ticker-row").Styled(ClockworkLook.TickerRow),
            ]).Styled(ClockworkLook.RailBody),
            key: "cw-rail").Class("cw-rail").Styled(ClockworkLook.Rail)
            .Eases(Eased.Opacity, 240.Ms())
            .ClassWhen("cw-moving", () => Moving.Value);

    private static Widget RailTabButton(StyleClass look, string label, string tab, Expr action) =>
        RawButton(Text(label), action)
            .Class(tab == "house" ? "cw-rail-tab cw-home" : "cw-rail-tab").Styled(look).Tints()
            // With the whole house in view, only the House tab is lit.
            .ClassWhen("cw-rail-active", () => Overview.Value ? tab == "house" : MobileTab.Value == tab)
            .Attr("data-cw-sfx", "focus")
            .Attr("data-cw-room", tab);

    private static Widget GuideDialog() =>
        Dialog("cw-guide", "No. 7 Clockwork House",
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Text("Everything in the cutaway is shared live across connected tabs."),
                Text("Attic Observatory: roll back the copper dome, slew the brass telescope, or fire a pneumatic mail capsule through the tubes."),
                Text("Radio Booth: pause the spinning tape reels and toggle the 3×8 jewel switchboard (Chime, Tick, Hum). Turn sound on for Web Audio foley."),
                Text("Greenhouse: flip the rain lever and tap the sleeping cat on the windowsill."),
                Text("Boiler Cellar: crank the red wheel to build steam until the whistle pops at 100 PSI, or pull the main breaker to throw the house into blackout."),
                Text("Night Sky: click any of the 5 stars to inspect or etch a note on its glass plate."),
                Text("Camera: drag to pan, focus and press + / − / arrows / Home to navigate, or click any moving mail capsule to ride along."),
            ]).Styled(ClockworkLook.GuideBody),
            actions: [
                RawButton(Text("Back to the house"), command: Command.Close("cw-guide"))
                    .Styled(ClockworkLook.PopPrimary),
            ]).Class("cw-guide-dialog").Styled(ClockworkLook.Guide);

    private static string NormalizeVisitor(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "guest";
        var chars = raw.Where(char.IsAsciiLetterOrDigit).Take(12).ToArray();
        return chars.Length == 0 ? "guest" : new string(chars);
    }

    private static string NewVisitorId() =>
        Random.Shared.Next(0x100000, 0xFFFFFF).ToString("x6");

    [Route("GET /clockwork", Group = "clockwork")]
    public sealed partial record Show
    {
        public static ClockworkPage Handle(Show route, SiteOrigin origin, ClockworkWorld world) =>
            new(origin, world.Read(), NewVisitorId());
    }

    /// <summary>
    /// Turns the difference between two snapshots into the smallest set of widget patches. A click in one room
    /// can change another (boiler heat fogs the glasshouse, rain through the dome floods the attic), so every
    /// action and every live stream tick goes through this one comparison.
    /// </summary>
    internal static Patch Reflect(HouseSnapshot? previous, HouseSnapshot next, string visitor)
    {
        var patch = Patch.None;
        List<Widget> updates = [];

        if (previous is null || previous.Blackout != next.Blackout)
            patch += Patch.Signals("_cwState", StateSignals(next));

        bool atticChanged = previous is null
            || previous.AtticMood != next.AtticMood
            || previous.Blackout != next.Blackout
            || previous.DomeOpen != next.DomeOpen
            || previous.Telescope != next.Telescope
            || previous.Capsules.Length != next.Capsules.Length
            || previous.RainOn != next.RainOn
            || previous.Puddle != next.Puddle
            || Math.Round(previous.TubeSpeed, 1) != Math.Round(next.TubeSpeed, 1);
        if (atticChanged)
            updates.Add(AtticRoom(next, visitor));

        bool radioRoomChanged = previous is null
            || previous.RadioMood != next.RadioMood
            || previous.DeckPlaying != next.DeckPlaying
            || previous.Blackout != next.Blackout
            || previous.Dripping != next.Dripping
            || previous.Deck != next.Deck;
        if (radioRoomChanged)
            updates.Add(RadioRoom(next, visitor));
        else if (!previous!.Pattern.AsSpan().SequenceEqual(next.Pattern))
            updates.Add(DeckSteps(next, visitor));

        bool greenChanged = previous is null
            || previous.GreenhouseMood != next.GreenhouseMood
            || previous.Blackout != next.Blackout
            || previous.RainOn != next.RainOn
            || previous.CatAwake != next.CatAwake
            || previous.CatLine != next.CatLine
            || previous.FogLevel != next.FogLevel;
        if (greenChanged)
            updates.Add(GreenhouseRoom(next, visitor));

        bool baseChanged = previous is null
            || previous.BasementMood != next.BasementMood
            || previous.Blackout != next.Blackout
            || previous.BoilerPressure != next.BoilerPressure
            || previous.ValveAngle != next.ValveAngle
            || previous.SteamBurst != next.SteamBurst
            || previous.Blowoffs != next.Blowoffs
            || previous.HeatLevel != next.HeatLevel;
        bool basketChanged = !baseChanged && previous!.DeliveredCount != next.DeliveredCount;
        if (baseChanged)
            updates.Add(BasementRoom(next, visitor));
        else if (basketChanged)
            updates.Add(CatchBasket(next));

        bool starsChanged = previous is null
            || previous.ScopedStar != next.ScopedStar
            || !previous.Stars.AsSpan().SequenceEqual(next.Stars);
        if (starsChanged)
            updates.Add(StarsLayer(next, visitor));

        bool atmosphereChanged = previous is null
            || previous.HeatLevel != next.HeatLevel
            || previous.RainOn != next.RainOn;
        if (atmosphereChanged)
            updates.Add(Atmosphere(next));
        if (previous is null || previous.RainOn != next.RainOn)
            updates.Add(SkyRain(next));

        bool rideChanged = previous is null
            || (previous.Capsules.Length > 0) != (next.Capsules.Length > 0)
            || (previous.Capsules.Length > 0 && next.Capsules.Length > 0 && previous.Capsules[0].Id != next.Capsules[0].Id);
        if (rideChanged)
            updates.Add(RideButton(next, visitor));

        bool thumbChanged = previous is null
            || previous.DomeOpen != next.DomeOpen
            || previous.DeckPlaying != next.DeckPlaying
            || previous.RainOn != next.RainOn;
        if (thumbChanged)
            updates.Add(ThumbActions(next, visitor));

        if (previous is null || previous.LastCue.Seq != next.LastCue.Seq || atmosphereChanged
            || previous.Blackout != next.Blackout || previous.Puddle != next.Puddle
            || previous.BoilerPressure != next.BoilerPressure)
            updates.Add(AudioCueNode(next));
        if (previous is null || previous.LastCue.Seq != next.LastCue.Seq)
            updates.Add(Ticker(next.LastCue));

        return updates.Count == 0 ? patch : patch + Patch.Widgets(updates);
    }

    /// <summary>Everything a live tab needs between two snapshots, including what moves without an action.</summary>
    public static Patch Changes(HouseSnapshot? previous, HouseSnapshot next, string visitor) =>
        DiffCapsules(previous, next) + DiffFireflies(previous, next) + Reflect(previous, next, visitor);

    private static Patch Act(ClockworkWorld world, string visitor, Func<ClockworkWorld, string, HouseSnapshot> action)
    {
        var before = world.Read();
        var after = action(world, visitor);
        return Reflect(before, after, visitor);
    }

    [Route("POST /clockwork/breaker/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleBreaker(string Visitor)
    {
        public static Patch Handle(ToggleBreaker route, ClockworkWorld world) =>
            Act(world, NormalizeVisitor(route.Visitor), static (w, v) => w.ToggleBreaker(v));
    }

    [Route("POST /clockwork/lamp/{Room}/{Visitor}", Group = "clockwork")]
    public sealed partial record CycleLamp(RoomId Room, string Visitor)
    {
        public static Patch Handle(CycleLamp route, ClockworkWorld world)
        {
            var room = route.Room;
            return Act(world, NormalizeVisitor(route.Visitor), (w, v) => w.CycleRoomMood(room, v));
        }
    }

    [Route("POST /clockwork/dome/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleDome(string Visitor)
    {
        public static Patch Handle(ToggleDome route, ClockworkWorld world) =>
            Act(world, NormalizeVisitor(route.Visitor), static (w, v) => w.ToggleDome(v));
    }

    [Route("POST /clockwork/telescope/{Visitor}", Group = "clockwork")]
    public sealed partial record SlewTelescope(string Visitor)
    {
        public static Patch Handle(SlewTelescope route, ClockworkWorld world) =>
            Act(world, NormalizeVisitor(route.Visitor), static (w, v) => w.SlewTelescope(v));
    }

    [Route("POST /clockwork/capsule/send/{Visitor}", Group = "clockwork")]
    public sealed partial record SendCapsule(string Visitor)
    {
        public static Patch Handle(SendCapsule route, ClockworkWorld world) =>
            Act(world, NormalizeVisitor(route.Visitor), static (w, v) => w.SendCapsule(v).Snapshot);
    }

    [Route("POST /clockwork/deck/toggle/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleDeck(string Visitor)
    {
        public static Patch Handle(ToggleDeck route, ClockworkWorld world) =>
            Act(world, NormalizeVisitor(route.Visitor), static (w, v) => w.ToggleDeck(v));
    }

    [Route("POST /clockwork/deck/step/{Voice}/{Step}/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleStep(int Voice, int Step, string Visitor)
    {
        public static Patch Handle(ToggleStep route, ClockworkWorld world)
        {
            var (voice, step) = (route.Voice, route.Step);
            return Act(world, NormalizeVisitor(route.Visitor), (w, v) => w.ToggleStep(voice, step, v));
        }
    }

    [Route("POST /clockwork/rain/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleRain(string Visitor)
    {
        public static Patch Handle(ToggleRain route, ClockworkWorld world) =>
            Act(world, NormalizeVisitor(route.Visitor), static (w, v) => w.ToggleRain(v));
    }

    [Route("POST /clockwork/cat/{Visitor}", Group = "clockwork")]
    public sealed partial record PetCat(string Visitor)
    {
        public static Patch Handle(PetCat route, ClockworkWorld world) =>
            Act(world, NormalizeVisitor(route.Visitor), static (w, v) => w.PetCat(v));
    }

    [Route("POST /clockwork/boiler/{Visitor}", Group = "clockwork")]
    public sealed partial record CrankBoiler(string Visitor)
    {
        public static Patch Handle(CrankBoiler route, ClockworkWorld world) =>
            Act(world, NormalizeVisitor(route.Visitor), static (w, v) => w.CrankBoiler(v));
    }

    [Route("POST /clockwork/star/{Index}/{Visitor}", Group = "clockwork")]
    public sealed partial record SetStar(int Index, string Visitor)
    {
        public static Patch Handle(SetStar route, Signals signals, ClockworkWorld world)
        {
            var draft = signals.Get(StarDraft);
            var index = route.Index;
            return Patch.Signals(StarDraft, "")
                + Patch.Run(Command.HidePopover($"cw-star-pop-{index}"))
                + Act(world, NormalizeVisitor(route.Visitor), (w, v) => w.SetStarNote(index, draft, v));
        }
    }

    [Route("GET /clockwork/live/{VisitorId}", Group = "clockwork")]
    public sealed partial record Live(string VisitorId)
    {
        public static IResult Handle(Live route, ClockworkWorld world) =>
            Patch.Stream(request => route.Feed(world, request));

        private async IAsyncEnumerable<Patch> Feed(ClockworkWorld world, StreamRequest request)
        {
            var visitor = NormalizeVisitor(VisitorId);
            HouseSnapshot? previous = null;
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
            do
            {
                var next = world.Read();
                if (previous is not null && previous.Revision == next.Revision)
                    continue;

                var patch = Changes(previous, next, visitor);
                previous = next;
                if (patch != Patch.None)
                    yield return patch;
            } while (await timer.WaitForNextTickAsync(request.Aborted));
        }
    }
}
