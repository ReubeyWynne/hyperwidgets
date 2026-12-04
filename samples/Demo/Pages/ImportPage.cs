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
            Button("Start import", onPressed: Post("/imports")))
        : Job.Status switch
    {
        ImportStatus.Running(var percent) => Panel(
            ProgressBar(percent),
            Text($"Importing… {percent}%", key: "import-percent"),
            Button("Cancel", onPressed: Post($"/imports/{Job.Id}/cancel"), variant: ButtonVariant.Outline))
            .Init(Get($"/imports/{Job.Id}/progress", closeWhenRemoved: true)),

        ImportStatus.Completed(var rows) => Panel(
            Text($"Imported {rows:N0} rows."),
            Button("Import again", onPressed: Post("/imports"))),

        ImportStatus.Cancelled(var percent) => Panel(
            Text($"Cancelled at {percent}%."),
            Button("Import again", onPressed: Post("/imports"))),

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
