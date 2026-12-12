using Site.Docs;
using Site.Pages;

namespace Site.Layouts;

public sealed partial record SiteShell(Widget Body) : Component
{
    protected override Widget Build() =>
        AppShell(
            title: Link(new HomePage.Show(), Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
                BrandMark(20),
                Text("hyperwidgets", style: TextStyle.Title),
            ])).Class("site-brand"),
            navigation: new SiteNav(),
            actions: Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
                Link("https://github.com/ReubeyWynne/hyperwidgets", Text("GitHub"), navigation: LinkNavigation.Document)
                    .Class("site-header-link"),
                ThemeToggle(),
            ]),
            body: Padding(EdgeInsets.All(Space.Lg), ConstrainedBox(maxWidth: Length.Rem(64), child: Body)));
}

public sealed partial record SiteNav : Component
{
    public override string? Key => "site-nav";

    protected override Widget Build() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            new NavLink("Overview", new HomePage.Show()),
            NavHeading("Playground"),
            new NavLink("Kit gallery", new KitGalleryPage.Show()),
            new NavLink("Forms", new FormsPage.Show()),
            new NavLink("Streams and patches", new StreamsPage.Show()),
            new NavLink("Benchmarks", new BenchmarksPage.Show()),
            NavHeading("Guides"),
            .. DocCatalog.All.Where(d => d.Group == DocGroup.Guides).Select(d => new NavLink(d.Title, new DocPage.Show(d.Slug))),
            NavHeading("Reference"),
            .. DocCatalog.All.Where(d => d.Group == DocGroup.Reference).Select(d => new NavLink(d.Title, new DocPage.Show(d.Slug))),
            NavHeading("Project"),
            Link("https://github.com/ReubeyWynne/hyperwidgets", Text("GitHub repository"), navigation: LinkNavigation.Document).Class("ui-nav-item"),
        ]);

    private static Widget NavHeading(string title) =>
        Padding(EdgeInsets.Only(top: 14, left: 10, right: 10, bottom: 4), Label(title));
}

public sealed record NavLink(string Label, IRoute Route) : Widget
{
    protected override bool CanBakeTemplate => false;

    protected override void RenderCore(RenderContext context)
    {
        var path = context.Request.PagePath;
        var active = string.Equals(path, Route.Url, StringComparison.OrdinalIgnoreCase);
        RenderChild(NavItem(Label, Route, active), ForwardKey(context));
    }
}
