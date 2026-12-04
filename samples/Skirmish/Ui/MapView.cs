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
                        Marks(s, own),
                        Marches(MarchItems(s, own)),
                        Towns(Markers(s, own, token)),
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

    private static TownMarker[] Markers(Snapshot s, TownView own, string token) =>
        [.. TownOrder(s).Select(t => TownMarker.From(t, t.Id == own.Id, token))];

    private static Widget Towns(IEnumerable<TownMarker> markers) =>
        Stack(key: "map-towns", children: [.. markers]).Class("layer towns");

    /// <summary>The towns as a live list. A town whose marker shows the same numbers isn't rendered or sent.</summary>
    public static LiveList TownList(Snapshot s, TownView own, string token) =>
        LiveList.Of("map-towns", () => Towns(Markers(s, own, token)), TownOrder(s), t => t.Key, t => TownMarker.From(t, t.Id == own.Id, token));

    // Marches move in the browser between their recorded start and end, so the server only patches when one starts,
    // turns back or ends. Each march is an item of a keyed list, so one march sends one item.

    private static IEnumerable<MarchView> Drawn(Snapshot s) =>
        s.Marches.Where(m => s.Town(m.FromId) is not null && s.Town(m.ToId) is not null).OrderBy(m => m.Id);

    private static MarchItem Item(Snapshot s, MarchView m, TownView own) => MarchItem.From(m, s.Town(m.FromId)!, s.Town(m.ToId)!, own);

    private static MarchItem[] MarchItems(Snapshot s, TownView own) => [.. Drawn(s).Select(m => Item(s, m, own))];

    private static Widget Marches(IEnumerable<MarchItem> items) =>
        Stack(key: "map-marches", children: [.. items]).Class("layer marches");

    /// <summary>The marches as a live list.</summary>
    public static LiveList MarchList(Snapshot s, TownView own) =>
        LiveList.Of("map-marches", () => Marches(MarchItems(s, own)), Drawn(s), m => $"march-{m.Id}", m => Item(s, m, own));

    /// <summary>
    /// The rings under the marches: a pulsing ring on each town that a march is heading for, and a flag ring on each
    /// town that the player's alliance plans to attack. Each ring is an item of a keyed list.
    /// </summary>
    private static IEnumerable<MarkItem> MarkItems(Snapshot s, TownView own)
    {
        foreach (var id in s.Marches.Where(m => m.Phase == MarchPhase.Outbound).Select(m => m.ToId).Distinct().Order())
            if (s.Town(id) is { } t) yield return new MarkItem($"threat-{t.Id}", t.X, t.Y, 0, "threat", null);
        foreach (var plan in s.Plans.Where(p => p.Alliance == own.Alliance && p.IsOpen))
            if (s.Town(plan.TargetId) is { } t) yield return new MarkItem($"plan-mark-{plan.Id}", t.X, t.Y, 0.5, "plan-target", own.Alliance.Colour);
    }

    private static Widget Marks(IEnumerable<MarkItem> items) => Stack(key: "map-marks", children: [.. items]).Class("layer marks");

    public static Widget Marks(Snapshot s, TownView own) => Marks(MarkItems(s, own));

    /// <summary>The rings as a live list, so that a march that starts or ends adds or removes one ring.</summary>
    public static LiveList MarkList(Snapshot s, TownView own) =>
        LiveList.Of("map-marks", () => Marks(s, own), MarkItems(s, own), m => m.Key!, m => m);

    public static Widget SelectionLayer(Snapshot s, TownView own, Player player)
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

/// <summary>
/// One march on the map: its line between the two towns, in a drawing of its own, and its dot. A translated lambda
/// places the dot between its two towns from the browser's clock, so the dot moves on every tick of the clock
/// without a patch. The march's numbers enter the expression as JSON literals.
/// </summary>
public sealed partial record MarchItem(int Id, bool Mine, bool Back, string Colour, double X, double Y, double Dx, double Dy, double Depart, double Span) : Component
{
    public override string? Key => $"march-{Id}";

    public static MarchItem From(MarchView m, TownView from, TownView to, TownView own)
    {
        var (x1, y1) = Iso.TownCentre(from.X, from.Y);
        var (x2, y2) = Iso.TownCentre(to.X, to.Y);
        y1 -= 8; y2 -= 8;
        var mine = m.OwnerId == own.Id;
        return new(m.Id, mine, m.Phase == MarchPhase.Returning, mine ? "#f5c851" : m.Alliance.Colour,
            Math.Round(x1, 1), Math.Round(y1, 1), Math.Round(x2 - x1, 1), Math.Round(y2 - y1, 1), m.DepartMs, Math.Max(1, m.ArriveMs - m.DepartMs));
    }

    protected override Widget Build(BuildContext context)
    {
        double x = X, y = Y, dx = Dx, dy = Dy, depart = Depart, span = Span;
        return Stack(children: [
            Class("layer", Svg(Iso.Width, Iso.Height, [
                Line(X, Y, X + Dx, Y + Dy, ("class", "march-under")),
                Line(X, Y, X + Dx, Y + Dy, ("class", Back ? "march-line march-back" : "march-line"), ("stroke", Colour), ("stroke-width", Mine ? "3.5" : "2.5")),
            ])),
            Container(key: $"march-dot-{Id}")
                .Class(Mine ? "march-dot mine" : "march-dot")
                .Var("--tint", Colour)
                .Style(() => new CssStyle
                {
                    Transform = Css.Translate(
                        x + dx * Math.Min(1, Math.Max(0, (GamePage.Time.Now + GamePage.Time.Skew - depart) / span)),
                        y + dy * Math.Min(1, Math.Max(0, (GamePage.Time.Now + GamePage.Time.Skew - depart) / span))),
                }),
        ]).Class("layer march");
    }
}

/// <summary>A ring around a town's footprint, in a drawing of its own, under the marches.</summary>
public sealed partial record MarkItem(string Id, int X, int Y, double Margin, string Kind, string? Stroke) : Component
{
    public override string? Key => Id;

    protected override Widget Build(BuildContext context)
    {
        double a = X - Margin, b = Y - Margin, c = X + 2 + Margin, d = Y + 2 + Margin;
        return Class("layer", Svg(Iso.Width, Iso.Height, [
            Polygon([Iso.Corner(a, b), Iso.Corner(c, b), Iso.Corner(c, d), Iso.Corner(a, d)],
                Stroke is null ? [("class", Kind)] : [("class", Kind), ("stroke", Stroke)]),
        ]));
    }
}
