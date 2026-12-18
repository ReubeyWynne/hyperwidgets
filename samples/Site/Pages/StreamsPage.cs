using Site.Docs;
using System.Runtime.CompilerServices;

namespace Site.Pages;

public sealed partial record StreamsPage(SiteOrigin Origin) : Page
{
    public override string Title => "Streams and patches | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/streams",
        "Deferred SSR streaming, per-job HTTP/2 Patch.Stream updates and sparse keyed list edits.");

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Link(new HomePage.Show(), Text("Overview")),
                    Text("/"),
                    Text("Streams and patches"),
                ]).Class("site-breadcrumbs"),
                Headline("Streams and patches"),
                Text("Long-lived background streams run per job over HTTP/2, Deferred sections stream into place during initial SSR, and list edits send only the rows that changed.",
                    style: TextStyle.Muted),
            ]),

            Split(Breakpoint.Md,
                primary: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                    Panel("Live progress stream", new StreamJobCard(null)),
                    Deferred("streams-deferred-summary", LoadDeferredSummaryAsync, DeferredPlaceholder()),
                ]),
                secondary: Panel("Keyed list patching", new TodosDemoRegion()),
                secondaryWidth: Length.Percent(50),
                spacing: Space.Lg),

            Panel("Source for each panel", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                SourceExamples.ProgressStream.Build(),
                SourceExamples.DeferredTrigger.Build(),
                SourceExamples.DeferredSection.Build(),
                SourceExamples.KeyedAdd.Build(),
                SourceExamples.KeyedToggle.Build(),
            ])),

            Rule(),

            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Wrap(spacing: Space.Md, runSpacing: Space.Xs, alignment: MainAxisAlignment.SpaceBetween, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    Heading(HeadingLevel.H2, "How each panel updates", style: TextStyle.Headline).Class("ui-heading"),
                    Link(new DocPage.Show("patches-and-streams"), Text("Read patches guide")).Class("site-anchor"),
                ]),
                AutoGrid(Length.Rem(14), spacing: Space.Lg, runSpacing: Space.Sm, hairlines: true, children: [
                    NoteCell("Patch.Stream", "Streams IAsyncEnumerable<Patch> over HTTP/2 SSE until completed, cancelled or removed from the DOM (closeWhenRemoved: true)."),
                    NoteCell("Deferred", "Sends initial shell immediately with placeholder markup and streams async content into place via declarative <template for>."),
                    NoteCell("Sparse keyed edits", "Patch.Append, Patch.Remove and Patch.Widgets morph only changed rows and counters instead of re-sending the entire list."),
                ]),
            ]),
        ]);

    private static Widget NoteCell(string title, string detail) =>
        Container(child: Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
            Mono(title),
            Text(detail, style: TextStyle.Muted),
        ])).Class("site-metric");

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

    [Route("GET /streams")]
    public sealed partial record Show
    {
        public static StreamsPage Handle(Show route, SiteOrigin origin) => new(origin);
    }

    [Route("POST /streams/jobs")]
    public sealed partial record StartJob
    {
        public static Patch Handle(StartJob route, StreamJobs jobs)
        {
            var job = jobs.Start();
            return Patch.Widgets(new StreamJobCard(job));
        }
    }

    [Route("POST /streams/jobs/{Id}/cancel")]
    public sealed partial record CancelJob(string Id)
    {
        public static async Task<Patch> Handle(CancelJob route, StreamJobs jobs)
        {
            var job = await jobs.CancelAsync(route.Id);
            return Patch.Widgets(new StreamJobCard(job, Expired: job is null));
        }
    }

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
}

public sealed partial record StreamJobCard(StreamJob? Job, bool Expired = false) : Component
{
    public override string? Key => "stream-job-card";

    protected override Widget Build()
    {
        if (Expired)
            return JobBox(
                StatusDot(Status.Warning, "That run expired or was cleared"),
                Text("Every stream ends with a current representation.", style: TextStyle.Muted),
                Button("Start job", onPressed: Send(new StreamsPage.StartJob())));

        if (Job is null)
            return JobBox(
                Text("Starts a short background import scoped to this run ID and streams updates over HTTP/2.", style: TextStyle.Muted),
                Button("Start job", onPressed: Send(new StreamsPage.StartJob())));

        return Job.Status switch
        {
            StreamJobStatus.Running(var percent) => JobBox(
                ProgressBar(percent),
                Tabular($"Importing… {percent}%", key: "stream-job-percent"),
                Button("Cancel", onPressed: Send(new StreamsPage.CancelJob(Job.Id)), variant: ButtonVariant.Outline))
                .Init(Send(new StreamsPage.JobProgress(Job.Id), closeWhenRemoved: true)),

            StreamJobStatus.Completed(var rows) => JobBox(
                StatusDot(Status.Success, $"Imported {rows:N0} rows"),
                Button("Run again", onPressed: Send(new StreamsPage.StartJob()))),

            StreamJobStatus.Cancelled(var percent) => JobBox(
                StatusDot(Status.Warning, $"Cancelled at {percent}%"),
                Button("Run again", onPressed: Send(new StreamsPage.StartJob()))),

            _ => throw new InvalidOperationException($"Unknown status {Job.Status}"),
        };
    }

