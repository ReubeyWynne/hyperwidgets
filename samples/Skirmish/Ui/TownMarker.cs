using System.Globalization;
using Skirmish.Game;
using static Hyper.SvgNode;

namespace Skirmish.Ui;

/// <summary>
/// One town on the map, as a native button. The drawing is the same for every town, and CSS custom properties give it
/// its place, colour and size, so the component compiles into a template whose holes are a few short strings.
/// The live stream patches a town on its own when its view changes.
/// </summary>
public sealed partial record TownMarker(TownView Town, bool IsOwn, string Token) : Component
{
    public override string? Key => Town.Key;

    /// <summary>
    /// The town's drawing, centred on the middle of its footprint. The map defines it once, and every town shows it
    /// with <c>&lt;use&gt;</c>. Its colours and size come from the town's custom properties, which the copy inherits.
    /// </summary>
    public static SvgNode Definition { get; } = Group([
        Polygon([(0, -24), (48, 0), (0, 24), (-48, 0)], ("class", "footprint")),
        Group([
            Polygon([(-14, -4), (0, 3), (0, -15), (-14, -22)], ("class", "wall-lit")),
            Polygon([(14, -4), (0, 3), (0, -15), (14, -22)], ("class", "wall-shade")),
            Polygon([(-14, -22), (0, -15), (14, -22), (0, -38)], ("class", "roof")),
            Line(0, -38, 0, -50, ("class", "pole")),
            Polygon([(0, -50), (9, -47), (0, -44)], ("class", "flag")),
        ], ("class", "keep")),
    ], ("id", "town-sprite"));

    private static readonly IReadOnlyList<SvgNode> Sprite = [El("use", [("href", "#town-sprite")])];

    protected override Widget Build(BuildContext context)
    {
        var centre = Iso.TownCentre(Town.X, Town.Y);
        var x = Num(centre.X - SpriteLeft);
        var y = Num(centre.Y - SpriteTop);
        // The keep grows with the troops at home, in steps of 10,000 troops, so that training doesn't redraw it every tick.
        var size = Num(0.75 + Math.Min(0.6, Math.Round(Town.Home / 10_000.0) * 10_000 / 120_000.0));
        return RawButton(
                Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Svg(SpriteWidth, SpriteHeight, Sprite, viewBox: SpriteViewBox).Class("sprite"),
                    Text(Town.Name).Class("plate"),
                ]),
                onPressed: Post($"/play/{Token}/select/{Town.Id}"))
            .Class(IsOwn ? "town own" : "town")
            .Class(Town.IsBot ? "bot" : "player")
            .Var("--x", x)
            .Var("--y", y)
            .Var("--depth", $"{Town.X + Town.Y}")
            .Var("--tint", Town.Alliance.Colour)
            .Var("--size", size)
            .Attr("aria-label", $"{Town.Name}, {Town.Alliance.Tag}, {Look.Number(Town.Home)} troops at home");
    }

    public const double SpriteWidth = 96, SpriteHeight = 84;

    /// <summary>Where the sprite's box starts, relative to the middle of the town's footprint.</summary>
    public const double SpriteLeft = 48, SpriteTop = 60;

    private const string SpriteViewBox = "-48 -60 96 84";

    private static string Num(double v) => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture);
}
