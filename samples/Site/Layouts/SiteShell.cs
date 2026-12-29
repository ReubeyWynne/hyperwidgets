using Site.Docs;
using Site.Pages;

namespace Site.Layouts;

public sealed partial record SiteShell(Widget Body) : Component
{
    protected override Widget Build() =>
        AppShell(
            title: Link(new HomePage.Show(), Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                BrandMark(20),
                Text("hyperwidgets").Class("site-brand-name"),
                Mono(AppVersion).Class("site-version"),
            ]).Class("site-brand-row")).Class("site-brand").Attr("aria-label", "hyperwidgets home"),
            navigation: new SiteNav(),
            actions: Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Button(Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                    Icon(IconName.Search, 14),
                    Text("Search").Class("site-search-label"),
                    Mono("/").Class("site-kbd"),
                ]), variant: ButtonVariant.Outline, command: Command.ShowModal("site-search"))
                    .Class("site-search-trigger")
                    .Attr("aria-label", "Search documentation"),
                Link("https://github.com/ReubeyWynne/hyperwidgets", Text("GitHub"), navigation: LinkNavigation.Document)
                    .Class("site-header-link"),
                Link("https://www.nuget.org/packages/HyperWidgets", Text("NuGet"), navigation: LinkNavigation.Document)
                    .Class("site-header-link"),
                IconButton(IconName.Settings, "Open settings", command: Command.ShowModal("site-settings")),
            ]).Class("site-actions-row"),
            body: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                Container(child: ConstrainedBox(maxWidth: Length.Rem(64), child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    Body,
                    FooterBar(),
                ])).Class("site-body-inner")).Class("site-body-pad"),
                new SiteSearchDialog(),
                new SiteSettingsDialog(),
            ]));

    private static Widget FooterBar() =>
        Container(tag: SemanticTag.Footer, child: Column(
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            spacing: Space.Sm,
            children: [
                Wrap(spacing: Space.Sm, runSpacing: Space.Xs, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Mono(AppVersion),
                    Text("Targets .NET 11 · MIT licence", style: TextStyle.Muted),
                ]),
                Wrap(spacing: Space.Md, runSpacing: Space.Xs, children: [
                    Link(new DocsIndexPage.Show(), Text("Guides")).Class("site-anchor"),
                    Link(new ShowcasePage.Show(), Text("Showcase")).Class("site-anchor"),
                    Link(new DocPage.Show("hyper-api"), Text("Hyper API")).Class("site-anchor"),
                    Link(new DocPage.Show("diagnostics"), Text("Diagnostics")).Class("site-anchor"),
                    Link("/llms.txt", Text("llms.txt"), navigation: LinkNavigation.Document).Class("site-anchor"),
                    Link("https://github.com/ReubeyWynne/hyperwidgets", Text("GitHub"), navigation: LinkNavigation.Document).Class("site-anchor"),
                    Link("https://www.nuget.org/packages/HyperWidgets", Text("NuGet"), navigation: LinkNavigation.Document).Class("site-anchor"),
                ]),
            ])).Class("site-footer");
}

public sealed partial record SiteNav : Component
{
    public override Key? Key => "site-nav";

    protected override Widget Build() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            new NavLink("Overview", new HomePage.Show(), IconName.Home),
            new NavLink("Getting started", new DocPage.Show("getting-started"), IconName.Play),
            new NavLink("Search", new SearchPage.Show(), IconName.Search),
            NavHeading("Playground"),
            new NavLink("Showcase", new ShowcasePage.Show(), IconName.Star),
            new NavLink("HyperRail", new HyperRailPage.Show(), IconName.Zap),
            Link(new ClockworkPage.Show(), Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [Icon(IconName.Sun), Text("Clockwork House")]), navigation: LinkNavigation.Document).Class("ui-nav-item"),
            new NavLink("Kit gallery", new KitGalleryPage.Show(), IconName.Layout),
            new NavLink("Layout lab", new LayoutLabPage.Show(), IconName.Settings),
            new NavLink("Forms", new FormsPage.Show(), IconName.Edit),
            new NavLink("Streams and patches", new StreamsPage.Show(), IconName.Refresh),
            new NavLink("Benchmarks", new BenchmarksPage.Show(), IconName.Gauge),
            NavHeading("Guides"),
            .. DocCatalog.All
                .Where(d => d.Group == DocGroup.Guides && d.Slug != "getting-started")
                .Select(d => new NavLink(d.Title, new DocPage.Show(d.Slug), DocIcons.For(d.Slug))),
            NavHeading("Reference"),
            .. DocCatalog.All
                .Where(d => d.Group == DocGroup.Reference)
                .Select(d => new NavLink(d.Title, new DocPage.Show(d.Slug), DocIcons.For(d.Slug))),
            NavHeading("Project"),
            Link("https://github.com/ReubeyWynne/hyperwidgets", Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [Icon(IconName.Code), Text("GitHub repository")]), navigation: LinkNavigation.Document).Class("ui-nav-item"),
            Link("https://www.nuget.org/packages/HyperWidgets", Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [Icon(IconName.Download), Text("NuGet packages")]), navigation: LinkNavigation.Document).Class("ui-nav-item"),
        ]);

    private static Widget NavHeading(string title) =>
        Padding(EdgeInsets.Only(top: 16, left: 12, right: 12, bottom: 4), Label(title).Class("site-nav-heading")).Class("site-nav-group");
}

public sealed record NavLink(string Label, IRoute Route, SvgIcon? Icon = null) : Widget
{
    protected override bool CanBakeTemplate => false;

    protected override void RenderCore(RenderContext context)
    {
        var path = context.Request.PagePath;
        var active = string.Equals(path, Route.Url, StringComparison.OrdinalIgnoreCase);
        RenderChild(NavItem(Label, Route, active, icon: Icon, navigation: LinkNavigation.Datastar), ForwardKey(context));
    }
}

/// <summary>The icon that marks each document in the navigation and on the home page.</summary>
public static class DocIcons
{
    public static IconName For(string slug) => slug switch
    {
        "getting-started" => IconName.Play,
        "architecture" => IconName.Layout,
        "layout" => IconName.Layout,
        "patches-and-streams" => IconName.Refresh,
        "ordered-streaming" => IconName.Download,
        "routes" => IconName.Link,
        "regions" => IconName.Folder,
        "client-code" => IconName.Code,
        "kit" => IconName.Star,
        "theming" => IconName.Sun,
        "templates" => IconName.File,
        "hosting" => IconName.Upload,
        "testing" => IconName.Check,
        "cookbook" => IconName.Book,
        "hyper-api" or "hyper-ui-api" => IconName.Terminal,
        "diagnostics" => IconName.Warning,
        "source-map" => IconName.Folder,
        _ => IconName.File,
    };
}
