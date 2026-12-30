using System.Globalization;
using DropHouse;
using static Site.Pages.DropHousePalette;

namespace Site.Pages;

public static partial class DropHouseScene
{
    public const string HouseId = "dh-house";
    public const string FloorsKey = "dh-floors";
    public const string CreditsKey = "dh-credits";
    public const string CtaKey = "dh-cta";
    /// <summary>Bursts that one floor can show at once. The page script rotates through them.</summary>
    public const int BurstSlots = 3;

    public static readonly Signal<bool> Muted = new("_dhMuted");
    public static readonly Signal<bool> Following = new("_dhFollow");
    public static readonly Signal<string> ActiveTheme = new("_dhTheme");
    public static readonly Signal<string> HandleDraft = new("dhHandle");
    // Without leading underscore so Datastar sends them to RotateSelected / DeleteSelected routes.
    public static readonly Signal<int> SelectedFloor = new("dhSelFloor");
    public static readonly Signal<int> SelectedPart = new("dhSelPart");
    public static readonly DropHouseFrame FrameSignal = new();
    public static readonly DropHouseDrag DragSignal = new();

    private static string K(ColorToken token) => token.Color.Css;

    private static string N(double value) =>
        Math.Round(value, 1).ToString(CultureInfo.InvariantCulture);

    public static Key FloorKey(int floorId) => $"dh-floor-{floorId}";

