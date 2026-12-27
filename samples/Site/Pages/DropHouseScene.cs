using System.Globalization;
using System.Text;
using DropHouse;

namespace Site.Pages;

public static partial class DropHouseScene
{
    public const string HouseId = "dh-house";
    public const string FloorsKey = "dh-floors";
    public const string FrameKey = "dh-frame";
    public const string CreditsKey = "dh-credits";
    public const string CtaKey = "dh-cta";

    public static readonly CoordinateSpace FloorSpace = new(TowerConstants.FloorWidth, TowerConstants.FloorHeight);

    public static readonly Signal<bool> Muted = new("_dhMuted");
    public static readonly Signal<bool> Following = new("_dhFollow");
    public static readonly Signal<string> HandleDraft = new("dhHandle");
    // Without leading underscore so Datastar sends them to RotateSelected / DeleteSelected routes.
    public static readonly Signal<int> SelectedFloor = new("dhSelFloor");
    public static readonly Signal<int> SelectedPart = new("dhSelPart");

    private const string Ink = "#1a1612";

    private static readonly string[] RoomWallColors =
    [
        "#fbf4e4",
        "#e9f1e4",
        "#faf0d2",
        "#e6eff4",
    ];

    private static string N(double value) =>
        Math.Round(value, 1).ToString(CultureInfo.InvariantCulture);

    public static Key FloorKey(int floorId) => $"dh-floor-{floorId}";

    public static string SerializeFrame(TowerSnapshot snap)
    {
        var sb = new StringBuilder(256);
        sb.Append("M:");
        for (var i = 0; i < snap.Marbles.Length; i++)
        {
            var m = snap.Marbles[i];
            if (i > 0) sb.Append(';');
            sb.Append(m.Id).Append(',')
              .Append(m.FloorIndex).Append(',')
              .Append(N(m.X)).Append(',')
              .Append(N(m.Y)).Append(',')
              .Append(N(m.Vx)).Append(',')
              .Append(N(m.Vy)).Append(',')
              .Append(N(m.SpinDeg)).Append(',')
              .Append(m.StyleIndex);
        }

        sb.Append("|P:");
        var dragSet = new HashSet<(int, int)>();
        foreach (var d in snap.LiveDragOverrides)
            dragSet.Add((d.FloorId, d.PartId));

        var wrotePart = false;
        foreach (var f in snap.Floors)
        {
            foreach (var p in f.Parts)
            {
                var flags = 0;
                if (snap.NowMs < p.ActiveUntilMs) flags |= 1;
                if (snap.NowMs < p.TiredUntilMs) flags |= 2;
                if (dragSet.Contains((f.Id, p.Id))) flags |= 4;
                if (flags == 0) continue;
                if (wrotePart) sb.Append(';');
                wrotePart = true;
                sb.Append(f.Id).Append(',')
                  .Append(p.Id).Append(',')
                  .Append(flags).Append(',')
                  .Append(N(p.X)).Append(',')
                  .Append(N(p.Y)).Append(',')
                  .Append(N(p.AngleDeg));
            }
        }

        sb.Append("|B:");
        for (var i = 0; i < snap.Floors.Length; i++)
        {
            var f = snap.Floors[i];
            var lit = snap.NowMs < f.BellLitUntilMs ? 1 : 0;
            var bypass = snap.NowMs < f.BypassUntilMs ? 1 : 0;
            if (i > 0) sb.Append(';');
            sb.Append(f.Id).Append(':').Append(lit).Append(',').Append(bypass);
        }

        sb.Append("|H:");
        var startHit = Math.Max(0, snap.RecentHits.Length - 6);
        for (var i = startHit; i < snap.RecentHits.Length; i++)
        {
            var h = snap.RecentHits[i];
            if (i > startHit) sb.Append(';');
            sb.Append(h.Seq).Append(',')
              .Append(h.FloorIndex).Append(',')
              .Append(N(h.X)).Append(',')
              .Append(N(h.Y)).Append(',')
              .Append(h.Word).Append(',')
              .Append(h.Sfx).Append(',')
              .Append(h.PitchStep);
        }

        return sb.ToString();
    }

