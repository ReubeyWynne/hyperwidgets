using System.Runtime.CompilerServices;

namespace Demo.Pages;

public sealed partial record ImportPage(ImportJob? Job) : Page
{
    public static ImportPage From(ImportJobs jobs) => new(jobs.Latest);

    public override string Title => "Import";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 16, children: [
            SectionTitle("Import"),
            Text("The import runs in a singleton on the server. The panel shows its current state " +
                 "and only the actions that make sense in that state.", style: TextStyle.Muted),
            new ImportPanel(Job),
        ]);

    /// <summary>The import page, with the latest job.</summary>
    [Route("GET /import")]
    public sealed partial record Show
    {
        public static ImportPage Handle(Show route, ImportJobs jobs) => From(jobs);
    }

    /// <summary>Starts an import, or joins the one that is running, and patches the panel.</summary>
    [Route("POST /imports")]
    public sealed partial record Start
    {
        public static Patch Handle(Start route, ImportJobs jobs)
        {
            jobs.Start();
            return Patch.PageElements(From(jobs), "import-panel");
        }
    }

    /// <summary>Cancels one import, waits for its final status and patches the panel.</summary>
    [Route("POST /imports/{Id}/cancel")]
    public sealed partial record Cancel(int Id)
    {
        public static async Task<Patch> Handle(Cancel route, ImportJobs jobs)
        {
            await jobs.CancelAsync(route.Id);
            return Patch.PageElements(From(jobs), "import-panel");
        }
    }

    /// <summary>
    /// The running panel opens this stream. The response stays open and re-renders the panel on each change,
    /// then ends with the final state. Closing the tab ends the stream but not the import.
    /// </summary>
    [Route("GET /imports/{Id}/progress")]
    public sealed partial record Progress(int Id)
    {
        public static async IAsyncEnumerable<Patch> Handle(Progress route, ImportJobs jobs, [EnumeratorCancellation] CancellationToken ct)
        {
            if (jobs.Find(route.Id) is not { } job) yield break;
            await foreach (var _ in job.Watch(ct))
                yield return Patch.PageElements(new ImportPage(job), "import-panel");
        }
    }
}

/// <summary>
/// One representation per state. While the job runs, the panel carries a link to its own progress
/// stream, so the browser connects whenever a running panel appears: after Start, and after a reload. The browser
/// closes the stream when the panel leaves the page, for example after a link click.
/// </summary>
public sealed partial record ImportPanel(ImportJob? Job) : Component
{
    public override string? Key => "import-panel";

    protected override Widget Build(BuildContext context) => Job is null
        ? Panel(
            Text("No import has run yet."),
            Button("Start import", onPressed: Send(new ImportPage.Start())))
        : Job.Status switch
    {
        ImportStatus.Running(var percent) => Panel(
            ProgressBar(percent),
            Text($"Importing… {percent}%", key: "import-percent"),
            Button("Cancel", onPressed: Send(new ImportPage.Cancel(Job.Id)), variant: ButtonVariant.Outline))
            .Init(Send(new ImportPage.Progress(Job.Id), closeWhenRemoved: true)),

        ImportStatus.Completed(var rows) => Panel(
            Text($"Imported {rows:N0} rows."),
            Button("Import again", onPressed: Send(new ImportPage.Start()))),

        ImportStatus.Cancelled(var percent) => Panel(
            Text($"Cancelled at {percent}%."),
            Button("Import again", onPressed: Send(new ImportPage.Start()))),

        _ => throw new InvalidOperationException($"Unknown status {Job.Status}"),
    };

    private static Widget Panel(params Widget[] children) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: children));

    private static Widget ProgressBar(int percent) =>
        Container(width: 300, height: 6, color: Colors.Border, child:
            Row(children: [
                Container(width: 3 * percent, height: 6, color: Colors.Accent),
            ]));
}
