using System.Runtime.CompilerServices;
using Site.Docs;

namespace Site.Pages;

public enum RailAction { Close, Open, Normal, Fast }

public sealed partial record HyperRailPage(SiteOrigin Origin, RailFrame Frame) : Page
{
    public override string Title => "HyperRail | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/hyperrail",
        "Dispatch trains through Manchester Piccadilly in a shared C# simulation.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Headline("HyperRail"),
            Text("Close Manchester Piccadilly to queue incoming trains. Everyone on this server shares the simulation. The station reopens automatically after 45 seconds."),
            Wrap(spacing: 8, runSpacing: 8, children: [
                Button("Close Piccadilly", onPressed: Send(new Dispatch(RailAction.Close))),
                Button("Reopen", onPressed: Send(new Dispatch(RailAction.Open)), variant: ButtonVariant.Outline),
                Button("1×", onPressed: Send(new Dispatch(RailAction.Normal)), variant: ButtonVariant.Outline),
                Button("4×", onPressed: Send(new Dispatch(RailAction.Fast)), variant: ButtonVariant.Outline),
            ]),
            Status(Frame).AsStatus(),
            Map(Frame),
            Heading(HeadingLevel.H2, "Services via Piccadilly", style: TextStyle.Headline),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch,
                children: Frame.Trains.Select(Service).ToArray()),
            Report(0, 0),
            Text("Each tab receives a snapshot on connection. After that, the server sends only changed markers and service rows. The counters exclude this report.", style: TextStyle.Muted),
            Wrap(spacing: 12, runSpacing: 8, children: [
                Link(new DocPage.Show("patches-and-streams"), Text("How patches work")),
                Link("https://github.com/ReubeyWynne/hyperwidgets/blob/main/samples/Site/Pages/HyperRailPage.cs",
                    Text("View C# source"), navigation: LinkNavigation.Document),
            ]),
        ]).Init(Send(new Live(), closeWhenRemoved: true));

    private static readonly string[] From = ["Liverpool", "Bolton", "Airport", "Crewe"];
    private static readonly string[] To = ["Leeds", "York", "Sheffield", "Buxton"];
    private static readonly Color Surface = Color.Hex("#102131");
    private static readonly Color[] Colours = [Color.Hex("#54e2c5"), Color.Hex("#ffbe62"), Color.Hex("#c3a3ff"), Color.Hex("#74c5ff")];
    private static readonly TextStyle Station = new(Length.Clamp(Length.Rem(.8125), Length.Vi(1.5), Length.Rem(1)), FontWeight.W600, Color.Hex("#f3f8ff"))
        { LineHeight = 1.15, NoWrap = true };
    private static readonly TextStyle Badge = new(Length.Rem(.8125), FontWeight.Bold, Color.Hex("#071624"))
        { LineHeight = 1.15, Tabular = true };
    private static readonly BoxDecoration Board = new() { Color = Surface };
    private static readonly BoxDecoration ServiceRow = new() { BottomBorder = new(Color.Current), Padding = EdgeInsets.Symmetric(vertical: 7) };
    private static readonly BoxDecoration NumberColumn = new() { MinWidth = Length.Rem(2) };
    private static readonly TextStyle Number = new(Weight: FontWeight.Bold) { Tabular = true };
    public static readonly Breakpoint Compact = Breakpoint.Custom("rail-compact", 620);

    private static readonly int[] TrackX = [32, 192, 312, 488, 608, 768];
    private static int OuterY(int line) => 48 + line * 72;
    private static int PlatformY(int line) => 126 + line * 20;
    private static readonly CoordinateSpace NetworkMap = new(800, 312);

    private static Widget Map(RailFrame frame)
    {
        List<SvgNode> tracks = [];
        List<Widget> labels = [];
        for (var line = 0; line < 4; line++)
        {
            var y = OuterY(line);
            var mid = PlatformY(line);
            var stroke = new Stroke(Colours[line], 4);
            var xs = TrackX;
            int[] ys = [y, y, mid, mid, y, y];
            for (var i = 1; i < xs.Length; i++)
                tracks.Add(SvgNode.Line(xs[i - 1], ys[i - 1], xs[i], ys[i], stroke));
            foreach (var x in new[] { xs[0], 400, xs[^1] })
                tracks.Add(SvgNode.Circle(x, x == 400 ? mid : y, 7, stroke, Surface));
            labels.Add(NetworkMap.Place(xs[0], y - 15, Text(From[line], Station), Alignment.BottomLeft));
            labels.Add(NetworkMap.Place(xs[^1], y - 15, Text(To[line], Station), Alignment.BottomRight));
        }

        return NetworkMap.Scene(tracks, [
            NetworkMap.Place(400, 63, Text("Piccadilly", Station)),
            .. labels,
            .. frame.Trains.Select(Marker),
        ], key: "rail-map").Decorate(Board).QueryContainer().AriaHidden();
    }

    private static Widget Marker(RailTrain train)
    {
        var x = TrackX[0] + (TrackX[^1] - TrackX[0]) * train.Position / 80d;
        var distance = Math.Min(x, 800 - x);
        var blend = Math.Clamp((distance - TrackX[1]) / (TrackX[2] - TrackX[1]), 0, 1);
        var y = OuterY(train.Line) + (PlatformY(train.Line) - OuterY(train.Line)) * blend;
        var badge = Container(Text(train.Id, Badge).HideBelow(Compact),
            padding: EdgeInsets.All(4), color: Colours[train.Line], radius: Radius.Full,
            border: new BorderSide(Surface));
        return NetworkMap.Place(x, y, badge, key: $"rail-marker-{train.Id}");
    }

    private static Widget Service(RailTrain train) =>
        Row(key: $"rail-row-{train.Id}", crossAxisAlignment: CrossAxisAlignment.Center, spacing: 10, children: [
            Text(train.Id, Number).Decorate(NumberColumn),
            Expanded(Text($"{From[train.Line]} → {To[train.Line]}")),
            Text(train.State),
        ]).Decorate(ServiceRow);

    private static Widget Status(RailFrame frame) =>
        Text($"Piccadilly {(frame.Closed ? "closed" : "open")} · {frame.Speed}× speed · {frame.Trains.Count(t => t.Held)} held", key: "rail-status");

    private static Widget Report(long updates, long widgets) =>
        Text($"{updates:N0} stream updates · {widgets:N0} widgets sent", key: "rail-report");

    [Route("GET /hyperrail")]
    public sealed partial record Show
    {
        public static HyperRailPage Handle(Show route, SiteOrigin origin, RailNetwork network) =>
            new(origin, network.Read());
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

    [Route("GET /hyperrail/live")]
    public sealed partial record Live
    {
        public static async IAsyncEnumerable<Patch> Handle(Live route, RailNetwork network,
            [EnumeratorCancellation] CancellationToken ct)
        {
            RailFrame? previous = null;
            long updates = 0, widgets = 0;
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
            do
            {
                var next = network.Read();
                List<Widget> changes = [];
                if (previous is null || previous.Speed != next.Speed || previous.Closed != next.Closed ||
                    previous.Trains.Count(t => t.Held) != next.Trains.Count(t => t.Held))
                    changes.Add(Status(next));
                for (var i = 0; i < next.Trains.Length; i++)
                {
                    var train = next.Trains[i];
                    var old = previous?.Trains[i];
                    if (old?.Position != train.Position) changes.Add(Marker(train));
                    if (old?.State != train.State) changes.Add(Service(train));
                }
                previous = next;
                if (changes.Count == 0) continue;
                widgets += changes.Count;
                changes.Add(Report(++updates, widgets));
                yield return Patch.Widgets(changes.ToArray());
            } while (await timer.WaitForNextTickAsync(ct));
        }
    }
}

