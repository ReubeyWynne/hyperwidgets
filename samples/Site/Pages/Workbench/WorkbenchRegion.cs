using Site.Docs;

namespace Site.Pages;

/// <summary>
/// The interactive workbench: four small apps that each do one job a real page does, with the code that runs them and
/// the HTML that the server sends. The selected tab lives in the query string, so a link restores it.
/// </summary>
[Region("/regions/workbench")]
public sealed partial record WorkbenchRegion(string? Tab = null) : Region
{
    public static readonly Signal<string> SearchQuery = new("workbenchQuery");
    public static readonly Signal<string> SearchChannel = new("workbenchChannel");

    private static readonly Signal<string> TicketMessage = new("ticketMessage");
    private static readonly Signal<string> TicketToken = new("ticketToken");
    private static readonly Signal<string> TicketContact = new("ticketContact");
    private static readonly Signal<string> TicketPhone = new("ticketPhone");

    private static readonly ChoiceOption[] ContactChoices = [new("email", "Email"), new("phone", "Phone")];
    private static readonly ChoiceOption[] ChannelChoices =
        [new("", "All channels"), new("Preview", "Preview"), new("Stable", "Stable"), new("Archive", "Archive")];

    private static readonly Key SearchResultsKey = "workbench-results";

    private static readonly Key TicketResult = "workbench-ticket-result";
    private static readonly Key TicketWire = "workbench-ticket-wire";

    protected override Widget Placeholder() => Text("Loading the workbench...", style: TextStyle.Muted);

