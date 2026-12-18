using Site.Docs;

namespace Site.Pages;

[Region("/regions/site-releases/{Scope}")]
public sealed partial record SiteReleasesRegion(string Scope, string? Sort = null) : Region
{
    public override Key? Key => $"site-releases-{Scope}";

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

