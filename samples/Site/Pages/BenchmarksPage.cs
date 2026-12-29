using Site.Docs;

namespace Site.Pages;

public sealed partial record BenchmarksPage(SiteOrigin Origin) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Benchmarks | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/benchmarks",
        "Measured rendering throughput, allocations, Native AOT builds and 900-stream fan-out latency.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Link(new HomePage.Show(), Text("Overview")),
                    Text("/"),
                    Text("Benchmarks"),
                ]).Class("site-breadcrumbs"),
                Headline("Benchmarks"),
                Text("Measurements from the BenchmarkDotNet suite and the Skirmish HTTP/2 load harness, pinned to dedicated CPU cores in Release mode.",
                    style: TextStyle.Muted),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Link(new DocPage.Show("templates"), Text("Compiled templates guide")).Class("ui-btn ui-outline"),
                    Link(new DocPage.Show("hosting"), Text("Hosting and Native AOT")).Class("ui-btn ui-outline"),
                    Link("https://github.com/ReubeyWynne/hyperwidgets/tree/main/Benchmarks",
                        Text("BenchmarkDotNet suite on GitHub"),
                        navigation: LinkNavigation.Document).Class("ui-btn ui-ghost"),
                ]),
            ]),

            Panel("Rendering throughput (1 core server, 1 core wrk)",
                DataList(BenchmarkData.RenderMetrics, [
                    new DataColumn<RenderMetricRow>("Scenario", r => Text(r.Scenario)),
                    new DataColumn<RenderMetricRow>("Mode", r => Text(r.Mode)),
                    new DataColumn<RenderMetricRow>("Throughput", r => Tabular(r.Throughput)) { AlignEnd = true },
                    new DataColumn<RenderMetricRow>("Allocated", r => Tabular(r.Allocated)) { AlignEnd = true },
                    new DataColumn<RenderMetricRow>("Notes", r => Text(r.Notes, style: TextStyle.Muted)) { Width = ColumnWidth.Flex() },
                ], rowKey: r => "render-" + r.Mode.ToLowerInvariant().Replace(' ', '-'))),

            Panel("Live HTTP/2 fan-out (Skirmish)",
                DataList(BenchmarkData.FanOutMetrics, [
                    new DataColumn<FanOutMetricRow>("Approach", r => Text(r.Architecture)) { Width = ColumnWidth.Flex() },
                    new DataColumn<FanOutMetricRow>("Streams", r => Tabular(r.Streams)),
                    new DataColumn<FanOutMetricRow>("Memory", r => Tabular(r.Memory)) { AlignEnd = true },
                    new DataColumn<FanOutMetricRow>("CPU", r => Tabular(r.Cpu)) { AlignEnd = true },
                    new DataColumn<FanOutMetricRow>("p95 latency", r => Tabular(r.P95Latency)) { AlignEnd = true },
                ], rowKey: r => "fanout-" + (r.Architecture.StartsWith("Stateless") ? "stateless" : "diff"))),

            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Heading(HeadingLevel.H2, "Reproducing locally", style: TextStyle.Headline).Class("ui-heading"),
                Text("Pin the server and load generator to separate cores and compare results only within a single run.", style: TextStyle.Muted),
                new CodeBlock("""
                    cd Benchmarks && dotnet run -c Release -- --filter '*'
                    cd samples/Skirmish && dotnet publish -c Release -r linux-x64 -p:PublishAot=true
                    tests/load/load.sh tabs16 aot --players 14 --tabs 16 --duration 30
                    """, "sh"),
            ]),

            Rule(),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Heading(HeadingLevel.H2, "Real sample apps", style: TextStyle.Headline).Class("ui-heading"),
                Text("Both samples below use the same core widget and streaming pipeline with completely different CSS in @layer hw.app.",
                    style: TextStyle.Muted),
                AutoGrid(Length.Rem(18), spacing: Space.Lg, children: [
                    ShowcaseItem(
                        "/images/skirmish.png",
                        "Skirmish: a real-time multiplayer strategy game with a War Table theme, isometric SVG map and live HTTP/2 patches.",
                        "Skirmish multiplayer map",
                        "Overrides every kit token in @layer hw.app, streams patches per viewer over HTTP/2 and publishes with Native AOT."),
                    ShowcaseItem(
                        "/images/portfolio.png",
                        "Fieldwork Studio: an editorial photography portfolio using SiteHeader, SiteHero, SiteGallery and document view transitions.",
                        "Fieldwork Studio public site",
                        "Uses the public-site widgets outside AppShell with art-directed responsive pictures and FetchPriority.High."),
                ]),
            ]),
        ]);

    private static Widget ShowcaseItem(string src, string alt, string title, string summary) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
            Image(new ImageSource(src, 1280, 800), alt, ImageLoading.Lazy).Class("site-shot"),
            Text(title, style: TextStyle.Title),
            Text(summary, style: TextStyle.Muted),
        ]));

    [Route("GET /benchmarks")]
    public sealed partial record Show
    {
        public static BenchmarksPage Handle(Show route, SiteOrigin origin) => new(origin);
    }
}
