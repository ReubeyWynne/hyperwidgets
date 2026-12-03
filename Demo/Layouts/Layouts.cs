namespace Demo.Layouts;

/// <summary>
/// The site shell. A layout is an ordinary component that takes the page body as a slot,
/// in the same way that Flutter's Scaffold takes a body.
/// </summary>
public sealed partial record AppShell(Widget Body) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            new NavBar(),
            // The shell fills the viewport, so Expanded gives the scroll area the remaining height.
            Expanded(Scroll(Padding(EdgeInsets.All(24), Body))),
        ]);
}

public sealed partial record NavBar : Component
{
    public override string? Key => "nav";

    protected override Widget Build(BuildContext context) =>
        // The nav bar is dark in both modes. The Theme widget switches the subtree to the dark half of every token,
        // so the links inside need no flag for the surface behind them.
        Theme(Brightness.Dark, Container(
            color: Colors.SurfaceContainer,
            padding: EdgeInsets.Symmetric(horizontal: 24, vertical: 12),
            child: Row(spacing: 20, children: [
                Text("hyperwidgets", style: TextStyle.Title with { Weight = FontWeight.Bold }),
                Spacer(),
                new NavLink("Home", "/"),
                new NavLink("Todos", "/todos"),
                new NavLink("Import", "/import"),
                new NavLink("Settings", "/settings/profile", ActivePrefix: "/settings"),
                new NavLink("Broken", "/broken"),
                ThemeToggle(),
            ])));
}

/// <summary>A link that highlights itself when the current page matches. It reads the page path from BuildContext.</summary>
public sealed partial record NavLink(string Label, string Href, string? ActivePrefix = null) : Component
{
    protected override Widget Build(BuildContext context)
    {
        var path = context.PagePath;
        bool active = ActivePrefix is not null ? path.StartsWith(ActivePrefix) : path == Href;
        // The surrounding theme decides what these roles look like, so the same link works on any surface.
        return Link(Href, Text(Label, style: active
            ? new TextStyle(Color: Colors.Primary, Weight: FontWeight.W600)
            : new TextStyle(Color: Colors.OnSurfaceVariant)));
    }
}

/// <summary>
/// A nested layout. Pages in the /settings group render inside this sidebar, and the sidebar
/// renders inside AppShell, because the route groups nest.
/// </summary>
public sealed partial record SettingsLayout(Widget Body) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 32, children: [
            SizedBox(width: 180, child: Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Text("Settings", style: TextStyle.Title),
                new NavLink("Profile", "/settings/profile"),
                new NavLink("About", "/settings/about"),
            ])),
            Expanded(Body),
        ]);
}
