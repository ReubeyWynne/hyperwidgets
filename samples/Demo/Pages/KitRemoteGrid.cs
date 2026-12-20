namespace Demo.Pages;

/// <summary>
/// A data grid whose rows come from a query that the server runs, not from <c>GridLocal</c>. It pages with opaque
/// cursors and pushes each query to the address bar, so it shows the same behaviour as the local grid above it.
/// </summary>
public sealed partial record KitPage
{
    public enum BuildColumn { Build, Branch, Duration, Commit, Author, Finished, Outcome }

    private sealed record Build(string Id, string Branch, string Outcome, int Seconds, string Commit, string Author, string Finished);

    private static readonly string[] BuildBranches = ["main", "release/2.4", "feature/grid-filters", "hotfix/focus"];

    private static readonly string[] BuildAuthors = ["Ada Lovelace", "Grace Hopper", "Alan Turing"];

    private static readonly IReadOnlyList<Build> Builds =
    [
        .. Enumerable.Range(0, 24).Select(i => new Build(
            $"b-{240 - i}", BuildBranches[i % BuildBranches.Length], i % 5 == 3 ? "Failed" : "Passed", 40 + i * 37 % 170,
            (0x3a9f1c + i * 7919).ToString("x7"), BuildAuthors[i % BuildAuthors.Length], $"2025-06-{28 - i % 20:00} 1{i % 10}:{i * 7 % 60:00}")),
    ];

    private static readonly IReadOnlyList<GridColumn<Build, BuildColumn>> BuildColumns =
    [
        new(BuildColumn.Build, new DataColumn<Build>("Build", b => Mono(b.Id)) { Sticky = true }) { Sortable = true },
        new(BuildColumn.Branch, new DataColumn<Build>("Branch", b => Text(b.Branch)) { Width = ColumnWidth.Flex() }) { Sortable = true },
        new(BuildColumn.Duration, new DataColumn<Build>("Duration", b => Tabular($"{b.Seconds} s")) { AlignEnd = true }) { Sortable = true },
        new(BuildColumn.Commit, new DataColumn<Build>("Commit", b => Mono(b.Commit))),
        new(BuildColumn.Author, new DataColumn<Build>("Author", b => Text(b.Author))),
        new(BuildColumn.Finished, new DataColumn<Build>("Finished", b => Tabular(b.Finished))),
        new(BuildColumn.Outcome, new DataColumn<Build>("Outcome", b => StatusDot(b.Outcome == "Failed" ? Status.Danger : Status.Success, b.Outcome))),
    ];

    private static GridQuery<BuildColumn> BuildQueryFor(RemoteGridView route)
    {
        var query = new GridQuery<BuildColumn>().WithPageSize(Math.Clamp(route.Size, 1, 20));
        if (Enum.TryParse<BuildColumn>(route.Sort, ignoreCase: true, out var column) && column is BuildColumn.Build or BuildColumn.Branch or BuildColumn.Duration)
        {
            if (string.Equals(route.Dir, "asc", StringComparison.OrdinalIgnoreCase)) query = query.WithSort(column);
            else if (string.Equals(route.Dir, "desc", StringComparison.OrdinalIgnoreCase)) query = query.WithSort(column).WithSort(column);
        }
        return string.IsNullOrEmpty(route.Cursor) ? query : query.WithCursor(route.Cursor);
    }

    /// <summary>The server's query. The cursor is an offset in the current order, which only this method reads.</summary>
    private static (IReadOnlyList<Build> Rows, GridPaging Paging) RunBuildQuery(GridQuery<BuildColumn> query)
    {
        IEnumerable<Build> ordered = Builds;
        if (query.Sort is { Direction: not SortDirection.None } sort)
        {
            Func<Build, IComparable> key = sort.Column switch
            {
                BuildColumn.Branch => b => b.Branch,
                BuildColumn.Duration => b => b.Seconds,
                _ => b => b.Id,
            };
            ordered = sort.Direction == SortDirection.Descending ? ordered.OrderByDescending(key) : ordered.OrderBy(key);
        }
        var all = ordered.ToList();
        var offset = query.Page.Cursor is { } c && c.StartsWith("o:", StringComparison.Ordinal)
            && int.TryParse(c[2..], out var parsed) && parsed >= 0 && parsed < all.Count ? parsed : 0;
        var size = query.Page.Size;
        var rows = all.Skip(offset).Take(size).ToList();
        var next = offset + size < all.Count ? $"o:{offset + size}" : null;
        var previous = offset > 0 ? $"o:{Math.Max(0, offset - size)}" : null;
        return (rows, GridPaging.Cursor(next, previous));
    }

    private static Widget RenderRemoteMeta(GridQuery<BuildColumn> query)
    {
        var sort = query.Sort is { Direction: not SortDirection.None } s ? $"{s.Column} ({s.Direction})" : "none";
        return Text($"Remote query: sort={sort}, cursor={query.Page.Cursor ?? "start"}", style: TextStyle.Muted, key: "kit-remote-meta");
    }

    private static Widget RenderRemoteGrid(RemoteGridView route)
    {
        var query = BuildQueryFor(route);
        var (rows, paging) = RunBuildQuery(query);
        return DataGrid(rows, BuildColumns, query,
            link: q => new RemoteGridView(
                Sort: q.Sort?.Column.ToString(),
                Dir: q.Sort?.Direction switch { SortDirection.Ascending => "asc", SortDirection.Descending => "desc", _ => null },
                Cursor: q.Page.Cursor,
                Size: q.Page.Size),
            rowKey: b => "remote-" + b.Id,
            paging: paging,
            maxHeight: Length.Px(300),
            empty: Text("No builds.", style: TextStyle.Muted),
            key: "kit-remote-grid");
    }

    /// <summary>Runs the sample build query on the server and pages it with opaque cursors.</summary>
    [Route("GET /kit/grid/remote")]
    public sealed partial record RemoteGridView(string? Sort = null, string? Dir = null, string? Cursor = null, int Size = 5)
    {
        // A grid click patches only the grid and its summary, then pushes the route's URL. A page load renders the same query in full.
        public static IResult Handle(RemoteGridView route, HttpContext http)
        {
            if (http.Request.Headers["Datastar-Request"] != "true") return new KitPage(RemoteGrid: route);
            return Patch.Widgets(RenderRemoteMeta(BuildQueryFor(route)), RenderRemoteGrid(route)) + Patch.PushUrl(route);
        }
    }
}