    public static Widget FrameNode(TowerSnapshot snap) =>
        Container(SizedBox(width: 0, height: 0), key: FrameKey)
            .Styled(DropHouseLook.ScreenReaderOnly)
            .AriaHidden()
            .Attr("data-dh-frame", SerializeFrame(snap));

    public static Widget HeaderBeam(TowerSnapshot snap, Floor? myFloor) =>
        Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, spacing: 6, children: [
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
                        Link(new ShowcasePage.Show(), Text("‹ Back"), navigation: LinkNavigation.Document)
                            .Styled(DropHouseLook.BackLink).Snaps()
                            .Attr("aria-label", "Back to hyperwidgets Showcase"),
                        Heading(HeadingLevel.H1, "Drop House").Styled(DropHouseLook.Title),
                    ]),
                    RawButton(
                        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 5, children: [
                            SoundIcon(),
                            Text(() => Muted.Value ? "Muted" : "Sound"),
                        ]),
                        Js(() => Muted.Value = !Muted.Value))
                        .Styled(DropHouseLook.WoodBtn).Snaps()
                        .ClassWhen("dh-on", () => !Muted.Value)
                        .AttrFrom("aria-pressed", () => Muted.Value ? "false" : "true")
                        .Attr("aria-label", "Toggle sound effects"),
                ]),
                Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: CrossAxisAlignment.Center, alignment: MainAxisAlignment.SpaceBetween, children: [
                    StatsCluster(snap),
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                        RawButton(
                            Text(() => Following.Value ? "Stop follow" : "Follow"),
                            Js(() => Following.Value = !Following.Value))
                            .Styled(DropHouseLook.WoodBtn).Snaps()
                            .ClassWhen("dh-on", () => Following.Value)
                            .AttrFrom("aria-pressed", () => Following.Value ? "true" : "false"),
                        .. (myFloor is { } mine
                            ? new[]
                            {
                                Link($"#{FloorKey(mine.Id).Value}", Text("My floor"))
                                    .Styled(DropHouseLook.WoodBtn).Snaps(),
                            }
                            : Array.Empty<Widget>()),
                    ]),
                ]),
            ]),
            key: "dh-header")
            .Styled(DropHouseLook.Beam);

    private static Widget StatsCluster(TowerSnapshot snap) =>
        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 4, children: [
                Text(snap.Visitors.ToString("D6", CultureInfo.InvariantCulture), key: "dh-visitors"),
                Text("visits"),
            ]).Styled(DropHouseLook.Odometer).Attr("aria-label", $"Visitors: {snap.Visitors}"),
            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 4, children: [
                Text("Best"),
                Text((snap.BestRun?.Score ?? 0).ToString(CultureInfo.InvariantCulture), key: "dh-best"),
            ]).Styled(DropHouseLook.FlipStat),
        ]);

    private static Widget SoundIcon() =>
        Svg(16, 16, [
            SvgNode.Path("M2.5 6 L5.5 6 L9 3 L9 13 L5.5 10 L2.5 10 Z",
                ("fill", "currentColor"), ("stroke", Ink), ("stroke-width", "1.4"), ("stroke-linejoin", "round")),
            SvgNode.Group([
                SvgNode.Path("M11.3 5.5 Q13.4 8 11.3 10.5",
                    ("fill", "none"), ("stroke", Ink), ("stroke-width", "1.5"), ("stroke-linecap", "round")),
                SvgNode.Path("M13.2 3.8 Q15.9 8 13.2 12.2",
                    ("fill", "none"), ("stroke", Ink), ("stroke-width", "1.4"), ("stroke-linecap", "round")),
            ]).Styled(DropHouseLook.SoundWave).ClassWhen("dh-muted", () => Muted.Value).Eases(Eased.Opacity, 120.Ms()),
            SvgNode.Line(11, 5.2, 15, 10.8, ("stroke", "#b83223"), ("stroke-width", "2"), ("stroke-linecap", "round"))
                .Styled(DropHouseLook.SoundSlash).ClassWhen("dh-muted", () => Muted.Value).Eases(Eased.Opacity, 120.Ms()),
            SvgNode.Line(15, 5.2, 11, 10.8, ("stroke", "#b83223"), ("stroke-width", "2"), ("stroke-linecap", "round"))
                .Styled(DropHouseLook.SoundSlash).ClassWhen("dh-muted", () => Muted.Value).Eases(Eased.Opacity, 120.Ms()),
        ], viewBox: "0 0 16 16").AriaHidden();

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

    private static Widget ScrapBox(Floor floor, string visitorId)
    {
        var full = floor.Parts.Length >= TowerConstants.MaxPartsPerFloor;
        return Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                    Text("Drag parts above or tap to add:").Styled(DropHouseLook.ScrapTitle),
                    Text($"{floor.Parts.Length}/{TowerConstants.MaxPartsPerFloor} parts").Styled(DropHouseLook.PartsCount),
                ]),
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    PartAddButton(floor.Id, PartKind.Ramp, "Ramp", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Bumper, "Bumper", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Fan, "Fan", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Flipper, "Flipper", visitorId, full),
                ]).Styled(DropHouseLook.PartsGrid),
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                    Text("Selected part:").Styled(DropHouseLook.ScrapTitle),
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                        RawButton(
                            Text("−15°"),
                            Call(new DropHousePage.RotateSelected(visitorId, -15), SignalFilter.Only(SelectedFloor, SelectedPart)))
                            .Styled(DropHouseLook.WoodBtn).Snaps()
                            .Attr("aria-label", "Rotate selected part left 15 degrees"),
                        RawButton(
                            Text("+15°"),
                            Call(new DropHousePage.RotateSelected(visitorId, 15), SignalFilter.Only(SelectedFloor, SelectedPart)))
                            .Styled(DropHouseLook.WoodBtn).Snaps()
                            .Attr("aria-label", "Rotate selected part right 15 degrees"),
                        RawButton(
                            Text("Remove"),
                            Call(new DropHousePage.DeleteSelected(visitorId), SignalFilter.Only(SelectedFloor, SelectedPart)))
                            .Styled(DropHouseLook.WoodBtn, DropHouseLook.DangerBtn).Snaps(),
                    ]),
                ], key: "dh-sel-bar")
                    .Styled(DropHouseLook.SelBar)
                    .Show(() => SelectedPart.Value > 0 && SelectedFloor.Value == floor.Id),
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                    Text("Name").Styled(DropHouseLook.ScrapTitle),
                    Expanded(TextField(HandleDraft,
                        placeholder: floor.OwnerLabel.TrimStart('@'),
                        onSubmit: Call(new DropHousePage.SetHandle(visitorId), SignalFilter.Only(HandleDraft)))
                        .Styled(DropHouseLook.HandleInput)
                        .Attr("aria-label", "Builder name")
                        .Attr("maxlength", "14")),
                    RawButton(Text("Save"), Call(new DropHousePage.SetHandle(visitorId), SignalFilter.Only(HandleDraft)))
                        .Styled(DropHouseLook.WoodBtn).Snaps(),
                ]).Styled(DropHouseLook.HandleRow),
            ]))
            .Styled(DropHouseLook.ScrapBox);
    }

    private static Widget PartAddButton(int floorId, PartKind kind, string label, string visitorId, bool disabled) =>
        RawButton(
            Column(crossAxisAlignment: CrossAxisAlignment.Center, spacing: 2, children: [
                MiniPartIcon(kind),
                Text(label),
            ]),
            disabled ? null : Call(new DropHousePage.AddPart(floorId, kind, visitorId)))
            .Styled(DropHouseLook.PartBtn).Snaps()
            .Attr("aria-label", $"Add {label} to your floor");

    private static Widget MiniPartIcon(PartKind kind)
    {
        SvgNode[] shapes = kind switch
        {
            PartKind.Ramp =>
            [
                SvgNode.Line(4, 9, 24, 17, ("stroke", Ink), ("stroke-width", "6"), ("stroke-linecap", "round")),
                SvgNode.Line(4, 9, 24, 17, ("stroke", "#d99a4e"), ("stroke-width", "3.2"), ("stroke-linecap", "round")),
            ],
            PartKind.Bumper =>
            [
                SvgNode.Rect(10, 14, 8, 6, ("rx", "2"), ("fill", "#f4e7c8"), ("stroke", Ink), ("stroke-width", "2")),
                SvgNode.Path("M4 15 Q14 2 24 15 Z", ("fill", "#f4c438"), ("stroke", Ink), ("stroke-width", "2.2"), ("stroke-linejoin", "round")),
                SvgNode.Circle(10, 10, 1.5, ("fill", "#d94635")),
                SvgNode.Circle(17, 11, 1.4, ("fill", "#d94635")),
            ],
            PartKind.Fan =>
            [
                SvgNode.Circle(10, 11, 7, ("fill", "#3ca9b8"), ("stroke", Ink), ("stroke-width", "2.2")),
                SvgNode.Line(10, 6, 10, 16, ("stroke", Ink), ("stroke-width", "2"), ("stroke-linecap", "round")),
                SvgNode.Line(5, 11, 15, 11, ("stroke", Ink), ("stroke-width", "2"), ("stroke-linecap", "round")),
                SvgNode.Path("M19 8 L26 8 M20 12 L27 12", ("stroke", "#2697a8"), ("stroke-width", "2"), ("stroke-linecap", "round")),
            ],
            _ =>
            [
                SvgNode.Path("M4 14 L24 9 Q26 11 24 14 L5 18 Z", ("fill", "#b83223"), ("stroke", Ink), ("stroke-width", "2.1"), ("stroke-linejoin", "round")),
                SvgNode.Circle(7, 15.5, 2.2, ("fill", "#f4ebd4"), ("stroke", Ink), ("stroke-width", "1.6")),
            ],
        };
        return Svg(28, 22, shapes, viewBox: "0 0 28 22").AriaHidden();
    }

    public static Widget BottomCta(TowerSnapshot snap, string visitorId, bool ownsFloor) =>
        Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                .. (!ownsFloor
                    ? new[]
                    {
                        RawButton(
                            Text(snap.Floors.Length >= TowerConstants.MaxFloors
                                ? "Claim an open floor"
                                : $"Bolt on Floor {snap.Floors.Length + 1}"),
                            Call(new DropHousePage.ClaimFloor(visitorId)))
                            .Styled(DropHouseLook.CtaBtn).Snaps(),
                    }
                    : Array.Empty<Widget>()),
            ]),
            key: CtaKey);

    public static Widget CreditsWall(TowerSnapshot snap) =>
        Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Heading(HeadingLevel.H2, "Run credits").Styled(DropHouseLook.CreditsHeading),
                Text(snap.RunsCompleted == 0
                    ? "First marble is on its way down."
                    : $"{snap.RunsCompleted} runs finished across {snap.Floors.Length} floors.")
                    .Styled(DropHouseLook.CreditCast),
                .. (snap.LastRun is { } last ? new[] { CreditRow("Last run", last) } : Array.Empty<Widget>()),
                .. (snap.BestRun is { } best ? new[] { CreditRow("Best run", best) } : Array.Empty<Widget>()),
            ]),
            key: CreditsKey)
            .Styled(DropHouseLook.Credits);

    private static Widget CreditRow(string label, RunCredit run) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                Text(label),
                Text($"{run.Score} pts · {run.BellsHit} bells · {run.DurationMs / 1000.0:0.0}s"),
            ]),
            Text(run.Builders.Length == 0 ? "@guest" : string.Join(" → ", run.Builders))
                .Styled(DropHouseLook.CreditCast),
        ]).Styled(DropHouseLook.CreditRow);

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
            ("stroke", "#c7bea8"), ("stroke-width", "1.4"), ("stroke-linecap", "round"), ("opacity", "0.75")));

        nodes.Add(SvgNode.Rect(wall, wall, 6, h - wall * 2, ("fill", Ink), ("opacity", "0.08")));
        nodes.Add(SvgNode.Rect(w - wall - 6, wall, 6, h - wall * 2, ("fill", Ink), ("opacity", "0.08")));

        nodes.Add(SvgNode.Path(
            $"M{N(floor.ExitX)} {N(h - 38)} L{N(floor.ExitX)} {N(h - 19)} M{N(floor.ExitX - 6)} {N(h - 25)} L{N(floor.ExitX)} {N(h - 19)} L{N(floor.ExitX + 6)} {N(h - 25)}",
            ("fill", "none"), ("stroke", "#7d6f5d"), ("stroke-width", "2.2"), ("stroke-linecap", "round"), ("stroke-linejoin", "round"), ("opacity", "0.7")));

        nodes.Add(SvgNode.Rect(0, 0, wall, h, ("fill", "#c89456"), ("stroke", Ink), ("stroke-width", "2.4")));
        nodes.Add(SvgNode.Rect(w - wall, 0, wall, h, ("fill", "#c89456"), ("stroke", Ink), ("stroke-width", "2.4")));

        var entryL = floor.EntryX - halfChute;
        var entryR = floor.EntryX + halfChute;
        nodes.Add(SvgNode.Rect(0, 0, entryL, wall, ("fill", "#c89456"), ("stroke", Ink), ("stroke-width", "2.4")));
        nodes.Add(SvgNode.Rect(entryR, 0, w - entryR, wall, ("fill", "#c89456"), ("stroke", Ink), ("stroke-width", "2.4")));
        nodes.Add(SvgNode.Rect(entryL - 4, 0, 8, wall + 8, ("rx", "2"), ("fill", "#e8b948"), ("stroke", Ink), ("stroke-width", "2.2")));
        nodes.Add(SvgNode.Rect(entryR - 4, 0, 8, wall + 8, ("rx", "2"), ("fill", "#e8b948"), ("stroke", Ink), ("stroke-width", "2.2")));

        var exitL = floor.ExitX - halfChute;
        var exitR = floor.ExitX + halfChute;
        nodes.Add(SvgNode.Group([
            SvgNode.Rect(0, h - wall, exitL, wall, ("fill", "#a67139"), ("stroke", Ink), ("stroke-width", "2.4")),
            SvgNode.Rect(exitR, h - wall, w - exitR, wall, ("fill", "#a67139"), ("stroke", Ink), ("stroke-width", "2.4")),
        ], ("class", "dh-floor-slab-solid")).Styled(DropHouseLook.FloorSlab));
        nodes.Add(SvgNode.Line(wall, h - wall + 2, w - wall, h - wall + 2,
            ("class", "dh-trapdoor"), ("stroke", "#b83223"), ("stroke-width", "3.2"), ("stroke-dasharray", "8 6"))
            .Styled(DropHouseLook.Trapdoor));

        if (isLast)
        {
            nodes.Add(SvgNode.Rect(exitL - 2, h - 22, halfChute * 2 + 4, 16,
                ("rx", "3"), ("fill", "#f4c438"), ("stroke", Ink), ("stroke-width", "2")));
            nodes.Add(SvgNode.Text(floor.ExitX, h - 10, "GOAL",
                ("text-anchor", "middle"), ("font-size", "10"), ("font-weight", "900"), ("fill", Ink)));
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
            SvgNode.Rect(-4, -20, 8, 7, ("rx", "2"), ("fill", "#8c5b28"), ("stroke", Ink), ("stroke-width", "2.2")),
            SvgNode.Path("M-16 10 C-15 -10 -7 -16 0 -16 C7 -16 15 -10 16 10 L18 13 L-18 13 Z",
                ("class", "dh-bell-dome"), ("fill", "#f2b938"), ("stroke", Ink), ("stroke-width", "2.6"), ("stroke-linejoin", "round")),
            SvgNode.Path("M-8 -5 C-7 -10 -3 -12 0 -12", ("fill", "none"), ("stroke", "#fff4bd"), ("stroke-width", "2.4"), ("stroke-linecap", "round")),
            SvgNode.Circle(0, 15, 4.2, ("fill", "#b87a1c"), ("stroke", Ink), ("stroke-width", "2.2")),
        ], ("class", bellLit ? "dh-bell dh-lit" : "dh-bell"), ("transform", $"translate({N(floor.BellX)} {N(floor.BellY)})")));

        foreach (var part in floor.Parts)
            nodes.Add(BuildPartNode(floor.Id, part, isOwner, nowMs));

        for (var s = 0; s < 4; s++)
        {
            nodes.Add(SvgNode.Group([
                SvgNode.Circle(0, 0, TowerConstants.MarbleRadius, ("class", "dh-m-base"), ("stroke", Ink), ("stroke-width", "2.4")),
                SvgNode.Path("M-8 -1 Q0 -6 8 -1 Q4 5 -4 4 Z", ("class", "dh-m-stripe")),
                SvgNode.Circle(0, 0, TowerConstants.MarbleRadius, ("fill", "none"), ("stroke", Ink), ("stroke-width", "2.4")),
                SvgNode.Circle(-3, -3.5, 2.4, ("fill", "#ffffff"), ("opacity", "0.85")),
            ], ("class", "dh-m-slot"), ("data-slot", s.ToString(CultureInfo.InvariantCulture)), ("data-style", "0"), ("hidden", "hidden")));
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
                    ], ("fill", "#ffe46b"), ("stroke", Ink), ("stroke-width", "2.6"), ("stroke-linejoin", "round")),
                    SvgNode.Text(0, 5, "BOING!", ("class", "dh-burst-word dh-w-boing"), ("text-anchor", "middle"), ("font-size", "12"), ("font-weight", "900"), ("fill", Ink)),
                    SvgNode.Text(0, 5, "KRONK!", ("class", "dh-burst-word dh-w-kronk"), ("text-anchor", "middle"), ("font-size", "12"), ("font-weight", "900"), ("fill", Ink)),
                    SvgNode.Text(0, 5, "FWOOSH!", ("class", "dh-burst-word dh-w-fwoosh"), ("text-anchor", "middle"), ("font-size", "10.5"), ("font-weight", "900"), ("fill", Ink)),
                    SvgNode.Text(0, 5, "DING!", ("class", "dh-burst-word dh-w-ding"), ("text-anchor", "middle"), ("font-size", "13"), ("font-weight", "900"), ("fill", Ink)),
                    SvgNode.Text(0, 5, "TIRED!", ("class", "dh-burst-word dh-w-tired"), ("text-anchor", "middle"), ("font-size", "12"), ("font-weight", "900"), ("fill", "#8d2216")),
                    SvgNode.Text(0, 5, "JAMMED!", ("class", "dh-burst-word dh-w-jammed"), ("text-anchor", "middle"), ("font-size", "11"), ("font-weight", "900"), ("fill", "#8d2216")),
                    SvgNode.Text(0, 5, "GOAL!", ("class", "dh-burst-word dh-w-goal"), ("text-anchor", "middle"), ("font-size", "13"), ("font-weight", "900"), ("fill", "#175e2c")),
                ]),
            ], ("class", "dh-burst"), ("data-slot", s.ToString(CultureInfo.InvariantCulture)), ("data-word", "BOING!"), ("hidden", "hidden")));
        }

        return nodes;
    }

    private static SvgNode BuildPartNode(int floorId, TowerPart part, bool isOwner, long nowMs)
    {
        var kindClass = part.Kind switch
        {
            PartKind.Ramp => "dh-part-ramp",
            PartKind.Bumper => "dh-part-bumper",
            PartKind.Fan => "dh-part-fan",
            _ => "dh-part-flipper",
        };
        var cls = $"dh-part {kindClass}";
        if (isOwner) cls += " dh-part-owned";
        if (nowMs < part.ActiveUntilMs) cls += " dh-active";
        if (nowMs < part.TiredUntilMs) cls += " dh-tired";

        var children = new List<SvgNode>();
        var half = part.Length * 0.5;
        double rotX = half + 16;
        double rotY = 0;

        switch (part.Kind)
        {
            case PartKind.Ramp:
                children.Add(SvgNode.Rect(-half - 5, -11, part.Length + 10, 22, ("rx", "8"),
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", "#145da0"), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing));
                children.Add(SvgNode.Rect(-half + 2, -3.5, part.Length, 12, ("rx", "5"), ("fill", Ink), ("opacity", "0.22")));
                children.Add(SvgNode.Rect(-half, -6, part.Length, 12, ("rx", "5"), ("fill", "#d99a4e"), ("stroke", Ink), ("stroke-width", "2.6")));
                children.Add(SvgNode.Line(-half + 8, -2.5, half - 8, -2.5, ("stroke", "#ecc07c"), ("stroke-width", "2"), ("stroke-linecap", "round")));
                children.Add(SvgNode.Line(-half + 14, 2.2, half - 18, 2.2, ("stroke", "#8c5b28"), ("stroke-width", "1.4"), ("stroke-linecap", "round")));
                children.Add(SvgNode.Circle(-half + 7, 0, 2.5, ("fill", "#f2c94c"), ("stroke", Ink), ("stroke-width", "1.5")));
                children.Add(SvgNode.Circle(half - 7, 0, 2.5, ("fill", "#f2c94c"), ("stroke", Ink), ("stroke-width", "1.5")));
                break;

            case PartKind.Bumper:
                rotX = 28;
                rotY = -24;
                children.Add(SvgNode.Circle(0, 0, TowerConstants.BumperRadius + 5,
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", "#145da0"), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing));
                children.Add(SvgNode.Group([
                    SvgNode.Circle(2, 3, TowerConstants.BumperRadius, ("fill", Ink), ("opacity", "0.18")),
                    SvgNode.Rect(-10, 4, 20, 14, ("rx", "5"), ("fill", "#f4e7c8"), ("stroke", Ink), ("stroke-width", "2.6")),
                    SvgNode.Path("M-22 6 C-22 -16 -10 -22 0 -22 C10 -22 22 -16 22 6 Q0 12 -22 6 Z",
                        ("class", "dh-bumper-cap"), ("fill", "#f4c438"), ("stroke", Ink), ("stroke-width", "2.8"), ("stroke-linejoin", "round")),
                    SvgNode.Circle(-11, -9, 3.6, ("fill", "#b83223"), ("stroke", Ink), ("stroke-width", "1.6")),
                    SvgNode.Circle(10, -10, 4.0, ("fill", "#b83223"), ("stroke", Ink), ("stroke-width", "1.6")),
                    SvgNode.Circle(0, -15, 2.6, ("fill", "#b83223"), ("stroke", Ink), ("stroke-width", "1.4")),
                    SvgNode.Group([
                        SvgNode.Circle(-6, -1, 2.4, ("fill", Ink)),
                        SvgNode.Circle(6, -1, 2.4, ("fill", Ink)),
                    ], ("class", "dh-eye-open")).Styled(DropHouseLook.EyeOpen),
                    SvgNode.Group([
                        SvgNode.Path("M-9 -1 L-3 -1 M3 -1 L9 -1", ("stroke", Ink), ("stroke-width", "2.3"), ("stroke-linecap", "round")),
                    ], ("class", "dh-eye-shut")).Styled(DropHouseLook.EyeShut),
                    SvgNode.Path("M-6 4 Q0 9 6 4", ("fill", "none"), ("stroke", Ink), ("stroke-width", "2.1"), ("stroke-linecap", "round")),
                    SvgNode.Group([
                        SvgNode.Path("M18 -14 Q23 -6 18 -3 Q13 -6 18 -14 Z", ("fill", "#5bc0eb"), ("stroke", Ink), ("stroke-width", "1.5")),
                        SvgNode.Path("M-18 -12 Q-22 -5 -18 -2 Q-14 -5 -18 -12 Z", ("fill", "#5bc0eb"), ("stroke", Ink), ("stroke-width", "1.5")),
                    ], ("class", "dh-bumper-sweat")).Styled(DropHouseLook.BumperSweat),
                ], ("class", "dh-bumper-body")));
                break;

            case PartKind.Fan:
                rotX = 28;
                rotY = -22;
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius + 6,
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", "#145da0"), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing));
                children.Add(SvgNode.Group([
                    SvgNode.Path("M22 -12 Q42 -18 64 -10 Q78 -6 92 -12", ("fill", "none"), ("stroke", "#2c8c9c"), ("stroke-width", "2.5"), ("stroke-linecap", "round")),
                    SvgNode.Path("M22 0 Q48 -4 74 0 Q96 4 114 0", ("fill", "none"), ("stroke", "#2c8c9c"), ("stroke-width", "2.8"), ("stroke-linecap", "round")),
                    SvgNode.Path("M22 12 Q42 18 66 11 Q82 7 96 13", ("fill", "none"), ("stroke", "#2c8c9c"), ("stroke-width", "2.5"), ("stroke-linecap", "round")),
                ]).Plays(DropHouseMotion.FanWind, 700.Ms(), Curve.EaseInOut));
                children.Add(SvgNode.Circle(2, 3, TowerConstants.FanRadius, ("fill", Ink), ("opacity", "0.2")));
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius, ("fill", "#3ca9b8"), ("stroke", Ink), ("stroke-width", "2.6")));
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius - 4, ("fill", "#8adce6"), ("stroke", Ink), ("stroke-width", "1.6")));
                children.Add(SvgNode.Group([
                    SvgNode.Path("M0 0 C-5 -6 -3 -12 2 -11 C6 -10 5 -4 0 0 Z", ("fill", "#1d5d66"), ("stroke", Ink), ("stroke-width", "1.5")),
                    SvgNode.Path("M0 0 C6 -5 12 -3 11 2 C10 6 4 5 0 0 Z", ("fill", "#1d5d66"), ("stroke", Ink), ("stroke-width", "1.5")),
                    SvgNode.Path("M0 0 C5 6 3 12 -2 11 C-6 10 -5 4 0 0 Z", ("fill", "#1d5d66"), ("stroke", Ink), ("stroke-width", "1.5")),
                    SvgNode.Path("M0 0 C-6 5 -12 3 -11 -2 C-10 -6 -4 -5 0 0 Z", ("fill", "#1d5d66"), ("stroke", Ink), ("stroke-width", "1.5")),
                ]).Plays(DropHouseMotion.FanSpin, 950.Ms()));
                children.Add(SvgNode.Circle(0, 0, 5.5, ("fill", "#f4ebd4"), ("stroke", Ink), ("stroke-width", "1.8")));
                children.Add(SvgNode.Circle(-1.8, -0.8, 1.3, ("fill", Ink)));
                children.Add(SvgNode.Circle(1.8, -0.8, 1.3, ("fill", Ink)));
                break;

            case PartKind.Flipper:
                rotX = half + 14;
                rotY = 0;
                children.Add(SvgNode.Rect(-half - 5, -12, part.Length + 10, 24, ("rx", "10"),
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", "#145da0"), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing));
                children.Add(SvgNode.Path("M-12 7 L-6 14 L0 8 L6 15 L12 8", ("fill", "none"), ("stroke", "#4f5659"), ("stroke-width", "2.6"), ("stroke-linecap", "round"), ("stroke-linejoin", "round")));
                children.Add(SvgNode.Group([
                    SvgNode.Path($"M{-half} -7 L{half} -4 Q{half + 6} 0 {half} 4 L{-half} 7 Q{-half - 6} 0 {-half} -7 Z",
                        ("fill", "#b83223"), ("stroke", Ink), ("stroke-width", "2.6"), ("stroke-linejoin", "round")),
                    SvgNode.Line(-half + 12, -2, half - 8, -1, ("stroke", "#ff9b8e"), ("stroke-width", "2"), ("stroke-linecap", "round")),
                    SvgNode.Circle(-24, 0, 4.8, ("fill", "#f4ebd4"), ("stroke", Ink), ("stroke-width", "2.2")),
                    SvgNode.Circle(-24, 0, 1.8, ("fill", Ink)),
                ], ("class", "dh-flipper-arm")));
                break;
        }

        if (isOwner)
        {
            children.Add(SvgNode.Group([
                SvgNode.Line(rotX - 10, rotY, rotX, rotY, ("stroke", Ink), ("stroke-width", "1.6"), ("stroke-dasharray", "3 2")),
                SvgNode.Circle(rotX, rotY, 9.5, ("fill", "#f4c438"), ("stroke", Ink), ("stroke-width", "2.2")),
                SvgNode.Path($"M{N(rotX - 3.5)} {N(rotY)} A3.5 3.5 0 1 1 {N(rotX + 1.5)} {N(rotY + 3)}",
                    ("fill", "none"), ("stroke", Ink), ("stroke-width", "1.8"), ("stroke-linecap", "round")),
            ], ("class", "dh-rot-handle")).Styled(DropHouseLook.RotHandle));
        }

        List<(string Name, string Value)> attrs =
        [
            ("class", cls),
            ("data-dh-floor", floorId.ToString(CultureInfo.InvariantCulture)),
            ("data-dh-part", part.Id.ToString(CultureInfo.InvariantCulture)),
            ("data-dh-kind", part.Kind.ToString()),
            ("transform", $"translate({N(part.X)} {N(part.Y)}) rotate({N(part.AngleDeg)})"),
        ];
        if (isOwner) attrs.Add(("tabindex", "0"));
        return SvgNode.Group(children, attrs.ToArray());
    }
}
