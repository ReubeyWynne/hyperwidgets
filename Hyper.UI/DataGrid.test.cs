using Hyper.UI;
using static Hyper.Widgets;
using static Hyper.Tests.KitRendering;

namespace Hyper.Tests;

public sealed class DataGridTests
{
    private enum ItemColumn { Name, Count, Actions }

    private sealed record GridItem(string Id, string Name, int? Count);

    private sealed record DummyRoute(string Url) : IRoute
    {
        public string Method => "GET";
    }

    private static IReadOnlyList<GridColumn<GridItem, ItemColumn>> Columns(Signal<string>? lastAction = null) =>
    [
        new(ItemColumn.Name, new DataColumn<GridItem>("Name", i => Text(i.Name)) { Sticky = true })
        {
            Sortable = true,
            Sort = i => i.Name,
        },
        new(ItemColumn.Count, new DataColumn<GridItem>("Count", i => Kit.Tabular(i.Count?.ToString() ?? "-")) { AlignEnd = true })
        {
            Sortable = true,
            Sort = i => i.Count,
        },
        new(ItemColumn.Actions, new DataColumn<GridItem>("Actions", i =>
            Kit.Button("Open", onPressed: lastAction is null ? Js("void 0") : new Expr($"${lastAction.Name} = '{i.Id}'")))),
    ];

    [Fact]
    public void DataGridRendersTableSemanticsCustomCellsRowActionsAndEmptyState()
    {
        var items = new[]
        {
            new GridItem("row-a", "Alpha", 10),
            new GridItem("row-b", "Beta", 2),
        };
        var query = new GridQuery<ItemColumn>();
        var action = new Signal<string>("lastAction");
        var html = Html(Kit.DataGrid(items, Columns(action), query,
            link: _ => new DummyRoute("/grid"),
            rowKey: i => i.Id,
            paging: GridPaging.Total(items.Length),
            empty: Text("Nothing here"),
            key: "items-grid"));

        Assert.Contains("id=\"items-grid\"", html);
        Assert.Contains("data-hw=\"data-grid\"", html);
        Assert.Contains("role=\"table\"", html);
        Assert.Contains("<thead", html);
        Assert.Contains("scope=\"col\"", html);
        Assert.Contains("role=\"columnheader\"", html);
        Assert.Contains("<tbody", html);
        Assert.Contains("id=\"row-a\"", html);
        Assert.Contains("id=\"row-b\"", html);
        Assert.Contains("role=\"row\"", html);
        Assert.Contains("role=\"cell\"", html);
        Assert.Contains("data-label=\"Name\"", html);
        Assert.Contains("data-label=\"Actions\"", html);
        Assert.Contains("data-hw=\"button\"", html);
        Assert.Contains("Open", html);

        var emptyHtml = Html(Kit.DataGrid([], Columns(action), query,
            link: _ => new DummyRoute("/grid"),
            rowKey: i => i.Id,
            paging: GridPaging.Total(0),
            empty: Text("Nothing here", key: "grid-empty")));

        Assert.Contains("id=\"grid-empty\"", emptyHtml);
        Assert.Contains("Nothing here", emptyHtml);
        Assert.DoesNotContain("<table", emptyHtml);
    }