    [Load]
    public Widget Load(TeamStore teams)
    {
        var active = NormalizeTab(Tab);
        var (demo, code) = active switch
        {
            "search" => (SearchDemo(), CodeFor(("WorkbenchRegion.cs", "search", "One command filters the list"))),
            "theme" => (ThemeDemo(), CodeFor(("SiteUi.cs", "scoped-themes", "Define two scoped themes"), ("WorkbenchRegion.cs", "theme", "Apply them to real components"))),
            "helpers" => (HelpersDemo(), CodeFor(("WorkbenchRegion.cs", "helpers", "Browser-only behaviour"), ("WorkbenchRegion.cs", "ticket", "The server check"))),
            _ => (new TeamRegion(teams.Create()), CodeFor(("TeamRegion.cs", "invite", "Validate an invite"), ("TeamRegion.cs", "remove", "Remove a member"), ("TeamRegion.cs", "content", "The widgets"))),
        };

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                TabButton("Team and invites", null, active == "team"),
                TabButton("Live search", "search", active == "search"),
                TabButton("Scoped themes", "theme", active == "theme"),
                TabButton("Browser-only form", "helpers", active == "helpers"),
            ]),
            Split(Breakpoint.Md, primary: demo, secondary: code, secondaryWidth: Length.Percent(50), spacing: Space.Lg),
        ]);
    }

    // excerpt: ticket
    [Command("POST /ticket")]
    public async Task<Patch> SendTicket(Signals signals, IServiceProvider services)
    {
        var message = (signals.Get(TicketMessage) ?? "").Trim();
        var byPhone = signals.Get(TicketContact) == "phone";
        var phone = (signals.Get(TicketPhone) ?? "").Trim();

        Widget result = message.Length < 10
            ? Text("Describe the problem in at least 10 characters.").Class("ui-hint ui-error")
            : byPhone && phone.Length < 7
                ? Text("Enter a phone number so that we can call you.").Class("ui-hint ui-error")
                : StatusDot(Status.Success, $"Ticket received. We will reply by {(byPhone ? "phone" : "email")}.");
        return await Wire.Echo(Patch.Widgets(Container(key: TicketResult, child: result)), TicketWire, services,
            "The browser checked the form first. The server then checked the rules that only it can.");
    }
    // end excerpt

    private Widget TabButton(string label, string? tab, bool selected) =>
        Button(label, onPressed: Actions.Refresh(this with { Tab = tab }, history: true),
            variant: selected ? ButtonVariant.Primary : ButtonVariant.Outline);

    private static string NormalizeTab(string? tab) => tab switch
    {
        "search" or "theme" or "helpers" => tab,
        _ => "team",
    };

    // excerpt: search
    [Command("POST /search")]
    public Patch Search(Signals signals) =>
        Patch.Widgets(SearchResults((signals.Get(SearchQuery) ?? "").Trim(), signals.Get(SearchChannel) ?? ""));

    private Widget SearchDemo() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Row(spacing: 8, children: [
                Expanded(TextField(SearchQuery, type: InputType.Search, placeholder: "Search versions and summaries", name: "q")
                    .On("input__debounce.200ms", Actions.Search())),
                SizedBox(width: 160, child: Select(SearchChannel, ChannelChoices, name: "channel").On("change", Actions.Search())),
            ]),
            SearchResults("", ""),
        ]).Signals(SearchQuery, "", ifMissing: true).Signals(SearchChannel, "", ifMissing: true);

    private static Widget SearchResults(string query, string channel)
    {
        var hits = ReleaseCatalog.Archive
            .Where(r => channel.Length == 0 || r.Channel == channel)
            .Where(r => query.Length == 0
                || r.Version.Contains(query, StringComparison.OrdinalIgnoreCase)
                || r.Summary.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Column(key: SearchResultsKey, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Tabular($"{hits.Count} of {ReleaseCatalog.Archive.Count} releases", style: TextStyle.Muted).AsStatus(),
            hits.Count == 0
                ? Text("No release matches. Clear the search or pick another channel.", style: TextStyle.Muted)
                : DataList(hits, [
                    new DataColumn<ReleaseRow>("Version", r => Mono(r.Version)) { Width = ColumnWidth.Auto, Sticky = true },
                    new DataColumn<ReleaseRow>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() },
                    new DataColumn<ReleaseRow>("Channel", r => Text(r.Channel)),
                ], rowKey: r => $"search-{Key.From(r.Version).Value}", maxHeight: 360),
        ]);
    }
    // end excerpt

    // excerpt: theme
    private static Widget ThemeDemo() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            InvoiceCard("Drafting", new Signal<bool>("invoicePaidDrafting")),
            Theme(WarmScoped, InvoiceCard("Warm", new Signal<bool>("invoicePaidWarm"))),
            Theme(MonoRuledScoped, InvoiceCard("Blueprint", new Signal<bool>("invoicePaidBlueprint"))),
        ]);

    private static Widget InvoiceCard(string theme, Signal<bool> paid) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
            Label($"Invoice 1042 · {theme}"),
            Text("Studio retainer, January", style: TextStyle.Title),
            Tabular("£2,400.00", style: TextStyle.Headline),
            Text(() => paid.Value ? "Paid on 9 January" : "Due on 14 January", style: TextStyle.Muted),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                Button("Mark as paid", onPressed: Js(() => paid.Value = true), variant: ButtonVariant.Accent).Show(() => !paid.Value),
                Button("Undo", onPressed: Js(() => paid.Value = false), variant: ButtonVariant.Outline).Show(() => paid.Value),
            ]),
        ])).Signals(paid, false, ifMissing: true);
    // end excerpt

    // excerpt: helpers
    private Widget HelpersDemo()
    {
        var ticket = new TicketSignals();
        var idle = Wire.Idle(TicketWire, "Send the form to see what the server returns. Typing, counting and showing the token never reach it.");
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Form(spacing: Space.Md, onSubmit: Actions.SendTicket(), children: [
                Field("What went wrong?", TextArea(TicketMessage, rows: 4, maxLength: 240, required: true, name: "message")),
                Text(() => $"{TicketMessage.Value.Length} of 240 characters", style: TextStyle.Muted),
                Field("API token", Row(spacing: 8, children: [
                    Expanded(TextField(TicketToken, type: InputType.Password, name: "token", autocomplete: "off", key: "ticket-token")
                        .AttrFrom("type", () => ticket.RevealToken ? "text" : "password")),
                    Button("Show", onPressed: () => ticket.RevealToken = !ticket.RevealToken, variant: ButtonVariant.Outline),
                ]), controlId: "ticket-token", hint: "Only you see this. It is never sent to the server."),
                RadioGroup(TicketContact, ContactChoices, name: "contact", label: "Contact me by"),
                Field("Phone number", TextField(TicketPhone, type: InputType.Tel, name: "phone", autocomplete: "tel"))
                    .Show(() => TicketContact.Value == "phone"),
                SubmitButton("Send ticket"),
                Container(key: TicketResult, child: Text("", style: TextStyle.Muted)),
            ]),
            idle,
        ]).Signals(ticket, ifMissing: true)
          .Signals(TicketMessage, "", ifMissing: true).Signals(TicketToken, "", ifMissing: true)
          .Signals(TicketContact, "email", ifMissing: true).Signals(TicketPhone, "", ifMissing: true);
    }
    // end excerpt

    private static Widget CodeFor(params (string File, string Name, string Title)[] blocks) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            .. blocks.Select(b => (Widget)new SourceExcerptBlock(b.File, b.Name, b.Title)),
        ]);
}

/// <summary>An excerpt of the file that runs an example, with a link to the whole file.</summary>
public sealed record SourceExcerptBlock(string File, string Name, string Title) : Component
{
    protected override Widget Build() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            new CodeBlock(SourceExcerpts.Read(File, Name), "csharp", ShowCopy: true, Title: Title),
            Link(SourceExample.RepositoryBlobBase + SourceExcerpts.PathOf(File),
                Text("View " + File + " on GitHub"), navigation: LinkNavigation.Document).Class("site-anchor"),
        ]).Class("site-source-example");
}
