using Demo.Pages;

namespace Demo.Layouts;

/// <summary>
/// The site shell. A layout is an ordinary component that takes the page body as a slot,
/// in the same way that Flutter's Scaffold takes a body. The kit's AppShell shows the navigation beside the body
/// on a wide window and as a drawer on a narrow one, from the same HTML.
/// </summary>
public sealed partial record SiteLayout(Widget Body) : Component
{
    protected override Widget Build() =>
        AppShell(
            drawer: true, header: Text("hyperwidgets", style: TextStyle.Title),
            navigation: [new SiteNav()],
            actions: ThemeToggle(),
            body: Padding(EdgeInsets.All(Space.Lg), Body));
}

public sealed partial record SiteNav : Component
{
    public override Key? Key => "nav";

    protected override Widget Build() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            new NavLink("Home", new HomePage.Show()),
            new NavLink("Todos", new TodosPage()),
            new NavLink("Import", new ImportPage.Show()),
            new NavLink("Kit", new KitPage.Show()),
            new NavLink("Lazy column", new LazyPage.Show()),
            new NavLink("Virtual column", new VirtualPage.Show()),
            new NavLink("Forms", new FormsPage()),
            new NavLink("Settings", new ProfilePage(), ActivePrefix: "/settings"),
            new NavLink("Broken", new BrokenPage()),
        ]);
}

/// <summary>A link that highlights itself when the current page matches. It computes the current link while rendering.</summary>
public sealed record NavLink(string Label, IRoute Route, string? ActivePrefix = null) : Widget
{
    protected override bool CanBakeTemplate => false;

    protected override void RenderCore(RenderContext context)
    {
        var path = context.Request.PagePath;
        bool active = ActivePrefix is not null ? path.StartsWith(ActivePrefix, StringComparison.Ordinal) : path == Route.Url;
        RenderChild(NavItem(Label, Route.Url, active, navigation: LinkNavigation.Datastar), ForwardKey(context));
    }
}

/// <summary>
/// A nested layout. Pages in the /settings group render inside this sidebar, and the sidebar
/// renders inside the site shell, because the route groups nest. Below 720 px of space the sidebar moves under the page.
/// </summary>
public sealed partial record SettingsLayout(Widget Body) : Component
{
    protected override Widget Build() =>
        Split(Breakpoint.Md, secondaryWidth: 200, spacing: Space.Xl,
            primary: Body,
            secondary: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
                new NavLink("Profile", new ProfilePage()),
                new NavLink("About", new AboutPage()),
            ]));
}
