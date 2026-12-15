using Site.Docs;

namespace Site.Pages;

[Region("/regions/site-releases/{Scope}")]
public sealed partial record SiteReleasesRegion(string Scope, string? Sort = null) : Region
{
    public override string? Key => $"site-releases-{Scope}";

    protected override Widget Placeholder() =>
        Text("Loading releases...", style: TextStyle.Muted);

    [Load]
    public Widget Load()
    {
        var releases = Sort == "size"
            ? [.. ReleaseCatalog.Samples.OrderBy(r => r.SizeKb)]
            : ReleaseCatalog.Samples;

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Row(spacing: 8, children: [
                Text("Sort:", style: TextStyle.Muted),
                Button("Version", onPressed: Actions.Refresh(this with { Sort = null }),
                    variant: Sort is null ? ButtonVariant.Primary : ButtonVariant.Outline),
                Button("Size", onPressed: Actions.Refresh(this with { Sort = "size" }),
                    variant: Sort == "size" ? ButtonVariant.Primary : ButtonVariant.Outline),
            ]),
            DataList(releases, [
                new DataColumn<ReleaseRow>("Version", r => Mono(r.Version)) { Width = ColumnWidth.Auto, Sticky = true },
                new DataColumn<ReleaseRow>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() },
                new DataColumn<ReleaseRow>("Status", r => r.Status == Status.Warning ? StatusDot(r.Status, r.StatusText) : Text(r.StatusText)),
                new DataColumn<ReleaseRow>("Size", r => Tabular($"{r.SizeKb:N0} kB")) { AlignEnd = true },
            ], rowKey: r => $"{Scope}-release-{r.Version.Replace('.', '-')}", maxHeight: Scope == "gallery" ? 240 : null),
        ]);
    }
}

[Region("/regions/playground")]
public sealed partial record PlaygroundRegion(string? Tab = null) : Region
{
    public static readonly Signal<string> OverlayAction = new("playgroundOverlayAction");
    public static readonly Signal<string> InviteEmail = new("playgroundInviteEmail");

    protected override Widget Placeholder() =>
        Text("Loading workbench...", style: TextStyle.Muted);

