using System.Text.Json;
using Site.Docs;
using Site.Layouts;

namespace Site.Pages;

public sealed partial record DocsIndexPage(SiteOrigin Origin) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Documentation | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/docs",
        "Guides and API reference for Hyper, Hyper.UI and Hyper.Generators.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Headline("Documentation"),
                Text("Guides for getting started, constraint layout, patches and streams, typed routes, reusable regions, browser lambdas, theming and Native AOT hosting.",
                    style: TextStyle.Muted),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Button("Search all documentation", variant: ButtonVariant.Outline, command: Command.ShowModal("site-search")),
                    Link(new SearchPage.Show(), Text("Open search page")).Class("ui-btn ui-ghost"),
                ]),
            ]),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Heading(HeadingLevel.H2, "Guides", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(16), spacing: Space.Lg, runSpacing: Space.Sm, children: [
                    .. DocCatalog.All.Where(d => d.Group == DocGroup.Guides).Select(DocCard),
                ]),
            ]),
            Rule(),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Heading(HeadingLevel.H2, "Reference", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(16), spacing: Space.Lg, runSpacing: Space.Sm, children: [
                    .. DocCatalog.All.Where(d => d.Group == DocGroup.Reference).Select(DocCard),
                ]),
            ]),
        ]);

    private static Widget DocCard(DocEntry doc) =>
        Link(new DocPage.Show(doc.Slug),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
                    Icon(DocIcons.For(doc.Slug), 18).Class("site-guide-icon"),
                    Text(doc.Title).Class("site-guide-title"),
                ]),
                Text(doc.Summary, style: TextStyle.Muted),
            ])).Class("site-guide-item");

    [Route("GET /docs")]
    public sealed partial record Show
    {
        public static DocsIndexPage Handle(Show route, SiteOrigin origin) => new(origin);
    }
}

