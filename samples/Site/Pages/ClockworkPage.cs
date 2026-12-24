using Clockwork;
using static Site.Pages.ClockworkScene;

namespace Site.Pages;

public sealed partial record ClockworkPage(SiteOrigin Origin, HouseSnapshot State, string VisitorId) : Page
{
    public override string Title => "No. 7 Clockwork House | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/clockwork",
        "An interactive Victorian clockpunk cutaway house built with Hyper, SVG, PathGeometry, InteractiveViewer, Web Audio and live HTTP/2 streams.");

    protected override Widget Scaffold() =>
        Container(
            Stack([
                Container(ViewerStage(State, VisitorId)).Class("cw-viewer-frame"),
                RawButton(
                    Text("Focus house"),
                    Js(() => { Viewer.Focus(ViewId, "cw-room-radio", 2.85); MobileTab.Value = "radio"; }),
                    key: "cw-mob-entry")
                    .Class("cw-sr-only")
                    .Attr("tabindex", "-1")
                    .AriaHidden(),
                TopOverlay(),
                BottomRail(State, VisitorId),
                GuideDialog(),
                AudioCueNode(State.LastCue),
                SizedBox(height: 0, key: "cw-subscription")
                    .Init(Listen(new Live(VisitorId), reopen: true)),
            ], Alignment.TopLeft).Class("cw-stage"),
            key: HouseId)
            .Class("cw-house")
            .Signals(Muted, false, ifMissing: true)
            .Signals(Zoom, 1.0, ifMissing: true)
            .Signals(MobileTab, "house", ifMissing: true)
            .Signals(StarDraft, "", ifMissing: true)
            .Signals("_cwState", StateSignals(State), ifMissing: true)
            .ClassWhen("cw-blackout", () => BlackoutSignal.Value == "1")
            .ClassWhen("cw-muted", () => Muted.Value);

    private static Widget TopOverlay() =>
        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
            Link(
                new ShowcasePage.Show(),
                Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    BackChevronIcon(),
                    Text("‹ hyperwidgets").Class("cw-desk-only-text"),
                ]),
                navigation: LinkNavigation.Document)
                .Class("cw-tag-btn cw-back-link")
                .Attr("aria-label", "Back to hyperwidgets Showcase"),
            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
                RawButton(
                    SoundHornIcon(),
                    Js(() => Muted.Value = !Muted.Value))
                    .Class("cw-tag-btn cw-icon-btn cw-mobile-sound")
                    .AttrFrom("aria-pressed", () => Muted.Value ? "false" : "true")
                    .Attr("aria-label", "Toggle synthesised Web Audio sound"),
                RawButton(
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        KeyGlyphIcon(),
                        Text("House key").Class("cw-desk-only-text"),
                    ]),
                    command: Command.ShowModal("cw-guide"))
                    .Class("cw-tag-btn cw-key-btn")
                    .Attr("data-cw-sfx", "focus")
                    .Attr("aria-label", "Open House key guide"),
            ]).Class("cw-top-right"),
        ]).Class("cw-top-overlay");

    private static Widget BackChevronIcon() =>
        Svg(16, 16, [
            SvgNode.Path("M10.5 3.5 L6 8 L10.5 12.5",
                ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.9"),
                ("stroke-linecap", "round"), ("stroke-linejoin", "round")),
        ], viewBox: "0 0 16 16").Class("cw-mob-icon").AriaHidden();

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
            ], ("class", "cw-sound-wave")),
            SvgNode.Line(12.5, 6.2, 16.5, 11.8,
                ("class", "cw-sound-slash"), ("stroke", "#f87171"), ("stroke-width", "1.8"),
                ("stroke-linecap", "round")),
            SvgNode.Line(16.5, 6.2, 12.5, 11.8,
                ("class", "cw-sound-slash"), ("stroke", "#f87171"), ("stroke-width", "1.8"),
                ("stroke-linecap", "round")),
        ], viewBox: "0 0 18 18").Class("cw-mob-icon").AriaHidden();

    private static Widget KeyGlyphIcon() =>
        Svg(18, 18, [
            SvgNode.Circle(6.2, 9, 3.4, ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.6")),
            SvgNode.Circle(6.2, 9, 1.0, ("fill", "currentColor")),
            SvgNode.Line(9.6, 9, 16, 9, ("stroke", "currentColor"), ("stroke-width", "1.6"), ("stroke-linecap", "round")),
            SvgNode.Line(13.2, 9, 13.2, 12.1, ("stroke", "currentColor"), ("stroke-width", "1.5"), ("stroke-linecap", "round")),
            SvgNode.Line(15.4, 9, 15.4, 11.3, ("stroke", "currentColor"), ("stroke-width", "1.5"), ("stroke-linecap", "round")),
        ], viewBox: "0 0 18 18").Class("cw-mob-icon").AriaHidden();

    private static Widget BottomRail(HouseSnapshot state, string visitorId) =>
        Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
                Wrap(spacing: 6, runSpacing: 6, crossAxisAlignment: CrossAxisAlignment.Center, alignment: MainAxisAlignment.Center, children: [
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        RailTabButton("House", "house", Js(() => { Viewer.Fit(ViewId); MobileTab.Value = "house"; })),
                        RailTabButton("Attic", "attic", Js(() => { Viewer.Focus(ViewId, "cw-room-attic", 1.85); MobileTab.Value = "attic"; })),
                        RailTabButton("Radio", "radio", Js(() => { Viewer.Focus(ViewId, "cw-room-radio", 2.25); MobileTab.Value = "radio"; })),
                        RailTabButton("Greenhouse", "greenhouse", Js(() => { Viewer.Focus(ViewId, "cw-room-greenhouse", 2.25); MobileTab.Value = "greenhouse"; })),
                        RailTabButton("Basement", "basement", Js(() => { Viewer.Focus(ViewId, "cw-room-basement", 1.85); MobileTab.Value = "basement"; })),
                    ]).Class("cw-rail-tabs cw-rail-tabs-desktop"),
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        RailTabButton("House", "house", Js(() => { Viewer.Focus(ViewId, "cw-house-center", 1.42); MobileTab.Value = "house"; })),
                        RailTabButton("Attic", "attic", Js(() => { Viewer.Focus(ViewId, "cw-room-attic", 2.4); MobileTab.Value = "attic"; })),
                        RailTabButton("Radio", "radio", Js(() => { Viewer.Focus(ViewId, "cw-room-radio", 3.15); MobileTab.Value = "radio"; })),
                        RailTabButton("Garden", "greenhouse", Js(() => { Viewer.Focus(ViewId, "cw-room-greenhouse", 3.15); MobileTab.Value = "greenhouse"; })),
                        RailTabButton("Cellar", "basement", Js(() => { Viewer.Focus(ViewId, "cw-room-basement", 2.75); MobileTab.Value = "basement"; })),
                    ]).Class("cw-rail-tabs cw-rail-tabs-mobile"),
                    Container(RideButton(state, visitorId)).Class("cw-ride-wrap"),
                    RawButton(
                        Text(() => Muted.Value ? "Sound off" : "Sound on"),
                        Js(() => Muted.Value = !Muted.Value))
                        .Class("cw-rail-btn cw-desktop-only")
                        .AttrFrom("aria-pressed", () => Muted.Value ? "false" : "true")
                        .Attr("aria-label", "Toggle synthesised Web Audio sound"),
                ]).Class("cw-rail-controls"),
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 10, children: [
                    Expanded(Ticker(state.LastCue)),
                    Text(() => $"{Math.Floor(Zoom.Value * 100 + 0.5)}%").Class("cw-zoom-readout"),
                ]).Class("cw-ticker-row"),
            ]),
            key: "cw-rail").Class("cw-rail");

    private static Widget RailTabButton(string label, string tab, Expr action) =>
        RawButton(Text(label), action)
            .Class("cw-rail-btn cw-rail-tab")
            .ClassWhen("cw-rail-active", () => MobileTab.Value == tab)
            .Attr("data-cw-sfx", "focus");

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
            ]).Class("cw-guide-body"),
            actions: [
                RawButton(Text("Back to the house"), command: Command.Close("cw-guide"))
                    .Class("cw-pop-btn cw-pop-primary"),
            ]).Class("cw-guide-dialog");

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

    [Route("POST /clockwork/breaker/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleBreaker(string Visitor)
    {
        public static Patch Handle(ToggleBreaker route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.ToggleBreaker(visitor);
            return Patch.Signals("_cwState", StateSignals(next))
                + Patch.Widgets(BasementRoom(next, visitor), RadioRoom(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/lamp/{Room}/{Visitor}", Group = "clockwork")]
    public sealed partial record CycleLamp(RoomId Room, string Visitor)
    {
        public static Patch Handle(CycleLamp route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.CycleRoomMood(route.Room, visitor);
            Widget room = route.Room switch
            {
                RoomId.Attic => AtticRoom(next, visitor),
                RoomId.Radio => RadioRoom(next, visitor),
                RoomId.Greenhouse => GreenhouseRoom(next, visitor),
                _ => BasementRoom(next, visitor),
            };
            return Patch.Widgets(room, AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/dome/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleDome(string Visitor)
    {
        public static Patch Handle(ToggleDome route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.ToggleDome(visitor);
            return Patch.Widgets(AtticRoom(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/telescope/{Visitor}", Group = "clockwork")]
    public sealed partial record SlewTelescope(string Visitor)
    {
        public static Patch Handle(SlewTelescope route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.SlewTelescope(visitor);
            return Patch.Widgets(AtticRoom(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/capsule/send/{Visitor}", Group = "clockwork")]
    public sealed partial record SendCapsule(string Visitor)
    {
        public static Patch Handle(SendCapsule route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var (next, _) = world.SendCapsule(visitor);
            return Patch.Widgets(AtticRoom(next, visitor), RideButton(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/deck/toggle/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleDeck(string Visitor)
    {
        public static Patch Handle(ToggleDeck route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.ToggleDeck(visitor);
            return Patch.Widgets(RadioRoom(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/deck/step/{Voice}/{Step}/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleStep(int Voice, int Step, string Visitor)
    {
        public static Patch Handle(ToggleStep route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.ToggleStep(route.Voice, route.Step, visitor);
            return Patch.Widgets(DeckSteps(next, visitor), DeckVu(next), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/rain/{Visitor}", Group = "clockwork")]
    public sealed partial record ToggleRain(string Visitor)
    {
        public static Patch Handle(ToggleRain route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.ToggleRain(visitor);
            return Patch.Widgets(GreenhouseRoom(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/cat/{Visitor}", Group = "clockwork")]
    public sealed partial record PetCat(string Visitor)
    {
        public static Patch Handle(PetCat route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.PetCat(visitor);
            return Patch.Widgets(GreenhouseRoom(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/boiler/{Visitor}", Group = "clockwork")]
    public sealed partial record CrankBoiler(string Visitor)
    {
        public static Patch Handle(CrankBoiler route, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var next = world.CrankBoiler(visitor);
            return Patch.Widgets(BasementRoom(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
        }
    }

    [Route("POST /clockwork/star/{Index}/{Visitor}", Group = "clockwork")]
    public sealed partial record SetStar(int Index, string Visitor)
    {
        public static Patch Handle(SetStar route, Signals signals, ClockworkWorld world)
        {
            var visitor = NormalizeVisitor(route.Visitor);
            var draft = signals.Get(StarDraft);
            var next = world.SetStarNote(route.Index, draft, visitor);
            return Patch.Signals(StarDraft, "")
                + Patch.Run(Command.HidePopover($"cw-star-pop-{route.Index}"))
                + Patch.Widgets(StarsLayer(next, visitor), AudioCueNode(next.LastCue), Ticker(next.LastCue));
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

                var patch = DiffCapsules(previous, next) + DiffFireflies(previous, next);
                List<Widget> updates = [];

                if (previous is null || previous.Blackout != next.Blackout)
                    patch += Patch.Signals("_cwState", StateSignals(next));

                bool atticChanged = previous is null
                    || previous.AtticMood != next.AtticMood
                    || previous.DomeOpen != next.DomeOpen
                    || previous.Telescope != next.Telescope
                    || previous.Capsules.Length != next.Capsules.Length;
                if (atticChanged)
                    updates.Add(AtticRoom(next, visitor));

                bool radioRoomChanged = previous is null
                    || previous.RadioMood != next.RadioMood
                    || previous.DeckPlaying != next.DeckPlaying
                    || previous.Blackout != next.Blackout;
                bool deckChanged = !radioRoomChanged && (previous!.DeckStep != next.DeckStep
                    || previous.VuLevel != next.VuLevel
                    || !previous.Pattern.AsSpan().SequenceEqual(next.Pattern));
                if (radioRoomChanged)
                {
                    updates.Add(RadioRoom(next, visitor));
                }
                else if (deckChanged)
                {
                    updates.Add(DeckSteps(next, visitor));
                    updates.Add(DeckVu(next));
                }

                bool greenChanged = previous is null
                    || previous.GreenhouseMood != next.GreenhouseMood
                    || previous.RainOn != next.RainOn
                    || previous.CatAwake != next.CatAwake
                    || previous.CatLine != next.CatLine;
                if (greenChanged)
                    updates.Add(GreenhouseRoom(next, visitor));

                bool baseChanged = previous is null
                    || previous.BasementMood != next.BasementMood
                    || previous.Blackout != next.Blackout
                    || previous.BoilerPressure != next.BoilerPressure
                    || previous.ValveAngle != next.ValveAngle
                    || previous.SteamBurst != next.SteamBurst
                    || previous.Blowoffs != next.Blowoffs;
                bool basketChanged = !baseChanged && previous!.DeliveredCount != next.DeliveredCount;
                if (baseChanged)
                    updates.Add(BasementRoom(next, visitor));
                else if (basketChanged)
                    updates.Add(CatchBasket(next));

                bool starsChanged = previous is null || !previous.Stars.AsSpan().SequenceEqual(next.Stars);
                if (starsChanged)
                    updates.Add(StarsLayer(next, visitor));

                bool rideChanged = previous is null
                    || (previous.Capsules.Length > 0) != (next.Capsules.Length > 0)
                    || (previous.Capsules.Length > 0 && next.Capsules.Length > 0 && previous.Capsules[0].Id != next.Capsules[0].Id);
                if (rideChanged)
                    updates.Add(RideButton(next, visitor));

                if (previous is null || previous.LastCue.Seq != next.LastCue.Seq)
                {
                    updates.Add(AudioCueNode(next.LastCue));
                    updates.Add(Ticker(next.LastCue));
                }

                previous = next;
                if (patch != Patch.None || updates.Count > 0)
                    yield return patch + Patch.Widgets(updates);
            } while (await timer.WaitForNextTickAsync(request.Aborted));
        }
    }
}
