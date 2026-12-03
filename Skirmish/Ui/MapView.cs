using System.Globalization;
using System.Text;
using Skirmish.Game;
using static Hyper.SvgNode;

namespace Skirmish.Ui;

/// <summary>
/// The kingdom map, drawn on the server as stacked SVG layers. The terrain never changes, so it is encoded once.
/// Towns, marches and the selection are separate keyed layers, so a patch sends only the layer that changed.
/// Panning and zooming happen in the browser, on signals that patches never touch.
/// </summary>
public static class MapView
{
    private static SvgNode? terrain;

    /// <summary>Encodes the terrain once at start-up. Every page then copies the same bytes.</summary>
    public static void Prepare(Terrain kingdom) => terrain = Freeze(TerrainShapes(kingdom));

    private static string N(double v) => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>The map viewport: camera signals, drag and wheel handlers, and the layers.</summary>
    public static Widget Viewport(Snapshot s, TownView own, Player player, string token)
    {
        var (hx, hy) = Iso.TownCentre(own.X, own.Y);
        const string signals = "{_cx: 0, _cy: 0, _z: 0.9, _drag: 0, _px: 0, _py: 0, _moved: false, _k: 1, _mx: 0, _my: 0}";
        var centre = $"$_cx = el.clientWidth / 2 - {N(hx)} * $_z; $_cy = el.clientHeight / 2 - {N(hy)} * $_z";
        const string down = "$_drag = 1; $_moved = false; $_px = evt.clientX; $_py = evt.clientY";
        const string move = "$_drag && (($_moved = $_moved || Math.abs(evt.clientX - $_px) + Math.abs(evt.clientY - $_py) > 4), ($_cx += evt.clientX - $_px), ($_cy += evt.clientY - $_py), ($_px = evt.clientX), ($_py = evt.clientY))";
        const string wheel = "($_k = Math.min(2.2, Math.max(0.3, $_z * (evt.deltaY < 0 ? 1.15 : 0.87))) / $_z), " +
            "($_mx = evt.clientX - el.getBoundingClientRect().left), ($_my = evt.clientY - el.getBoundingClientRect().top), " +
            "($_cx = $_mx - ($_mx - $_cx) * $_k), ($_cy = $_my - ($_my - $_cy) * $_k), ($_z = $_z * $_k)";
        const string transform = "'translate(' + $_cx + 'px,' + $_cy + 'px) scale(' + $_z + ')'";

        return Container(key: "map", child: Container(child: Column(children: [
                    Class("layer", Svg(Iso.Width, Iso.Height, [terrain!])),
                    Marches(s, own),
                    Towns(s, own, player, token),
                    SelectionLayer(s, own, player),
                ])).Class("map-world").StyleFrom("transform", Js(transform)))
            .Class("map")
            .Signals(signals, ifMissing: true)
            .Init(Js(centre))
            .On("pointerdown", Js(down))
            .On("pointermove", Js(move))
            .On("pointerup", Js("$_drag = 0"), EventModifiers.Window)
            .On("wheel", Js(wheel), EventModifiers.Prevent);
    }

    // Terrain: each run of equal ground along a row of tiles is one parallelogram, and each ground kind is one path.