    [Fact]
    public void RowKeysRemainStableAfterReordering()
    {
        var items = new[]
        {
            new GridItem("item-gamma", "Gamma", 3),
            new GridItem("item-alpha", "Alpha", 1),
            new GridItem("item-beta", "Beta", 2),
        };
        var columns = Columns();
        var ascQuery = new GridQuery<ItemColumn>().WithSort(ItemColumn.Name);
        var descQuery = ascQuery.WithSort(ItemColumn.Name);

        var asc = GridLocal.Apply(items, ascQuery, columns);
        var desc = GridLocal.Apply(items, descQuery, columns);

        var ascHtml = Html(Kit.DataGrid(asc.Rows, columns, ascQuery, _ => new DummyRoute("/"), i => i.Id, asc.Paging));
        var descHtml = Html(Kit.DataGrid(desc.Rows, columns, descQuery, _ => new DummyRoute("/"), i => i.Id, desc.Paging));

        Assert.True(ascHtml.IndexOf("id=\"item-alpha\"", StringComparison.Ordinal) < ascHtml.IndexOf("id=\"item-beta\"", StringComparison.Ordinal));
        Assert.True(ascHtml.IndexOf("id=\"item-beta\"", StringComparison.Ordinal) < ascHtml.IndexOf("id=\"item-gamma\"", StringComparison.Ordinal));
        Assert.True(descHtml.IndexOf("id=\"item-gamma\"", StringComparison.Ordinal) < descHtml.IndexOf("id=\"item-beta\"", StringComparison.Ordinal));
        Assert.True(descHtml.IndexOf("id=\"item-beta\"", StringComparison.Ordinal) < descHtml.IndexOf("id=\"item-alpha\"", StringComparison.Ordinal));
    }

    [Fact]
    public void DataGridValidatesRowKeysAndColumns()
    {
        var query = new GridQuery<ItemColumn>();
        var paging = GridPaging.Total(2);
        var columns = Columns();
        var items = new[] { new GridItem("dup", "A", 1), new GridItem("dup", "B", 2) };

        Assert.Throws<ArgumentNullException>(() =>
            Kit.DataGrid(items, columns, query, _ => new DummyRoute("/"), null!, paging));
        Assert.Throws<ArgumentException>(() =>
            Kit.DataGrid([new GridItem("  ", "A", 1)], columns, query, _ => new DummyRoute("/"), i => i.Id, GridPaging.Total(1)));
        Assert.Throws<ArgumentException>(() =>
            Kit.DataGrid(items, columns, query, _ => new DummyRoute("/"), i => i.Id, paging));
        Assert.Throws<ArgumentException>(() =>
            Kit.DataGrid<GridItem, ItemColumn>([], [], query, _ => new DummyRoute("/"), i => i.Id, GridPaging.Total(0)));
    }

