using HyperRail;
using Site.Docs;
using static Site.Pages.RailMap;

namespace Site.Pages;

public sealed partial record HyperRailPage(SiteOrigin Origin, Snapshot Frame, int Speed) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "HyperRail · Manchester | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/hyperrail",
        "Follow a train through Manchester and see how delaying a departure affects other services.");

    private static readonly TextStyle Figures = new(Weight: FontWeight.W600) { Tabular = true, NoWrap = true };
    private static readonly TextStyle Quiet = TextStyle.Muted with { Tabular = true };
    private static readonly BoxDecoration Rule = new() { BottomBorder = new(Colors.Border), Padding = EdgeInsets.Symmetric(vertical: 9) };
    private static readonly Signal<bool> Stats = new("_railStats");
    private static string Time(int seconds) => new TimeOnly(7, 0).Add(TimeSpan.FromSeconds(seconds)).ToString("HH:mm");
    private static string StatusOf(Train t) => t.HoldUntil > 0 ? "Held" : t.BlockedBy != null ? "Signal" :
        t.Delay >= 60 ? $"+{t.Delay / 60} min" : "On time";

    protected override Widget Scaffold() =>
        Column(key: "rail-desk", crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Wrap(spacing: 14, runSpacing: 5, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Headline("HyperRail"), Text("Manchester · Simulation", Quiet),
            ]),
            Split(Breakpoint.Md, Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                Clock(Frame, Speed),
                ViewerBoard(Frame),
                Wrap(spacing: 14, runSpacing: 6, children: [
                    Legend(Mint, "On time"), Legend(Amber, "Late"), Legend(Red, "Held or blocked")
                ]).Decorate(new BoxDecoration { Color = Surface, Padding = EdgeInsets.All(12) }),
                Row(spacing: 8, children: [
                    Button("Overview", () => Viewer.Fit(View), ButtonVariant.Ghost),
                    Text(() => $"{Math.Floor(Zoom.Value * 100 + .5)}%", Quiet, key: "rail-zoom"),
                    Spacer(), Button("Stream stats", () => Stats.Value = !Stats.Value, ButtonVariant.Ghost)
                ]),
                Report(0, 0, 0).Show(() => Stats.Value),
            ]), Panel(Frame, Station.Piccadilly, null, []), secondaryWidth: 310, spacing: 20),
            Notice(""),
            Subscription(Station.Piccadilly, 0),
            Wrap(spacing: 18, runSpacing: 6, children: [
                Link("https://github.com/ReubeyWynne/hyperwidgets/tree/main/samples/HyperRail", Text("Simulation source"), navigation: LinkNavigation.Document),
                Link("https://github.com/ReubeyWynne/hyperwidgets/blob/main/samples/Site/Pages/HyperRailPage.cs", Text("Page source"), navigation: LinkNavigation.Document)
            ])
        ]);

    private static Widget Clock(Snapshot frame, int speed) =>
        Column(key: "rail-clock", crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            Row(spacing: 10, children: [
                Text($"{frame.Trains.Length} trains", Figures with { Color = Ink }),
                Spacer(),
                Text(Time(frame.Seconds), Figures with { Color = Amber })
            ]),
            Row(spacing: 4, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Text("Speed", Figures with { Color = Ink }),
                Spacer(),
                .. RailNetwork.Speeds.Select(value => SpeedButton(value, speed))
            ])
        ]).Decorate(new BoxDecoration { Padding = EdgeInsets.Symmetric(horizontal: 12, vertical: 8), Color = Surface });

    private static Widget SpeedButton(int value, int current) =>
        RawButton(Text(value == 0 ? "Pause" : $"{value}×", Figures with { Color = value == current ? Amber : Ink }),
                Call(new SetSpeed(value)), key: $"rail-speed-{value}")
            .Decorate(new BoxDecoration
            {
                Padding = EdgeInsets.Symmetric(horizontal: 8, vertical: 8),
                Outline = value == current ? new BorderSide(Amber) : null,
            })
            .Attr("aria-pressed", value == current ? "true" : "false");

    private static Widget Legend(Color colour, string label) =>
        Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
            Container(width: 10, height: 7, color: colour, radius: 2),
            Text(label, new TextStyle(Length.Rem(.8125), Color: Ink))
        ]);

    private static Widget Report(int events, long bytes, double render) =>
        Text($"{events:N0} events · {bytes / 1024d:N1} KiB · {render:N1} ms rendering", Quiet, key: "rail-report");

    private static Widget Notice(string text) => Text(text, Quiet, key: "rail-notice").AsStatus();

    private static Widget Subscription(Station station, int id) =>
        Container(SizedBox(height: 0, key: $"rail-feed-{station}-{id}")
            .Init(Listen(new Live(station, id))), key: "rail-subscription");

    private static Widget Panel(Snapshot frame, Station station, Train? selected, IReadOnlyList<Consequence> forecast) =>
        Column(key: "rail-panel", crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children:
            selected is null ? Departures(frame, station) : Journey(frame, selected, station, forecast));

    private static Widget[] Departures(Snapshot frame, Station station)
    {
        var calls = frame.Trains.SelectMany(t => t.Service.Calls.Skip(t.Next)
            .Where(c => c.Platform.Station == station).Select(c => (Train: t, Stop: c)))
            .OrderBy(c => c.Stop.Arrival + c.Train.Delay).ToArray();
        return [
            Heading(HeadingLevel.H2, Name(station), TextStyle.Title),
            Text("Select a train to follow it or hold a departure.", Quiet),
            .. calls.Take(9).Select(c => BoardRow(c.Train, c.Stop, station)),
            .. (calls.Length == 0 ? new[] { Text("No trains due", Quiet) } : Array.Empty<Widget>()),
            .. frame.Trains.Where(t => t.HoldUntil > 0 && calls.All(c => c.Train != t))
                .Select(t => Button($"{t.Service.Code} held at {Name(t.Call.Platform.Station)}",
                    Call(new Inspect(station, t.Service.Id)), ButtonVariant.Outline, key: $"rail-held-{t.Service.Id}"))
        ];
    }

    private static Widget BoardRow(Train train, Call call, Station station)
    {
        bool arriving = station == train.Service.Destination;
        var direction = arriving ? $"From {Name(train.Service.Origin)}" : Name(train.Service.Destination);
        return RawButton(Row(spacing: 10, children: [
            Text(Time(arriving ? call.Arrival : call.Departure), Figures),
            Expanded(Column(crossAxisAlignment: CrossAxisAlignment.Start, children: [
                Text(direction, Figures with { NoWrap = false }),
                Text($"{train.Service.Code} · Platform {call.Platform.Number}", Quiet)
            ])),
            Text(StatusOf(train), Quiet)
        ]), Call(new Inspect(station, train.Service.Id)), key: $"rail-row-{train.Service.Id}").Decorate(Rule);
    }

    private static Widget[] Journey(Snapshot frame, Train train, Station station, IReadOnlyList<Consequence> forecast)
    {
        int id = train.Service.Id;
        var marker = MarkerId(id).Value;
        var next = Name(train.Call.Platform.Station);
        var blocker = frame.Trains.FirstOrDefault(t => t.Service.Id == train.BlockedBy);
        return [
            Row(children: [
                Button("‹ " + Name(station), Call(new Inspect(station, 0)), ButtonVariant.Ghost, key: "rail-back"),
                Spacer(),
                Button("Follow", () => Viewer.Follow(View, marker, 3), ButtonVariant.Outline, key: "rail-follow")
            ]),
            Heading(HeadingLevel.H2, $"{train.Service.Code} to {Name(train.Service.Destination)}", TextStyle.Title),
            Text(train.Moving ? $"{train.Speed * 2.237:0} mph · Approaching {next}" : $"At {next} · Platform {train.Call.Platform.Number}", Quiet),
            blocker is null ? Text(StatusOf(train), Figures) :
                Button($"Waiting for {blocker.Service.Code}", Call(new Inspect(station, blocker.Service.Id)), ButtonVariant.Outline),
            .. DispatchControls(train, next, forecast),
            .. frame.Trains.Where(t => t.BlockedBy == id).Select(t =>
                Button($"{t.Service.Code} waiting for this train", Call(new Inspect(station, t.Service.Id)), ButtonVariant.Outline)),
            Row(children: [Text("Scheduled arrival", Quiet), Spacer(), Text("Actual", Quiet)]),
            .. train.Service.Calls.Select((call, index) => StopRow(train, call, index))
        ];
    }

    private static Widget StopRow(Train train, Call call, int index)
    {
        var here = index == train.Next;
        var actual = index < train.Arrivals.Length ? Time(train.Arrivals[index]) : "—";
        return RawButton(Row(spacing: 10, children: [
            Text(Time(call.Arrival), Quiet),
            Expanded(Text(Name(call.Platform.Station), here ? Figures with { NoWrap = false } : Quiet)),
            Text(actual, Figures)
        ]), Call(new Inspect(call.Platform.Station, 0))).Decorate(Rule);
    }

    private static IEnumerable<Widget> DispatchControls(Train train, string next, IReadOnlyList<Consequence> forecast)
    {
        int id = train.Service.Id;
        if (train.HoldUntil > 0)
        {
            yield return Text(train.Moving ? $"Hold at {next} for 2 min" :
                $"Held until {Time(train.HoldUntil)}", Quiet, key: "rail-hold-time");
            yield return Button("Release", Call(new Dispatch(id, train.Next, false)), ButtonVariant.Accent, key: "rail-release");
        }
        else if (train.CanHold)
        {
            yield return Button($"Hold at {next} for 2 min", Call(new Dispatch(id, train.Next, true)), ButtonVariant.Outline, key: "rail-hold");
            yield return Text("Holds affect everyone on this railway.", Quiet);
            var others = forecast.Where(f => f.Service.Id != id).ToArray();
            yield return Text(others.Length == 0 ? "No other delays forecast over 15 min." :
                $"Forecast for {others.Length} other {(others.Length == 1 ? "service" : "services")} over 15 min", Quiet, key: "rail-forecast");
            foreach (var effect in others.Take(2))
                yield return Text($"{effect.Service.Code} · {Name(effect.Platform.Station)} · {effect.Held - effect.Normal:+0;-0} s", Figures with { NoWrap = false });
        }
    }

    [Route("GET /hyperrail")]
    public sealed partial record Show
    {
        public static HyperRailPage Handle(Show route, SiteOrigin origin, RailNetwork network) => new(origin, network.Read(), network.Speed);
    }

    [Route("GET /hyperrail/inspect/{Place}/{Id}")]
    public sealed partial record Inspect(Station Place, int Id)
    {
        public static Patch Handle(Inspect route) => Enum.IsDefined(route.Place) && route.Id >= 0
            ? Patch.Widgets(Subscription(route.Place, route.Id), Notice("")) : Patch.None;
    }

    [Route("POST /hyperrail/dispatch/{Id}/{Index}/{Hold}")]
    public sealed partial record Dispatch(int Id, int Index, bool Hold)
    {
        public static Patch Handle(Dispatch route, RailNetwork network)
        {
            bool accepted = network.Dispatch(new(route.Id, route.Index), route.Hold);
            return Patch.Widgets(Notice(accepted ? "" : "That departure has already changed."));
        }
    }

    [Route("POST /hyperrail/speed/{Value}")]
    public sealed partial record SetSpeed(int Value)
    {
        public static Patch Handle(SetSpeed route, RailNetwork network)
        {
            bool accepted = network.SetSpeed(route.Value);
            return Patch.Widgets(Clock(network.Read(), network.Speed), Notice(accepted ? "" : "That speed isn't available."));
        }
    }

    [Route("GET /hyperrail/live/{Place}/{Id}")]
    public sealed partial record Live(Station Place, int Id)
    {
        public static IResult Handle(Live route, RailNetwork network) => Patch.Stream(request => route.Feed(network, request));

        private async IAsyncEnumerable<Patch> Feed(RailNetwork network, StreamRequest request)
        {
            if (!Enum.IsDefined(Place) || Id < 0) yield break;
            Snapshot? previous = null;
            int speed = -1;
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
            do
            {
                var next = network.Read();
                var currentSpeed = network.Speed;
                var selected = next.Trains.FirstOrDefault(t => t.Service.Id == Id);
                var patch = Changes(previous, next);
                List<Widget> updates = [];
                foreach (var junction in Enum.GetValues<Junction>())
                    if (previous == null || previous.Routes.ContainsKey(junction) != next.Routes.ContainsKey(junction))
                        updates.Add(Signal(next, junction));
                if (previous == null || previous.Seconds / 60 != next.Seconds / 60 || previous.Trains.Length != next.Trains.Length || speed != currentSpeed)
                    updates.Add(Clock(next, currentSpeed));
                if (previous == null || selected == null && previous.Trains.Any(t => t.Service.Id == Id))
                    updates.Add(RailMap.Route(selected?.Service));
                if (previous == null || selected != null || previous.Seconds / 30 != next.Seconds / 30 ||
                    !previous.Trains.Select(t => (t.Stop, t.HoldUntil, t.BlockedBy)).SequenceEqual(next.Trains.Select(t => (t.Stop, t.HoldUntil, t.BlockedBy))))
                    updates.Add(Panel(next, Place, selected, selected?.CanHold == true ? network.Forecast(selected.Stop) : []));
                if (previous == null || previous.Seconds / 16 != next.Seconds / 16)
                {
                    var stats = request.Stats;
                    updates.Add(Report(stats.Patches, stats.Bytes, stats.RenderTime.TotalMilliseconds).Show(() => Stats.Value));
                }
                previous = next;
                speed = currentSpeed;
                yield return patch + Patch.Widgets(updates);
            } while (await timer.WaitForNextTickAsync(request.Aborted));
        }
    }
}
