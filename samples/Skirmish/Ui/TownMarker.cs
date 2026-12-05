using System.Globalization;
using Skirmish.Game;
using static Hyper.SvgNode;

namespace Skirmish.Ui;

/// <summary>
/// One town on the map, as a native button. The drawing is the same for every town, and CSS custom properties give it
/// its place, colour and size, so the component compiles into a template whose holes are a few short strings.
/// The marker holds only what it shows, so a change that it doesn't show, such as a march, leaves it equal to the last
/// one and the live stream skips it.
/// </summary>
public sealed partial record TownMarker(int Id, string Town, int X, int Y, Alliance Alliance, bool IsBot, bool IsOwn, string Size, SelectTown Select) : Component
{
    public override string? Key => $"town-{Id}";

    public static TownMarker From(TownView town, bool isOwn, string token) => new(
        town.Id, town.Name, town.X, town.Y, town.Alliance, town.IsBot, isOwn,
        // The keep grows with the troops at home, in steps of 10,000 troops, so that training doesn't redraw it every tick.
        Num(0.75 + Math.Min(0.6, Math.Round(town.Home / 10_000.0) * 10_000 / 120_000.0)),
        new SelectTown(token, town.Id));

    /// <summary>
    /// The town's drawing, centred on the middle of its footprint: a walled stone platform with a crenellated keep,
    /// three round towers with roofs and a banner in the alliance's colour. The map defines it once, and every town
    /// shows it with <c>&lt;use&gt;</c>. Its colours and size come from the town's custom properties, which the copy inherits.
    /// </summary>
    public static SvgNode Definition { get; } = Group([
        Polygon([(0, -24), (48, 0), (0, 24), (-48, 0)], ("class", "footprint")),
        Group([
            Tower(0, -PlatformB - PlatformH, 14),
            .. Platform(),
            Tower(-PlatformA + 7, -PlatformH, 15),
            Tower(PlatformA - 7, -PlatformH, 15),
            .. Keep(),
            Tower(0, PlatformB - PlatformH - 1, 11),
        ], ("class", "castle")),
    ], ("id", "town-sprite"));

    // The platform is a raised diamond: its half-width, half-height and height.
    private const double PlatformA = 34, PlatformB = 17, PlatformH = 7;

    private static IEnumerable<SvgNode> Platform()
    {
        const double a = PlatformA, b = PlatformB, h = PlatformH;
        return
        [
            Polygon([(-a, -h), (0, b - h), (0, b), (-a, 0)], ("class", "stone-lit")),
            Polygon([(0, b - h), (a, -h), (a, 0), (0, b)], ("class", "stone-shade")),
            Polygon([(0, -b - h), (a, -h), (0, b - h), (-a, -h)], ("class", "courtyard")),
            // Merlons along the front edges of the wall.
            Path(Inv($"M{-a} {-h - 1.5}L0 {b - h - 1.5}L{a} {-h - 1.5}"), ("class", "merlons")),
        ];
    }

    private static IEnumerable<SvgNode> Keep()
    {
        const double k = 13, top = PlatformH + 26;
        return
        [
            Polygon([(-k, -PlatformH), (0, k / 2 - PlatformH), (0, k / 2 - top), (-k, -top)], ("class", "stone-lit")),
            Polygon([(0, k / 2 - PlatformH), (k, -PlatformH), (k, -top), (0, k / 2 - top)], ("class", "stone-shade")),
            Polygon([(0, -k / 2 - top), (k, -top), (0, k / 2 - top), (-k, -top)], ("class", "stone-top")),
            Path(Inv($"M{-k} {-top - 1.5}L0 {k / 2 - top - 1.5}L{k} {-top - 1.5}"), ("class", "merlons")),
            Path(Inv($"M-4 {-PlatformH + 1}v-7a4 4 0 0 1 8 0v7z"), ("class", "gate")),
            Line(0, -top, 0, -top - 20, ("class", "pole")),
            Path(Inv($"M0 {-top - 20}h13l-3 4 3 4H0z"), ("class", "flag")),
        ];
    }

    /// <summary>A round tower whose base is centred at (x, y), with a conical roof.</summary>
    private static SvgNode Tower(double x, double y, double height)
    {
        const double r = 5;
        return Group([
            Path(Inv($"M{x - r} {y}v{-height}h{r}v{height + r / 2}a{r} {r / 2} 0 0 1 {-r} {-r / 2}z"), ("class", "stone-lit")),
            Path(Inv($"M{x} {y - height}h{r}v{height}a{r} {r / 2} 0 0 1 {-r} {r / 2}z"), ("class", "stone-shade")),
            Path(Inv($"M{x - r - 1.5} {y - height}L{x} {y - height - 13}L{x} {y - height + 2.5}Q{x - r} {y - height + 2} {x - r - 1.5} {y - height}z"), ("class", "roof")),
            Path(Inv($"M{x} {y - height - 13}L{x + r + 1.5} {y - height}Q{x + r} {y - height + 2} {x} {y - height + 2.5}z"), ("class", "roof-shade")),
        ]);
    }

    private static string Inv(FormattableString f) => FormattableString.Invariant(f);

    private static readonly IReadOnlyList<SvgNode> Sprite = [El("use", [("href", "#town-sprite")])];

    protected override Widget Build(BuildContext context)
    {
        var centre = Iso.TownCentre(X, Y);
        var x = Num(centre.X - SpriteLeft);
        var y = Num(centre.Y - SpriteTop);
        // The troops at home change on every tick of training, so the label reads them from a signal that the live
        // stream patches, and the marker's HTML stays the same.
        var troops = Troops.Of(Id);
        var label = $"{Town}, {Alliance.Tag}, ";
        return RawButton(
                Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Svg(SpriteWidth, SpriteHeight, Sprite, viewBox: SpriteViewBox).Class("sprite"),
                    Text(Town).Class("plate"),
                ]),
                onPressed: Send(Select))
            .Class(IsOwn ? "town own" : "town")
            .Class(IsBot ? "bot" : "player")
            .Var("--x", x)
            .Var("--y", y)
            .Var("--depth", $"{X + Y}")
            .Var("--tint", Alliance.Colour)
            .Var("--size", Size)
            .AttrFrom("aria-label", () => label + troops.Value + " troops at home");
    }

    public const double SpriteWidth = 96, SpriteHeight = 84;

    /// <summary>Where the sprite's box starts, relative to the middle of the town's footprint.</summary>
    public const double SpriteLeft = 48, SpriteTop = 60;

    private const string SpriteViewBox = "-48 -60 96 84";

    private static string Num(double v) => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture);
}
