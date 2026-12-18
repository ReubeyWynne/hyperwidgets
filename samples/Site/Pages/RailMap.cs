using HyperRail;
using static HyperRail.Station;

namespace Site.Pages;

internal static partial class RailMap
{
    public const string View = "rail-view";
    public static readonly Signal<double> Zoom = new("_railZoom");
    private static readonly Signal<double> Width = new("_railWidth");
    public static readonly Color Surface = Color.Rgb(0x091923);
    public static readonly Color Ink = Color.Rgb(0xe9f5ff);
    public static readonly Color Mint = Color.Rgb(0x5af0d0);
    public static readonly Color Amber = Color.Rgb(0xffc55c);
    public static readonly Color Red = Color.Rgb(0xff8875);
    private static readonly Color Rail = Color.Rgb(0x627f92);
    private static readonly Color Bed = Color.Rgb(0x152f3e);
    private static readonly CoordinateSpace Map = new(1000, 800);
    private static readonly TextStyle Caption = new(Length.Clamp(Length.Rem(.8125), Length.Cqi(2.05), Length.Rem(1.1)),
        FontWeight.W600, Ink) { NoWrap = true, LineHeight = 1.1 };
    private static readonly Motion Movement = Motion.Position(500);
    private sealed record SitePoint(string Name, string Code, int X, int Y, int LabelX, int LabelY);

    private static readonly Dictionary<Station, SitePoint> Points = new()
    {
        [Bolton] = new("Bolton", "Bolton", 82, 88, 82, 34),
        [Wigan] = new("Wigan", "Wigan", 82, 262, 82, 320),
        [Crescent] = new("Salford Crescent", "SLD", 274, 175, 312, 94),
        [Central] = new("Salford Central", "SFD", 464, 175, 425, 236),
        [Victoria] = new("Victoria", "Victoria", 659, 175, 659, 82),
        [Rochdale] = new("Rochdale", "Rochdale", 900, 87, 890, 32),
        [Stalybridge] = new("Stalybridge", "SYB", 910, 288, 896, 212),
        [Liverpool] = new("Liverpool", "LIV", 82, 593, 82, 655),
        [Trafford] = new("Trafford Park", "TRA", 222, 593, 248, 658),
        [Deansgate] = new("Deansgate", "Deansgate", 364, 470, 411, 552),
        [Oxford] = new("Oxford Road", "Oxford Rd", 531, 470, 492, 414),
        [Piccadilly] = new("Piccadilly", "Piccadilly", 707, 470, 718, 353),
        [Sheffield] = new("Sheffield", "SHF", 917, 470, 916, 408),
        [Airport] = new("Manchester Airport", "Airport", 682, 719, 682, 769),
        [Stockport] = new("Stockport", "Stockport", 911, 638, 886, 716)
    };

    public static string Name(Station station) => Points[station].Name;
    private static readonly Dictionary<Section, PathGeometry> Lines = Timetable.Sections
        .SelectMany(t => new[] { t, t.Reverse }).ToDictionary(t => t, Path);
    private static readonly SvgNode Drawing = SvgNode.Freeze(Background());

    private static int Level(Platform p) => Points[p.Station].Y + (p.Number % 2 == 1 ? -12 : 12) +
        ((p.Station, p.Number) switch
        {
            (Piccadilly, 1 or 2) => -42,
            (Piccadilly, 3 or 4) => 42,
            (Piccadilly, 7 or 8) => 84,
            (Victoria, 1 or 2) => -42,
            (Victoria, 3 or 4) => 42,
            (Oxford, 3 or 4) => 42,
            _ => 0
        });

    private static PathGeometry Path(Section track)
    {
        var forward = Timetable.Sections.Contains(track);
        var a = Points[track.From];
        var b = Points[track.To];
        var offset = forward ? -12 : 12;
        int sign = Math.Sign(b.X - a.X);
        int start = a.Y + offset, end = b.Y + offset;
        var path = PathGeometry.Begin(a.X, start);
        if (track.From == Airport || track.To == Airport)
        {
            int x = 770 - offset;
            return path.LineTo(x - 16, start).QuadraticTo(x, start, x, start + (forward ? 16 : -16))
                .LineTo(x, end - (forward ? 16 : -16)).QuadraticTo(x, end, x - 16, end).LineTo(b.X, end);
        }
        if (start == end) return path.LineTo(b.X, end);
        int bend = Math.Min(Math.Abs(b.X - a.X) / 2 - 18, Math.Abs(end - start) / 2);
        int middle = (a.X + b.X) / 2;
        if (track.From == Stalybridge && track.To == Piccadilly || track.From == Piccadilly && track.To == Stalybridge)
            middle -= 12;
        if (track.From == Stockport || track.To == Stockport) middle += 12;
        int rise = Math.Sign(end - start);
        return path.LineTo(middle - sign * (bend + 4), start)
            .QuadraticTo(middle - sign * bend, start, middle - sign * (bend - 5), start + rise * 6)
            .LineTo(middle + sign * (bend - 5), end - rise * 6)
            .QuadraticTo(middle + sign * bend, end, middle + sign * (bend + 4), end)
            .LineTo(b.X, end);
    }

