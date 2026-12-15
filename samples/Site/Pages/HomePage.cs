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
                Heading(HeadingLevel.H2, "Explore by task", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(14), spacing: Space.Lg, runSpacing: Space.Md, children: [
                    TaskGroup("Learn the basics", [
                        Link(new DocPage.Show("getting-started"), Text("Get started")),
                        Link(new DocPage.Show("architecture"), Text("Architecture")),
                        Link(new DocPage.Show("layout"), Text("Layout")),
                    ]),
                    TaskGroup("See it in use", [
                        Link(new ShowcasePage.Show(), Text("Showcase")),
                        Link(new KitGalleryPage.Show(), Text("Kit gallery")),
                        Link(new LayoutLabPage.Show(), Text("Layout lab")),
                    ]),
                    TaskGroup("Look things up", [
                        Link(new DocPage.Show("hyper-api"), Text("API reference")),
                        Link(new BenchmarksPage.Show(), Text("Benchmarks and measured performance")),
                    ]),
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

    private static Widget TaskGroup(string title, Widget[] links) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 6, children: [
            Heading(HeadingLevel.H3, title, style: TextStyle.Title).Class("ui-heading"),
            Column(tag: SemanticTag.UnorderedList, crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                .. links.Select(l => Container(tag: SemanticTag.ListItem, child: l)),
            ]),
        ]);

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