    [Load]
    public Widget Load(PlaygroundStore store)
    {
        var active = NormalizeTab(Tab);
        var (demo, code) = active switch
        {
            "region" => (RegionDemo(), RegionCode),
            "overlays" => (OverlaysDemo(), OverlaysCode),
            "theming" => (ThemingDemo(), ThemingCode),
            "client" => (ClientDemo(), ClientCode),
            _ => (PatchDemo(store.Count), PatchCode),
        };

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                TabButton("Keyed patch", null, active == "patch"),
                TabButton("Region table", "region", active == "region"),
                TabButton("Overlays", "overlays", active == "overlays"),
                TabButton("Scoped theme", "theming", active == "theming"),
                TabButton("Browser lambdas", "client", active == "client"),
            ]),
            Split(
                Breakpoint.Md,
                primary: demo,
                secondary: new CodeBlock(code, "csharp"),
                secondaryWidth: Length.Percent(50),
                spacing: Space.Lg),
        ]);
    }

    [Command("POST /inc")]
    public Patch Increment(PlaygroundStore store) =>
        Patch.Widgets(new PlaygroundCounterCard(store.Add(1), Actions.Decrement(), Actions.Increment(), Actions.Reset()))
            .WithViewTransition(this);

    [Command("POST /dec")]
    public Patch Decrement(PlaygroundStore store) =>
        Patch.Widgets(new PlaygroundCounterCard(store.Add(-1), Actions.Decrement(), Actions.Increment(), Actions.Reset()))
            .WithViewTransition(this);

    [Command("POST /reset")]
    public Patch Reset(PlaygroundStore store) =>
        Patch.Widgets(new PlaygroundCounterCard(store.Reset(), Actions.Decrement(), Actions.Increment(), Actions.Reset()))
            .WithViewTransition(this);

    private Widget TabButton(string label, string? tab, bool selected) =>
        Button(label, onPressed: Actions.Refresh(this with { Tab = tab }),
            variant: selected ? ButtonVariant.Primary : ButtonVariant.Outline);

    private static string NormalizeTab(string? tab) => tab switch
    {
        "region" or "overlays" or "theming" or "client" => tab,
        _ => "patch",
    };

    private Widget PatchDemo(int count) =>
        Panel("Server-patched counter", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: [
            Text("Clicks post to a Region command and morph only the counter card by key.", style: TextStyle.Muted),
            new PlaygroundCounterCard(count, Actions.Decrement(), Actions.Increment(), Actions.Reset()),
        ]));

    private static Widget RegionDemo() =>
        Panel("Sortable releases table", new SiteReleasesRegion("playground"));

    private static Widget OverlaysDemo() =>
        Panel("Invoker overlays", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: [
            Text("Overlays open natively via commandfor and command without a server round trip.", style: TextStyle.Muted),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Popover("pg-popover", Text("Popover"), Text("Press Escape or click outside to dismiss.")),
                Menu("pg-menu", "Menu", [
                    new MenuItem("Duplicate", Js(() => OverlayAction.Value = "Duplicated")),
                    new MenuItem("Archive", Js(() => OverlayAction.Value = "Archived")),
                    new MenuItem("Delete", Js(() => OverlayAction.Value = "Deleted")) { Danger = true },
                ]),
                Button("Dialog", variant: ButtonVariant.Outline, command: Command.ShowModal("pg-dialog")),
                Button("Sheet", variant: ButtonVariant.Accent, command: Command.ShowModal("pg-sheet")),
            ]),
            Text(() => "Last action: " + OverlayAction.Value, style: TextStyle.Muted)
                .Show(() => OverlayAction.Value != "")
                .Signals("{playgroundOverlayAction: ''}", ifMissing: true),
            Dialog("pg-dialog", "Invite a teammate",
                Field("Email", TextField(InviteEmail, type: InputType.Email, placeholder: "ada@example.com"),
                    hint: "Receives a seven-day invite link."),
                actions: [
                    Button("Cancel", variant: ButtonVariant.Ghost, command: Command.Close("pg-dialog")),
                    Button("Send invite", onPressed: Js(() => OverlayAction.Value = "Invited"), command: Command.Close("pg-dialog")),
                ]),
            Sheet("pg-sheet", "Sheet behaviour",
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                    StatusDot(Status.Success, "Native top-layer dialog"),
                    Text("On narrow screens this sheet docks at the bottom and closes with a downward swipe.", style: TextStyle.Muted),
                ]),
                actions: [Button("Done", command: Command.Close("pg-sheet"))]),
        ]));

    private static Widget ThemingDemo() =>
        AutoGrid(Length.Rem(13), spacing: Space.Md, children: [
            ThemeCard("Drafting default", "Boxed panels, teal accent, browser-resolved light and dark tokens."),
            Theme(WarmScoped, Column(children: [
                ThemeCard("Warm ruled scope", "Style query switches PanelStyle to ruled and shifts the accent."),
            ])),
        ]);

    private static Widget ClientDemo()
    {
        var preview = new PreviewCardSignals();
        var alpha = new TileCounter { InstanceKey = "alpha" };
        var beta = new TileCounter { InstanceKey = "beta" };

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Text("Translated browser lambdas", style: TextStyle.Title),
                Text("Buttons mutate ClientSignals directly in the browser with zero network requests.", style: TextStyle.Muted),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Button("Toggle highlight", onPressed: () => { preview.Highlight = !preview.Highlight; preview.Clicks++; }),
                    Button("Toggle scale", onPressed: () => { preview.Scale = preview.Scale > 1.0 ? 1.0 : 1.02; preview.Clicks++; },
                        variant: ButtonVariant.Outline),
                ]),
                Text(() => $"Client interactions: {preview.Clicks}", style: TextStyle.Muted),
            ]))
            .Signals(preview, ifMissing: true)
            .ClassWhen("site-preview-active", () => preview.Highlight)
            .Style(() => new() { Transform = Hyper.Css.Scale(preview.Scale) }),

            AutoGrid(Length.Rem(12), spacing: Space.Md, children: [
                Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                    Text("Instance alpha", style: TextStyle.Title),
                    Button("Increment alpha", onPressed: () => alpha.Count++, variant: ButtonVariant.Outline),
                    Text(() => $"alpha count: {alpha.Count}", style: TextStyle.Muted),
                ])).Signals(alpha, ifMissing: true),
                Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                    Text("Instance beta", style: TextStyle.Title),
                    Button("Increment beta", onPressed: () => beta.Count++, variant: ButtonVariant.Outline),
                    Text(() => $"beta count: {beta.Count}", style: TextStyle.Muted),
                ])).Signals(beta, ifMissing: true),
            ]),
        ]);
    }

    private static Widget ThemeCard(string title, string body) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
            Text(title, style: TextStyle.Title),
            Text(body, style: TextStyle.Muted),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                Button("Primary", onPressed: () => { }),
                Button("Accent", onPressed: () => { }, variant: ButtonVariant.Accent),
            ]),
        ]));

    private const string PatchCode = """
        [Command("POST /inc")]
        public Patch Increment(PlaygroundStore store) =>
            Patch.Widgets(
                new PlaygroundCounterCard(
                    store.Add(1),
                    Actions.Decrement(),
                    Actions.Increment(),
                    Actions.Reset()))
                .WithViewTransition(this);

        public sealed partial record PlaygroundCounterCard(
            int Count, Expr Dec, Expr Inc, Expr Reset)
            : Component
        {
            public override string? Key => "playground-counter";

            protected override Widget Build() =>
                Row(mainAxisSize: MainAxisSize.Min, spacing: 8,
                    children: [
                        Button("-", onPressed: Dec,
                            variant: ButtonVariant.Outline),
                        Tabular($"{Count}",
                            style: TextStyle.Title),
                        Button("+", onPressed: Inc),
                        Button("Reset", onPressed: Reset,
                            variant: ButtonVariant.Ghost),
                    ]);
        }
        """;

    private const string RegionCode = """
        [Region("/regions/site-releases/{Scope}")]
        public sealed partial record SiteReleasesRegion(
            string Scope, string? Sort = null) : Region
        {
            [Load]
            public Widget Load() =>
                Column(spacing: 12, children: [
                    Row(spacing: 8, children: [
                        Button("Version",
                            onPressed: Actions.Refresh(
                                this with { Sort = null })),
                        Button("Size",
                            onPressed: Actions.Refresh(
                                this with { Sort = "size" })),
                    ]),
                    DataList(releases, [
                        new("Version", r => Mono(r.Version)),
                        new("Summary", r => Text(r.Summary))
                            { Width = ColumnWidth.Flex() },
                        new("Size", r => Tabular($"{r.SizeKb} kB"))
                            { AlignEnd = true },
                    ]),
                ]);
        }
        """;

    private const string OverlaysCode = """
        Wrap(spacing: Space.Sm, children: [
            Popover("pg-popover", Text("Popover"),
                Text("Press Escape or click outside.")),
            Menu("pg-menu", "Menu", [
                new MenuItem("Duplicate",
                    Js(() => Action.Value = "Duplicated")),
                new MenuItem("Delete",
                    Js(() => Action.Value = "Deleted"))
                    { Danger = true },
            ]),
            Button("Dialog", variant: ButtonVariant.Outline,
                command: Command.ShowModal("pg-dialog")),
            Button("Sheet", variant: ButtonVariant.Accent,
                command: Command.ShowModal("pg-sheet")),
        ]);
        """;

    private const string ThemingCode = """
        public static ThemeData WarmScoped { get; } =
            (Drafting.Theme with { Name = "warm" })
                .With(Colors.Accent, "#c2410c", "#fb923c")
                .With(Tokens.PanelStyle, "ruled");

        Theme(WarmScoped, Column(children: [
            ThemeCard("Warm ruled scope", "..."),
        ]));
        """;

    private const string ClientCode = """
        [SignalName("_preview")]
        public sealed class PreviewCardSignals
            : ClientSignals
        {
            public bool Highlight { get; set; }
            public double Scale { get; set; } = 1.0;
            public int Clicks { get; set; }
        }

        Card(Column(children: [
            Button("Toggle highlight", onPressed: () =>
            {
                preview.Highlight = !preview.Highlight;
                preview.Clicks++;
            }),
            Text(() => $"Clicks: {preview.Clicks}"),
        ]))
        .Signals(preview, ifMissing: true)
        .ClassWhen("site-preview-active",
            () => preview.Highlight)
        .Style(() => new()
        {
            Transform = Css.Scale(preview.Scale),
        });

        var alpha = new TileCounter { InstanceKey = "alpha" };
        var beta = new TileCounter { InstanceKey = "beta" };
        """;
}

public sealed partial record PlaygroundCounterCard(int Count, Expr Dec, Expr Inc, Expr Reset) : Component
{
    public override string? Key => "playground-counter";

    protected override Widget Build() =>
        Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
            Button("−", onPressed: Dec, variant: ButtonVariant.Outline).Attr("aria-label", "Decrease count"),
            SizedBox(width: 52, child: Center(Tabular($"{Count}", style: TextStyle.Title))),
            Button("+", onPressed: Inc).Attr("aria-label", "Increase count"),
            Button("Reset", onPressed: Reset, variant: ButtonVariant.Ghost),
        ]);
}
