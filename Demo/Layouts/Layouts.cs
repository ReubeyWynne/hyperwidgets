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
        Container(
            color: "#1e1b4b",
            padding: EdgeInsets.Symmetric(horizontal: 24, vertical: 12),
            child: Row(spacing: 20, children: [
                Text("hyperwidgets", style: new TextStyle(Size: 18, Weight: 700, Color: "#fff")),
                Spacer(),
                new NavLink("Home", "/", OnDark: true),
                new NavLink("Todos", "/todos", OnDark: true),
                new NavLink("Import", "/import", OnDark: true),
                new NavLink("Settings", "/settings/profile", OnDark: true, ActivePrefix: "/settings"),
                new NavLink("Broken", "/broken", OnDark: true),
            ]));
}

/// <summary>A link that highlights itself when the current page matches. It reads the page path from BuildContext.</summary>
public sealed partial record NavLink(string Label, string Href, bool OnDark = false, string? ActivePrefix = null) : Component
{
    protected override Widget Build(BuildContext context)
    {
        var path = context.PagePath;
        bool active = ActivePrefix is not null ? path.StartsWith(ActivePrefix) : path == Href;
        var color = (OnDark, active) switch
        {
            (true, true) => "#fff",
            (true, false) => "#a5b4fc",
            (false, true) => "#4338ca",
            (false, false) => "#475569",
        };
        return Link(Href, Text(Label, style: new TextStyle(Color: color, Weight: active ? 600 : 400)));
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
