namespace Demo.Pages;

/// <summary>A small workspace using the same navigation links in the rail and bottom bar.</summary>
public sealed partial record WorkspaceShellPage(string Area, bool Bounded = false, bool Notice = false) : Page
{
    private static readonly (string Name, IconName Icon)[] Areas =
        [("Overview", IconName.Home), ("Work", IconName.Folder), ("People", IconName.User),
         ("Time", IconName.Clock), ("Settings", IconName.Settings)];

    public override string Title => Area;
    public override bool DocumentScroll => !Bounded;
    public override PageScripts Scripts => PageScripts.None;

    protected override Widget Scaffold() =>
        AppShellFrame(
            header: Link(new Show(), Text("Studio", TextStyle.Title)).Part("app-shell-brand"),
            navigation: Areas.Select(item => NavItem(item.Name, new Show(item.Name, Bounded),
                item.Name == Area, icon: item.Icon)).ToArray(),
            body: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
                // The page owns its action independently of the header and navigation.
                Row(spacing: 12, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Headline(Area),
                    Link("#workspace-note", Text("Add a note")).Class("ui-btn ui-outline"),
                ]).Class("workspace-shell-heading"),
                .. Enumerable.Range(1, 24).Select(number =>
                    Column(spacing: 8, children: [Text($"Work item {number}"), Rule()])),
                Column(spacing: 8, crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    Label("Workspace note"),
                    TextField("note", key: "workspace-note").Attr("aria-label", "Workspace note"),
                ]),
                Notice ? ToastRegion("workspace-notifications", [
                    Toast("workspace-notice", "Workspace ready", dismissible: false),
                ]).Class("workspace-shell-toasts") : null,
            ]).Class("workspace-shell-content"),
            navigationLabel: "Workspace");

    [Route("GET /workspace-shell", Group = "workspace-shell")]
    public sealed partial record Show(string area = "Overview", bool bounded = false, bool notice = false)
    {
        public static WorkspaceShellPage Handle(Show route) =>
            new(Areas.Any(item => item.Name == route.area) ? route.area : "Overview", route.bounded, route.notice);
    }
}
