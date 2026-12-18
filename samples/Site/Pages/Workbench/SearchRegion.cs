namespace Site.Pages;

/// <summary>
/// A release search. The command takes the two signals and the archive as parameters, asks the archive for the hits and
/// patches the list, so the search rules and the drawing stay apart.
/// </summary>
[Region("/regions/release-search")]
public sealed partial record SearchRegion : Region
{
    private static readonly Signal<string> Query = new("releaseQuery");
    private static readonly Signal<string> Channel = new("releaseChannel");

    private static readonly ChoiceOption[] Channels =
        [new("", "All channels"), new("Preview", "Preview"), new("Stable", "Stable"), new("Archive", "Archive")];

    protected override Widget Placeholder() => Text("Loading the releases...", style: TextStyle.Muted);

    // excerpt: search
    [Load]
    public Widget Load(ReleaseArchive archive) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Row(spacing: 8, children: [
                Expanded(TextField(Query, type: InputType.Search, placeholder: "Search versions and summaries", name: "q")
                    .On("input__debounce.200ms", Actions.Search())),
                SizedBox(width: 160, child: Select(Channel, Channels, name: "channel").On("change", Actions.Search())),
            ]),
            new ReleaseResults(archive.Search(null, null), archive.Count),
        ]).Signals(Query, "", ifMissing: true).Signals(Channel, "", ifMissing: true);

    [Command("POST /")]
    public Patch Search(string query, string channel, ReleaseArchive archive) =>
        Patch.Widgets(new ReleaseResults(archive.Search(query, channel), archive.Count));
    // end excerpt
}

/// <summary>Draws the hits that it receives. It knows nothing about how they were found.</summary>
public sealed record ReleaseResults(IReadOnlyList<ReleaseRow> Hits, int Total) : Component
{
    public override Key? Key => "release-results";

    protected override Widget Build() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Tabular($"{Hits.Count} of {Total} releases", style: TextStyle.Muted).AsStatus(),
            Hits.Count == 0
                ? Text("No release matches. Clear the search or pick another channel.", style: TextStyle.Muted)
                : DataList(Hits, [
                    new DataColumn<ReleaseRow>("Version", r => Mono(r.Version)) { Width = ColumnWidth.Auto, Sticky = true },
                    new DataColumn<ReleaseRow>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() },
                    new DataColumn<ReleaseRow>("Channel", r => Text(r.Channel)),
                ], rowKey: r => $"search-{Key.From(r.Version).Value}", maxHeight: 360),
        ]);
}
