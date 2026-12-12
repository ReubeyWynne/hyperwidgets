namespace Site.Pages;

public sealed partial record KitGalleryPage(SiteOrigin Origin) : Page
{
    public static readonly Signal<string> LastAction = new("kitGalleryAction");
    public static readonly Signal<string> Email = new("kitGalleryEmail");

    public override string Title => "Kit gallery | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/kit",
        "Hyper.UI buttons, density, native invoker overlays, responsive tables and scoped themes.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Headline("Kit gallery"),
                Text("Adaptive controls built from core primitives in @layer hw.components. Resize the viewport to see the shell drawer, stacked table rows and bottom sheet.",
                    style: TextStyle.Muted),
            ]),

            Panel("Buttons and density", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 14, children: [
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Button("Primary", onPressed: Js(() => LastAction.Value = "Primary")),
                    Button("Accent", onPressed: Js(() => LastAction.Value = "Accent"), variant: ButtonVariant.Accent),
                    Button("Outline", onPressed: Js(() => LastAction.Value = "Outline"), variant: ButtonVariant.Outline),
                    Button("Ghost", onPressed: Js(() => LastAction.Value = "Ghost"), variant: ButtonVariant.Ghost),
                    Button("Danger", onPressed: Js(() => LastAction.Value = "Danger"), variant: ButtonVariant.Danger),
                    Button("Disabled"),
                ]),
                Wrap(spacing: Space.Md, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    WithDensity(Density.Compact, Button("Compact control", onPressed: Js(() => LastAction.Value = "Compact"), variant: ButtonVariant.Outline)),
                    Button("Default control", onPressed: Js(() => LastAction.Value = "Default"), variant: ButtonVariant.Outline),
                    WithDensity(Density.Comfortable, Button("Comfortable control", onPressed: Js(() => LastAction.Value = "Comfortable"), variant: ButtonVariant.Outline)),
                ]),
            ])),

            Panel("Native overlays", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: [
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Popover("kit-info", Text("Popover"), Text("Positioned with CSS anchor positioning. Press Escape to close.")),
                    Menu("kit-menu", "Menu", [
                        new MenuItem("Duplicate", Js(() => LastAction.Value = "Duplicated")),
                        new MenuItem("Archive", Js(() => LastAction.Value = "Archived")),
                        MenuItem.Link("Read kit guide", new DocPage.Show("kit")),
                        new MenuItem("Delete", Js(() => LastAction.Value = "Deleted")) { Danger = true },
                    ]),
                    Button("Dialog", variant: ButtonVariant.Outline, command: Command.ShowModal("kit-dialog")),
                    Button("Sheet", variant: ButtonVariant.Accent, command: Command.ShowModal("kit-sheet")),
                    Text(() => "Last action: " + LastAction.Value, style: TextStyle.Muted)
                        .Show(() => LastAction.Value != "")
                        .Signals("{kitGalleryAction: ''}", ifMissing: true),
                ]),
            ])),

            Dialog("kit-dialog", "Invite a teammate",
                Field("Email", TextField(Email, type: InputType.Email, placeholder: "ada@example.com"),
                    hint: "They get a link that works for 7 days."),
                actions: [
                    Button("Cancel", variant: ButtonVariant.Ghost, command: Command.Close("kit-dialog")),
                    Button("Send invite", onPressed: Js(() => LastAction.Value = "Invited"), command: Command.Close("kit-dialog")),
                ]),

            Sheet("kit-sheet", "Cluster health",
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                    StatusDot(Status.Success, "Primary database connected"),
                    StatusDot(Status.Warning, "One replica is syncing"),
                    Text("On phones this sheet docks at the bottom and closes with a downward swipe.", style: TextStyle.Muted),
                ]),
                actions: [Button("Done", command: Command.Close("kit-sheet"))]),

            Panel("Native data table", new SiteReleasesRegion("gallery")),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Heading(HeadingLevel.H2, "Scoped themes", style: TextStyle.Headline).Class("ui-heading"),
                AutoGrid(Length.Rem(15), spacing: Space.Md, children: [
                    Theme(Brightness.Light, ThemeSample("Always light")),
                    Theme(Brightness.Dark, ThemeSample("Always dark")),
                    Theme(WarmScoped, Column(children: [ThemeSample("Warm ruled scope")])),
                ]),
            ]),
        ]);

    private static Widget ThemeSample(string title) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
            Text(title, style: TextStyle.Title),
            Text("Colours resolve in CSS without server branching.", style: TextStyle.Muted),
            StatusDot(Status.Warning, "Review needed"),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                Button("Primary", onPressed: () => { }),
                Button("Accent", onPressed: () => { }, variant: ButtonVariant.Accent),
                Button("Outline", onPressed: () => { }, variant: ButtonVariant.Outline),
            ]),
        ]));

    [Route("GET /kit")]
    public sealed partial record Show
    {
        public static KitGalleryPage Handle(Show route, SiteOrigin origin) => new(origin);
    }
}
