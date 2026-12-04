using System.Globalization;
using System.Text;
using Skirmish.Game;
using static Hyper.SvgNode;
using static Skirmish.Ui.Plugins;

namespace Skirmish.Ui;

/// <summary>
/// The kingdom map: a native scroll container around stacked layers. The ground never changes, so it is one cached
/// image that <see cref="TerrainArt"/> draws at start-up, and pages carry only its address.
/// Towns, marches and the selection are separate keyed layers, so a patch sends only the layer that changed.
/// Panning and zooming happen in the browser, on signals that patches never touch.
/// </summary>
public static partial class MapView
{
    private static SvgNode? sprites;

    /// <summary>The ground as an SVG file, and its address with a version that changes when the drawing does.</summary>
    public static string TerrainSvg { get; private set; } = "";
    private static string terrainUrl = "";

    /// <summary>Draws the ground and encodes the town sprite once at start-up. Every page then copies the same bytes.</summary>
    public static void Prepare(Terrain kingdom)
    {
        TerrainSvg = TerrainArt.Svg(kingdom);
        terrainUrl = $"url(/terrain.svg?v={(uint)TerrainSvg.GetHashCode(StringComparison.Ordinal):x8})";
        sprites = Freeze([El("defs", [], [TownMarker.Definition])]);
    }

    private static string N(double v) => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>The camera signals. The instance only names the group and holds its initial values.</summary>
    public static readonly Camera Cam = new();

