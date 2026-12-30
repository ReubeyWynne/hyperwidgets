using System.Globalization;
using DropHouse;
using static Site.Pages.DropHousePalette;

namespace Site.Pages;

public static partial class DropHouseScene
{
    public static readonly CoordinateSpace FloorSpace = new(TowerConstants.FloorWidth, TowerConstants.FloorHeight);

    private static readonly ColorToken[] RoomWallColors = [Room0, Room1, Room2, Room3];

    private static readonly (ColorToken Base, ColorToken Stripe)[] MarblePalette =
    [
        (MarbleRed, MarbleRedStripe),
        (MarbleBlue, MarbleBlueStripe),
        (MarbleGreen, MarbleGreenStripe),
        (MarbleAmber, MarbleAmberStripe),
        (MarblePurple, MarblePurpleStripe),
        (MarblePink, MarblePinkStripe),
        (MarbleTeal, MarbleTealStripe),
        (MarbleCoal, MarbleGold),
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
                        Call(new DropHousePage.PokePart(floor.Id, p.Id)))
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
                            OwnerTag(floor, isOwner),
                            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                                .. (floor.JamStreak > 0
                                    ? new[] { Text($"Jams {floor.JamStreak}").Styled(DropHouseLook.JamChip) }
                                    : Array.Empty<Widget>()),
                                .. (canClaimJammed
                                    ? new[]
                                    {
                                        RawButton(Text("Fix floor", style: new TextStyle(Size: Length.Rem(.8125), Weight: FontWeight.Bold)),
                                            Call(new DropHousePage.ClaimJammed(floor.Id))).Class("dh-fix-btn"),
                                    }
                                    : Array.Empty<Widget>()),
                            ]),
                        ]).Styled(DropHouseLook.FloorHeader),
                        FloorSpace.Scene(svgNodes, overlays)
                            .Styled(DropHouseLook.FloorScene)
                            .Attr("data-dh-scene", "1")
                            .Attr("role", "img")
                            .Attr("aria-label", $"Floor {floor.Index + 1} built by {floor.OwnerLabel}, {floor.Parts.Length} parts"),
                    ])).Styled(DropHouseLook.FloorFrame),
                .. (isOwner ? new[] { ScrapBox(floor, visitorId) } : Array.Empty<Widget>()),
            ]),
            key: FloorKey(floor.Id))
            .Styled(DropHouseLook.Floor)
            .Attr("data-dh-floor", floor.Id.ToString(CultureInfo.InvariantCulture))
            .Attr("data-dh-index", floor.Index.ToString(CultureInfo.InvariantCulture))
            .Attr("data-dh-mine", isOwner ? "1" : "0");
    }

    // The marbles and the bursts are the same on every floor, so they are encoded once and copied into each render.
    private static readonly SvgNode MarbleSlots = BuildMarbleSlots();
    private static readonly SvgNode Bursts = BuildBursts();

    private static SvgNode BuildMarbleSlots()
    {
        var slots = new List<SvgNode>();
        for (var s = 0; s < MarblePalette.Length; s++)
        {
            var (baseFill, stripeFill) = MarblePalette[s];
            slots.Add(SvgNode.Group([
                SvgNode.Circle(0, 0, TowerConstants.MarbleRadius, new Stroke(Ink, 2.4), baseFill),
                SvgNode.Path("M-8 -1 Q0 -6 8 -1 Q4 5 -4 4 Z", ("fill", K(stripeFill))),
                SvgNode.Circle(0, 0, TowerConstants.MarbleRadius, ("fill", "none"), ("stroke", K(Ink)), ("stroke-width", "2.4")),
                SvgNode.Circle(-3, -3.5, 2.4, ("fill", K(Glint)), ("opacity", "0.85")),
            ], ("class", "dh-m-slot"), ("data-slot", s.ToString(CultureInfo.InvariantCulture)), ("hidden", "hidden")));
        }
        return SvgNode.Freeze(slots);
    }

    private static SvgNode BuildBursts()
    {
        var slots = new List<SvgNode>();
        for (var s = 0; s < BurstSlots; s++)
        {
            // The outer group is where a script puts the burst. The inner group plays the pop, so the two transforms never meet.
            slots.Add(SvgNode.Group([
                SvgNode.Group([
                    SvgNode.Polygon(
                    [
                        (-38, -14), (-20, -10), (-14, -24), (-2, -12), (14, -22),
                        (18, -10), (38, -14), (24, 0), (36, 12), (16, 10),
                        (8, 22), (-4, 11), (-20, 20), (-22, 9), (-40, 12), (-26, -1),
                    ], new Stroke(Ink, 2.6, StrokeCap.Butt, StrokeJoin.Round), BurstBg),
                    .. HitWord.All.Select(BurstWordText),
                ], ("data-dh-pop", "1")).PlaysWhile(DropHouseMotion.Pop, TimeSpan.FromMilliseconds(580), Curve.EaseOut),
            ], ("class", "dh-burst"), ("data-dh-burst", s.ToString(CultureInfo.InvariantCulture)), ("hidden", "hidden")));
        }
        return SvgNode.Freeze(slots);
    }

    private static SvgNode BurstWordText(string word)
    {
        var (size, fill) = word switch
        {
            HitWord.Fwoosh => (10.5, Ink),
            HitWord.Jammed => (11, Red),
            HitWord.Tired => (12, Red),
            HitWord.Goal => (13, BurstInk),
            HitWord.Ding => (13, Ink),
            _ => (12, Ink),
        };
        return SvgNode.Text(0, 5, word,
            ("data-dh-word", word), ("display", "none"), ("text-anchor", "middle"),
            ("font-size", size.ToString(CultureInfo.InvariantCulture)), ("font-weight", "900"), ("fill", K(fill)));
    }

    private static Widget OwnerTag(Floor floor, bool isOwner)
    {
        var tag = Text(isOwner
                ? $"Floor {floor.Index + 1} · {floor.OwnerLabel} (yours)"
                : $"Floor {floor.Index + 1} · {floor.OwnerLabel}")
            .Styled(DropHouseLook.TapeTag);
        return isOwner ? tag.Class("dh-mine") : tag;
    }

    private static List<SvgNode> BuildFloorSvgNodes(Floor floor, long nowMs, bool isOwner, ColorToken roomBg, bool isLast)
    {
        var nodes = new List<SvgNode>();
        // Bit 1 lights the bell and bit 2 opens the trapdoor, both from one signal for the floor.
        var bypass = DropHouseState.Floor(floor.Id);
        var w = TowerConstants.FloorWidth;
        var h = TowerConstants.FloorHeight;
        var wall = TowerConstants.WallThickness;
        var halfChute = TowerConstants.ChuteWidth * 0.5;

        nodes.Add(SvgNode.Rect(0, 0, w, h, ("fill", K(roomBg))));
        nodes.Add(SvgNode.Path(
            "M48 70 H62 M55 63 V77 M328 70 H342 M335 63 V77 M188 134 H202 M195 127 V141 M48 205 H62 M55 198 V212 M328 205 H342 M335 198 V212",
            ("stroke", K(GridCross)), ("stroke-width", "1.4"), ("stroke-linecap", "round"), ("opacity", "0.75")));

        nodes.Add(SvgNode.Rect(wall, wall, 6, h - wall * 2, ("fill", K(Ink)), ("opacity", "0.08")));
        nodes.Add(SvgNode.Rect(w - wall - 6, wall, 6, h - wall * 2, ("fill", K(Ink)), ("opacity", "0.08")));

        nodes.Add(SvgNode.Path(
            $"M{N(floor.ExitX)} {N(h - 38)} L{N(floor.ExitX)} {N(h - 19)} M{N(floor.ExitX - 6)} {N(h - 25)} L{N(floor.ExitX)} {N(h - 19)} L{N(floor.ExitX + 6)} {N(h - 25)}",
            ("fill", "none"), ("stroke", K(GridCross)), ("stroke-width", "2.2"), ("stroke-linecap", "round"), ("stroke-linejoin", "round"), ("opacity", "0.7")));

        nodes.Add(SvgNode.Rect(0, 0, wall, h, new Stroke(Ink, 2.4), Wood));
        nodes.Add(SvgNode.Rect(w - wall, 0, wall, h, new Stroke(Ink, 2.4), Wood));

        var entryL = floor.EntryX - halfChute;
        var entryR = floor.EntryX + halfChute;
        nodes.Add(SvgNode.Rect(0, 0, entryL, wall, new Stroke(Ink, 2.4), Wood));
        nodes.Add(SvgNode.Rect(entryR, 0, w - entryR, wall, new Stroke(Ink, 2.4), Wood));
        nodes.Add(SvgNode.Rect(entryL - 4, 0, 8, wall + 8, new Stroke(Ink, 2.2), Yellow, radius: 2));
        nodes.Add(SvgNode.Rect(entryR - 4, 0, 8, wall + 8, new Stroke(Ink, 2.2), Yellow, radius: 2));

        var exitL = floor.ExitX - halfChute;
        var exitR = floor.ExitX + halfChute;
        nodes.Add(SvgNode.Group([
            SvgNode.Rect(0, h - wall, exitL, wall, new Stroke(Ink, 2.4), WoodDark),
            SvgNode.Rect(exitR, h - wall, w - exitR, wall, new Stroke(Ink, 2.4), WoodDark),
        ], ("class", "dh-floor-slab-solid"))
            .Styled(DropHouseLook.FloorSlab)
            .ClassWhen("dh-on", () => (bypass.Value & 2) != 0));
        nodes.Add(SvgNode.Line(wall, h - wall + 2, w - wall, h - wall + 2,
            ("class", "dh-trapdoor"), ("stroke", K(Red)), ("stroke-width", "3.2"), ("stroke-dasharray", "8 6"))
            .Styled(DropHouseLook.Trapdoor)
            .ClassWhen("dh-on", () => (bypass.Value & 2) != 0));

        if (isLast)
        {
            nodes.Add(SvgNode.Rect(exitL - 2, h - 22, halfChute * 2 + 4, 16,
                ("rx", "3"), ("fill", K(Yellow)), ("stroke", K(Ink)), ("stroke-width", "2")));
            nodes.Add(SvgNode.Text(floor.ExitX, h - 10, "GOAL",
                ("text-anchor", "middle"), ("font-size", "10"), ("font-weight", "900"), ("fill", K(OnYellow))));
        }

        nodes.Add(SvgNode.Group([
            SvgNode.Group([
                SvgNode.Line(-20, -14, -27, -20, new Stroke(Ink, 2.4, StrokeCap.Round)),
                SvgNode.Line(20, -14, 27, -20, new Stroke(Ink, 2.4, StrokeCap.Round)),
                SvgNode.Line(-24, 0, -32, 0, new Stroke(Ink, 2.4, StrokeCap.Round)),
                SvgNode.Line(24, 0, 32, 0, new Stroke(Ink, 2.4, StrokeCap.Round)),
                SvgNode.Line(0, -24, 0, -31, new Stroke(Ink, 2.4, StrokeCap.Round)),
            ], ("class", "dh-bell-rays"))
                .Styled(DropHouseLook.BellRays)
                .ClassWhen("dh-on", () => (bypass.Value & 1) != 0),
            SvgNode.Path("M-12 10 Q-14 -12 2 -14 Q16 -12 18 10 Z", ("fill", K(Ink)), ("opacity", "0.18")),
            SvgNode.Rect(-4, -20, 8, 7, new Stroke(Ink, 2.2), WoodDark, radius: 2),
            SvgNode.Path("M-16 10 C-15 -10 -7 -16 0 -16 C7 -16 15 -10 16 10 L18 13 L-18 13 Z",
                ("class", "dh-bell-dome"), ("fill", K(Yellow)), ("stroke", K(Ink)), ("stroke-width", "2.6"), ("stroke-linejoin", "round"))
                .Styled(DropHouseLook.BellDome)
                .ClassWhen("dh-on", () => (bypass.Value & 1) != 0),
            SvgNode.Path("M-8 -5 C-7 -10 -3 -12 0 -12", ("fill", "none"), ("stroke", K(WoodHighlight)), ("stroke-width", "2.4"), ("stroke-linecap", "round")),
            SvgNode.Circle(0, 15, 4.2, new Stroke(Ink, 2.2), WoodDark),
        ], ("class", "dh-bell"), ("transform", $"translate({N(floor.BellX)} {N(floor.BellY)})")));

        foreach (var part in floor.Parts)
            nodes.Add(BuildPartNode(floor.Id, part, isOwner, nowMs));

        nodes.Add(MarbleSlots);
        nodes.Add(Bursts);

        return nodes;
    }
}
