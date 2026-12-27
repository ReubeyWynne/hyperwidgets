using System.Globalization;
using DropHouse;

namespace Site.Pages;

public static partial class DropHouseScene
{
    public static readonly CoordinateSpace FloorSpace = new(TowerConstants.FloorWidth, TowerConstants.FloorHeight);

    private static readonly string[] RoomWallColors =
    [
        "var(--dh-room-0)",
        "var(--dh-room-1)",
        "var(--dh-room-2)",
        "var(--dh-room-3)",
    ];

    private static readonly (string Base, string Stripe)[] MarblePalette =
    [
        ("#e04f3e", "#fff3cf"),
        ("#2f6fde", "#a9e2ff"),
        ("#2d9e5f", "#d6ffd6"),
        ("#f2a922", "#fff6cc"),
        ("#7c4fd6", "#eedbff"),
        ("#e86c9a", "#ffe6f0"),
        ("#2697a8", "#e0fbff"),
        ("#2e2a27", "#f7c93e"),
    ];

    public static Widget FloorWidget(Floor floor, long nowMs, string visitorId, bool isLast)
    {
        var isOwner = floor.OwnerId == visitorId;
        var canClaimJammed = floor.JamStreak >= TowerConstants.JamClaimThreshold && !isOwner;
        var roomBg = RoomWallColors[floor.Index % RoomWallColors.Length];
        var svgNodes = BuildFloorSvgNodes(floor, nowMs, isOwner, roomBg, isLast);

        // Pure Hyper clickable poke buttons placed via CoordinateSpace on unowned fans & flippers.
        var overlays = isOwner
            ? Array.Empty<Widget>()
            : floor.Parts
                .Where(p => p.Kind is PartKind.Flipper or PartKind.Fan)
                .Select(p => FloorSpace.Place(
                    p.X,
                    p.Y,
                    RawButton(
                        SizedBox(width: 1, height: 1),
                        Call(new DropHousePage.PokePart(floor.Id, p.Id, visitorId)))
                        .Styled(DropHouseLook.PokeHit)
                        .Attr("aria-label", p.Kind == PartKind.Fan
                            ? $"Boost fan on floor {floor.Index + 1}"
                            : $"Trigger flipper on floor {floor.Index + 1}"),
                    anchor: Alignment.Center,
                    width: 48,
                    height: 48))
                .ToArray();

        return Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 0, children: [
                Container(
                    Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 0, children: [
                        Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                            Text(isOwner
                                    ? $"Floor {floor.Index + 1} · {floor.OwnerLabel} (yours)"
                                    : $"Floor {floor.Index + 1} · {floor.OwnerLabel}")
                                .Styled(DropHouseLook.TapeTag)
                                .Class(isOwner ? "dh-mine" : ""),
                            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                                .. (floor.JamStreak > 0
                                    ? new[] { Text($"Jams {floor.JamStreak}").Styled(DropHouseLook.JamChip) }
                                    : Array.Empty<Widget>()),
                                .. (canClaimJammed
                                    ? new[]
                                    {
                                        RawButton(Text("Fix floor"), Call(new DropHousePage.ClaimJammed(floor.Id, visitorId)))
                                            .Styled(DropHouseLook.FixBtn),
                                    }
                                    : Array.Empty<Widget>()),
                            ]),
                        ]).Styled(DropHouseLook.FloorHeader),
                        FloorSpace.Scene(svgNodes, overlays)
                            .Class("dh-floor-scene")
                            .Attr("role", "img")
                            .Attr("aria-label", $"Floor {floor.Index + 1} built by {floor.OwnerLabel}, {floor.Parts.Length} parts"),
                    ])).Styled(DropHouseLook.FloorFrame),
                .. (isOwner ? new[] { ScrapBox(floor, visitorId) } : Array.Empty<Widget>()),
            ]),
            key: FloorKey(floor.Id))
            .Styled(DropHouseLook.Floor)
            .Class("dh-floor")
            .Attr("data-dh-floor", floor.Id.ToString(CultureInfo.InvariantCulture))
            .Attr("data-dh-index", floor.Index.ToString(CultureInfo.InvariantCulture))
            .Attr("data-dh-mine", isOwner ? "1" : "0");
    }

    private static List<SvgNode> BuildFloorSvgNodes(Floor floor, long nowMs, bool isOwner, string roomBg, bool isLast)
    {
        var nodes = new List<SvgNode>();
        var w = TowerConstants.FloorWidth;
        var h = TowerConstants.FloorHeight;
        var wall = TowerConstants.WallThickness;
        var halfChute = TowerConstants.ChuteWidth * 0.5;

        nodes.Add(SvgNode.Rect(0, 0, w, h, ("fill", roomBg)));
        nodes.Add(SvgNode.Path(
            "M48 70 H62 M55 63 V77 M328 70 H342 M335 63 V77 M188 134 H202 M195 127 V141 M48 205 H62 M55 198 V212 M328 205 H342 M335 198 V212",
            ("stroke", "var(--dh-grid-cross)"), ("stroke-width", "1.4"), ("stroke-linecap", "round"), ("opacity", "0.75")));

        nodes.Add(SvgNode.Rect(wall, wall, 6, h - wall * 2, ("fill", Ink), ("opacity", "0.08")));
        nodes.Add(SvgNode.Rect(w - wall - 6, wall, 6, h - wall * 2, ("fill", Ink), ("opacity", "0.08")));

        nodes.Add(SvgNode.Path(
            $"M{N(floor.ExitX)} {N(h - 38)} L{N(floor.ExitX)} {N(h - 19)} M{N(floor.ExitX - 6)} {N(h - 25)} L{N(floor.ExitX)} {N(h - 19)} L{N(floor.ExitX + 6)} {N(h - 25)}",
            ("fill", "none"), ("stroke", "var(--dh-grid-cross)"), ("stroke-width", "2.2"), ("stroke-linecap", "round"), ("stroke-linejoin", "round"), ("opacity", "0.85")));

        nodes.Add(SvgNode.Rect(0, 0, wall, h, ("fill", "var(--dh-wood)"), ("stroke", Ink), ("stroke-width", "2.4")));
        nodes.Add(SvgNode.Rect(w - wall, 0, wall, h, ("fill", "var(--dh-wood)"), ("stroke", Ink), ("stroke-width", "2.4")));

        var entryL = floor.EntryX - halfChute;
        var entryR = floor.EntryX + halfChute;
        nodes.Add(SvgNode.Rect(0, 0, entryL, wall, ("fill", "var(--dh-wood)"), ("stroke", Ink), ("stroke-width", "2.4")));
        nodes.Add(SvgNode.Rect(entryR, 0, w - entryR, wall, ("fill", "var(--dh-wood)"), ("stroke", Ink), ("stroke-width", "2.4")));
        nodes.Add(SvgNode.Rect(entryL - 4, 0, 8, wall + 8, ("rx", "2"), ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "2.2")));
        nodes.Add(SvgNode.Rect(entryR - 4, 0, 8, wall + 8, ("rx", "2"), ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "2.2")));

        var exitL = floor.ExitX - halfChute;
        var exitR = floor.ExitX + halfChute;
        nodes.Add(SvgNode.Group([
            SvgNode.Rect(0, h - wall, exitL, wall, ("fill", "var(--dh-wood-dark)"), ("stroke", Ink), ("stroke-width", "2.4")),
            SvgNode.Rect(exitR, h - wall, w - exitR, wall, ("fill", "var(--dh-wood-dark)"), ("stroke", Ink), ("stroke-width", "2.4")),
        ], ("class", "dh-floor-slab-solid")).Styled(DropHouseLook.FloorSlab));
        nodes.Add(SvgNode.Line(wall, h - wall + 2, w - wall, h - wall + 2,
            ("class", "dh-trapdoor"), ("stroke", "var(--dh-red)"), ("stroke-width", "3.2"), ("stroke-dasharray", "8 6"))
            .Styled(DropHouseLook.Trapdoor));

        if (isLast)
        {
            nodes.Add(SvgNode.Rect(exitL - 2, h - 22, halfChute * 2 + 4, 16,
                ("rx", "3"), ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "2")));
            nodes.Add(SvgNode.Text(floor.ExitX, h - 10, "GOAL",
                ("text-anchor", "middle"), ("font-size", "10"), ("font-weight", "900"), ("fill", "var(--dh-on-yellow)")));
        }

        var bellLit = nowMs < floor.BellLitUntilMs;
        nodes.Add(SvgNode.Group([
            SvgNode.Group([
                SvgNode.Line(-20, -14, -27, -20, ("stroke", Ink), ("stroke-width", "2.4"), ("stroke-linecap", "round")),
                SvgNode.Line(20, -14, 27, -20, ("stroke", Ink), ("stroke-width", "2.4"), ("stroke-linecap", "round")),
                SvgNode.Line(-24, 0, -32, 0, ("stroke", Ink), ("stroke-width", "2.4"), ("stroke-linecap", "round")),
                SvgNode.Line(24, 0, 32, 0, ("stroke", Ink), ("stroke-width", "2.4"), ("stroke-linecap", "round")),
                SvgNode.Line(0, -24, 0, -31, ("stroke", Ink), ("stroke-width", "2.4"), ("stroke-linecap", "round")),
            ], ("class", "dh-bell-rays")).Styled(DropHouseLook.BellRays),
            SvgNode.Path("M-12 10 Q-14 -12 2 -14 Q16 -12 18 10 Z", ("fill", Ink), ("opacity", "0.18")),
            SvgNode.Rect(-4, -20, 8, 7, ("rx", "2"), ("fill", "var(--dh-wood-dark)"), ("stroke", Ink), ("stroke-width", "2.2")),
            SvgNode.Path("M-16 10 C-15 -10 -7 -16 0 -16 C7 -16 15 -10 16 10 L18 13 L-18 13 Z",
                ("class", "dh-bell-dome"), ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "2.6"), ("stroke-linejoin", "round")),
            SvgNode.Path("M-8 -5 C-7 -10 -3 -12 0 -12", ("fill", "none"), ("stroke", "var(--dh-wood-highlight)"), ("stroke-width", "2.4"), ("stroke-linecap", "round")),
            SvgNode.Circle(0, 15, 4.2, ("fill", "var(--dh-wood-dark)"), ("stroke", Ink), ("stroke-width", "2.2")),
        ], ("class", bellLit ? "dh-bell dh-lit" : "dh-bell"), ("transform", $"translate({N(floor.BellX)} {N(floor.BellY)})")));

        foreach (var part in floor.Parts)
            nodes.Add(BuildPartNode(floor.Id, part, isOwner, nowMs));

        for (var s = 0; s < MarblePalette.Length; s++)
        {
            var (baseFill, stripeFill) = MarblePalette[s];
            nodes.Add(SvgNode.Group([
                SvgNode.Circle(0, 0, TowerConstants.MarbleRadius, ("fill", baseFill), ("stroke", Ink), ("stroke-width", "2.4")),
                SvgNode.Path("M-8 -1 Q0 -6 8 -1 Q4 5 -4 4 Z", ("fill", stripeFill)),
                SvgNode.Circle(0, 0, TowerConstants.MarbleRadius, ("fill", "none"), ("stroke", Ink), ("stroke-width", "2.4")),
                SvgNode.Circle(-3, -3.5, 2.4, ("fill", "#ffffff"), ("opacity", "0.85")),
            ], ("class", "dh-m-slot"), ("data-slot", s.ToString(CultureInfo.InvariantCulture)), ("hidden", "hidden")));
        }

        for (var s = 0; s < 3; s++)
        {
            nodes.Add(SvgNode.Group([
                SvgNode.Group([
                    SvgNode.Polygon(
                    [
                        (-38, -14), (-20, -10), (-14, -24), (-2, -12), (14, -22),
                        (18, -10), (38, -14), (24, 0), (36, 12), (16, 10),
                        (8, 22), (-4, 11), (-20, 20), (-22, 9), (-40, 12), (-26, -1),
                    ], ("fill", "var(--dh-burst-bg)"), ("stroke", Ink), ("stroke-width", "2.6"), ("stroke-linejoin", "round")),
                    SvgNode.Text(0, 5, "BOING!", ("class", "dh-burst-word dh-w-boing"), ("text-anchor", "middle"), ("font-size", "12"), ("font-weight", "900"), ("fill", "var(--dh-burst-ink)")),
                    SvgNode.Text(0, 5, "KRONK!", ("class", "dh-burst-word dh-w-kronk"), ("text-anchor", "middle"), ("font-size", "12"), ("font-weight", "900"), ("fill", "var(--dh-burst-ink)")),
                    SvgNode.Text(0, 5, "FWOOSH!", ("class", "dh-burst-word dh-w-fwoosh"), ("text-anchor", "middle"), ("font-size", "10.5"), ("font-weight", "900"), ("fill", "var(--dh-burst-ink)")),
                    SvgNode.Text(0, 5, "DING!", ("class", "dh-burst-word dh-w-ding"), ("text-anchor", "middle"), ("font-size", "13"), ("font-weight", "900"), ("fill", "var(--dh-burst-ink)")),
                    SvgNode.Text(0, 5, "TIRED!", ("class", "dh-burst-word dh-w-tired"), ("text-anchor", "middle"), ("font-size", "12"), ("font-weight", "900"), ("fill", "var(--dh-red)")),
                    SvgNode.Text(0, 5, "JAMMED!", ("class", "dh-burst-word dh-w-jammed"), ("text-anchor", "middle"), ("font-size", "11"), ("font-weight", "900"), ("fill", "var(--dh-red)")),
                    SvgNode.Text(0, 5, "GOAL!", ("class", "dh-burst-word dh-w-goal"), ("text-anchor", "middle"), ("font-size", "13"), ("font-weight", "900"), ("fill", "var(--dh-burst-ink)")),
                ], ("class", "dh-burst-inner")),
            ], ("class", "dh-burst"), ("data-slot", s.ToString(CultureInfo.InvariantCulture)), ("data-word", "BOING!"), ("hidden", "hidden")));
        }

        return nodes;
    }
}