    private static SvgNode[] Background()
    {
        List<SvgNode> nodes = [];
        var grid = new Stroke(Color.Rgb(0x102530), 1);
        for (int x = 0; x < 1000; x += 40) nodes.Add(SvgNode.Line(x, 0, x, 800, grid));
        for (int y = 0; y < 800; y += 40) nodes.Add(SvgNode.Line(0, y, 1000, y, grid));
        var river = PathGeometry.Begin(390,-5).LineTo(390,68).QuadraticTo(390,102,412,122)
            .LineTo(498,208).QuadraticTo(548,258,489,304).LineTo(330,412)
            .QuadraticTo(309,426,278,426).LineTo(120,426).QuadraticTo(98,426,72,452).LineTo(-8,532);
        nodes.Add(river.Draw(new Stroke(Color.Rgb(0x183949), 23)));
        nodes.Add(river.Draw(new Stroke(Color.Rgb(0x102d3d), 19)));
        foreach (var path in Lines.Values) nodes.Add(path.Draw(new Stroke(Bed, 12, StrokeCap.Round)));
        foreach (var (track, path) in Lines)
        {
            nodes.Add(path.Draw(new Stroke(Rail, 4, StrokeCap.Round)));
            for (int i = 1; i < track.Blocks; i++)
            {
                var (x, y, _) = path.Sample((double)i / track.Blocks);
                nodes.Add(SvgNode.Circle(x, y, 3.5, new Stroke(Rail, 1.5), Surface));
            }
        }
        foreach (var (station, point) in Points)
        {
            var x = point.X;
            int[] pairs = station switch
            {
                Piccadilly => [13, 1, 3, 7], Victoria => [5, 1, 3], Oxford => [1, 3], _ => [1]
            };
            foreach (int pair in pairs)
            {
                int y = Level(new(station, pair)) + 12;
                nodes.Add(SvgNode.Line(x-26,y,x+26,y,new Stroke(Color.Rgb(0x94adbb),7,StrokeCap.Round)));
                foreach (int dy in new[] { -12, 12 })
                {
                    if (y != point.Y)
                    {
                        int sign = station == Oxford ? -1 : 1;
                        nodes.Add(SvgNode.Line(x+sign*23,y+dy,x+sign*69,point.Y+dy,new Stroke(Rail,3)));
                    }
                    nodes.Add(SvgNode.Line(x-23,y+dy,x+23,y+dy,new Stroke(Ink,4,StrokeCap.Round)));
                }
            }
        }
        return [.. nodes];
    }

    public static Widget ViewerBoard(Snapshot frame) =>
        InteractiveViewer(View, "Manchester railway. Select a station or a train.", Map.Scene([Drawing], [
            Route(null),
            .. Enum.GetValues<Junction>().Select(j => Signal(frame, j)),
            Fleet(frame),
            .. Points.Select(p => Label(p.Key, p.Value))
        ], key: "rail-map").Decorate(new BoxDecoration { Color = Surface }).QueryContainer())
            .On(Viewer.Changed, e => { Zoom.Value = e.Scale; Width.Value = e.Width * e.Scale; });

    private static Widget Label(Station station, SitePoint point)
    {
        var name = point.Name;
        var code = point.Code;
        var caption = Text(() => Width.Value * Zoom.Value >= 605 ? name : code, Caption);
        return Map.Place(point.LabelX, point.LabelY,
            RawButton(caption, Send(new HyperRailPage.Inspect(station, 0)))
                .Attr("aria-label", name + " departures")
                .Decorate(new BoxDecoration { Padding = EdgeInsets.Symmetric(horizontal: 3, vertical: 4), Color = Surface })
                .Style(() => new() { Transform = Hyper.Css.Scale(1.0 / Math.Max(1.0, Zoom.Value)) }),
            key: $"rail-station-{station}");
    }

    public static Widget Route(Service? train)
    {
        List<SvgNode> route = [];
        if (train != null)
            for (int i = 1; i < train.Calls.Length; i++)
            {
                var section = Timetable.Track(train.Calls[i - 1].Platform.Station, train.Calls[i].Platform.Station);
                route.Add(Lines[section].Draw(new Stroke(Mint, 7, StrokeCap.Round)));
            }
        return Map.Place(0, 0, Map.Scene(route, []), Alignment.TopLeft, "rail-route");
    }

