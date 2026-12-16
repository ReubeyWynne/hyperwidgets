namespace Site.Docs;

/// <summary>
/// A short, copyable excerpt of the C# that produces a live example, with a link to the file that holds it.
/// <c>SourceExampleTests</c> checks that each excerpt still appears as a contiguous block in its file.
/// </summary>
public sealed record SourceExample(string Id, string Title, string File, string Code)
{
    public const string RepositoryBlobBase = "https://github.com/ReubeyWynne/hyperwidgets/blob/main/";

    public string Url => RepositoryBlobBase + File;

    public Widget Build() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            new CodeBlock(Code, "csharp", ShowCopy: true, Title: Title),
            Link(Url, Text("View " + System.IO.Path.GetFileName(File) + " on GitHub"), navigation: LinkNavigation.Document)
                .Class("site-anchor"),
        ]).Class("site-source-example");
}

public static class SourceExamples
{
    public static readonly SourceExample DialogTrigger = new(
        "dialogtrigger", "Open the dialog", "samples/Site/Pages/KitGalleryPage.cs",
        """
        Button("Dialog", variant: ButtonVariant.Outline, command: Command.ShowModal("kit-dialog")),
        """);

    public static readonly SourceExample KitDialog = new(
        "kit-dialog", "Dialog actions", "samples/Site/Pages/KitGalleryPage.cs",
        """
        Dialog("kit-dialog", "Invite a teammate",
            Field("Email", TextField(Email, type: InputType.Email, placeholder: "ada@example.com"),
                hint: "They get a link that works for 7 days."),
            actions: [
                Button("Cancel", variant: ButtonVariant.Ghost, command: Command.Close("kit-dialog")),
                Button("Send invite", onPressed: Js(() => LastAction.Value = "Invited"), command: Command.Close("kit-dialog")),
            ]),
        """);

    public static readonly SourceExample KitMenu = new(
        "kit-menu", "Menu actions and guide link", "samples/Site/Pages/KitGalleryPage.cs",
        """
        Menu("kit-menu", "Menu", [
            new MenuItem("Duplicate", Js(() => LastAction.Value = "Duplicated")),
            new MenuItem("Archive", Js(() => LastAction.Value = "Archived")),
            MenuItem.Link("Read kit guide", new DocPage.Show("kit")),
            new MenuItem("Delete", Js(() => LastAction.Value = "Deleted")) { Danger = true },
        ]),
        """);

    public static readonly SourceExample FormHandler = new(
        "form-handler", "Validate a release and return the form", "samples/Site/Pages/FormsPage.cs",
        """
        [Command("POST /")]
        public Patch Submit(Signals signals)
        {
            var tag = (signals.Get(ReleaseTag) ?? "").Trim();
            var percent = signals.Get(RolloutPercent);
            var shipDate = signals.Get(ShipDate);
            var channel = signals.Get(Channel) ?? "preview";
            var strategy = signals.Get(Strategy) ?? "rolling";
            var notes = (signals.Get(Notes) ?? "").Trim();
            var confirmed = signals.Get(Confirm);
            var file = signals.Get(Manifest)?.FirstOrDefault();

            string? tagError = null;
            string? percentError = null;
            string? confirmError = null;

            if (tag.Length == 0 || tag.Contains(' '))
                tagError = "Enter a version tag without spaces, such as 0.1.0-preview.1.";
            else if (string.Equals(tag, "0.0.0", StringComparison.Ordinal))
                tagError = "Server validation rejected 0.0.0 as a reserved placeholder version.";

            if (percent is < 1 or > 100)
                percentError = "Enter a rollout percentage between 1 and 100.";

            if (!confirmed)
                confirmError = "Confirm that tests and package checks passed.";

            if (tagError is not null || percentError is not null || confirmError is not null)
                return Replace(BuildForm(tagError, percentError, confirmError, null));

            var fileSummary = file is null
                ? "no manifest attached"
                : $"manifest {file.Name} ({file.ReadBytes().Length:N0} bytes)";
            var noteSummary = notes.Length == 0 ? "" : $" Notes: {notes}.";
            var confirmation = Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 6, children: [
                StatusDot(Status.Success, $"Validated release {tag}"),
                Text($"Channel: {channel}, rollout: {percent}% ({strategy}), target date: {shipDate:d MMMM yyyy}, {fileSummary}.{noteSummary}",
                    style: TextStyle.Muted),
            ]));

            return Replace(BuildForm(null, null, null, confirmation));
        }
        """);

