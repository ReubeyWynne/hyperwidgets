namespace Site.Pages;

internal static class RailMap
{
    public static readonly Color Surface = Color.Rgb(0x0b1923);
    public static readonly Color Ink = Color.Rgb(0xecf5fa);
    public static readonly Color Muted = Color.Rgb(0xabc0cb);
    public static readonly Color Amber = Color.Rgb(0xffc35b);
    public static readonly Color[] Lines = [Color.Rgb(0x68e4ce), Color.Rgb(0x95caff), Amber, Color.Rgb(0xf4a7cc)];
    public static readonly Breakpoint Compact = Breakpoint.Custom("rail-compact", 600);
    private static readonly CoordinateSpace Map = new(1000, 500);
    private static readonly int[] Levels = [94, 152, 348, 406];
    private static readonly PathGeometry[] Paths = Levels.Select(Through).ToArray();
    private static readonly SvgNode Drawing = SvgNode.Freeze(Background());
    private static readonly Motion Movement = Motion.Position(200);
    private static readonly Motion Turn = Motion.Transform(200, Curve.Linear);
    private static readonly TextStyle Station = new(Length.Clamp(Length.Rem(.8125), Length.Cqi(1.95), Length.Rem(1.1)),
        FontWeight.W600, Ink) { NoWrap = true, LineHeight = 1.1 };
    private static readonly TextStyle Badge = new(Length.Rem(.8125), FontWeight.Bold, Surface)
        { NoWrap = true, LineHeight = 1, Tabular = true };

    private static PathGeometry Through(int y)
    {
        var sign = Math.Sign(250 - y);
        var inner = 250 - sign * 98;
        var path = PathGeometry.Begin(255, y);
        path = y == inner ? path.LineTo(360, inner)
            : path.QuadraticTo(287, y, 308, y + sign * 29).QuadraticTo(329, inner, 360, inner);
        path = path.QuadraticTo(383, inner, 399, 250 - sign * 70)
            .LineTo(423, 250 - sign * 28)
            .QuadraticTo(439, 250, 464, 250).LineTo(536, 250)
            .QuadraticTo(561, 250, 577, 250 - sign * 28)
            .LineTo(601, 250 - sign * 70)
            .QuadraticTo(617, inner, 640, inner);
        return y == inner ? path.LineTo(745, y)
            : path.QuadraticTo(671, inner, 692, y + sign * 29).QuadraticTo(713, y, 745, y);
    }

    private static SvgNode[] Background()
    {
        var grid = new Stroke(Color.Rgb(0x142936), 1);
        var shapes = new List<SvgNode>();
        for (int x = 20; x < 1000; x += 40) shapes.Add(SvgNode.Line(x, 0, x, 500, grid));
        for (int y = 10; y < 500; y += 40) shapes.Add(SvgNode.Line(0, y, 1000, y, grid));
        var bank = PathGeometry.Begin(346, -10).LineTo(346, 45).QuadraticTo(346, 80, 313, 113)
            .LineTo(225, 201).QuadraticTo(180, 246, 218, 284).LineTo(360, 426).QuadraticTo(397, 463, 397, 515);
        shapes.Add(bank.Draw(new Stroke(Color.Rgb(0x204153), 20)));
        shapes.Add(bank.Draw(new Stroke(Color.Rgb(0x122e41), 17)));
        var rail = new Stroke(Color.Rgb(0x597887), 5, StrokeCap.Round);
        var deck = new Stroke(Color.Rgb(0x203c4c), 14, StrokeCap.Round);
        for (var i = 0; i < Levels.Length; i++)
        {
            var y = Levels[i];
            var line = new Stroke(Lines[i], 4, StrokeCap.Round);
            foreach (var x in new[] { 52, 948 })
            {
                var direction = x == 52 ? 1 : -1;
                shapes.Add(SvgNode.Line(x, y, x + direction * 203, y, deck));
                shapes.Add(SvgNode.Line(x, y, x + direction * 203, y, line));
                shapes.Add(SvgNode.Line(x - direction * 12, y - 11, x - direction * 12, y + 11, rail));
                shapes.Add(SvgNode.Circle(x, y, 8, line, Surface));
                shapes.Add(SvgNode.Line(x + direction * 20, y + 15, x + direction * 104, y + 15,
                    new Stroke(Color.Rgb(0x526c79), 6)));
            }
            shapes.Add(Paths[i].Draw(deck));
        }
        foreach (var path in Paths) shapes.Add(path.Draw(rail));
        foreach (var x in new[] { 360, 640 })
            foreach (var y in new[] { 152, 348 })
                shapes.Add(SvgNode.Circle(x, y, 6, new Stroke(Muted, 2), Surface));
        foreach (var y in new[] { 228, 272 })
            shapes.Add(SvgNode.Line(451, y, 549, y, new Stroke(Muted, 5, StrokeCap.Round)));
        return [.. shapes];
    }

    public static Widget Board(RailFrame frame) =>
        Map.Scene([Drawing], [
            Reserved(frame.Occupant),
            Map.Place(42, 50, Text("Bolton", Station), Alignment.CenterLeft),
            Map.Place(958, 50, Text("Piccadilly", Station), Alignment.CenterRight),
            Map.Place(42, 462, Text("Liverpool", Station), Alignment.CenterLeft),
            Map.Place(958, 462, Text("Airport", Station), Alignment.CenterRight),
            Map.Place(500, 94, Text("Oxford Road", Station)),
            Map.Place(500, 406, Text("Castlefield", Station with { Color = Muted }).HideBelow(Compact)),
            .. frame.Trains.Select(Lamp),
            .. frame.Trains.Select(Marker),
        ], key: "rail-map").Decorate(new BoxDecoration { Color = Surface }).QueryContainer().AriaHidden();

    public static Widget Reserved(int occupant)
    {
        SvgNode[] drawing = occupant < 0 ? [] : [
            Paths[occupant].Draw(new Stroke(Color.Mix(Lines[occupant], Surface, 25), 17, StrokeCap.Round)),
            Paths[occupant].Draw(new Stroke(Lines[occupant], 6, StrokeCap.Round)),
        ];
        return Map.Place(0, 0, Map.Scene(drawing, []), Alignment.TopLeft, "rail-route");
    }

    public static Widget Lamp(RailTrain train)
    {
        var colour = train.Inside ? Color.Rgb(0x7cffa0) : train.Inbound ? Color.Rgb(0xff7366) : Color.Rgb(0x456373);
        var lamp = Container(width: 10, height: 10, radius: Radius.Full, color: colour, border: new BorderSide(Surface))
            .Animate(Motion.Color(160));
        return Map.Place(train.Westbound ? 745 : 255, Levels[train.Line] - 23, lamp, key: $"rail-light-{train.Id}");
    }

    public static Widget Marker(RailTrain train)
    {
        var p = train.Position;
        var (x, y, angle) = p switch
        {
            < RailTrain.Entry => (52 + 203d * p / RailTrain.Entry, (double)Levels[train.Line], 0d),
            > RailTrain.Exit => (745 + 203d * (p - RailTrain.Exit) / RailTrain.Entry, (double)Levels[train.Line], 0d),
            _ => Paths[train.Line].Sample((p - RailTrain.Entry) / 48d),
        };
        var badge = Container(Text(train.Id, Badge).HideBelow(Compact),
            padding: EdgeInsets.Symmetric(horizontal: 7, vertical: 4), color: Lines[train.Line],
            radius: 4, border: new BorderSide(Surface));
        return Map.Place(x, y, badge, key: $"rail-marker-{train.Id}")
            .Transform(rotation: angle).Animate(Movement, Turn);
    }
}
