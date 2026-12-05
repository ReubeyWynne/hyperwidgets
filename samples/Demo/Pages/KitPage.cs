namespace Demo.Pages;

/// <summary>
/// The kit's adaptive widgets. Narrow the window to see the navigation become a drawer, the data list become cards
/// and the sheet dock at the bottom. None of it needs the server to know the viewport.
/// </summary>
public sealed partial record KitPage(IReadOnlyList<Release> Releases) : Page
{
    public static readonly Signal<string> LastAction = new("lastAction");
    public static readonly Signal<string> Email = new("email");

    public static KitPage Sample() => new(Release.Samples);

    public override string Title => "Kit";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            SectionTitle("Kit"),
            Text("Popovers, menus, dialogs and sheets open through HTML invoker commands, so they need no script. " +
                 "The sheet is a native scroll container: on a phone, swipe it down to close it.", style: TextStyle.Muted),

            Panel("Overlays", Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Popover("kit-info", Text("Popover"), ConstrainedBox(maxWidth: 260, child: Column(spacing: 6, children: [
                    Label("Anchored"),
                    Text("CSS anchor positioning places this below its button, and flips it when there is no room."),
                ]))),
                Menu("kit-menu", "Menu", [
                    new MenuItem("Duplicate", Js(() => LastAction.Value = "Duplicated")),
                    new MenuItem("Archive", Js(() => LastAction.Value = "Archived")),
                    new MenuItem("Delete", Js(() => LastAction.Value = "Deleted")) { Danger = true },
                ]),
                Button("Dialog", variant: ButtonVariant.Outline, command: Command.ShowModal("kit-dialog")),
                Button("Sheet", variant: ButtonVariant.Accent, command: Command.ShowModal("kit-sheet")),
                Text(() => LastAction.Value == "" ? "No action yet" : "Last action: " + LastAction.Value, style: TextStyle.Muted)
                    .Signals("{lastAction: ''}", ifMissing: true),
            ])),

            Dialog("kit-dialog", "Invite a teammate",
                Field("Email", TextField(Email, type: InputType.Email, placeholder: "ada@example.com"), hint: "They get a link that works for 7 days."),
                actions: [
                    Button("Cancel", variant: ButtonVariant.Ghost, command: Command.Close("kit-dialog")),
                    Button("Send invite", onPressed: Js(() => LastAction.Value = "Invited"), command: Command.Close("kit-dialog")),
                ]),

            Sheet("kit-sheet", "Filters",
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                    Text("On a phone this panel is a bottom sheet that follows your finger. On a wide window it is a dialog."),
                    StatusDot(Status.Success, "Synced 2 minutes ago"),
                    StatusDot(Status.Warning, "One source is slow"),
                ]),
                actions: [Button("Done", command: Command.Close("kit-sheet"))]),

            Panel("Releases", trailing: StatusDot(Status.Success, "Live"), child:
                DataList(Releases, [
                    new DataColumn<Release>("Version", r => Mono(r.Version)) { Width = ColumnWidth.Auto },
                    new DataColumn<Release>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() },
                    new DataColumn<Release>("Status", r => StatusDot(r.Status, r.StatusText)),
                    new DataColumn<Release>("Size", r => Mono($"{r.SizeKb:N0} kB")) { AlignEnd = true },
                ], rowKey: r => "release-" + r.Version.Replace('.', '-'))),

            WithDensity(Density.Compact, Panel("Compact density", Row(spacing: 8, children: [
                Expanded(TextField(Email, placeholder: "Search")),
                Button("Find"),
            ]))),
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
        new("2.4.0", "Sheets that follow the finger", Status.Success, "Shipped", 182),
        new("2.3.1", "Anchor-positioned menus", Status.Success, "Shipped", 176),
        new("2.3.0", "Container style queries for labels", Status.Warning, "Rolling out", 175),
        new("2.2.0", "Subgrid data lists", Status.Neutral, "Draft", 171),
    ];
}