    private static IReadOnlyList<SvgNode> TerrainShapes(Terrain terrain)
    {
        var paths = new Dictionary<Ground, StringBuilder>();
        for (var y = 0; y < terrain.Size; y++)
        {
            var x = 0;
            while (x < terrain.Size)
            {
                var kind = terrain[x, y];
                var end = x;
                while (end + 1 < terrain.Size && terrain[end + 1, y] == kind) end++;
                var a = Iso.Corner(x, y);
                var b = Iso.Corner(end + 1, y);
                var c = Iso.Corner(end + 1, y + 1);
                var d = Iso.Corner(x, y + 1);
                var sb = paths.TryGetValue(kind, out var existing) ? existing : paths[kind] = new StringBuilder();
                sb.Append($"M{N(a.X)} {N(a.Y)}L{N(b.X)} {N(b.Y)}L{N(c.X)} {N(c.Y)}L{N(d.X)} {N(d.Y)}Z");
                x = end + 1;
            }
        }
        string Fill(Ground g) => g switch
        {
            Ground.Water => "#12304a",
            Ground.Sand => "#8d7d55",
            Ground.Grass => "#3d5a2f",
            Ground.Forest => "#2a4226",
            _ => "#5f5543",
        };
        var shapes = new List<SvgNode>();
        foreach (var (kind, d) in paths.OrderBy(p => p.Key))
            shapes.Add(Path(d.ToString(), ("fill", Fill(kind)), ("stroke", Fill(kind)), ("stroke-width", "0.6")));
        // A faint grid over the land, every four tiles, so distances read at a glance.
        var grid = new StringBuilder();
        for (var i = 0; i <= terrain.Size; i += 4)
        {
            var (ax, ay) = Iso.Corner(i, 0); var (bx, by) = Iso.Corner(i, terrain.Size);
            var (cx, cy) = Iso.Corner(0, i); var (dx, dy) = Iso.Corner(terrain.Size, i);
            grid.Append($"M{N(ax)} {N(ay)}L{N(bx)} {N(by)}M{N(cx)} {N(cy)}L{N(dx)} {N(dy)}");
        }
        shapes.Add(Path(grid.ToString(), ("stroke", "#ffffff"), ("stroke-opacity", "0.06"), ("fill", "none")));
        return shapes;
    }

    // Towns

    /// <summary>Back to front, so that nearer towns cover the ones behind them.</summary>
    public static IEnumerable<TownView> TownOrder(Snapshot s) => s.Towns.OrderBy(t => t.X + t.Y);

    private static Widget Towns(Snapshot s, TownView own, Player player, string token)
    {
        var shapes = TownOrder(s).Select(t => Town(t, t.Id == own.Id)).ToList();
        // One click handler for every town. Each town is its own keyed shape, so a change to one town patches only that town.
        const string click = "!$_moved && evt.target.closest('.town') && @post('/play/{0}/select/' + evt.target.closest('.town').dataset.town)";
        return Svg(Iso.Width, Iso.Height, shapes, key: "map-towns").Class("layer").On("click", Js(string.Format(click, token)));
    }

    private static SvgNode Town(TownView t, bool isOwn)
    {
        var (cx, cy) = Iso.TownCentre(t.X, t.Y);
        var colour = t.Alliance.Colour;
        var footprint = new[] { Iso.Corner(t.X, t.Y), Iso.Corner(t.X + 2, t.Y), Iso.Corner(t.X + 2, t.Y + 2), Iso.Corner(t.X, t.Y + 2) };
        // The keep grows with the troops at home, so a beaten town looks smaller until it has trained again.
        // Steps of 10,000 troops, so that training doesn't change the drawing on every tick.
        var scale = 0.75 + Math.Min(0.6, Math.Round(t.Home / 10_000.0) * 10_000 / 120_000.0);
        double W(double v) => v * scale;
        var name = t.Name.Length > 14 ? t.Name[..13] + "…" : t.Name;
        var plateWidth = 14 + name.Length * 6.2;
        var children = new List<SvgNode>
        {
            Polygon(footprint, ("fill", colour), ("fill-opacity", "0.28"), ("stroke", colour), ("stroke-opacity", "0.7")),
            Polygon([(cx - W(14), cy - W(4)), (cx, cy + W(3)), (cx, cy - W(15)), (cx - W(14), cy - W(22))], ("fill", "#b9a47a")),
            Polygon([(cx + W(14), cy - W(4)), (cx, cy + W(3)), (cx, cy - W(15)), (cx + W(14), cy - W(22))], ("fill", "#8f7c58")),
            Polygon([(cx - W(14), cy - W(22)), (cx, cy - W(15)), (cx + W(14), cy - W(22)), (cx, cy - W(38))], ("fill", colour)),
            Line(cx, cy - W(38), cx, cy - W(50), ("stroke", "#e9dfc6"), ("stroke-width", "1.2")),
            Polygon([(cx, cy - W(50)), (cx + 9, cy - W(47)), (cx, cy - W(44))], ("fill", t.IsBot ? "#a49a84" : "#f5c851")),
        };
        children.Add(Group([
            Rect(cx - plateWidth / 2, cy + 12, plateWidth, 17, ("class", "plate"), ("rx", "2")),
            Text(cx, cy + 24.5, name, ("class", "plate-text"), ("text-anchor", "middle")),
        ], ("class", isOwn ? "plate-own" : "plate-group")));
        return Group(children, ("id", $"town-{t.Id}"), ("class", "town"), ("data-town", t.Id.ToString()));
    }