    public static readonly SourceExample FormField = new(
        "form-field", "Field that shows the returned error", "samples/Site/Pages/FormsPage.cs",
        """
        Field("Version tag",
            TextField(ReleaseTag, placeholder: "0.1.0-preview.1", required: true, name: "tag"),
            hint: "Try 0.0.0 to trigger a server-side validation error.",
            error: tagError),
        """);

    public static readonly SourceExample KeyedAdd = new(
        "keyed-add", "Command that returns keyed patches", "samples/Site/Pages/StreamsPage.cs",
        """
        [Command("POST /")]
        public IResult Add(Signals signals, TodosDemoStore store)
        {
            var title = signals.Get(NewTitle)?.Trim();
            if (string.IsNullOrEmpty(title)) return Results.NoContent();
            if (title.Length > 80) title = title[..80];

            var todo = store.Add(title, out var wasEmpty);
            if (todo is null)
                return Patch.Widgets(Text("Demo limit reached. Delete an item or reset the list.", key: "site-todo-summary", style: TextStyle.Muted));

            return (wasEmpty ? Patch.Remove(EmptyKey) : Patch.None)
                + Patch.Append(ListKey, Item(todo))
                + Patch.Widgets(new DemoTodoSummary(store.All()))
                + Patch.Signals(NewTitle, "");
        }
        """);

    public static readonly SourceExample KeyedToggle = new(
        "keyed-toggle", "Toggle that re-renders one row", "samples/Site/Pages/StreamsPage.cs",
        """
        [Command("POST /{id}/toggle")]
        public Patch Toggle(int id, TodosDemoStore store)
        {
            var todo = store.Toggle(id);
            return todo is null ? Patch.None : Patch.Widgets(Item(todo), new DemoTodoSummary(store.All())).WithViewTransition(this);
        }
        """);

    public static readonly SourceExample ProgressStream = new(
        "progress-stream", "Route that streams one patch per change", "samples/Site/Pages/StreamsPage.cs",
        """
        [Route("GET /streams/jobs/{Id}/progress")]
        public sealed partial record JobProgress(string Id)
        {
            public static async IAsyncEnumerable<Patch> Handle(JobProgress route, StreamJobs jobs, [EnumeratorCancellation] CancellationToken ct)
            {
                if (jobs.Find(route.Id) is not { } job)
                {
                    yield return Patch.Widgets(new StreamJobCard(null, Expired: true));
                    yield break;
                }
                await foreach (var _ in job.Watch(ct))
                    yield return Patch.Widgets(new StreamJobCard(job));
            }
        }
        """);

    public static readonly SourceExample DeferredTrigger = new(
        "deferredtrigger", "Render the placeholder", "samples/Site/Pages/StreamsPage.cs",
        """
        Deferred("streams-deferred-summary", LoadDeferredSummaryAsync, DeferredPlaceholder()),
        """);

    public static readonly SourceExample DeferredSection = new(
        "deferred-section", "Load the deferred summary", "samples/Site/Pages/StreamsPage.cs",
        """
        private static Widget Summary(string status, string detail) =>
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                StatusDot(Status.Success, status),
                Text(detail, style: TextStyle.Muted),
            ]);

        private static Widget DeferredPlaceholder() =>
            Panel("Deferred summary", Skeleton(Summary("Loading the summary", "Waiting for the server to finish preparing the summary.")));

        private static async Task<Widget> LoadDeferredSummaryAsync(CancellationToken ct)
        {
            await Task.Delay(220, ct);
            return Panel("Deferred summary", Summary("Streamed after initial HTML shell",
                "The document shell painted immediately while this summary resolved on the server."));
        }
        """);

    public static IReadOnlyList<SourceExample> All { get; } =
        [DialogTrigger, KitDialog, KitMenu, FormHandler, FormField, KeyedAdd, KeyedToggle, ProgressStream, DeferredTrigger, DeferredSection];
}
