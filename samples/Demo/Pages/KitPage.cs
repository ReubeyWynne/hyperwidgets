namespace Demo.Pages;

/// <summary>
/// The kit's adaptive widgets. Narrow the window to see the navigation become a drawer, the data list stack its columns
/// and the sheet dock at the bottom. None of it needs the server to know the viewport.
/// </summary>
public sealed partial record KitPage(
    IReadOnlyList<Choice<string>>? TeamSelected = null,
    string? TeamMessage = null) : Page
{
    public static readonly Signal<string> LastAction = new("lastAction");
    public static readonly Signal<int> Confirmed = new("confirmed");
    public static readonly Signal<string> Section = new("_section");
    public static readonly Signal<string> Email = new("email");
    public static readonly Signal<string> PaletteQuery = new("_paletteQuery");
    public static readonly Signal<DateOnly> ReleaseDate = new("releaseDate");
    public static readonly Signal<string> SavedDate = new("savedDate");
    public static readonly Signal<bool> SwitchOn = new("_switchOn");
    public static readonly Signal<string> AffixValue = new("_affixValue");
    public static readonly Signal<string> RangeStart = new("rangeStart");
    public static readonly Signal<string> RangeEnd = new("rangeEnd");
    public static readonly Signal<string> SavedRange = new("savedRange");
    public static readonly Signal<string> SelectedReviewer = new("selectedReviewer");
    public static readonly Signal<string> SavedReviewer = new("savedReviewer");
    public static readonly Signal<string> RemoteReviewer = new("remoteReviewer");
    public static readonly Signal<string> SavedRemoteReviewer = new("savedRemoteReviewer");
    public static readonly Signal<string[]> TeamReviewers = new("teamReviewers");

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

            Panel("Aligned controls", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Wrap(spacing: Space.Md, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Switch(SwitchOn, "Alerts", key: "kit-switch"),
                    WithDensity(Density.Compact, Switch(SwitchOn, "Compact alerts", key: "kit-switch-compact")),
                    Switch(SwitchOn, "Invalid switch", key: "kit-switch-invalid", invalid: true),
                    IconButton(IconName.Settings, "Open compact dialog", variant: ButtonVariant.Outline, command: Command.ShowModal("kit-compact"), key: "kit-icon-btn"),
                    AdaptiveButton(IconName.Check, "Apply settings", variant: ButtonVariant.Outline, onPressed: Js(() => LastAction.Value = "Applied settings")).Attr("id", "kit-adaptive-btn"),
                ]),
                ConstrainedBox(maxWidth: 320, child: Field("Amount", FieldAffix(
                    TextField(AffixValue, placeholder: "120", invalid: true, key: "kit-affix-input"),
                    prefix: "$", suffix: "USD"), controlId: "kit-affix-input")),
            ]).Signals("{_switchOn: false, _affixValue: ''}", ifMissing: true)),

            CompactDialog("kit-compact", "Compact preferences",
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                    Switch(SwitchOn, "Email alerts"),
                    Text("Scrollable compact body with persistent actions.", style: TextStyle.Muted),
                ]),
                actions: [Button("Done", command: Command.Close("kit-compact"))]),

            Panel("Notifications", Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Button("Notify saved", variant: ButtonVariant.Outline, onPressed: Send(new SendToast("saved"))),
                Button("Notify with action", variant: ButtonVariant.Outline, onPressed: Send(new SendToast("action"))),
                Button("Notify alert", variant: ButtonVariant.Danger, onPressed: Send(new SendToast("alert"))),
            ])),

            ToastRegion("kit-toasts", maxVisible: 3),
            Panel("Date entry", Form(spacing: Space.Sm, onSubmit: Send(new SaveDate()), children: [
                Field("Release date", DateField(ReleaseDate, min: new DateOnly(2024, 1, 1), max: new DateOnly(2026, 12, 31),
                    required: true, key: "kit-date"), hint: "Accepts dates from 2024 to 2026, including leap days."),
                Row(spacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    SubmitButton("Save date"),
                    Text(() => "Saved date: " + SavedDate.Value, style: TextStyle.Muted)
                        .Show(() => SavedDate.Value != ""),
                ]),
            ]).Signals("{releaseDate: '2024-02-29', savedDate: ''}", ifMissing: true)),

            Panel("Date range", Form(spacing: Space.Sm, onSubmit: Send(new SaveRange()), children: [
                DateRange("kit-range", "Release window", RangeStart, RangeEnd,
                    min: new DateOnly(2024, 1, 1), max: new DateOnly(2026, 12, 31),
                    allowOpenStart: true, allowOpenEnd: true,
                    hint: "Leave either bound empty for an open range. Equal dates are allowed."),
                Row(spacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    SubmitButton("Save range"),
                    Text(() => "Saved range: " + SavedRange.Value, style: TextStyle.Muted)
                        .Show(() => SavedRange.Value != ""),
                ]),
            ]).Signals("{rangeStart: '2024-06-01', rangeEnd: '2024-06-15', savedRange: ''}", ifMissing: true)),

            Panel("Tree", Tree("kit-tree", [
                new TreeNode("tree-src", "src")
                {
                    Expanded = true,
                    Icon = IconName.Folder,
                    OnSelect = Js(() => LastAction.Value = "Selected src"),
                    Children = [
                        new TreeNode("tree-components", "components")
                        {
                            Expanded = false,
                            Icon = IconName.Folder,
                            OnSelect = Js(() => LastAction.Value = "Selected components"),
                            Children = [
                                new TreeNode("tree-button", "Button.cs")
                                {
                                    Icon = IconName.File,
                                    OnSelect = Js(() => LastAction.Value = "Selected Button.cs"),
                                },
                            ],
                        },
                        new TreeNode("tree-program", "Program.cs")
                        {
                            Selected = true,
                            Icon = IconName.File,
                            OnSelect = Js(() => LastAction.Value = "Selected Program.cs"),
                        },
                    ],
                },
                new TreeNode("tree-readme", "README.md")
                {
                    Icon = IconName.File,
                    OnSelect = Js(() => LastAction.Value = "Selected README.md"),
                },
                new TreeNode("tree-services", "services (lazy)")
                {
                    Icon = IconName.Folder,
                    LoadChildren = new LoadTreeBranch("services"),
                },
                new TreeNode("tree-archive", "archive (retry)")
                {
                    Icon = IconName.Folder,
                    LoadChildren = new LoadTreeBranch("archive", DelayMs: 120, FailOnce: true),
                },
            ], "Project files")),

            Panel("Searchable selection", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                Form(spacing: Space.Sm, onSubmit: Send(new SaveReviewer()), children: [
                    Field("Reviewer", SearchChoice(SelectedReviewer, null, "reviewer", ReviewerChoices,
                        placeholder: "Search reviewers...", key: "kit-combobox"),
                        controlId: "kit-combobox-input",
                        hint: "Includes duplicate labels keyed by distinct IDs."),
                    Row(spacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        SubmitButton("Save reviewer"),
                        Text(() => "Saved reviewer: " + SavedReviewer.Value, style: TextStyle.Muted)
                            .Show(() => SavedReviewer.Value != ""),
                    ]),
                ]).Signals("{selectedReviewer: '', savedReviewer: ''}", ifMissing: true),
                Form(spacing: Space.Sm, onSubmit: Send(new SaveRemoteReviewer()), children: [
                    Field("Remote reviewer", SearchChoice(RemoteReviewer, null, "remoteReviewer",
                        q => new LookupReviewers(q.Text, q.Limit, q.Cursor),
                        placeholder: "Search remote reviewers...",
                        limit: 4,
                        debounceMs: 80,
                        key: "kit-remote-combobox"),
                        controlId: "kit-remote-combobox-input",
                        hint: "Loads paged options over GET. Type 'retry' to trigger a one-time failure."),
                    Row(spacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        SubmitButton("Save remote reviewer"),
                        Text(() => "Saved remote reviewer: " + SavedRemoteReviewer.Value, style: TextStyle.Muted)
                            .Show(() => SavedRemoteReviewer.Value != ""),
                    ]),
                ]).Signals("{remoteReviewer: '', savedRemoteReviewer: ''}", ifMissing: true),
                PostForm(new SaveTeamReviewers(), [
                    Field("Team reviewers", SearchChoiceMany(TeamReviewers, TeamSelected ?? [], "teamReviewers",
                        q => new LookupReviewers(q.Text, q.Limit, q.Cursor, Target: "kit-multi-combobox"),
                        max: 3,
                        placeholder: "Add reviewers...",
                        limit: 6,
                        debounceMs: 60,
                        key: "kit-multi-combobox"),
                        controlId: "kit-multi-combobox-input",
                        hint: "Select up to 3 reviewers across searches. Remove with Backspace or each chip button."),
                    Row(spacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                        SubmitButton("Save team"),
                        TeamMessage is not null
                            ? Text(TeamMessage, key: "kit-team-result", style: TextStyle.Muted).Attr("role", "status")
                            : null,
                    ]),
                ]),
            ])),

            Panel("Releases", new ReleasesRegion("kit")),

            Panel("Data grid", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Button("Order ascending", variant: ButtonVariant.Outline, onPressed: Send(new GridState("asc"))),
                    Button("Order descending", variant: ButtonVariant.Outline, onPressed: Send(new GridState("desc"))),
                    Button("Show empty", variant: ButtonVariant.Outline, onPressed: Send(new GridState("empty"))),
                    Button("Page 2 (filtered)", variant: ButtonVariant.Outline,
                        onPressed: Send(new GridView(Sort: "Version", Dir: "desc", Page: 2, Size: 2, Filter: "keep"))),
                ]),
                RenderGridMeta(new GridQuery<ReleaseColumn>().WithSort(ReleaseColumn.Version).WithSort(ReleaseColumn.Version)),
                RenderGridView("Version", "desc", 1, 25, null, false),
            ])),

            Panel("Pagination", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                RenderTotalPager(1, 2),
                RenderUnknownPager(1),
                RenderCursorPager(null),
            ])),

            Panel("Progress", ConstrainedBox(maxWidth: 360, child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Text("Release upload (64%)", style: TextStyle.Muted),
                Progress("Release upload", 64, key: "kit-progress"),
                Text("Syncing replicas", style: TextStyle.Muted),
                Progress("Syncing replicas", key: "kit-progress-indeterminate"),
            ]))),
        ]);

    public enum ReleaseColumn { Version, Summary, Status, Size, Actions }

    private static readonly IReadOnlyList<GridColumn<Release, ReleaseColumn>> GridColumns =
    [
        new(ReleaseColumn.Version, new DataColumn<Release>("Version", r => Mono(r.Version)) { Sticky = true })
        {
            Sortable = true,
            Sort = r => r.Version,
        },
        new(ReleaseColumn.Summary, new DataColumn<Release>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() })
        {
            Sortable = true,
            Sort = r => r.Summary,
        },
        new(ReleaseColumn.Status, new DataColumn<Release>("Status", r => StatusDot(r.Status, r.StatusText))),
        new(ReleaseColumn.Size, new DataColumn<Release>("Size", r => Tabular($"{r.SizeKb} KB")) { AlignEnd = true })
        {
            Sortable = true,
            Sort = r => r.SizeKb,
        },
        new(ReleaseColumn.Actions, new DataColumn<Release>("Actions", r =>
            Button("Inspect", variant: ButtonVariant.Ghost,
                onPressed: new Expr($"${LastAction.Name} = 'Inspected {r.Version}'")))),
    ];

    private static GridQuery<ReleaseColumn> BuildGridQuery(string? sort, string? dir, int page, int size, string? filter)
    {
        var query = new GridQuery<ReleaseColumn>().WithPageSize(Math.Max(1, size));
        if (!string.IsNullOrEmpty(filter))
            query = query.WithFilter(ReleaseColumn.Summary, filter);
        if (Enum.TryParse<ReleaseColumn>(sort, ignoreCase: true, out var column))
        {
            if (string.Equals(dir, "asc", StringComparison.OrdinalIgnoreCase))
                query = query.WithSort(column);
            else if (string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase))
                query = query.WithSort(column).WithSort(column);
        }
        return query.WithPage(Math.Max(1, page));
    }

    private static Widget RenderGridMeta(GridQuery<ReleaseColumn> query)
    {
        var sortLabel = query.Sort is { } s ? $"{s.Column} ({s.Direction})" : "none";
        var filterLabel = query.Filters.TryGetValue(ReleaseColumn.Summary, out var f) ? f : "none";
        return Text($"Grid query: sort={sortLabel}, page={query.Page.Number}, filter={filterLabel}",
            style: TextStyle.Muted, key: "kit-grid-meta");
    }

    private static Widget RenderGridView(string? sort, string? dir, int page, int size, string? filter, bool empty)
    {
        var query = BuildGridQuery(sort, dir, page, size, filter);
        var source = empty ? [] : Release.Samples;
        var result = GridLocal.Apply(source, query, GridColumns,
            filter: (_, _, _) => true);
        return DataGrid(result.Rows, GridColumns, query,
            link: q => new GridView(
                Sort: q.Sort?.Column.ToString(),
                Dir: q.Sort?.Direction switch { SortDirection.Ascending => "asc", SortDirection.Descending => "desc", _ => null },
                Page: q.Page.Number,
                Size: q.Page.Size,
                Filter: q.Filters.TryGetValue(ReleaseColumn.Summary, out var f) ? f : null),
            rowKey: r => "grid-rel-" + r.Version.Replace('.', '-'),
            paging: result.Paging,
            empty: Text("No matching releases.", style: TextStyle.Muted, key: "kit-grid-empty"),
            key: "kit-grid");
    }

    private static Widget RenderGrid(string mode) => mode switch
    {
        "asc" => RenderGridView("Version", "asc", 1, 25, null, false),
        "empty" => RenderGridView("Version", "desc", 1, 25, null, true),
        _ => RenderGridView("Version", "desc", 1, 25, null, false),
    };

    private static Widget RenderTotalPager(int page, int size) =>
        Pager(new GridPage(Math.Max(1, page), Math.Max(1, size)), GridPaging.Total(6),
            next => new PagerTotal(next.Number, next.Size),
            pageSizes: [2, 4],
            label: "Numbered pagination",
            key: "kit-pager-total");

    private static Widget RenderUnknownPager(int page) =>
        Pager(new GridPage(Math.Max(1, page), 2), GridPaging.Unknown(hasNext: page < 2),
            next => new PagerUnknown(next.Number),
            label: "Unknown total pagination",
            key: "kit-pager-unknown");

    private static Widget RenderCursorPager(string? cursor)
    {
        var paging = cursor switch
        {
            "tok:2/a" => GridPaging.Cursor("tok:3/b", "tok:1/a"),
            "tok:3/b" => GridPaging.Cursor(null, "tok:2/a"),
            _ => GridPaging.Cursor("tok:2/a", null),
        };
        return Pager(new GridPage(1, 2, cursor), paging,
            next => new PagerCursor(next.Cursor),
            label: "Cursor pagination",
            key: "kit-pager-cursor");
    }

    /// <summary>Reorders or empties the sample data grid.</summary>
    [Route("GET /kit/grid/{Mode}")]
    public sealed partial record GridState(string Mode)
    {
        public static Patch Handle(GridState route)
        {
            var query = route.Mode == "asc"
                ? BuildGridQuery("Version", "asc", 1, 25, null)
                : BuildGridQuery("Version", "desc", 1, 25, null);
            return Patch.Widgets(RenderGridMeta(query), RenderGrid(route.Mode));
        }
    }

    /// <summary>Applies typed sort, filter and pagination parameters to the sample data grid.</summary>
    [Route("GET /kit/grid/view")]
    public sealed partial record GridView(string? Sort = null, string? Dir = null, int Page = 1, int Size = 25, string? Filter = null)
    {
        public static Patch Handle(GridView route)
        {
            var query = BuildGridQuery(route.Sort, route.Dir, route.Page, route.Size, route.Filter);
            return Patch.Widgets(
                RenderGridMeta(query),
                RenderGridView(route.Sort, route.Dir, route.Page, route.Size, route.Filter, false));
        }
    }

    /// <summary>Updates the numbered pagination example.</summary>
    [Route("GET /kit/pager/total/{Page}/{Size}")]
    public sealed partial record PagerTotal(int Page, int Size)
    {
        public static Patch Handle(PagerTotal route) => Patch.Widgets(RenderTotalPager(route.Page, route.Size));
    }

    /// <summary>Updates the unknown-total pagination example.</summary>
    [Route("GET /kit/pager/unknown/{Page}")]
    public sealed partial record PagerUnknown(int Page)
    {
        public static Patch Handle(PagerUnknown route) => Patch.Widgets(RenderUnknownPager(route.Page));
    }

    /// <summary>Updates the opaque cursor pagination example.</summary>
    [Route("GET /kit/pager/cursor")]
    public sealed partial record PagerCursor(string? Cursor = null)
    {
        public static Patch Handle(PagerCursor route) => Patch.Widgets(RenderCursorPager(route.Cursor));
    }

    private static readonly IReadOnlyList<Choice<string>> ReviewerChoices =
    [
        new("usr-17", "Alex Smith") { Description = "Platform" },
        new("usr-99", "Legacy Bot") { Description = "Archived", Disabled = true },
        new("usr-42", "Alex Smith") { Description = "Design" },
        new("usr-09", "Priya Nair") { Description = "Security" },
    ];

    private static readonly IReadOnlyList<Choice<string>> RemoteReviewerChoices =
    [
        new("usr-17", "Alex Smith") { Description = "Platform" },
        new("usr-99", "Legacy Bot") { Description = "Archived", Disabled = true },
        new("usr-42", "Alex Smith") { Description = "Design" },
        new("usr-09", "Priya Nair") { Description = "Security" },
        new("usr-21", "Samira Patel") { Description = "Payments" },
        new("usr-28", "Ben Carter") { Description = "Search" },
        new("usr-34", "Ava Chen") { Description = "Mobile" },
        new("usr-55", "Devon Brooks") { Description = "Data" },
        new("usr-retry", "Retry Reviewer") { Description = "Recovery" },
    ];

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> RemoteChoiceAttempts = new(StringComparer.Ordinal);

    private static int nextToastId;

    /// <summary>Echoes the selected reviewer ID submitted from the local combobox.</summary>
    [Route("POST /kit/reviewer")]
    public sealed partial record SaveReviewer
    {
        public static Patch Handle(SaveReviewer route, Signals signals) =>
            Patch.Signals(SavedReviewer, signals.Get(SelectedReviewer) ?? "");
    }

    /// <summary>Echoes the selected reviewer ID submitted from the remote combobox.</summary>
    [Route("POST /kit/remote-reviewer")]
    public sealed partial record SaveRemoteReviewer
    {
        public static Patch Handle(SaveRemoteReviewer route, Signals signals) =>
            Patch.Signals(SavedRemoteReviewer, signals.Get(RemoteReviewer) ?? "");
    }

    /// <summary>Returns a paged list of reviewers for the remote combobox, failing once on "retry".</summary>
    [Route("GET /kit/choices/reviewers")]
    public sealed partial record LookupReviewers(string? Text = null, int Limit = 4, string? Cursor = null, string? Target = null)
    {
        public static IResult Handle(LookupReviewers route)
        {
            var rawText = route.Text ?? "";
            var term = rawText.Trim();
            if (string.Equals(term, "retry", StringComparison.OrdinalIgnoreCase))
            {
                var attempt = RemoteChoiceAttempts.AddOrUpdate("retry", 1, (_, count) => count + 1);
                if (attempt == 1)
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            var pageSize = Math.Clamp(route.Limit, 1, 50);
            var offset = 0;
            if (!string.IsNullOrEmpty(route.Cursor)
                && (!int.TryParse(route.Cursor, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out offset) || offset < 0))
            {
                offset = 0;
            }

            var matches = RemoteReviewerChoices
                .Where(c => term.Length == 0
                    || c.Label.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (c.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();

            var items = matches.Skip(offset).Take(pageSize).ToList();
            var nextCursor = offset + pageSize < matches.Count
                ? (offset + pageSize).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : null;
            var page = new ChoicePage<string>(items, nextCursor);
            var targetKey = string.IsNullOrWhiteSpace(route.Target) ? "kit-remote-combobox" : route.Target;
            return Patch.Widgets(SearchChoiceOptions(targetKey, page, queryText: rawText));
        }
    }

    /// <summary>Validates submitted team reviewer IDs, enforcing maximum count server-side.</summary>
    [Route("POST /kit/team-reviewers")]
    public sealed partial record SaveTeamReviewers
    {
        public static async Task<KitPage> Handle(SaveTeamReviewers route, HttpRequest http)
        {
            var form = await http.ReadFormAsync();
            var submitted = form["teamReviewers"]
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id!)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var known = RemoteReviewerChoices.ToDictionary(c => c.Id, StringComparer.Ordinal);
            var resolved = new List<Choice<string>>();
            foreach (var id in submitted)
            {
                if (known.TryGetValue(id, out var choice) && !choice.Disabled)
                    resolved.Add(choice);
            }

            if (resolved.Count > 3)
            {
                return new KitPage(
                    TeamSelected: resolved.Take(3).ToList(),
                    TeamMessage: "Choose at most 3 reviewers.");
            }

            var summary = resolved.Count == 0
                ? "Saved team: none"
                : $"Saved team: {string.Join(", ", resolved.Select(c => c.Id))}";
            return new KitPage(TeamSelected: resolved, TeamMessage: summary);
        }
    }

    /// <summary>The kit page with its sample releases.</summary>
    [Route("GET /kit")]
    public sealed partial record Show
    {
        public static KitPage Handle(Show route)
        {
            RemoteChoiceAttempts.TryRemove("retry", out _);
            return Sample();
        }
    }

    /// <summary>Appends a sample toast notification to the page's toast region.</summary>
    [Route("POST /kit/toast/{Kind}")]
    public sealed partial record SendToast(string Kind)
    {
        public static Patch Handle(SendToast route)
        {
            var id = Interlocked.Increment(ref nextToastId);
            var key = new Key($"kit-toast-{id}");
            var toast = route.Kind switch
            {
                "action" => Toast(key, "Release archived.", status: Status.Success, title: "Archived",
                    actionLabel: "Undo", onAction: Js(() => LastAction.Value = "Undid archive"), durationMs: 0),
                "alert" => Toast(key, "Deploy failed. Check the server logs.", status: Status.Danger,
                    title: "Deploy failed", durationMs: 0),
                _ => Toast(key, "Changes saved.", status: Status.Neutral, title: "Saved", durationMs: 5000),
            };
            return Patch.Append("kit-toasts", toast);
        }
    }

    /// <summary>Validates and echoes a submitted ISO date-only value.</summary>
    [Route("POST /kit/date")]
    public sealed partial record SaveDate
    {
        public static Patch Handle(SaveDate route, Signals signals)
        {
            var date = signals.Get(ReleaseDate);
            var error = DateConstraints.Validate(date, new DateOnly(2024, 1, 1), new DateOnly(2026, 12, 31));
            return Patch.Signals(SavedDate, error ?? DateConstraints.FormatIso(date));
        }
    }

    /// <summary>Validates paired ISO start/end dates and patches the range group with any shared error.</summary>
    [Route("POST /kit/date-range")]
    public sealed partial record SaveRange
    {
        public static Patch Handle(SaveRange route, Signals signals)
        {
            var rawStart = signals.Get(RangeStart);
            var rawEnd = signals.Get(RangeEnd);
            var startOk = DateConstraints.TryParseOptionalIso(rawStart, out var start);
            var endOk = DateConstraints.TryParseOptionalIso(rawEnd, out var end);
            string? error;
            if (!startOk || !endOk)
                error = "Enter dates in YYYY-MM-DD format.";
            else
                error = DateConstraints.ValidateRange(start, end,
                    min: new DateOnly(2024, 1, 1), max: new DateOnly(2026, 12, 31),
                    allowEqual: true, allowOpenStart: true, allowOpenEnd: true);

            var range = DateRange("kit-range", "Release window", RangeStart, RangeEnd,
                min: new DateOnly(2024, 1, 1), max: new DateOnly(2026, 12, 31),
                allowOpenStart: true, allowOpenEnd: true,
                hint: "Leave either bound empty for an open range. Equal dates are allowed.",
                error: error);
            var summary = error is not null
                ? ""
                : $"{(start is { } s ? DateConstraints.FormatIso(s) : "open")} to {(end is { } e ? DateConstraints.FormatIso(e) : "open")}";
            return Patch.Widgets(range) + Patch.Signals(SavedRange, summary);
        }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> TreeAttempts = new(StringComparer.Ordinal);

    /// <summary>Returns lazy child nodes for a tree branch, failing once when requested to exercise retry.</summary>
    [Route("GET /kit/tree/{Branch}")]
    public sealed partial record LoadTreeBranch(string Branch, int DelayMs = 0, bool FailOnce = false)
    {
        public static async Task<IResult> Handle(LoadTreeBranch route, CancellationToken ct)
        {
            if (route.Branch is not ("services" or "archive")) return Results.NotFound();
            var delay = Math.Clamp(route.DelayMs, 0, 2000);
            if (delay > 0)
                await Task.Delay(delay, ct);

            var attempt = TreeAttempts.AddOrUpdate(route.Branch, 1, (_, count) => count + 1);
            if (route.FailOnce && attempt == 1)
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

            var parentKey = new Key("tree-" + route.Branch);
            TreeNode[] children = route.Branch switch
            {
                "services" => [
                    new("tree-services-api", "Api.csproj") { Icon = IconName.File, OnSelect = Js(() => LastAction.Value = "Selected Api.csproj") },
                    new("tree-services-worker", "Worker.csproj") { Icon = IconName.File, OnSelect = Js(() => LastAction.Value = "Selected Worker.csproj") },
                ],
                "archive" => [
                    new("tree-archive-2025", "2025-notes.md") { Icon = IconName.File, OnSelect = Js(() => LastAction.Value = "Selected 2025-notes.md") },
                ],
                _ => [],
            };
            return Patch.Widgets(TreeChildren(parentKey, children, parentLevel: 1));
        }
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
