namespace Demo.Pages;

/// <summary>
/// The kit's adaptive widgets. Narrow the window to see the navigation become a drawer, the data list stack its columns
/// and the sheet dock at the bottom. None of it needs the server to know the viewport.
/// </summary>
public sealed partial record KitPage : Page
{
    public static readonly Signal<string> LastAction = new("lastAction");
    public static readonly Signal<int> Confirmed = new("confirmed");
    public static readonly Signal<string> Section = new("_section");
    public static readonly Signal<string> Email = new("email");
    public static readonly Signal<string> PaletteQuery = new("_paletteQuery");

    public static KitPage Sample() => new();

    public override string Title => "Kit";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            SectionTitle("Kit"),

            Panel("Overlays", Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Popover("kit-info", Text("Popover"), Text("Use Escape to close this popover.")),
                Menu("kit-menu", "Menu", [
                    new MenuItem("Duplicate", Js(() => LastAction.Value = "Duplicated")),
                    new MenuItem("Archive", Js(() => LastAction.Value = "Archived")),
                    new MenuItem("Delete", Js(() => LastAction.Value = "Deleted")) { Danger = true },
                ]),
                Tooltip("kit-tip", Button("Tooltip", variant: ButtonVariant.Outline, onPressed: Js(() => LastAction.Value = "Pressed")), "A hint popover. It leaves open menus alone."),
                Button("Dialog", variant: ButtonVariant.Outline, command: Command.ShowModal("kit-dialog")),
                Button("Sheet", variant: ButtonVariant.Accent, command: Command.ShowModal("kit-sheet")),
                Text(() => "Last action: " + LastAction.Value, style: TextStyle.Muted)
                    .Show(() => LastAction.Value != "")
                    .Signals("{lastAction: ''}", ifMissing: true),
            ])),

            Panel("Breadcrumbs", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                Breadcrumbs([new Crumb("Home", "/"), new Crumb("Projects", "/portfolio"), new Crumb("Hyperwidgets", "/kit"), new Crumb("Release notes")], key: "kit-crumbs"),
                Breadcrumbs([
                    new Crumb("الصفحة الرئيسية", "/"),
                    new Crumb("مشاريع التصميم والتطوير الطويلة جدا", "/portfolio"),
                    new Crumb("تقارير الإصدار الشهرية المفصلة للمهندسين", "/kit"),
                    new Crumb("ملاحظات الإصدار الأخيرة للنسخة الجديدة بالكامل"),
                ], label: "مسار الصفحة", key: "kit-crumbs-rtl").Attr("dir", "rtl").Attr("lang", "ar"),
            ])),

            Panel("Confirmation", Row(spacing: Space.Sm, children: [
                Button("Delete project", variant: ButtonVariant.Danger, command: Command.ShowModal("kit-confirm")),
                Text(() => "Confirmed " + Confirmed.Value + " times", style: TextStyle.Muted)
                    .Signals("{confirmed: 0}", ifMissing: true),
            ])),

            ConfirmDialog("kit-confirm", "Delete this project?", "The project and its releases are removed. You can't undo this.",
                Js(() => Confirmed.Value = Confirmed.Value + 1), confirmLabel: "Delete project"),

            Panel("Command palette", Row(spacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Button("Command palette", variant: ButtonVariant.Outline, command: Command.ShowModal("kit-palette")),
                Text("Press Ctrl+K or / to open.", style: TextStyle.Muted),
            ])),

            CommandPalette("kit-palette", PaletteQuery, [
                PaletteCommand.Action("Archive release", Js(() => LastAction.Value = "Archived from palette"),
                    description: "Mark the current draft release as archived.", group: "Actions", shortcut: "A"),
                PaletteCommand.Action("Publish release", onPressed: null,
                    description: "Unavailable until checks pass.", group: "Actions", disabled: true),
                PaletteCommand.Action("Duplicate draft", Js(() => LastAction.Value = "Duplicated from palette"),
                    description: "Create a copy of the release draft.", group: "Actions", shortcut: "D"),
                PaletteCommand.Link("Lazy list", new LazyPage.Show(),
                    description: "Open the incremental loading demo.", group: "Navigate"),
                PaletteCommand.Link("Virtual list", new VirtualPage.Show(),
                    description: "Open the fixed-height virtual column demo.", group: "Navigate"),
                PaletteCommand.Link("Todos", new TodosPage(),
                    description: "Open the keyed todos region demo.", group: "Navigate"),
            ], title: "Commands"),

            Panel("Tabs", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                Tabs("kit-tabs", Section, [
                    new TabPanel("overview", "Overview", Text("A summary of the release.")),
                    new TabPanel("changes", "Changes", Text("Swipe to close sheets. Menus stay within the window.")),
                    new TabPanel("notes", "Upgrade notes with a long label", Text("Nothing to do.")),
                ], "Release sections"),
                RouteTabs([new RouteTab("Kit", "/kit", true), new RouteTab("Lazy list", "/lazy", false), new RouteTab("Virtual list", "/virtual", false)], "Demo pages", key: "kit-route-tabs"),
            ])),

            Dialog("kit-dialog", "Invite a teammate",
                Field("Email", TextField(Email, type: InputType.Email, placeholder: "ada@example.com"), hint: "They get a link that works for 7 days."),
                actions: [
                    Button("Cancel", variant: ButtonVariant.Ghost, command: Command.Close("kit-dialog")),
                    Button("Send invite", onPressed: Js(() => LastAction.Value = "Invited"), command: Command.Close("kit-dialog")),
                ]),

            Sheet("kit-sheet", "Import status",
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                    StatusDot(Status.Warning, "One source is taking longer than expected"),
                    Text("Last successful import: 2 minutes ago.", style: TextStyle.Muted),
                ]),
                actions: [Button("Done", command: Command.Close("kit-sheet"))]),

            Panel("Releases", new ReleasesRegion("kit")),
        ]);

    /// <summary>The kit page with its sample releases.</summary>
    [Route("GET /kit")]
    public sealed partial record Show
    {
        public static KitPage Handle(Show route) => Sample();
    }
}

public sealed record Release(string Version, string Summary, Status Status, string StatusText, int SizeKb)
{
    public static IReadOnlyList<Release> Samples { get; } =
    [
        new("2.4.0", "Swipe to close sheets", Status.Success, "Shipped", 182),
        new("2.3.1", "Menus stay within the window", Status.Success, "Shipped", 176),
        new("2.3.0", "Theme options for labels", Status.Warning, "Rolling out", 175),
        new("2.2.0", "Data lists fit narrow screens", Status.Neutral, "Draft", 171),
    ];
}
