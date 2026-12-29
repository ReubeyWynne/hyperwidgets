using System.Globalization;
using Site.Docs;

namespace Site.Pages;

public sealed partial record LayoutLabPage(SiteOrigin Origin) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Layout lab | hyperwidgets";

    public override PageMetadata Metadata => MetadataFor(Origin, "/layout",
        "Interactive Flutter-style constraint layout, responsive grids, overlays and live LayoutException inspector.");

    public override bool? StreamSections => false;

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Link(new HomePage.Show(), Text("Overview")),
                    Text("/"),
                    Text("Layout lab"),
                ]).Class("site-breadcrumbs"),
                Headline("Layout lab"),
                Text("Inspect Hyper's constraint propagation interactively: flex ratios, gap hairlines, container-query Split and AutoGrid, Stack overlays, semantic RawTable and live LayoutException checks.",
                    style: TextStyle.Muted),
            ]),
            new LayoutLabRegion(),
        ]);

    [Route("GET /layout")]
    public sealed partial record Show
    {
        public static LayoutLabPage Handle(Show route, SiteOrigin origin) => new(origin);
    }
}

[Region("/regions/layout-lab")]
public sealed partial record LayoutLabRegion(
    string? Align = null,
    bool Hairlines = true,
    string? SplitBp = null,
    string? Probe = null) : Region
{
    private static readonly Signal<string> DummyFieldSignal = new("layoutProbeField");

    public override Key? Key => "layout-lab";

    protected override Widget Placeholder() => Text("Loading layout lab...", style: TextStyle.Muted);

    [Load]
    public async Task<Widget> Load(HttpContext http)
    {
        var alignment = Align switch
        {
            "center" => MainAxisAlignment.Center,
            "between" => MainAxisAlignment.SpaceBetween,
            "evenly" => MainAxisAlignment.SpaceEvenly,
            _ => MainAxisAlignment.Start,
        };
        var activeAlign = Align is "center" or "between" or "evenly" ? Align : "start";
        var bp = SplitBp == "sm" ? Breakpoint.Sm : Breakpoint.Md;
        var activeBp = SplitBp == "sm" ? "sm" : "md";
        var activeProbe = Probe is "positioned" or "textfield" ? Probe : "expanded";

        var probeResult = await RunProbeAsync(http, activeProbe);

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            FlexSection(alignment, activeAlign),
            ResponsiveSection(bp, activeBp),
            StackSection(),
            TableAndProseSection(),
            ProbeSection(activeProbe, probeResult),
        ]);
    }

    private Widget FlexSection(MainAxisAlignment alignment, string activeAlign)
    {
        var code = $$"""
            Row(
                mainAxisAlignment: MainAxisAlignment.{{alignment}},
                spacing: Space.Sm,
                hairlines: {{(Hairlines ? "true" : "false")}},
                children: [
                    Box("Item 1"), Box("Item 2"), Box("Item 3"),
                ]);

            Row(spacing: Space.Sm, hairlines: {{(Hairlines ? "true" : "false")}}, children: [
                Expanded(Box("flex: 1"), flex: 1),
                Expanded(Box("flex: 2"), flex: 2),
                Flexible(Box("Flexible shrink-fit")),
            ]);
            """;

        return Panel("Flex, alignment, hairlines and Expanded ratios",
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 14, children: [
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Text("Alignment:", style: TextStyle.Muted),
                    AlignButton("Start", "start", activeAlign),
                    AlignButton("Center", "center", activeAlign),
                    AlignButton("SpaceBetween", "between", activeAlign),
                    AlignButton("SpaceEvenly", "evenly", activeAlign),
                    Button(Hairlines ? "Hairlines: on" : "Hairlines: off",
                        onPressed: Actions.Refresh(this with { Hairlines = !Hairlines }),
                        variant: Hairlines ? ButtonVariant.Accent : ButtonVariant.Outline),
                ]),
                Container(
                    padding: EdgeInsets.All(Space.Sm),
                    color: Colors.SurfaceSubtle,
                    border: new BorderSide(Colors.Border),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                        Row(
                            mainAxisAlignment: alignment,
                            spacing: Space.Sm,
                            hairlines: Hairlines,
                            children: [
                                LabBox(Text("Item 1")),
                                LabBox(Text("Item 2")),
                                LabBox(Text("Item 3")),
                            ]),
                        Row(
                            spacing: Space.Sm,
                            hairlines: Hairlines,
                            children: [
                                Expanded(LabAccent(Text("Expanded (flex: 1)")), flex: 1),
                                Expanded(LabBox(Text("Expanded (flex: 2)")), flex: 2),
                                Flexible(LabBox(Text("Flexible"))),
                            ]),
                    ])),
                new CodeBlock(code, "csharp"),
            ]));
    }

    private Widget ResponsiveSection(Breakpoint bp, string activeBp) =>
        Panel("Container-query Split, AutoGrid, Wrap and horizontal Scroll",
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 14, children: [
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Text("Split breakpoint:", style: TextStyle.Muted),
                    Button("Breakpoint.Sm (480px)",
                        onPressed: Actions.Refresh(this with { SplitBp = "sm" }),
                        variant: activeBp == "sm" ? ButtonVariant.Primary : ButtonVariant.Outline),
                    Button("Breakpoint.Md (720px)",
                        onPressed: Actions.Refresh(this with { SplitBp = "md" }),
                        variant: activeBp == "md" ? ButtonVariant.Primary : ButtonVariant.Outline),
                ]),
                Split(bp,
                    primary: LabBox(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                        Text("Primary pane", style: TextStyle.Title),
                        Text($"Receives remaining width above {(activeBp == "sm" ? "480px" : "720px")} via container query.", style: TextStyle.Muted),
                    ])),
                    secondary: LabAccent(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                        Text("Secondary pane", style: TextStyle.Title),
                        Text("Fixed 14rem track.", style: TextStyle.Muted),
                    ])),
                    secondaryWidth: Length.Rem(14),
                    spacing: Space.Md),
                AutoGrid(Length.Rem(10), spacing: Space.Sm, runSpacing: Space.Sm, hairlines: Hairlines, children: [
                    GridTile("AutoGrid 1", "Min 10rem"),
                    GridTile("AutoGrid 2", "Subgrid / equal"),
                    GridTile("AutoGrid 3", "Gap hairlines"),
                    GridTile("AutoGrid 4", "No viewport media"),
                ]),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, balance: true, hairlines: Hairlines, children: [
                    LabBox(Text("Wrap + balance: true")),
                    LabBox(Text("Chip two")),
                    LabBox(Text("Chip three")),
                    LabBox(Text("Chip four")),
                    LabBox(Text("Chip five")),
                ]),
                Scroll(
                    Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
                        .. Enumerable.Range(1, 8).Select(n =>
                            LabBox(Tabular($"Horizontal scroll #{n}"))),
                    ]),
                    direction: Axis.Horizontal),
            ]));

    private static Widget GridTile(string title, string note) =>
        LabBox(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 2, children: [
            Text(title, style: TextStyle.Title),
            Text(note, style: TextStyle.Muted),
        ]));

    private static Widget StackSection() =>
        Panel("Stack, Positioned and inline Svg",
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Text("Stack overlays Positioned children over a shared CSS grid cell. Badges below render over an inline Svg diagram.", style: TextStyle.Muted),
                SizedBox(
                    height: 156,
                    child: Container(
                        color: Colors.SurfaceSubtle,
                        border: new BorderSide(Colors.Border),
                        child: Stack(fit: StackFit.Expand, children: [
                            Center(Svg(240, 110, [
                                SvgNode.Rect(4, 4, 232, 102, ("rx", "3"), ("fill", "none"), ("stroke", "currentColor"), ("stroke-opacity", "0.35")),
                                SvgNode.Line(4, 55, 236, 55, ("stroke", "currentColor"), ("stroke-opacity", "0.28"), ("stroke-dasharray", "4 4")),
                                SvgNode.Line(120, 4, 120, 106, ("stroke", "currentColor"), ("stroke-opacity", "0.28"), ("stroke-dasharray", "4 4")),
                                SvgNode.Circle(120, 55, 18, ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.5")),
                            ], viewBox: "0 0 240 110")),
                            Positioned(LabBadge(Text("top: 10, left: 10")), top: 10, left: 10),
                            Positioned(LabBadge(Text("top: 10, right: 10")), top: 10, right: 10),
                            Widgets.Align(Alignment.Center, LabBadge(Text("Align.Center"))),
                            Positioned(LabBadge(Text("bottom: 10, right: 10")), bottom: 10, right: 10),
                        ]))),
            ]));

    private static Widget TableAndProseSection() =>
        Panel("Semantic RawTable and RichText",
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                RichText([
                    Span("Mix "),
                    Strong("bold emphasis"),
                    Span(", "),
                    Em("italics"),
                    Span(", "),
                    Code("inline code"),
                    Span(" and "),
                    InlineLink(new DocPage.Show("layout"), "documented links"),
                    Span(" in one paragraph."),
                ]),
                Scroll(
                    RawTable(
                        headers: [Text("Primitive"), Text("Element"), Text("Constraint rule")],
                        rows: [
                            [CodeCell("Row / Column"), CodeCell("div"), Text("Loose main axis; Column stretch uses CSS; Row stretch needs bounded height")],
                            [CodeCell("Expanded"), Text("Forwarding (no DOM node)"), Text("Direct child of bounded Row or Column")],
                            [CodeCell("Positioned"), Text("Any child"), Text("Direct child of Stack")],
                        ],
                        caption: "Core Hyper primitives emit semantic HTML5 without kit styles.")
                    .Class("site-doc-table"),
                    direction: Axis.Horizontal).Class("site-table-scroll"),
            ]));

    private static Widget CodeCell(string code) => Mono(code);

    private Widget ProbeSection(string activeProbe, (string Reason, string WidgetPath, string BadCode, string GoodCode) result) =>
        Panel("Live LayoutException guard",
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Text("Select an invalid tree to execute it inside try/catch (LayoutException) on the server and inspect its live diagnostic path.",
                    style: TextStyle.Muted),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    ProbeButton("Expanded in unbounded Column", "expanded", activeProbe),
                    ProbeButton("Positioned outside Stack", "positioned", activeProbe),
                    ProbeButton("TextField directly in Row", "textfield", activeProbe),
                ]),
                LabError(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                    StatusDot(Status.Danger, "LayoutException caught on server"),
                    Text(result.Reason),
                    Label("Widget path"),
                    Mono(result.WidgetPath),
                ])),
                Split(Breakpoint.Md,
                    primary: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
                        Label("Throws LayoutException"),
                        new CodeBlock(result.BadCode, "csharp"),
                    ]),
                    secondary: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
                        Label("Valid fix"),
                        new CodeBlock(result.GoodCode, "csharp"),
                    ]),
                    secondaryWidth: Length.Percent(50),
                    spacing: Space.Md),
            ]));

    private static Widget LabBox(Widget child) => Container(
        child: child,
        padding: EdgeInsets.Symmetric(horizontal: 12, vertical: 8),
        border: new BorderSide(Colors.BorderStrong),
        radius: CoreTokens.RadiusMd,
        color: Colors.Surface);

    private static Widget LabAccent(Widget child) => Container(
        child: child,
        padding: EdgeInsets.Symmetric(horizontal: 12, vertical: 8),
        border: new BorderSide(Colors.Accent),
        radius: CoreTokens.RadiusMd,
        color: Colors.AccentSoft);

    private static Widget LabBadge(Widget child) => Container(
        child: child,
        padding: EdgeInsets.Symmetric(horizontal: 10, vertical: 4),
        border: new BorderSide(Colors.BorderStrong),
        radius: CoreTokens.RadiusSm,
        color: Colors.Surface).Class("site-lab-badge");

    private static Widget LabError(Widget child) => Container(
        child: child,
        padding: EdgeInsets.Symmetric(horizontal: 14, vertical: 12),
        border: new BorderSide(Colors.Danger),
        radius: CoreTokens.RadiusMd,
        color: Colors.SurfaceSubtle);

    private Widget AlignButton(string label, string key, string active) =>
        Button(label,
            onPressed: Actions.Refresh(this with { Align = key }),
            variant: key == active ? ButtonVariant.Primary : ButtonVariant.Outline);

    private Widget ProbeButton(string label, string key, string active) =>
        Button(label,
            onPressed: Actions.Refresh(this with { Probe = key }),
            variant: key == active ? ButtonVariant.Primary : ButtonVariant.Outline);

    private static async Task<(string Reason, string WidgetPath, string BadCode, string GoodCode)> RunProbeAsync(HttpContext http, string probe)
    {
        var (bad, badCode, goodCode) = probe switch
        {
            "positioned" => (
                Column(children: [Positioned(Text("Overlay"), top: 8, left: 8)]),
                """
                Column(children: [
                    Positioned(Text("Overlay"), top: 8, left: 8),
                ])
                """,
                """
                SizedBox(height: 120, child: Stack(children: [
                    Positioned(Text("Overlay"), top: 8, left: 8),
                ]))
                """),
            "textfield" => (
                Row(children: [TextField(DummyFieldSignal, placeholder: "Name")]),
                """
                Row(children: [
                    TextField(NameSignal, placeholder: "Name"),
                ])
                """,
                """
                Row(children: [
                    Expanded(TextField(NameSignal, placeholder: "Name")),
                ])
                """),
            _ => (
                Scroll(Column(children: [Expanded(Text("Body"))])),
                """
                Scroll(Column(children: [
                    Expanded(Text("Body")),
                ]))
                """,
                """
                SizedBox(height: 240, child: Column(children: [
                    Expanded(Scroll(Text("Body"))),
                ]))
                """),
        };

        var probeHttp = new DefaultHttpContext { RequestServices = http.RequestServices };
        probeHttp.Response.Body = Stream.Null;
        try
        {
            await Patch.Widgets(bad with { Key = "layout-probe" }).ExecuteAsync(probeHttp);
            return ("Unexpectedly succeeded.", "(none)", badCode, goodCode);
        }
        catch (LayoutException ex)
        {
            return (ex.Reason, ex.WidgetPath, badCode, goodCode);
        }
    }
}