public sealed partial record DocPage(DocDocument Doc, SiteOrigin Origin, string? ExpandType = null) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => $"{Doc.Entry.Title} | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, $"/docs/{Doc.Entry.Slug}", Doc.LeadText);
    public override bool? StreamSections => Doc.Entry.Slug is "hyper-api" or "hyper-ui-api" ? false : null;

    protected override Widget Scaffold() => BuildScaffold();

    private Widget BuildScaffold()
    {
        var (prev, next) = DocCatalog.Neighbours(Doc.Entry.Slug);
        var isApi = Doc.Entry.Slug is "hyper-api" or "hyper-ui-api";
        var groupLabel = Doc.Entry.Group == DocGroup.Reference ? "Reference" : "Guides";

        Widget body;
        if (Doc.Entry.Slug is "hyper-api" or "hyper-ui-api")
        {
            body = new ApiReferenceRegion(Doc.Entry.Slug, Expand: ExpandType);
        }
        else
        {
            var article = DocMarkdown.RenderDocument(Doc);
            var docBody = Doc.Outline.Count > 1
                ? Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                    new CompactOutline("On this page", OutlineLinks(Doc.Outline)),
                    Split(Breakpoint.Md, primary: article, secondary: OutlinePanel(Doc.Outline), secondaryWidth: Length.Rem(14), spacing: Space.Xl),
                ])
                : article;
            var live = LiveEmbed(Doc.Entry.Slug);
            body = live is null ? docBody
                : Doc.Entry.Slug == "getting-started"
                    ? Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [docBody, live])
                    : Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [live, docBody]);
        }

        string metaSummary;
        if (Doc.Entry.Slug is "hyper-api" or "hyper-ui-api" && ApiReference.Load(Doc.Entry.Slug) is { } apiDoc)
            metaSummary = $"{apiDoc.Types.Count} types · {apiDoc.AssemblyName}";
        else
            metaSummary = $"{Doc.ReadingMinutes} min read";

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Link(new DocsIndexPage.Show(), Text("Documentation")),
                    Text("/"),
                    Text(groupLabel),
                ]).Class("site-breadcrumbs"),
                Heading(HeadingLevel.H1, Doc.Entry.Title, style: TextStyle.Display).Class("ui-heading"),
                isApi ? Text(Doc.Entry.Summary, style: TextStyle.Muted) : null,
                Tabular(metaSummary, style: TextStyle.Muted),
            ]),
            body,
            Rule(),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, alignment: MainAxisAlignment.SpaceBetween, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    prev is not null
                        ? Link(new Show(prev.Slug), Text($"Previous: {prev.Title}")).Class("ui-btn ui-outline")
                        : null,
                    next is not null
                        ? Link(new Show(next.Slug), Text($"Next: {next.Title}")).Class("ui-btn ui-outline")
                        : null,
                ]),
                Wrap(spacing: Space.Sm, runSpacing: Space.Xs, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Link("#doc-outline", Text("Back to outline"), navigation: LinkNavigation.Document)
                        .Class("site-meta-action site-back-outline"),
                    new CopyMarkdownButton($"/docs/{Doc.Entry.Slug}.md"),
                    Link($"/docs/{Doc.Entry.Slug}.md", Text("View .md"), navigation: LinkNavigation.Document)
                        .Class("site-meta-action"),
                    Link($"https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/{Doc.Entry.Slug}.md",
                        Text("Edit this page on GitHub"),
                        navigation: LinkNavigation.Document).Class("site-meta-action"),
                ]),
            ]).Class("site-doc-footer"),
        ]).Class("site-doc-wide");
    }

    private sealed record CopyMarkdownButton(string MarkdownUrl) : Widget
    {
        private static readonly SvgNode[] CopyIconNodes =
        [
            SvgNode.Rect(5.5, 5.5, 8, 8, ("rx", "1.5"), ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.4")),
            SvgNode.Path("M3.5 10.5H3A1.5 1.5 0 0 1 1.5 9V3A1.5 1.5 0 0 1 3 1.5h6A1.5 1.5 0 0 1 10.5 3v.5",
                ("fill", "none"), ("stroke", "currentColor"), ("stroke-width", "1.4"), ("stroke-linecap", "round")),
        ];

        protected override void RenderCore(RenderContext ctx)
        {
            var rowCtx = ctx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false });
            var wrap = rowCtx.Element("div", Key, ctx.Layout.Fill((false, false))).Class("hw-row").Class("hw-ai-c");
            wrap.Open();

            var btn = rowCtx.Element("button", null, (false, false))
                .Class("site-meta-action")
                .Attr("type", "button")
                .Attr("data-copy-url", MarkdownUrl)
                .Attr("data-copy-success", "Copied Markdown");
            btn.Open();
            RenderChild(Svg(14, 14, CopyIconNodes, viewBox: "0 0 16 16").Attr("aria-hidden", "true"), rowCtx);
            RenderChild(Text("Copy Markdown").Class("site-copy-txt").Attr("data-copy-label", ""), rowCtx);
            btn.Close();

            var live = rowCtx.Element("span", null, (false, false))
                .Class("site-sr")
                .Attr("aria-live", "polite");
            live.Open();
            live.Close();
            wrap.Close();
        }
    }

    private static Widget? LiveEmbed(string slug) => slug switch
    {
        "getting-started" => Panel("Live Region counter", new QuickCounterRegion()),
        "layout" => Panel("Live constraint layout", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
            Text("Explore flex ratios, Split, AutoGrid, Wrap hairlines, Stack and live LayoutException traces in the interactive Layout lab.", style: TextStyle.Muted),
            Link(new LayoutLabPage.Show(), Text("Open Layout lab")).Class("ui-btn ui-outline"),
        ])),
        "patches-and-streams" => Panel("Live keyed patching", new WorkbenchRegion()),
        "routes" => Panel("Live typed route URLs", new RouteBuilderRegion()),
        "regions" => Panel("Live Region mounted from this guide", new SiteReleasesRegion("docs-regions")),
        "client-code" => Panel("Live browser lambdas", new WorkbenchRegion("helpers")),
        "kit" => Panel("Live Kit controls", new WorkbenchRegion()),
        "theming" => Panel("Live scoped theme", new WorkbenchRegion("theme")),
        _ => null,
    };

    private static Widget OutlineLinks(IReadOnlyList<DocHeading> headings) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            .. headings.Select(h =>
                Link($"#{h.Id}", Text(h.Title), navigation: LinkNavigation.Document)
                    .Class(h.Level >= 3 ? "site-toc-link site-toc-sub" : "site-toc-link")),
        ]).Class("site-toc");

    private static Widget OutlinePanel(IReadOnlyList<DocHeading> headings) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            Label("On this page"),
            OutlineLinks(headings),
        ]).Class("site-toc-wrap");

    [Route("GET /docs/{Slug}")]
    public sealed partial record Show(string Slug, string? Type = null)
    {
        public static IResult Handle(Show route, SiteOrigin origin) =>
            DocCatalog.Load(route.Slug) is { } doc
                ? new DocPage(doc, origin, route.Type)
                : new NotFoundDocPage(route.Slug);
    }
}

