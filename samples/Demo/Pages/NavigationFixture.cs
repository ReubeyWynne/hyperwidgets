namespace Demo.Pages;

public sealed partial record NavigationFixture : Page
{
    public override string Title => "Navigation start";

    protected override Widget Scaffold() =>
        Column(children: [
            Link(new Destination(), Text("Open destination")),
            Link(new Destination(redirect: true), Text("Open via redirect")),
        ]);

    [Route("GET /navigation-fixture", Group = "navigation-fixture")]
    public sealed partial record Start
    {
        public static NavigationFixture Handle(Start route) => new();
    }

    [Route("GET /navigation-fixture/destination", Group = "navigation-fixture")]
    public sealed partial record Destination(bool filtered = false, bool redirect = false)
    {
        public static PatchOrDocument Handle(Destination route)
        {
            var patch = Patch.Widgets(FilterResult(route.filtered)) + Patch.PushUrl(new Destination(route.filtered));
            return route.redirect
                ? patch.WithDocumentAt(new Destination(route.filtered))
                : patch.WithDocument(new DestinationPage(route.filtered));
        }
    }

    private static Widget FilterResult(bool filtered) =>
        Text(filtered ? "Filtered results" : "All results", key: "filter-result");

    private sealed partial record DestinationPage(bool Filtered) : Page
    {
        public override string Title => "Navigation destination";

        protected override Widget Scaffold() =>
            Column(children: [
                FilterResult(Filtered),
                Link(new Destination(filtered: true), Text("Filter results"), navigation: LinkNavigation.Datastar),
            ]);
    }
}
