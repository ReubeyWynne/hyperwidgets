using Site.Docs;
namespace Site.Pages;

public sealed partial record KitGalleryPage(SiteOrigin Origin) : Page
{
    public override bool DocumentScroll => false;

    public static readonly Signal<string> LastAction = new("kitGalleryAction");
    public static readonly Signal<string> Email = new("kitGalleryEmail");
    public static readonly Signal<bool> GallerySwitch = new("_kitGallerySwitch");
    public static readonly Signal<string> GallerySize = new("_kitGallerySize");
    public static readonly Signal<string> GalleryTab = new("_kitGalleryTab");

    public override string Title => "Kit gallery | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/kit",
        "Hyper.UI buttons, density, typography, native invoker overlays, public-site primitives, tables and scoped themes.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Link(new HomePage.Show(), Text("Overview")),
                    Text("/"),
                    Text("Kit gallery"),
                ]).Class("site-breadcrumbs"),
                Headline("Kit gallery"),
                Text("Adaptive controls built from core primitives in @layer hw.components. Resize the viewport to inspect the shell drawer, stacked DataList rows, public-site splits and bottom sheet.",
                    style: TextStyle.Muted),
            ]),

            Section("Buttons and density", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 14, children: [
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

            Section("Typography and status", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 14, children: [
                Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 6, children: [
                    Label("Text roles and numeric formatting"),
                    Text("Display role", style: TextStyle.Display),
                    Text("Headline role", style: TextStyle.Headline),
                    Text("Title role", style: TextStyle.Title),
                    Text("Body text uses the root body token and keeps line measure comfortable."),
                    Text("Muted secondary description text.", style: TextStyle.Muted),
                    Wrap(spacing: Space.Md, runSpacing: Space.Xs, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        Mono(AppVersion),
                        Tabular("41,200 req/s"),
                        Text("Small role", style: TextStyle.Small),
                    ]),
                ]),
                Rule(),
                Wrap(spacing: Space.Lg, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    StatusDot(Status.Neutral, "Neutral"),
                    StatusDot(Status.Success, "Success"),
                    StatusDot(Status.Warning, "Warning"),
                    StatusDot(Status.Danger, "Danger"),
                ]),
            ])),

            Section("Native overlays", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: [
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
                        .Signals(LastAction, "", ifMissing: true),
                ]),
            ])),

            Panel("Dialog and menu source", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                SourceExamples.DialogTrigger.Build(),
                SourceExamples.KitDialog.Build(),
                SourceExamples.KitMenu.Build(),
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

            Section("Controls and affixes", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                Breadcrumbs([
                    new Crumb("Home", "/"),
                    new Crumb("Kit gallery"),
                ], key: "gallery-crumbs"),
                Wrap(spacing: Space.Md, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Switch(GallerySwitch, "Notifications", key: "gallery-switch"),
                    WithDensity(Density.Compact, Switch(GallerySwitch, "Compact switch", key: "gallery-switch-compact")),
                    IconButton(IconName.Settings, "Preferences", variant: ButtonVariant.Outline, command: Command.ShowModal("gallery-compact")),
                    AdaptiveButton(IconName.Check, "Confirm", variant: ButtonVariant.Outline, command: Command.ShowModal("gallery-confirm")),
                    Tooltip("gallery-tip", Button("Tooltip", variant: ButtonVariant.Outline, onPressed: Js(() => LastAction.Value = "Tooltip button")), "Hint shown on hover and keyboard focus."),
                ]),
                ConstrainedBox(maxWidth: 320, child: Field("Width", FieldAffix(
                    TextField(GallerySize, placeholder: "240", key: "gallery-size"), suffix: "px"),
                    hint: "FieldAffix aligns height with density tokens.", controlId: "gallery-size")),
                ConstrainedBox(maxWidth: 320, child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                    Text("Release upload (64%)", style: TextStyle.Muted),
                    Progress("Release upload", 64, key: "gallery-progress"),
                    Text("Syncing replicas", style: TextStyle.Muted),
                    Progress("Syncing replicas", key: "gallery-progress-indeterminate"),
                ])),
                Tabs("gallery-tabs", GalleryTab, [
                    new TabPanel("summary", "Summary", Text("Switch, FieldAffix, IconButton, AdaptiveButton and CompactDialog now share consistent hooks and density.")),
                    new TabPanel("errors", "Error states", Switch(GallerySwitch, "Required acknowledgement", key: "gallery-switch-invalid", invalid: true)),
                ], "Gallery control examples"),
            ]).Signals("{_kitGallerySwitch: false, _kitGallerySize: '240'}", ifMissing: true)),

            CompactDialog("gallery-compact", "Preferences",
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                    Switch(GallerySwitch, "Receive email updates"),
                    Text("CompactDialog keeps actions visible while the body scrolls.", style: TextStyle.Muted),
                ]),
                actions: [Button("Done", command: Command.Close("gallery-compact"))]),

            ConfirmDialog("gallery-confirm", "Reset preview?", "This resets the preview state in your browser.",
                Js(() => LastAction.Value = "Reset confirmed"), confirmLabel: "Reset"),

            Section("Native data table", new SiteReleasesRegion("gallery")),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Wrap(spacing: Space.Md, runSpacing: Space.Xs, alignment: MainAxisAlignment.SpaceBetween, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Heading(HeadingLevel.H2, "Public-site primitives", style: TextStyle.Headline).Class("ui-heading"),
                    Link("/docs/kit#the-public-site-kit-uses-normal-document-flow", Text("Public-site docs"), navigation: LinkNavigation.Document).Class("site-anchor"),
                ]),
                SiteHero(
                    content: Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                        Text("SiteHero split layout", style: TextStyle.Title),
                        Text("Places copy beside art-directed media above 48rem without fixing hero height to the viewport.", style: TextStyle.Muted),
                    ]),
                    media: Image(new ImageSource("/images/skirmish.png", 1280, 800), "Skirmish strategy map rendered in SiteHero", ImageLoading.Lazy).Class("site-shot"),
                    layout: SiteHeroLayout.Split),
                SiteGallery([
                    GalleryCard("/images/skirmish.png", "Skirmish multiplayer canvas", "War Table override in @layer hw.app"),
                    GalleryCard("/images/portfolio.png", "Fieldwork Studio portfolio", "Editorial SiteHeader and SiteGallery"),
                ]),
            ]),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Heading(HeadingLevel.H2, "Scoped themes and container style tokens", style: TextStyle.Headline).Class("ui-heading"),
                Text("Subtree themes switch colours and label styles. The gallery’s CSS gives warm and blueprint cards ruled borders.",
                    style: TextStyle.Muted),
                AutoGrid(Length.Rem(15), spacing: Space.Md, children: [
                    Theme(Brightness.Light, ThemeSample("Always light")),
                    Theme(Brightness.Dark, ThemeSample("Always dark")),
                    Theme(WarmScoped, Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [ThemeSample("Warm ruled scope")]).Class("site-ruled-cards")),
                    Theme(MonoRuledScoped, Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [ThemeSample("Mono + ruled scope")]).Class("site-ruled-cards")),
                ]),
            ]),
        ]);

    private static Widget Section(string title, Widget content) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Heading(HeadingLevel.H2, title, style: TextStyle.Headline).Class("ui-heading"),
            Card(content),
        ]);

    private static Widget GalleryCard(string src, string alt, string caption) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
            Image(new ImageSource(src, 1280, 800), alt, ImageLoading.Lazy).Class("site-shot"),
            Text(caption, style: TextStyle.Muted),
        ]));

    private static Widget ThemeSample(string title) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
            Label("Scoped token preview"),
            Text(title, style: TextStyle.Title),
            Text("Colours and panel borders resolve in CSS.", style: TextStyle.Muted),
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
