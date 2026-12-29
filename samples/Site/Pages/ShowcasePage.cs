namespace Site.Pages;

public sealed partial record ShowcasePage(SiteOrigin Origin) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Showcase | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/showcase",
        "Real applications and interactive demos built with Hyper, Hyper.UI, compiled UTF-8 templates and HTTP/2 patches.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Link(new HomePage.Show(), Text("Overview")),
                    Text("/"),
                    Text("Showcase"),
                ]).Class("site-breadcrumbs"),
                Headline("Showcase"),
                Text("Explore the examples or open their C# source.",
                    style: TextStyle.Muted),
            ]),

            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Heading(HeadingLevel.H2, "HyperRail", style: TextStyle.Headline).Class("ui-heading"),
                Text("Follow trains across Manchester. Hold a departure and see which other services it delays."),
                Link(new HyperRailPage.Show(), Text("Open HyperRail")).Class("ui-btn ui-outline"),
            ]),

            ShowcaseCard(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Heading(HeadingLevel.H2, "Drop House", style: TextStyle.Headline).Class("ui-heading"),
                Text("Shared vertical Rube Goldberg marble tower. Claim a floor, drag chunky hand-drawn parts straight into the live room, poke fans and flippers mid-flight, and follow the credits down the tower."),
                Link(new DropHousePage.Show(), Text("Open Drop House"), navigation: LinkNavigation.Document).Class("ui-btn ui-outline"),
            ])),

            ShowcaseCard(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Heading(HeadingLevel.H2, "No. 7 Clockwork House", style: TextStyle.Headline).Class("ui-heading"),
                Text("Full-viewport Victorian clockpunk cutaway inspired by classic Flash worlds. Fire pneumatic mail capsules, spin the tape deck switchboard, wake the greenhouse cat, throw the main breaker and leave notes in the stars."),
                Link(new ClockworkPage.Show(), Text("Open Clockwork House"), navigation: LinkNavigation.Document).Class("ui-btn ui-outline"),
            ])),

            ShowcaseProject(
                title: "Skirmish multiplayer war table",
                summary: "Real-time isometric strategy game broadcasting per-viewer deltas via HTTP/2 Patch.Stream. Replaces the kit chrome in @layer hw.app using War Table surfaces and compiles cleanly under Native AOT.",
                imageSrc: "/images/skirmish.png",
                imageWidth: 1280,
                imageHeight: 800,
                imageAlt: "Skirmish isometric map and battle feed rendered in @layer hw.app",
                eager: true,
                links: [
                    Link("https://github.com/ReubeyWynne/hyperwidgets/tree/main/samples/Skirmish",
                        Text("Source on GitHub"), navigation: LinkNavigation.Document).Class("ui-btn ui-outline"),
                    Link(new BenchmarksPage.Show(), Text("900-stream benchmarks")).Class("ui-btn ui-outline"),
                    Link(new DocPage.Show("patches-and-streams"), Text("Streams guide")).Class("ui-btn ui-ghost"),
                ]),

            ShowcaseProject(
                title: "Fieldwork Studio portfolio",
                summary: "Editorial photography showcase outside AppShell using SiteHeader, SiteHero, SiteGallery, art-directed responsive Picture crops, and document view transitions.",
                imageSrc: "/images/portfolio.png",
                imageWidth: 1280,
                imageHeight: 800,
                imageAlt: "Fieldwork Studio editorial photography portfolio built with public-site widgets",
                eager: false,
                links: [
                    Link("https://github.com/ReubeyWynne/hyperwidgets/blob/main/samples/Demo/Pages/Portfolio.cs",
                        Text("Source on GitHub"), navigation: LinkNavigation.Document).Class("ui-btn ui-outline"),
                    Link(new KitGalleryPage.Show(), Text("Open Kit gallery")).Class("ui-btn ui-outline"),
                    Link(new DocPage.Show("kit"), Text("The kit guide")).Class("ui-btn ui-ghost"),
                ]),

            ShowcaseCard(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Heading(HeadingLevel.H2, "Hyperwidgets documentation site", style: TextStyle.Headline).Class("ui-heading"),
                Text("This portal itself runs on AppShell, compiled UTF-8 Component templates, Region-based interactive sandboxes, an XML-doc-backed API explorer, keyboard-navigable search, and Native AOT publishing.",
                    style: TextStyle.Muted),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Link("https://github.com/ReubeyWynne/hyperwidgets/tree/main/samples/Site",
                        Text("Source on GitHub"), navigation: LinkNavigation.Document).Class("ui-btn ui-outline"),
                    Link(new DocPage.Show("architecture"), Text("Architecture guide")).Class("ui-btn ui-outline"),
                    Link(new DocPage.Show("hyper-api"), Text("Hyper API explorer")).Class("ui-btn ui-ghost"),
                ]),
            ])),

            Rule(),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Heading(HeadingLevel.H2, "Recorded overlay and layout behaviour", style: TextStyle.Headline).Class("ui-heading"),
                Text("Capture recordings showing top-layer dialogs, anchor-positioned popovers, menus, container-queried drawers and swipeable mobile sheets.",
                    style: TextStyle.Muted),
                AutoGrid(Length.Rem(18), spacing: Space.Lg, children: [
                    GifCard(
                        "/images/kit.gif", 820, 522,
                        "Animated walkthrough of Hyper.UI overlays including Dialog, Menu, Popover and Sheet",
                        "Overlays and keyboard menus",
                        "Native HTML commandfor invokers and arrow-key menu focus without SPA hydration.",
                        new KitGalleryPage.Show(), "Open Kit gallery"),
                    GifCard(
                        "/images/responsive.gif", 720, 478,
                        "Responsive walkthrough showing AppShell drawer, stacked DataList rows and Split breakpoint reflow",
                        "Container-responsive layouts",
                        "AppShell drawer, Split, AutoGrid and DataList adapt in CSS from a single HTML tree.",
                        new LayoutLabPage.Show(), "Open Layout lab"),
                ]),
            ]),
        ]);

    private static Widget ShowcaseProject(
        string title,
        string summary,
        string imageSrc,
        int imageWidth,
        int imageHeight,
        string imageAlt,
        bool eager,
        IReadOnlyList<Widget> links)
    {
        var image = eager
            ? Image(new ImageSource(imageSrc, imageWidth, imageHeight), imageAlt, ImageLoading.Auto, FetchPriority.High)
            : Image(new ImageSource(imageSrc, imageWidth, imageHeight), imageAlt, ImageLoading.Lazy);

        return ShowcaseCard(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
            Heading(HeadingLevel.H2, title, style: TextStyle.Headline).Class("ui-heading"),
            Text(summary, style: TextStyle.Muted),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: links),
            Shot(image.Class("site-shot")),
        ]));
    }

    private static Widget GifCard(
        string src,
        int width,
        int height,
        string alt,
        string title,
        string caption,
        IRoute route,
        string cta) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
            Shot(Image(new ImageSource(src, width, height), alt, ImageLoading.Lazy).Class("site-shot")),
            Text(title, style: TextStyle.Title),
            Text(caption, style: TextStyle.Muted),
            Link(route, Text(cta)).Class("ui-btn ui-outline"),
        ]));

    private static Widget ShowcaseCard(Widget child) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 0, children: [
            Rule(),
            Padding(EdgeInsets.Only(top: 14), child),
        ]);

    private static Widget Shot(Widget child) => Container(
        child: child,
        border: new BorderSide(Colors.Border),
        radius: CoreTokens.RadiusMd);

    [Route("GET /showcase")]
    public sealed partial record Show
    {
        public static ShowcasePage Handle(Show route, SiteOrigin origin) => new(origin);
    }
}

