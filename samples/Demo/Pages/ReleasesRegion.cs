namespace Demo.Pages;

[Region("/regions/releases/{Scope}")]
public sealed partial record ReleasesRegion(string Scope, string? Sort = null) : Region
{
    public override Key? Key => Scope == "kit" ? "kit-releases" : $"releases-{Scope}";

    protected override Widget Placeholder() =>
        Text("Loading releases...", style: TextStyle.Muted);

    [Load]
    public Widget Load()
    {
        var releases = Sort == "size"
            ? [.. Release.Samples.OrderBy(r => r.SizeKb)]
            : Release.Samples;

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Row(spacing: 8, children: [
                Text("Sort:", style: TextStyle.Muted),
                Button("Version", onPressed: Actions.Refresh(this with { Sort = null }),
                    variant: Sort is null ? ButtonVariant.Primary : ButtonVariant.Outline),
                Button("Size", onPressed: Actions.Refresh(this with { Sort = "size" }),
                    variant: Sort == "size" ? ButtonVariant.Primary : ButtonVariant.Outline),
            ]),
            DataList(releases, [
                new DataColumn<Release>("Version", r => Mono(r.Version)) { Width = ColumnWidth.Auto, Sticky = true },
                new DataColumn<Release>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() },
                new DataColumn<Release>("Status", r => r.Status == Status.Warning ? StatusDot(r.Status, r.StatusText) : Text(r.StatusText)),
                new DataColumn<Release>("Size", r => Tabular($"{r.SizeKb:N0} kB")) { AlignEnd = true },
            ], rowKey: r => (Scope is "all" or "kit" ? "release-" : $"{Scope}-release-") + r.Version.Replace('.', '-'), maxHeight: Scope == "all" ? 140 : null),
        ]);
    }
}

[Route("GET /releases")]
public sealed partial record ReleasesPage : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Releases";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            SectionTitle("Releases"),
            Panel("All releases", new ReleasesRegion("all")),
            Panel("Recent releases", new ReleasesRegion("recent")),
            Panel("Releases loaded after the page", new ReleasesRegion("lazy") { LoadMode = RegionLoad.Lazy }),
        ]);

    public static ReleasesPage Handle(ReleasesPage route) => route;
}