public sealed partial record NotFoundDocPage(string Slug) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Guide not found | hyperwidgets";
    public override int StatusCode => StatusCodes.Status404NotFound;

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 16, children: [
            Headline("Guide not found"),
            Text($"No guide exists at /docs/{Slug}.", style: TextStyle.Muted),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                Link(new DocsIndexPage.Show(), Text("Browse all guides")).Class("ui-btn ui-outline"),
                Link(new SearchPage.Show(), Text("Search documentation")).Class("ui-btn ui-ghost"),
            ]),
        ]);
}

[Region("/regions/quick-counter")]
public sealed partial record QuickCounterRegion(int Count = 0) : Region
{
    public override Key? Key => "quick-counter";

    protected override Widget Placeholder() => Text("Loading counter...", style: TextStyle.Muted);

    [Load]
    public Widget Load() =>
        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
            Button("-", onPressed: Actions.Refresh(this with { Count = Count - 1 }), variant: ButtonVariant.Outline)
                .Attr("aria-label", "Decrease quick counter"),
            SizedBox(width: 44, child: Center(Tabular($"{Count}", style: TextStyle.Title))),
            Button("+", onPressed: Actions.Refresh(this with { Count = Count + 1 }))
                .Attr("aria-label", "Increase quick counter"),
            Button("Reset", onPressed: Actions.Refresh(this with { Count = 0 }), variant: ButtonVariant.Ghost),
        ]);
}

[Region("/regions/route-builder")]
public sealed partial record RouteBuilderRegion(string Slug = "layout", string? Tab = null) : Region
{
    public override Key? Key => "route-builder";

    protected override Widget Placeholder() => Text("Loading route preview...", style: TextStyle.Muted);

    [Load]
    public Widget Load()
    {
        var docRoute = new DocPage.Show(Slug);
        var homeRoute = new HomePage.Show(Tab);
        var code = $$"""
            var doc = new DocPage.Show({{JsonSerializer.Serialize(Slug, SiteJson.Default.String)}});
            // doc.Url -> {{docRoute.Url}}

            var home = new HomePage.Show({{(Tab is null ? "null" : JsonSerializer.Serialize(Tab, SiteJson.Default.String))}});
            // home.Url -> {{homeRoute.Url}}
            // Call(home) -> {{Call(homeRoute).Code}}
            """;

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                PresetButton("Slug: layout", "layout", null),
                PresetButton("Slug: diagnostics", "diagnostics", null),
                PresetButton("Home Tab: client", Slug, "client"),
                PresetButton("Home Tab: overlays", Slug, "overlays"),
                PresetButton("Clear tab", Slug, null),
            ]),
            new CodeBlock(code, "csharp"),
        ]);
    }

    private Widget PresetButton(string label, string slug, string? tab) =>
        Button(label,
            onPressed: Actions.Refresh(this with { Slug = slug, Tab = tab }),
            variant: Slug == slug && Tab == tab ? ButtonVariant.Primary : ButtonVariant.Outline);
}

/// <summary>
/// A disclosure that holds the outline near the title on narrow screens. CSS hides it beside the article
/// and hides the side outline below it, so the page has one visible outline at each width.
/// </summary>
internal sealed record CompactOutline(string Summary, Widget Links) : Widget
{
    protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected override void RenderCore(RenderContext ctx)
    {
        var details = ctx.Element("details", Key, ctx.Layout.Fill((true, false)))
            .Class("site-outline-compact")
            .Attr("id", "doc-outline");
        details.Open();

        var innerCtx = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
        var summary = innerCtx.Element("summary", null, (true, false));
        summary.Open();
        RenderChild(Text(Summary).Class("hw-t"), innerCtx);
        summary.Close();

        RenderChild(Links, innerCtx);
        details.Close();
    }
}

