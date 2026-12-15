using Site.Docs;

namespace Site.Pages;

public sealed partial record HomePage(SiteOrigin Origin, string? Tab = null) : Page
{
    public override string Title => "hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/",
        "Flutter-style declarative C# widgets rendered on the server to HTML5 with Datastar.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Heading(HeadingLevel.H1, "hyperwidgets", style: TextStyle.Display).Class("ui-heading"),
                Text("Flutter-style declarative widget trees in C#, rendered on the server to semantic HTML5 with Datastar for interaction.",
                    style: TextStyle.Title).Class("site-lead"),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Link(new DocPage.Show("getting-started"), Text("Get started")).Class("ui-btn"),
                    Link(new ShowcasePage.Show(), Text("Showcase")).Class("ui-btn ui-outline"),
                    Link(new KitGalleryPage.Show(), Text("Kit gallery")).Class("ui-btn ui-outline"),
                    Link(new LayoutLabPage.Show(), Text("Layout lab")).Class("ui-btn ui-outline"),
                    Link(new DocPage.Show("hyper-api"), Text("API reference")).Class("ui-btn ui-outline"),
                    Link(new BenchmarksPage.Show(), Text("Benchmarks")).Class("ui-btn ui-ghost"),
                ]),
                new CodeBlock("dotnet add package HyperWidgets --prerelease\ndotnet add package HyperWidgets.UI --prerelease", "sh"),
            ]),

            Rule(),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Heading(HeadingLevel.H2, "Interactive workbench", style: TextStyle.Headline).Class("ui-heading"),
                Text("Every example below runs live beside its C# definition: server patches, Regions, native overlays, scoped themes and client lambdas.",
                    style: TextStyle.Muted),
                new PlaygroundRegion(Tab),
            ]),

            Rule(),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Heading(HeadingLevel.H2, "Measured performance", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(12), spacing: Space.Lg, runSpacing: Space.Md, hairlines: true, children: [
                    Metric("37,500 to 41,200 req/s", "Compiled templates", "2.7x faster than normal tree rendering"),
                    Metric("21 KB", "Allocations per request", "Down from 58 KB on the 10-item todo page"),
                    Metric("900 streams", "Live HTTP/2 fan-out", "0.4 GB RAM, p95 under 230 ms"),
                    Metric("0 warnings", "Native AOT", "Source-generated routes, regions and JSON"),
                ]),
            ]),

            Rule(),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Heading(HeadingLevel.H2, "Guides", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(16), spacing: Space.Lg, runSpacing: Space.Sm, children: [
                    .. DocCatalog.All.Where(d => d.Group == DocGroup.Guides).Select(GuideItem),
                ]),
            ]),

            Rule(),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Heading(HeadingLevel.H2, "Reference", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(16), spacing: Space.Lg, runSpacing: Space.Sm, children: [
                    .. DocCatalog.All.Where(d => d.Group == DocGroup.Reference).Select(GuideItem),
                ]),
            ]),
        ]);

    private static Widget Metric(string value, string label, string note) =>
        Container(child: Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
            Tabular(value).Class("site-metric-value"),
            Text(label).Class("site-metric-label"),
            Text(note, style: TextStyle.Small),
        ])).Class("site-metric");

    private static Widget GuideItem(DocEntry doc) =>
        Link(new DocPage.Show(doc.Slug),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                Text(doc.Title).Class("site-guide-title"),
                Text(doc.Summary, style: TextStyle.Muted),
            ])).Class("site-guide-item");

    [Route("GET /")]
    public sealed partial record Show(string? Tab = null)
    {
        public static HomePage Handle(Show route, SiteOrigin origin) => new(origin, route.Tab);
    }
}