    [Fact]
    public void GridQueryTransitionsFollowAdr001Rules()
    {
        var q = new GridQuery<ItemColumn>().WithPage(3).WithCursor("cur-3");
        Assert.Equal(3, q.WithPage(3).Page.Number);
        Assert.Null(q.WithPage(3).Page.Cursor);
        Assert.Equal(1, q.Page.Number);
        Assert.Equal("cur-3", q.Page.Cursor);

        var explicitSort = q.WithFilter(ItemColumn.Count, "42").WithCursor("next")
            .WithSort(ItemColumn.Name, SortDirection.Descending);
        Assert.Equal(new GridSort<ItemColumn>(ItemColumn.Name, SortDirection.Descending), explicitSort.Sort);
        Assert.Equal("42", explicitSort.Filters[ItemColumn.Count]);
        Assert.Equal(1, explicitSort.Page.Number);
        Assert.Null(explicitSort.Page.Cursor);
        Assert.Null(explicitSort.WithSort(ItemColumn.Name, SortDirection.None).Sort);
        Assert.Throws<ArgumentOutOfRangeException>(() => q.WithSort(ItemColumn.Name, (SortDirection)99));

        var s1 = q.WithSort(ItemColumn.Name);
        Assert.Equal(new GridSort<ItemColumn>(ItemColumn.Name, SortDirection.Ascending), s1.Sort);
        Assert.Equal(1, s1.Page.Number);
        Assert.Null(s1.Page.Cursor);

        var s2 = s1.WithPage(2).WithSort(ItemColumn.Name);
        Assert.Equal(new GridSort<ItemColumn>(ItemColumn.Name, SortDirection.Descending), s2.Sort);
        Assert.Equal(1, s2.Page.Number);

        var s3 = s2.WithSort(ItemColumn.Name);
        Assert.Null(s3.Sort);

        var switched = s1.WithSort(ItemColumn.Count);
        Assert.Equal(new GridSort<ItemColumn>(ItemColumn.Count, SortDirection.Ascending), switched.Sort);

        var filtered = switched.WithPage(4).WithFilter(ItemColumn.Name, "alp");
        Assert.Equal("alp", filtered.Filters[ItemColumn.Name]);
        Assert.Equal(1, filtered.Page.Number);
        Assert.Null(filtered.Page.Cursor);

        var cleared = filtered.WithFilter(ItemColumn.Name, "");
        Assert.Empty(cleared.Filters);

        var resized = filtered.WithCursor("c2").WithPageSize(50);
        Assert.Equal(50, resized.Page.Size);
        Assert.Equal(1, resized.Page.Number);
        Assert.Null(resized.Page.Cursor);

        Assert.Throws<ArgumentOutOfRangeException>(() => q.WithPageSize(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => q.WithPage(0));
    }

    [Fact]
    public void GridPagingAndGridLocalApplyHandleSortingFilteringAndPaging()
    {
        var total = GridPaging.Total(12);
        Assert.Equal(GridPagingKind.Total, total.Kind);
        Assert.Equal(12, total.TotalCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => GridPaging.Total(-1));

        var unknown = GridPaging.Unknown(true);
        Assert.Equal(GridPagingKind.Unknown, unknown.Kind);
        Assert.True(unknown.HasNext);
        Assert.Null(unknown.TotalCount);

        var cursor = GridPaging.Cursor("next-tok", "prev-tok");
        Assert.Equal(GridPagingKind.Cursor, cursor.Kind);
        Assert.Equal("next-tok", cursor.NextCursor);
        Assert.Equal("prev-tok", cursor.PreviousCursor);
        Assert.True(cursor.HasNext);
        Assert.False(GridPaging.Cursor(null, "prev").HasNext);

        var items = new[]
        {
            new GridItem("1", "Delta", null),
            new GridItem("2", "Alpha", 20),
            new GridItem("3", "Charlie", 5),
            new GridItem("4", "Bravo", 10),
        };
        var columns = Columns();

        var sortedAsc = GridLocal.Apply(items, new GridQuery<ItemColumn>().WithSort(ItemColumn.Count), columns);
        Assert.Equal(["1", "3", "4", "2"], sortedAsc.Rows.Select(i => i.Id));

        var sortedDesc = GridLocal.Apply(items, new GridQuery<ItemColumn>().WithSort(ItemColumn.Count).WithSort(ItemColumn.Count), columns);
        Assert.Equal(["2", "4", "3", "1"], sortedDesc.Rows.Select(i => i.Id));

        var paged = GridLocal.Apply(items, new GridQuery<ItemColumn>().WithSort(ItemColumn.Name).WithPageSize(2).WithPage(2), columns);
        Assert.Equal(["3", "1"], paged.Rows.Select(i => i.Id));
        Assert.Equal(4, paged.Paging.TotalCount);

        var filterQuery = new GridQuery<ItemColumn>().WithFilter(ItemColumn.Name, "a");
        Assert.Throws<ArgumentNullException>(() => GridLocal.Apply(items, filterQuery, columns));

        var filtered = GridLocal.Apply(items, filterQuery, columns,
            (item, col, value) => col == ItemColumn.Name && item.Name.Contains(value, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(4, filtered.Paging.TotalCount);

        var unsortable = new GridQuery<ItemColumn>().WithSort(ItemColumn.Actions);
        Assert.Throws<InvalidOperationException>(() => GridLocal.Apply(items, unsortable, columns));
    }

    [Fact]
    public void LargePageOffsetsDoNotWrapToTheFirstRow()
    {
        var query = new GridQuery<ItemColumn>().WithPageSize(4).WithPage(1_073_741_825);
        var result = GridLocal.Apply(new[] { new GridItem("x", "Row", 1) }, query, Columns());
        Assert.Empty(result.Rows);
        Assert.Equal(1, result.Paging.TotalCount);
    }

    [Fact]
    public void SortableHeadersExposeAriaSortCycleAndPreserveFilters()
    {
        var items = new[] { new GridItem("a", "Alpha", 1) };
        var columns = Columns();
        var baseQuery = new GridQuery<ItemColumn>()
            .WithFilter(ItemColumn.Name, "keep")
            .WithPageSize(10)
            .WithPage(3);

        var noneHtml = RenderSortGrid(baseQuery);
        Assert.Contains("aria-sort=\"none\"", noneHtml);
        Assert.Contains("data-hw-part=\"data-grid-sort\"", noneHtml);
        Assert.Contains("href=\"/grid?sort=Name&amp;dir=Ascending&amp;filter=keep&amp;page=1\"", noneHtml);
        Assert.Contains("href=\"/grid?sort=Count&amp;dir=Ascending&amp;filter=keep&amp;page=1\"", noneHtml);
        // Non-sortable Actions column omits aria-sort.
        Assert.Equal(2, noneHtml.Split("aria-sort=").Length - 1);

        var ascQuery = baseQuery.WithSort(ItemColumn.Name);
        var ascHtml = RenderSortGrid(ascQuery);
        Assert.Contains("aria-sort=\"ascending\"", ascHtml);
        Assert.Contains("href=\"/grid?sort=Name&amp;dir=Descending&amp;filter=keep&amp;page=1\"", ascHtml);

        var descQuery = ascQuery.WithSort(ItemColumn.Name);
        var descHtml = RenderSortGrid(descQuery);
        Assert.Contains("aria-sort=\"descending\"", descHtml);
        Assert.Contains("href=\"/grid?sort=&amp;dir=&amp;filter=keep&amp;page=1\"", descHtml);

        var cleared = descQuery.WithSort(ItemColumn.Name);
        Assert.Null(cleared.Sort);
        Assert.Equal("keep", cleared.Filters[ItemColumn.Name]);
        Assert.Equal(1, cleared.Page.Number);
        Assert.Null(cleared.Page.Cursor);

        string RenderSortGrid(GridQuery<ItemColumn> q) => Html(Kit.DataGrid(
            items,
            columns,
            q,
            link: next => new DummyRoute(
                $"/grid?sort={next.Sort?.Column}&dir={next.Sort?.Direction}&filter={next.Filters.GetValueOrDefault(ItemColumn.Name)}&page={next.Page.Number}"),
            rowKey: i => i.Id,
            paging: GridPaging.Total(items.Length)));
    }

    [Fact]
    public void GridFilterRangeParsesAndRejectsInvalidBounds()
    {
        Assert.Equal("2025-01-01..2025-05-01", GridFilterRange.Join(" 2025-01-01 ", " 2025-05-01 "));
        Assert.Equal("..2025-05-01", GridFilterRange.Join("", "2025-05-01"));
        Assert.Null(GridFilterRange.Join("  ", null));

        Assert.Equal(("2025-01-01", "2025-05-01"), GridFilterRange.Split("2025-01-01..2025-05-01"));
        Assert.Equal((null, "2025-05-01"), GridFilterRange.Split("..2025-05-01"));
        Assert.Equal((null, null), GridFilterRange.Split(""));

        Assert.True(GridFilterRange.TryParseDateRange("2025-02-01", "2025-04-01", out var ds, out var de, out var dErr));
        Assert.Equal(new DateOnly(2025, 2, 1), ds);
        Assert.Equal(new DateOnly(2025, 4, 1), de);
        Assert.Empty(dErr);

        Assert.False(GridFilterRange.TryParseDateRange("2025-05-01", "2025-02-01", out _, out _, out dErr));
        Assert.NotEmpty(dErr);
        Assert.False(GridFilterRange.TryParseDateRange("2025-02-30", null, out _, out _, out dErr));
        Assert.NotEmpty(dErr);

        Assert.True(GridFilterRange.TryParseNumericRange("170", "185", out var nMin, out var nMax, out var nErr));
        Assert.Equal(170m, nMin);
        Assert.Equal(185m, nMax);
        Assert.Empty(nErr);

        Assert.False(GridFilterRange.TryParseNumericRange("200", "100", out _, out _, out nErr));
        Assert.NotEmpty(nErr);
        Assert.False(GridFilterRange.TryParseNumericRange("abc", "100", out _, out _, out nErr));
        Assert.NotEmpty(nErr);
    }

    [Fact]
    public void TypedFilterControlsRenderAttemptsAndErrors()
    {
        var textHtml = Html(Kit.GridTextFilter(new GridFilter("filter", "swipe", []), "Summary", placeholder: "Search..."));
        Assert.Contains("type=\"search\"", textHtml);
        Assert.Contains("name=\"filter\"", textHtml);
        Assert.Contains("value=\"swipe\"", textHtml);

        var enumHtml = Html(Kit.GridEnumFilter(
            new GridFilter("status", "Invalid", ["Choose a valid status."]),
            "Status",
            [new("Success", "Shipped"), new("Neutral", "Draft")]));
        Assert.Contains("name=\"status\"", enumHtml);
        Assert.Contains("aria-invalid=\"true\"", enumHtml);
        Assert.Contains("Choose a valid status.", enumHtml);

        var dateHtml = Html(Kit.GridDateRangeFilter(
            new GridFilter("shipped", "2025-05-01..2025-02-01", ["End date must be on or after start date."]),
            "Shipped"));
        Assert.Contains("name=\"shippedFrom\"", dateHtml);
        Assert.Contains("value=\"2025-05-01\"", dateHtml);
        Assert.Contains("name=\"shippedTo\"", dateHtml);
        Assert.Contains("value=\"2025-02-01\"", dateHtml);
        Assert.Contains("aria-invalid=\"true\"", dateHtml);

        var numHtml = Html(Kit.GridNumericRangeFilter(
            new GridFilter("sizeKb", "12x..100", ["Enter valid numbers for the range."]),
            "Size (KB)"));
        Assert.Contains("name=\"sizeKbMin\"", numHtml);
        Assert.Contains("value=\"12x\"", numHtml);
        Assert.Contains("name=\"sizeKbMax\"", numHtml);
        Assert.Contains("value=\"100\"", numHtml);
        Assert.Contains("aria-invalid=\"true\"", numHtml);
    }

    [Fact]
    public void DataGridFilterBarPreservesSortAndClearsOneFilterAtATime()
    {
        var items = new[] { new GridItem("a", "Alpha", 10) };
        var columns = new[]
        {
            new GridColumn<GridItem, ItemColumn>(ItemColumn.Name, new DataColumn<GridItem>("Name", i => Text(i.Name)))
            {
                Sortable = true,
                Sort = i => i.Name,
                Filter = f => Kit.GridTextFilter(f, "Name"),
            },
            new GridColumn<GridItem, ItemColumn>(ItemColumn.Count, new DataColumn<GridItem>("Count", i => Text(i.Count?.ToString() ?? "")))
            {
                Filter = f => Kit.GridNumericRangeFilter(f, "Count"),
            },
        };
        var query = new GridQuery<ItemColumn>()
            .WithSort(ItemColumn.Name)
            .WithFilter(ItemColumn.Name, "alp")
            .WithFilter(ItemColumn.Count, "5..20")
            .WithPageSize(10)
            .WithPage(2);
        var filters = new Dictionary<ItemColumn, GridFilter>
        {
            [ItemColumn.Name] = new("name", "alp", []),
            [ItemColumn.Count] = new("count", "5..20", []),
        };

        var html = Html(Kit.DataGrid(
            items,
            columns,
            query,
            link: next =>
            {
                var (min, max) = next.Filters.TryGetValue(ItemColumn.Count, out var c)
                    ? GridFilterRange.Split(c)
                    : (null, null);
                return new DummyRoute(
                    $"/grid?sort={next.Sort?.Column}&dir={next.Sort?.Direction}&page={next.Page.Number}&size={next.Page.Size}&name={next.Filters.GetValueOrDefault(ItemColumn.Name)}&countMin={min}&countMax={max}");
            },
            rowKey: i => i.Id,
            paging: GridPaging.Total(1),
            filters: filters,
            key: "g1"));

        Assert.Contains("data-hw-part=\"data-grid-filters\"", html);
        Assert.Contains("method=\"get\"", html);
        Assert.Contains("action=\"/grid\"", html);
        Assert.Contains("name=\"sort\" value=\"Name\"", html);
        Assert.Contains("name=\"dir\" value=\"Ascending\"", html);
        Assert.Contains("name=\"page\" value=\"1\"", html);
        Assert.Contains("name=\"size\" value=\"10\"", html);
        Assert.Contains("data-hw-part=\"data-grid-filter-clear\"", html);
        Assert.Contains("aria-label=\"Clear Name filter\"", html);
        Assert.Contains("countMin=5&amp;countMax=20", html);
        Assert.Contains("Clear all", html);
    }

    [Fact]
    public void DataGridSelectionIntersectsVisibleRowsAndSupportsExternalFilterForm()
    {
        var items = new[]
        {
            new GridItem("r1", "Alpha", 1),
            new GridItem("r2", "Bravo", 2),
        };
        var columns = new[]
        {
            new GridColumn<GridItem, ItemColumn>(ItemColumn.Name, new DataColumn<GridItem>("Name", i => Text(i.Name)))
            {
                Sortable = true,
                Sort = i => i.Name,
                Filter = f => Kit.GridTextFilter(f, "Name", formId: "ext-filters"),
            },
        };
        var query = new GridQuery<ItemColumn>().WithSort(ItemColumn.Name).WithFilter(ItemColumn.Name, "a");
        var filters = new Dictionary<ItemColumn, GridFilter>
        {
            [ItemColumn.Name] = new("name", "a", []),
        };
        var partialSelection = new GridSelection(
            new HashSet<string>(StringComparer.Ordinal) { "r1", "off-page-99" },
            "selected",
            Kit.SubmitButton("Archive"));

        var html = Html(Kit.DataGrid(
            items,
            columns,
            query,
            link: next => new DummyRoute($"/grid?sort={next.Sort?.Column}&page={next.Page.Number}&name={next.Filters.GetValueOrDefault(ItemColumn.Name)}"),
            rowKey: i => i.Id,
            paging: GridPaging.Total(2),
            filters: filters,
            selection: partialSelection,
            key: "sel-grid",
            filterFormId: "ext-filters"));

        Assert.Contains("data-hw-part=\"data-grid-selection\"", html);
        Assert.Contains("data-hw-part=\"data-grid-select\"", html);
        Assert.Contains("1 of 2 on this page selected", html);
        Assert.Contains("data-indeterminate=\"true\"", html);
        Assert.Contains("name=\"selected\" value=\"r1\"", html);
        Assert.Contains("name=\"selected\" value=\"r2\"", html);
        Assert.DoesNotContain("off-page-99", html);
        Assert.DoesNotContain("<form", html);
        Assert.Contains("form=\"ext-filters\"", html);

        var fullSelection = new GridSelection(
            new HashSet<string>(StringComparer.Ordinal) { "r1", "r2" },
            "selected",
            Kit.SubmitButton("Archive"));
        var fullHtml = Html(Kit.DataGrid(items, columns, query,
            link: _ => new DummyRoute("/grid"),
            rowKey: i => i.Id,
            paging: GridPaging.Total(2),
            selection: fullSelection));
        Assert.Contains("2 of 2 on this page selected", fullHtml);
        Assert.DoesNotContain("data-indeterminate=", fullHtml);

        var extForm = Html(Kit.GridFilterForm("ext-filters", query,
            next => new DummyRoute($"/grid?sort={next.Sort?.Column}&page={next.Page.Number}&name={next.Filters.GetValueOrDefault(ItemColumn.Name)}"),
            filters));
        Assert.Contains("id=\"ext-filters\"", extForm);
        Assert.Contains("method=\"get\"", extForm);
        Assert.Contains("name=\"sort\" value=\"Name\"", extForm);
        Assert.DoesNotContain("name=\"name\"", extForm);

        var noSelection = Html(Kit.DataGrid(items, columns, new GridQuery<ItemColumn>(), _ => new DummyRoute("/grid"), i => i.Id, GridPaging.Total(2)));
        Assert.DoesNotContain("data-grid-selection", noSelection);
        Assert.DoesNotContain("data-grid-select", noSelection);
    }
}
