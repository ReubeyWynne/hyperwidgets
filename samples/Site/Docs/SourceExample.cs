namespace Site.Docs;

/// <summary>
/// A short, copyable excerpt of the C# that produces a live example, with a link to the file that holds it.
/// <c>SourceExampleTests</c> checks that every code line of an excerpt still appears in its file.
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
    public static readonly SourceExample KitDialog = new(
        "kit-dialog", "Dialog, command and action", "samples/Site/Pages/KitGalleryPage.cs",
        """
        Button("Dialog", variant: ButtonVariant.Outline, command: Command.ShowModal("kit-dialog")),

        Dialog("kit-dialog", "Invite a teammate",
            Field("Email", TextField(Email, type: InputType.Email, placeholder: "ada@example.com"),
                hint: "They get a link that works for 7 days."),
            actions: [
                Button("Cancel", variant: ButtonVariant.Ghost, command: Command.Close("kit-dialog")),
                Button("Send invite", onPressed: Js(() => LastAction.Value = "Invited"), command: Command.Close("kit-dialog")),
            ]),
        """);

    public static readonly SourceExample KitMenu = new(
        "kit-menu", "Menu items that write a signal", "samples/Site/Pages/KitGalleryPage.cs",
        """
        Menu("kit-menu", "Menu", [
            new MenuItem("Duplicate", Js(() => LastAction.Value = "Duplicated")),
            new MenuItem("Archive", Js(() => LastAction.Value = "Archived")),
            new MenuItem("Delete", Js(() => LastAction.Value = "Deleted")) { Danger = true },
        ]),
        Text(() => "Last action: " + LastAction.Value, style: TextStyle.Muted)
            .Show(() => LastAction.Value != "")
            .Signals("{kitGalleryAction: ''}", ifMissing: true),
        """);

    public static readonly SourceExample FormHandler = new(
        "form-handler", "Command that rejects a submission", "samples/Site/Pages/FormsPage.cs",
        """
        [Command("POST /")]
        public Patch Submit(Signals signals)
        {
            var tag = (signals.Get(ReleaseTag) ?? "").Trim();
            string? tagError = null;
            string? percentError = null;
            string? confirmError = null;

            if (tag.Length == 0 || tag.Contains(' '))
                tagError = "Enter a version tag without spaces, such as 0.1.0-preview.1.";
            else if (string.Equals(tag, "0.0.0", StringComparison.Ordinal))
                tagError = "Server validation rejected 0.0.0 as a reserved placeholder version.";

            if (tagError is not null || percentError is not null || confirmError is not null)
                return Replace(BuildForm(tagError, percentError, confirmError, null));
            // ...
        }
        """);

    public static readonly SourceExample FormField = new(
        "form-field", "Field that shows the returned error", "samples/Site/Pages/FormsPage.cs",
        """
        Card(Form(spacing: Space.Md, onSubmit: Actions.Submit(), children: [
            Field("Version tag",
                TextField(ReleaseTag, placeholder: "0.1.0-preview.1", required: true, name: "tag"),
                hint: "Try 0.0.0 to trigger a server-side validation error.",
                error: tagError),
            SubmitButton("Submit release"),
        ]).Signals(InitialSignalsJson(), ifMissing: true));
        """);

    public static readonly SourceExample KeyedAdd = new(
        "keyed-add", "Command that returns keyed patches", "samples/Site/Pages/StreamsPage.cs",
        """
        [Command("POST /")]
        public IResult Add(Signals signals, TodosDemoStore store)
        {
            var title = signals.Get(NewTitle)?.Trim();
            var todo = store.Add(title, out var wasEmpty);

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
                await foreach (var _ in job.Watch(ct))
                    yield return Patch.Widgets(new StreamJobCard(job));
            }
        }
        """);

    public static readonly SourceExample DeferredSection = new(
        "deferred-section", "Deferred section that streams into place", "samples/Site/Pages/StreamsPage.cs",
        """
        Deferred("streams-deferred-summary", LoadDeferredSummaryAsync, DeferredPlaceholder()),

        private static async Task<Widget> LoadDeferredSummaryAsync(CancellationToken ct)
        {
            await Task.Delay(220, ct);
        }
        """);

    public static IReadOnlyList<SourceExample> All { get; } =
        [KitDialog, KitMenu, FormHandler, FormField, KeyedAdd, KeyedToggle, ProgressStream, DeferredSection];
}
