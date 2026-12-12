using Site.Docs;

namespace Site.Pages;

public sealed partial record DocsIndexPage(SiteOrigin Origin) : Page
{
    public override string Title => "Documentation | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/docs",
        "Guides and API reference for Hyper, Hyper.UI and Hyper.Generators.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Headline("Documentation"),
                Text("Guides for layout rules, patches and streams, typed routes, reusable regions, theming and Native AOT hosting.",
                    style: TextStyle.Muted),
            ]),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Heading(HeadingLevel.H2, "Guides", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(16), spacing: Space.Lg, runSpacing: Space.Sm, children: [
                    .. DocCatalog.All.Where(d => d.Group == DocGroup.Guides).Select(DocCard),
                ]),
            ]),
            Rule(),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Heading(HeadingLevel.H2, "API reference", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(16), spacing: Space.Lg, runSpacing: Space.Sm, children: [
                    .. DocCatalog.All.Where(d => d.Group == DocGroup.Reference).Select(DocCard),
                ]),
            ]),
        ]);

    private static Widget DocCard(DocEntry doc) =>
        Link(new DocPage.Show(doc.Slug),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                Text(doc.Title).Class("site-guide-title"),
                Text(doc.Summary, style: TextStyle.Muted),
            ])).Class("site-guide-item");

    [Route("GET /docs")]
    public sealed partial record Show
    {
        public static DocsIndexPage Handle(Show route, SiteOrigin origin) => new(origin);
    }
}

public sealed partial record DocPage(DocDocument Doc, SiteOrigin Origin) : Page
{
    public override string Title => $"{Doc.Entry.Title} | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, $"/docs/{Doc.Entry.Slug}", Doc.LeadText);

    protected override Widget Scaffold()
    {
        var (prev, next) = DocCatalog.Neighbours(Doc.Entry.Slug);
        var liveEmbed = LiveEmbed(Doc.Entry.Slug);
        var article = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
            liveEmbed,
            DocMarkdown.RenderDocument(Doc),
        ]);

        var body = Doc.Outline.Count is > 1 and <= 24
            ? Split(Breakpoint.Md, primary: article, secondary: OutlinePanel(Doc.Outline), secondaryWidth: Length.Rem(13), spacing: Space.Xl)
            : article;

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Heading(HeadingLevel.H1, Doc.Entry.Title, style: TextStyle.Display).Class("ui-heading"),
                Text(Doc.Entry.Summary, style: TextStyle.Muted),
            ]),
            Rule(),
            body,
            Rule(),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, alignment: MainAxisAlignment.SpaceBetween, children: [
                prev is not null
                    ? Link(new Show(prev.Slug), Text($"Previous: {prev.Title}")).Class("ui-btn ui-outline")
                    : null,
                next is not null
                    ? Link(new Show(next.Slug), Text($"Next: {next.Title}")).Class("ui-btn ui-outline")
                    : null,
            ]),
        ]);
    }

    private static Widget? LiveEmbed(string slug) => slug switch
    {
        "regions" => Panel("Live Region mounted from this guide", new SiteReleasesRegion("docs-regions")),
        "kit" => Panel("Live Kit controls", new PlaygroundRegion("overlays")),
        "theming" => Panel("Live scoped theme", new PlaygroundRegion("theming")),
        "patches-and-streams" => Panel("Live keyed patching", new PlaygroundRegion("patch")),
        _ => null,
    };

    private static Widget OutlinePanel(IReadOnlyList<DocHeading> headings) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            Label("On this page"),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
                .. headings.Select(h =>
                    Link($"#{h.Id}", Text(h.Title), navigation: LinkNavigation.Document).Class("site-toc-link")),
            ]).Class("site-toc"),
        ]);

    [Route("GET /docs/{Slug}")]
    public sealed partial record Show(string Slug)
    {
        public static IResult Handle(Show route, SiteOrigin origin) =>
            DocCatalog.Load(route.Slug) is { } doc
                ? new DocPage(doc, origin)
                : new NotFoundDocPage(route.Slug);
    }
}

public sealed partial record NotFoundDocPage(string Slug) : Page
{
    public override string Title => "Guide not found | hyperwidgets";
    public override int StatusCode => StatusCodes.Status404NotFound;

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 16, children: [
            Headline("Guide not found"),
            Text($"No guide exists at /docs/{Slug}.", style: TextStyle.Muted),
            Link(new DocsIndexPage.Show(), Text("Browse all guides")).Class("ui-btn ui-outline"),
        ]);
}