    public static Widget Signal(Snapshot frame, Junction junction)
    {
        var (x, y) = junction switch
        {
            Junction.Castlefield => (321, 507),
            Junction.PiccadillyEast => (804, 460),
            Junction.Salford => (215, 178),
            Junction.VictoriaEast => (762, 180),
            _ => throw new ArgumentOutOfRangeException(nameof(junction))
        };
        var reserved = frame.Routes.ContainsKey(junction);
        var lamp = Container(width: 8, height: 8, radius: Radius.Full, color: reserved ? Red : Mint,
            border: new BorderSide(Surface)).Animate(Motion.Color(160));
        return Map.Place(x, y, lamp.AriaHidden(), key: $"rail-junction-{junction}");
    }

    public static Widget Fleet(Snapshot frame) =>
        Map.Place(0, 0, Map.Scene([], [.. frame.Trains.Select(Marker)]), Alignment.TopLeft, "rail-fleet");

    public static string MarkerId(int id) => $"rail-marker-{id}";

    private static (double X, double Y, double Angle) Position(Train train)
    {
        var station = train.Call.Platform.Station;
        double x = Points[station].X, y = Level(train.Call.Platform), angle = 0;
        if (train.Moving)
        {
            var progress = (double)train.Metres / train.Track.Metres;
            (x, y, angle) = Lines[train.Track].Sample(progress);
            var from = train.Service.Calls[train.Index].Platform;
            var to = train.Call.Platform;
            y += (Level(from) - Lines[train.Track].Sample(0).Y) * Math.Max(0, 1 - progress * 5);
            y += (Level(to) - Lines[train.Track].Sample(1).Y) * Math.Max(0, progress * 5 - 4);
        }
        return (x, y, Math.Round(angle / 15) * 15);
    }

    private static Color Livery(Train train) => train.HoldUntil > 0 || train.BlockedBy != null ? Red : train.Delay >= 60 ? Amber : Mint;
    private static void Locate(Train train, Dictionary<string, string?> values)
    {
        var (x, y, _) = Position(train);
        values[$"x{train.Service.Id}"] = Length.Percent(Math.Round(x / 10, 3)).Css;
        values[$"y{train.Service.Id}"] = Length.Percent(Math.Round(y / 8, 3)).Css;
    }

    public static Patch Changes(Snapshot? previous, Snapshot next)
    {
        if (previous is null) return Patch.Widgets(Fleet(next));
        var before = previous.Trains.ToDictionary(t => t.Service.Id);
        List<Widget> changed = [], added = [];
        Dictionary<string, string?> values = [];
        foreach (var train in next.Trains)
        {
            if (!before.Remove(train.Service.Id, out var old))
                added.Add(Marker(train));
            else if (old.Stop != train.Stop || Livery(old) != Livery(train) || Position(old).Angle != Position(train).Angle)
                changed.Add(Marker(train));
            if (old is null || old.Metres != train.Metres || old.Index != train.Index)
                Locate(train, values);
        }
        foreach (var id in before.Keys) values[$"x{id}"] = values[$"y{id}"] = null;
        return Patch.Remove(before.Keys.Select(MarkerId)) + Patch.Append("rail-fleet", added)
            + Patch.Widgets(changed.ToArray()) + Patch.Signals("_fleet", values);
    }

    private static Widget Marker(Train train)
    {
        var (x, y, angle) = Position(train);
        var station = train.Call.Platform.Station;
        var colour = Livery(train);
        var left = new Signal<string>($"_fleet.x{train.Service.Id}");
        var top = new Signal<string>($"_fleet.y{train.Service.Id}");
        Dictionary<string, string?> position = [];
        Locate(train, position);
        var badge = Row(mainAxisSize: MainAxisSize.Min, spacing: 2, children: [
            Container(width: Length.Cqi(1.55), height: Length.Cqi(.98), color: colour, radius: 2),
            Container(width: Length.Cqi(.72), height: Length.Cqi(.98), color: colour, radius: 2)
        ]).Decorate(new BoxDecoration { Color = Surface, Padding = EdgeInsets.All(1), Radius = 3 })
            .Transform(rotation: angle);
        var number = Text(train.Service.Code, Caption with { Color = Surface })
            .Decorate(new BoxDecoration { Color = colour, Padding = EdgeInsets.All(2), Radius = 2 })
            .Style(() => new() { Transform = Hyper.Css.Scale(1.0 / Math.Max(1.0, Zoom.Value)) })
            .Show(() => Width.Value * Zoom.Value > 1300);
        var marker = RawButton(Stack([badge.Show(() => Width.Value * Zoom.Value <= 1300), number], Alignment.Center),
            Send(new HyperRailPage.Inspect(station, train.Service.Id)))
            .Attr("aria-label", $"{train.Service.Code} to {Name(train.Service.Destination)}")
            .Decorate(new BoxDecoration { Padding = EdgeInsets.All(3) });
        return Map.Place(x, y, marker, key: MarkerId(train.Service.Id))
            .Signals("_fleet", position)
            .Style(() => new() { Left = left.Value, Top = top.Value })
            .Animate(Movement);
    }
}