public sealed record RailFrame(bool Closed, int Speed, RailTrain[] Trains);

public sealed record RailTrain(int Line, string Id, int Position, bool Held = false)
{
    public string State => Held ? "Held" : Position switch
    {
        < 32 => "Inbound",
        < 40 => "Approaching",
        40 => "At station",
        _ => "Outbound",
    };
}

public sealed class RailNetwork(TimeProvider time)
{
    private readonly Lock gate = new();
    private readonly RailTrain[] trains = Enumerable.Range(0, 12)
        .Select(i => new RailTrain(i / 3, $"{(char)('A' + i / 3)}{i % 3 + 1}", (i * 27 + i / 3 * 6) % 80))
        .ToArray();
    private long last = time.GetTimestamp();
    private long reopen;
    private long normal;
    private long tick;

    public RailFrame Read()
    {
        lock (gate)
        {
            Advance();
            return new(tick < reopen, tick < normal ? 4 : 1, [.. trains]);
        }
    }

    public void Change(RailAction action)
    {
        lock (gate)
        {
            Advance();
            switch (action)
            {
                case RailAction.Close when tick >= reopen: reopen = tick + 90; break;
                case RailAction.Open: reopen = tick; break;
                case RailAction.Fast: normal = tick + 90; break;
                case RailAction.Normal: normal = tick; break;
            }
        }
    }

    private void Advance()
    {
        var now = time.GetTimestamp();
        var interval = time.TimestampFrequency / 2;
        var elapsed = (now - last) / interval;
        last += elapsed * interval;
        var end = tick + elapsed;
        while (tick < end)
        {
            var steps = tick < normal ? 4 : 1;
            for (var step = 0; step < steps; step++)
                Move();
            tick++;
            if (tick >= Math.Max(reopen, normal) + 80 && end - tick > 80)
                tick += (end - tick) / 80 * 80;
        }
    }

    private void Move()
    {
        Span<bool> blocked = stackalloc bool[12];
        for (var i = 0; i < trains.Length; i++)
        {
            var train = trains[i];
            var ahead = trains[i / 3 * 3 + (i + 1) % 3];
            blocked[i] = (tick < reopen && train.Position == 35) ||
                (ahead.Position - train.Position + 80) % 80 <= 6;
        }
        for (var i = 0; i < trains.Length; i++)
        {
            var train = trains[i];
            trains[i] = train with { Position = blocked[i] ? train.Position : (train.Position + 1) % 80, Held = blocked[i] };
        }
    }
}