    private static Widget JobBox(params Widget[] children) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: children);

    private static Widget ProgressBar(int percent) =>
        Container(width: 260, height: 6, color: Colors.Border, child:
            Row(children: [
                Container(width: Math.Clamp(percent, 0, 100) * 2.6, height: 6, color: Colors.Accent),
            ]));
}

[Region("/regions/todos-demo")]
public sealed partial record TodosDemoRegion : Region
{
    private static readonly Signal<string> NewTitle = new("siteTodoNewTitle");
    internal static readonly Signal<bool> ShowDone = new("siteTodoShowDone");

    private const string ListKey = "site-todo-list";
    private const string EmptyKey = "site-todo-empty";

    protected override Widget Placeholder() => Text("Loading tasks...", style: TextStyle.Muted);

    [Load]
    public Widget Load(TodosDemoStore store) => Content(store.All());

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

    [Command("POST /{id}/toggle")]
    public Patch Toggle(int id, TodosDemoStore store)
    {
        var todo = store.Toggle(id);
        return todo is null ? Patch.None : Patch.Widgets(Item(todo), new DemoTodoSummary(store.All())).WithViewTransition(this);
    }

    [Command("POST /{id}/delete")]
    public Patch Delete(int id, TodosDemoStore store)
    {
        if (!store.Remove(id)) return Patch.None;
        var todos = store.All();
        return Patch.Remove(DemoTodoItem.KeyFor(id))
            + (todos.Count == 0 ? Patch.Append(ListKey, Empty()) : Patch.None)
            + Patch.Widgets(new DemoTodoSummary(todos));
    }

    [Command("POST /reset")]
    public Patch Reset(TodosDemoStore store) =>
        Replace(Content(store.Reset()));

    private Widget Content(IReadOnlyList<DemoTodo> todos) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Row(spacing: 8, children: [
                Expanded(TextField(NewTitle, placeholder: "Add a task...", onSubmit: Actions.Add())),
                Button("Add", onPressed: Actions.Add()),
            ]),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Checkbox(ShowDone, "Show completed"),
                new DemoTodoSummary(todos),
                Button("Reset", onPressed: Actions.Reset(), variant: ButtonVariant.Ghost),
            ]),
            Column(key: ListKey, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8,
                children: todos.Count == 0 ? [Empty()] : [.. todos.Select(Item)]),
        ]).Signals(NewTitle, "", ifMissing: true).Signals(ShowDone, true, ifMissing: true);

    private static Widget Empty() => Text("Nothing left to do.", key: EmptyKey, style: TextStyle.Muted);
    private DemoTodoItem Item(DemoTodo todo) => new(todo, Actions.Toggle(todo.Id), Actions.Delete(todo.Id));
}

public sealed partial record DemoTodoSummary(IReadOnlyList<DemoTodo> Todos) : Component
{
    public override string? Key => "site-todo-summary";

    protected override Widget Build()
    {
        var done = Todos.Count(t => t.Done);
        return Tabular($"{Todos.Count - done} open, {done} done", style: TextStyle.Muted);
    }
}

public sealed partial record DemoTodoItem(DemoTodo Todo, Expr Toggle, Expr Delete) : Component
{
    public override string? Key => KeyFor(Todo.Id);

    public static string KeyFor(int id) => $"site-todo-{id}";

    protected override Widget Build()
    {
        var card = Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
            Text(Todo.Title, style: Todo.Done ? new TextStyle(Color: Colors.InkMuted, Decoration: TextDecoration.LineThrough) : null),
            Row(spacing: 8, children: [
                Button(Todo.Done ? "Undo" : "Done", onPressed: Toggle,
                    variant: Todo.Done ? ButtonVariant.Outline : ButtonVariant.Primary),
                Button("Delete", onPressed: Delete, variant: ButtonVariant.Danger),
            ]),
        ])).ViewTransition(KeyFor(Todo.Id));

        return Todo.Done ? card.Show(TodosDemoRegion.ShowDone) : card;
    }
}