    /// <summary>
    /// The map viewport: a native scroll container around the world. Scrolling, a trackpad and a touch screen pan it
    /// with the browser's own momentum, and the map plugin adds zoom and dragging with a mouse.
    /// </summary>
    public static Widget Viewport(Snapshot s, TownView own, Player player, string token)
    {
        var (hx, hy) = Iso.TownCentre(own.X, own.Y);
        return Stack(fit: StackFit.Expand, children: [
            Container(key: "map", child: Container(child: Column(children: [
                        Class("layer", Svg(Iso.Width, Iso.Height, [sprites!])),
                        Marches(s, own),
                        Towns(s, own, token),
                        SelectionLayer(s, own, player),
                    ])).Class("map-world").Var("--terrain", terrainUrl))
                .Class("map")
                .Attr("tabindex", "0")
                .Attr("aria-label", "Kingdom map")
                .Signals(Cam, ifMissing: true)
                .MapScroll(Cam, centreX: Math.Round(hx, 1), centreY: Math.Round(hy, 1)),
            Container().Class("map-frame"),
            // The developer overlay, which F3 toggles. It reads signals that the stream sets after each render, so it
            // changes without a patch.
            Positioned(left: 12, bottom: 12, child: Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
                SizedBox(width: 8, height: 8).Class("live-dot"),
                Text(() => $"Stream · {GamePage.Sent.Patches} patches · {GamePage.Sent.Kb:F1} KB · {GamePage.Sent.Ms:F2} ms render").Class("tabular"),
            ]).Class("hud live-meter").Show(() => GamePage.Hud.Value)),
            Positioned(right: 12, bottom: 12, child: Row(mainAxisSize: MainAxisSize.Min, spacing: 4, children: [
                Button("−", onPressed: Js(() => Cam.Zoom = Math.Max(MinZoom, Cam.Zoom / 1.25)), variant: ButtonVariant.Outline),
                Button("+", onPressed: Js(() => Cam.Zoom = Math.Min(MaxZoom, Cam.Zoom * 1.25)), variant: ButtonVariant.Outline),
                Button("Home", onPressed: Js(() => FocusOn(Cam, Math.Round(hx, 1), Math.Round(hy, 1))), variant: ButtonVariant.Outline),
            ]).Class("map-controls")),
        ]);
    }

    public const double MinZoom = 0.35, MaxZoom = 2.2;

    // Towns

    /// <summary>Back to front, so that nearer towns cover the ones behind them.</summary>
    public static IEnumerable<TownView> TownOrder(Snapshot s) => s.Towns.OrderBy(t => t.X + t.Y);

    private static Widget Towns(Snapshot s, TownView own, string token) =>
        Stack(key: "map-towns", children: [.. TownOrder(s).Select(t => new TownMarker(t, t.Id == own.Id, token))]).Class("layer towns");

    // Marches move in the browser between their recorded start and end, so the server only patches when one starts or ends.

    private static Widget Marches(Snapshot s, TownView own)
    {
        var shapes = new List<SvgNode>();
        var dots = new List<Widget>();
        // A pulsing ring marks each town that a march is heading for.
        foreach (var id in s.Marches.Where(m => m.Phase == MarchPhase.Outbound).Select(m => m.ToId).Distinct().Order())
        {
            if (s.Town(id) is not { } t) continue;
            shapes.Add(Polygon([Iso.Corner(t.X, t.Y), Iso.Corner(t.X + 2, t.Y), Iso.Corner(t.X + 2, t.Y + 2), Iso.Corner(t.X, t.Y + 2)], ("class", "threat")));
        }
        // A flag ring marks each town that the player's alliance plans to attack.
        foreach (var plan in s.Plans.Where(p => p.Alliance == own.Alliance && p.IsOpen))
        {
            if (s.Town(plan.TargetId) is not { } t) continue;
            shapes.Add(Polygon([Iso.Corner(t.X - 0.5, t.Y - 0.5), Iso.Corner(t.X + 2.5, t.Y - 0.5), Iso.Corner(t.X + 2.5, t.Y + 2.5), Iso.Corner(t.X - 0.5, t.Y + 2.5)],
                ("class", "plan-target"), ("stroke", own.Alliance.Colour)));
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
            shapes.Add(Group([
                Line(x1, y1, x2, y2, ("class", "march-under")),
                Line(x1, y1, x2, y2, ("class", "march-line" + back), ("stroke", colour), ("stroke-width", mine ? "3.5" : "2.5")),
            ], ("id", $"march-{m.Id}")));
            dots.Add(MarchDot(m, mine, colour, Math.Round(x1, 1), Math.Round(y1, 1), Math.Round(x2 - x1, 1), Math.Round(y2 - y1, 1)));
        }
        return Stack(key: "map-marches", children: [Svg(Iso.Width, Iso.Height, shapes), .. dots]).Class("layer marches");
    }

    /// <summary>
    /// A march's dot. A translated lambda places it between its two towns from the browser's clock, so the dot moves
    /// on every tick of the clock without a patch. The march's numbers enter the expression as JSON literals.
    /// </summary>
    private static Widget MarchDot(MarchView m, bool mine, string colour, double x, double y, double dx, double dy)
    {
        double depart = m.DepartMs, span = Math.Max(1, m.ArriveMs - m.DepartMs);
        return Container(key: $"march-dot-{m.Id}")
            .Class(mine ? "march-dot mine" : "march-dot")
            .Var("--tint", colour)
            .Style(() => new CssStyle
            {
                Transform = Css.Translate(
                    x + dx * Math.Min(1, Math.Max(0, (GamePage.Time.Now + GamePage.Time.Skew - depart) / span)),
                    y + dy * Math.Min(1, Math.Max(0, (GamePage.Time.Now + GamePage.Time.Skew - depart) / span))),
            });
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
        if (player.Selection is Selection.Plan { Id: var planId } && s.Plan(planId) is { } plan && s.Town(plan.TargetId) is { } target)
        {
            shapes.Add(Polygon([Iso.Corner(target.X - 0.3, target.Y - 0.3), Iso.Corner(target.X + 2.3, target.Y - 0.3), Iso.Corner(target.X + 2.3, target.Y + 2.3), Iso.Corner(target.X - 0.3, target.Y + 2.3)],
                ("class", "ring")));
            var (x2, y2) = Iso.TownCentre(target.X, target.Y);
            foreach (var pledge in plan.Pledges)
            {
                if (s.Town(pledge.TownId) is not { } from) continue;
                var (x1, y1) = Iso.TownCentre(from.X, from.Y);
                shapes.Add(Line(x1, y1 - 8, x2, y2 - 8, ("class", "route")));
            }
        }
        return Class("layer", Svg(Iso.Width, Iso.Height, shapes, key: "map-selection"));
    }
}
