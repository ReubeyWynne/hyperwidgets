using System.Runtime.CompilerServices;
using Site.Docs;

namespace Site.Pages;

public sealed partial record HyperRailPage(SiteOrigin Origin, RailFrame Frame) : Page
{
    public override string Title => "HyperRail · Castlefield | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/hyperrail",
        "Dispatch four trains through a shared single-track section at Manchester Oxford Road.");

    private const string View = "rail-view";
    private static readonly Signal<double> Zoom = new("_railZoom");
    private static readonly TextStyle Figures = new(Weight: FontWeight.W600) { Tabular = true, NoWrap = true };
    private static readonly TextStyle Light = Figures with { Color = RailMap.Ink };
    private static readonly BoxDecoration ServiceRow = new() { BottomBorder = new(Colors.Border), Padding = EdgeInsets.Symmetric(vertical: 8) };

    protected override Widget Scaffold() =>
        Column(key: "rail-desk", crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Wrap(spacing: 16, runSpacing: 6, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Headline("HyperRail"),
                Text("Castlefield · Shared simulation", style: TextStyle.Muted),
            ]),
            Split(Breakpoint.Lg, Diagram(), SignalsDesk(), secondaryWidth: 360, spacing: 20),
            Wrap(spacing: 16, runSpacing: 6, children: [
                Report(0, 0),
                Link(new DocPage.Show("layout"), Text("Scene API")),
                Link("https://github.com/ReubeyWynne/hyperwidgets/blob/main/samples/Site/Pages/HyperRailPage.cs",
                    Text("C# source"), navigation: LinkNavigation.Document),
            ]),
        ]).Init(Send(new Live(), closeWhenRemoved: true));

    private Widget Diagram() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                Clock(Frame),
                InteractiveViewer(View, "Castlefield track diagram", RailMap.Board(Frame))
                    .On(Viewer.Changed, e => Zoom.Value = e.Scale),
                StatusLine(Frame),
            ]).Decorate(new BoxDecoration { Color = RailMap.Surface, Radius = Radius.Md }),
            Wrap(spacing: 5, runSpacing: 6, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Button("Zoom in", () => Viewer.ZoomBy(View, 1.4), ButtonVariant.Outline),
                Button("Zoom out", () => Viewer.ZoomBy(View, .714285714), ButtonVariant.Outline),
                Button("Fit", () => Viewer.Fit(View), ButtonVariant.Ghost),
                Text(() => $"{Math.Floor(Zoom.Value * 100 + .5)}%", Figures, key: "rail-zoom"),
                Speed(Frame.Speed),
            ]),
        ]);

    private Widget SignalsDesk() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
            Wrap(spacing: 12, runSpacing: 6, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Heading(HeadingLevel.H2, "Signals", style: TextStyle.Title),
                Button("Hold entries", Send(new Dispatch(RailAction.Hold)), ButtonVariant.Outline),
                Button("Automatic", Send(new Dispatch(RailAction.Auto)), ButtonVariant.Outline),
            ]),
            Text("Send next reserves Oxford Road. Other trains wait until the line clears.", style: TextStyle.Muted),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children:
                Frame.Trains.Select(t => Service(t, Frame)).ToArray()),
        ]);

    private static Widget Speed(int speed) =>
        Button(speed == 1 ? "2×" : "1×", Send(new Dispatch(speed == 1 ? RailAction.Fast : RailAction.Normal)),
            ButtonVariant.Outline, key: "rail-speed");

    private static Widget Clock(RailFrame frame) =>
        Row(key: "rail-clock", spacing: 10, children: [
            Text(frame.Completed == 1 ? "1 crossing" : $"{frame.Completed} crossings", Light),
            Spacer(),
            Text($"{frame.Speed}×", Light with { Color = RailMap.Muted }),
            Text($"{frame.Clock:HH:mm}", Light with { Color = RailMap.Amber }),
        ]).Decorate(new BoxDecoration { Padding = EdgeInsets.Symmetric(horizontal: 16, vertical: 10) });

    private static Widget StatusLine(RailFrame frame)
    {
        var occupied = frame.Occupant < 0 ? "Line clear" : $"{frame.Trains[frame.Occupant].Id} crossing";
        var next = frame.HoldSeconds > 0 ? $"Held · {frame.HoldSeconds}s" :
            frame.Next >= 0 ? $"Next · {frame.Trains[frame.Next].Id}" : "Automatic";
        return Row(key: "rail-status", spacing: 8, children: [
            Text(occupied, Light).AsStatus(),
            Spacer(),
            Text(next, Light with { Color = frame.HoldSeconds > 0 ? RailMap.Amber : RailMap.Ink }),
        ]).Decorate(new BoxDecoration { Padding = EdgeInsets.Symmetric(horizontal: 16, vertical: 12) });
    }

    private static Widget Service(RailTrain train, RailFrame frame)
    {
        var west = train.Line < 2 ? "Bolton" : "Liverpool";
        var east = train.Line < 2 ? "Piccadilly" : "Airport";
        var route = train.Westbound ? $"{east} → {west}" : $"{west} → {east}";
        var timing = frame.Slots[train.Line] is { } slot ? $"Slot {slot:HH:mm}" : train.State;
        if (train.Wait >= 5) timing += $" · +{train.Wait / 5} min";
        var marker = $"rail-marker-{train.Id}";
        var queued = frame.Priority == train.Line;
        return Row(key: $"rail-row-{train.Id}", spacing: 10, children: [
            Container(width: 5, height: 32, color: RailMap.Lines[train.Line], radius: Radius.Full),
            Button(train.Id, () => Viewer.Focus(View, marker, 2.3), ButtonVariant.Outline),
            Expanded(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 2, children: [
                Text(route, Figures with { NoWrap = false }),
                Text(timing, TextStyle.Muted),
            ])),
            train.Inbound
                ? Button(queued ? "Queued" : "Send next", Send(new Prioritise(train.Line)),
                    queued ? ButtonVariant.Accent : ButtonVariant.Outline, key: $"rail-next-{train.Id}")
                : Text(train.Inside ? "On line" : "Clear", TextStyle.Muted),
        ]).Decorate(ServiceRow);
    }

    private static Widget Report(long updates, long widgets) =>
        Text($"{updates:N0} updates · {widgets:N0} widgets", TextStyle.Muted, key: "rail-report");

    [Route("GET /hyperrail")]
    public sealed partial record Show
    {
        public static HyperRailPage Handle(Show route, SiteOrigin origin, RailNetwork network) => new(origin, network.Read());
    }

    [Route("POST /hyperrail/dispatch/{ActionName}")]
    public sealed partial record Dispatch(RailAction ActionName)
    {
        public static Patch Handle(Dispatch route, RailNetwork network)
        {
            network.Change(route.ActionName);
            return Patch.None;
        }
    }

    [Route("POST /hyperrail/next/{Line}")]
    public sealed partial record Prioritise(int Line)
    {
        public static Patch Handle(Prioritise route, RailNetwork network)
        {
            network.Prioritise(route.Line);
            return Patch.None;
        }
    }

    [Route("GET /hyperrail/live")]
    public sealed partial record Live
    {
        public static async IAsyncEnumerable<Patch> Handle(Live route, RailNetwork network,
            [EnumeratorCancellation] CancellationToken ct)
        {
            RailFrame? previous = null;
            long updates = 0, widgets = 0;
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
            do
            {
                var next = network.Read();
                List<Widget> changes = [];
                if (previous is null || previous.Completed != next.Completed || previous.Clock != next.Clock || previous.Speed != next.Speed)
                    changes.Add(Clock(next));
                if (previous?.Speed != next.Speed) changes.Add(Speed(next.Speed));
                if (previous?.Occupant != next.Occupant)
                    changes.Add(RailMap.Reserved(next.Occupant));
                if (previous is null || previous.Occupant != next.Occupant || previous.Next != next.Next || previous.HoldSeconds != next.HoldSeconds)
                    changes.Add(StatusLine(next));
                foreach (var train in next.Trains)
                {
                    var old = previous?.Trains[train.Line];
                    if (old?.Position != train.Position) changes.Add(RailMap.Marker(train));
                    if (old is null || old.Value.Inside != train.Inside || old.Value.Inbound != train.Inbound || old.Value.Westbound != train.Westbound)
                        changes.Add(RailMap.Lamp(train));
                    if (old is null || previous?.Slots[train.Line] != next.Slots[train.Line] || old.Value.State != train.State || old.Value.Wait / 5 != train.Wait / 5 ||
                        (previous?.Priority == train.Line) != (next.Priority == train.Line))
                        changes.Add(Service(train, next));
                }
                previous = next;
                if (changes.Count == 0) continue;
                widgets += changes.Count;
                if (++updates % 5 == 0 || updates == 1) changes.Add(Report(updates, widgets));
                yield return Patch.Widgets(changes.ToArray());
            } while (await timer.WaitForNextTickAsync(ct));
        }
    }
}