    public static Widget HeaderBeam(TowerSnapshot snap, Floor? myFloor) =>
        Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, spacing: 6, children: [
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
                        Link(new ShowcasePage.Show(), Text("‹ Back"), navigation: LinkNavigation.Document)
                            .Class("scene-dh-back").Snaps()
                            .Attr("aria-label", "Back to hyperwidgets Showcase"),
                        Heading(HeadingLevel.H1, "Drop House").Class("scene-dh-title"),
                    ]),
                    RawButton(
                        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 5, children: [
                            SoundIcon(),
                            Text(() => Muted.Value ? "Muted" : "Sound"),
                        ]),
                        Js(() => Muted.Value = !Muted.Value))
                        .Class("scene-dh-wood-btn").Snaps()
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
                            .Class("scene-dh-wood-btn").Snaps()
                            .ClassWhen("dh-on", () => Following.Value)
                            .AttrFrom("aria-pressed", () => Following.Value ? "true" : "false"),
                        .. (myFloor is { } mine
                            ? new[]
                            {
                                Link($"#{FloorKey(mine.Id).Value}", Text("My floor"))
                                    .Class("scene-dh-wood-btn").Snaps(),
                            }
                            : Array.Empty<Widget>()),
                    ]),
                ]),
                ThemeStrip(),
            ]),
            key: "dh-header")
            .Class("scene-dh-beam");

    private static Widget ThemeStrip() =>
        Wrap(spacing: 4, runSpacing: 4, crossAxisAlignment: CrossAxisAlignment.Center, children: [
            ThemeButton("scrapbook", "Scrapbook", Js(() => ActiveTheme.Value = "scrapbook")),
            ThemeButton("blueprint", "Blueprint", Js(() => ActiveTheme.Value = "blueprint")),
            ThemeButton("arcade", "Arcade", Js(() => ActiveTheme.Value = "arcade")),
            ThemeButton("greenhouse", "Greenhouse", Js(() => ActiveTheme.Value = "greenhouse")),
        ])
            .Attr("role", "group")
            .Attr("aria-label", "Theme");

    private static Widget ThemeButton(string id, string label, Expr action) =>
        RawButton(Text(label), action)
            .Class("scene-dh-theme-btn").Snaps()
            .ClassWhen("dh-on", () => ActiveTheme.Value == id)
            .AttrFrom("aria-pressed", () => ActiveTheme.Value == id ? "true" : "false");

    private static Widget StatsCluster(TowerSnapshot snap) =>
        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 4, children: [
                Text(snap.Visitors.ToString("D6", CultureInfo.InvariantCulture), key: "dh-visitors"),
                Text("visits"),
            ]).Class("scene-dh-odometer").Attr("aria-label", $"Visitors: {snap.Visitors}"),
            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 4, children: [
                Text("Best"),
                Text((snap.BestRun?.Score ?? 0).ToString(CultureInfo.InvariantCulture), key: "dh-best"),
            ]).Class("scene-dh-flip"),
        ]);

    private static Widget SoundIcon() =>
        Svg(16, 16, [
            SvgNode.Path("M2.5 6 L5.5 6 L9 3 L9 13 L5.5 10 L2.5 10 Z",
                ("fill", "currentColor"), ("stroke", K(Ink)), ("stroke-width", "1.4"), ("stroke-linejoin", "round")),
            SvgNode.Group([
                SvgNode.Path("M11.3 5.5 Q13.4 8 11.3 10.5",
                    ("fill", "none"), ("stroke", K(Ink)), ("stroke-width", "1.5"), ("stroke-linecap", "round")),
                SvgNode.Path("M13.2 3.8 Q15.9 8 13.2 12.2",
                    ("fill", "none"), ("stroke", K(Ink)), ("stroke-width", "1.4"), ("stroke-linecap", "round")),
            ], ("class", "dh-sound-wave")).ClassWhen("dh-muted", () => Muted.Value).Eases(Eased.Opacity, 120.Ms()),
            SvgNode.Line(11, 5.2, 15, 10.8,
                ("class", "dh-sound-slash"), ("stroke", K(Red)), ("stroke-width", "2"), ("stroke-linecap", "round"))
                .ClassWhen("dh-muted", () => Muted.Value).Eases(Eased.Opacity, 120.Ms()),
            SvgNode.Line(15, 5.2, 11, 10.8,
                ("class", "dh-sound-slash"), ("stroke", K(Red)), ("stroke-width", "2"), ("stroke-linecap", "round"))
                .ClassWhen("dh-muted", () => Muted.Value).Eases(Eased.Opacity, 120.Ms()),
        ], viewBox: "0 0 16 16").AriaHidden();

    private static Widget ScrapBox(Floor floor, string visitorId)
    {
        var full = floor.Parts.Length >= TowerConstants.MaxPartsPerFloor;
        return Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                    Text("Drag parts above or tap to add:").Class("scene-dh-scrap-title"),
                    Text($"{floor.Parts.Length}/{TowerConstants.MaxPartsPerFloor} parts").Class("scene-dh-parts-count"),
                ]),
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    PartAddButton(floor.Id, PartKind.Ramp, "Ramp", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Bumper, "Bumper", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Fan, "Fan", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Flipper, "Flipper", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Peg, "Peg", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Springboard, "Spring", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Conveyor, "Belt", visitorId, full),
                    PartAddButton(floor.Id, PartKind.Magnet, "Magnet", visitorId, full),
                ]).Class("scene-dh-parts-grid"),
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                    Text("Selected part:").Class("scene-dh-scrap-title"),
                    Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                        RawButton(
                            Text("−15°"),
                            Call(new DropHousePage.RotateSelected(-15), SignalFilter.Only(SelectedFloor, SelectedPart)))
                            .Class("scene-dh-wood-btn").Snaps()
                            .Attr("aria-label", "Rotate selected part left 15 degrees"),
                        RawButton(
                            Text("+15°"),
                            Call(new DropHousePage.RotateSelected(15), SignalFilter.Only(SelectedFloor, SelectedPart)))
                            .Class("scene-dh-wood-btn").Snaps()
                            .Attr("aria-label", "Rotate selected part right 15 degrees"),
                        RawButton(
                            Text("Remove"),
                            Call(new DropHousePage.DeleteSelected(), SignalFilter.Only(SelectedFloor, SelectedPart)))
                            .Class("scene-dh-wood-btn scene-dh-danger-btn").Snaps(),
                    ]),
                ], key: "dh-sel-bar")
                    .Class("scene-dh-sel-bar")
                    .Show(() => SelectedPart.Value > 0 && SelectedFloor.Value == floor.Id),
                Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                    Text("Name").Class("scene-dh-scrap-title"),
                    Expanded(TextField(HandleDraft,
                        placeholder: floor.OwnerLabel.TrimStart('@'),
                        onSubmit: Call(new DropHousePage.SetHandle(), SignalFilter.Only(HandleDraft)))
                        .Class("scene-dh-handle-input")
                        .Attr("aria-label", "Builder name")
                        .Attr("maxlength", "14")),
                    RawButton(Text("Save"), Call(new DropHousePage.SetHandle(), SignalFilter.Only(HandleDraft)))
                        .Class("scene-dh-wood-btn").Snaps(),
                ]).Class("scene-dh-handle-row"),
            ]))
            .Class("scene-dh-scrapbox");
    }

    private static Widget PartAddButton(int floorId, PartKind kind, string label, string visitorId, bool disabled) =>
        RawButton(
            Column(crossAxisAlignment: CrossAxisAlignment.Center, spacing: 2, children: [
                MiniPartIcon(kind),
                Text(label),
            ]),
            disabled ? null : Call(new DropHousePage.AddPart(floorId, kind)))
            .Class("scene-dh-part-btn").Snaps()
            .Attr("aria-label", $"Add {label} to your floor");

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
                            Call(new DropHousePage.ClaimFloor()))
                            .Class("scene-dh-cta-btn").Snaps(),
                    }
                    : Array.Empty<Widget>()),
            ]),
            key: CtaKey);

    public static Widget CreditsWall(TowerSnapshot snap) =>
        Container(
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Heading(HeadingLevel.H2, "Run credits").Class("scene-dh-credits-heading"),
                Text(snap.RunsCompleted == 0
                    ? "First marble is on its way down."
                    : $"{snap.RunsCompleted} runs finished across {snap.Floors.Length} floors.")
                    .Class("scene-dh-credit-cast"),
                .. (snap.LastRun is { } last ? new[] { CreditRow("Last run", last) } : Array.Empty<Widget>()),
                .. (snap.BestRun is { } best ? new[] { CreditRow("Best run", best) } : Array.Empty<Widget>()),
            ]),
            key: CreditsKey)
            .Class("scene-dh-credits");

    private static Widget CreditRow(string label, RunCredit run) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                Text(label),
                Text($"{run.Score} pts · {run.BellsHit} bells · {run.DurationMs / 1000.0:0.0}s"),
            ]),
            Text(run.Builders.Length == 0 ? "@guest" : string.Join(" → ", run.Builders))
                .Class("scene-dh-credit-cast"),
        ]).Class("scene-dh-credit-row");
}