    // Marches move in the browser between their recorded start and end, so the server only patches when one starts or ends.

    private static Widget Marches(Snapshot s, TownView own)
    {
        var shapes = new List<SvgNode>();
        // A pulsing ring marks each town that a march is heading for.
        foreach (var id in s.Marches.Where(m => m.Phase == MarchPhase.Outbound).Select(m => m.ToId).Distinct().Order())
        {
            if (s.Town(id) is not { } t) continue;
            shapes.Add(Polygon([Iso.Corner(t.X, t.Y), Iso.Corner(t.X + 2, t.Y), Iso.Corner(t.X + 2, t.Y + 2), Iso.Corner(t.X, t.Y + 2)], ("class", "threat")));
        }
        foreach (var m in s.Marches.OrderBy(m => m.Id))
        {
            if (s.Town(m.FromId) is not { } from || s.Town(m.ToId) is not { } to) continue;
            var (x1, y1) = Iso.TownCentre(from.X, from.Y);
            var (x2, y2) = Iso.TownCentre(to.X, to.Y);
            y1 -= 8; y2 -= 8;
            var mine = m.OwnerId == own.Id;
            var colour = mine ? "#f5c851" : m.Alliance.Colour;
            var back = m.Phase == MarchPhase.Returning ? " march-back" : "";
            var progress = $"Math.min(1, Math.max(0, ($_now + $_skew - {m.DepartMs}) / {m.ArriveMs - m.DepartMs}))";
            var position = $"'translate(' + ({N(x1)} + {N(x2 - x1)} * {progress}) + 'px,' + ({N(y1)} + {N(y2 - y1)} * {progress}) + 'px)'";
            shapes.Add(Group([
                Line(x1, y1, x2, y2, ("class", "march-under")),
                Line(x1, y1, x2, y2, ("class", "march-line" + back), ("stroke", colour), ("stroke-width", mine ? "3.5" : "2.5")),
                Circle(0, 0, mine ? 6 : 4.5, ("class", "march-dot"), ("fill", colour), ("stroke", "#05070c"), ("stroke-width", "1.5"),
                    ("data-style:transform", position)),
            ], ("id", $"march-{m.Id}")));
        }
        return Class("layer", Svg(Iso.Width, Iso.Height, shapes, key: "map-marches"));
    }

    private static Widget SelectionLayer(Snapshot s, TownView own, Player player)
    {
        var shapes = new List<SvgNode>();
        if (player.Selection is Selection.Town { Id: var id } && s.Town(id) is { } t)
        {
            shapes.Add(Polygon([Iso.Corner(t.X - 0.3, t.Y - 0.3), Iso.Corner(t.X + 2.3, t.Y - 0.3), Iso.Corner(t.X + 2.3, t.Y + 2.3), Iso.Corner(t.X - 0.3, t.Y + 2.3)],
                ("class", "ring")));
            if (t.Id != own.Id)
            {
                var (x1, y1) = Iso.TownCentre(own.X, own.Y);
                var (x2, y2) = Iso.TownCentre(t.X, t.Y);
                shapes.Add(Line(x1, y1 - 8, x2, y2 - 8, ("class", "route")));
            }
        }
        return Class("layer", Svg(Iso.Width, Iso.Height, shapes, key: "map-selection"));
    }
}
