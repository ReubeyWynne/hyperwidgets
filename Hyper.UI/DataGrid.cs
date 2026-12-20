using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>The direction used to order a grid column.</summary>
public enum SortDirection
{
    None,
    Ascending,
    Descending,
}

/// <summary>Describes which pagination metadata a grid query returned.</summary>
public enum GridPagingKind
{
    Total,
    Unknown,
    Cursor,
}

/// <summary>A column key and direction pair representing the active sort of a grid query.</summary>
/// <typeparam name="TColumn">An enum identifying columns in the grid.</typeparam>
public sealed record GridSort<TColumn>(TColumn Column, SortDirection Direction)
    where TColumn : struct, Enum;

/// <summary>Page position and page size parameters for a grid query.</summary>
public sealed record GridPage(int Number = 1, int Size = 25, string? Cursor = null);

/// <summary>
/// Immutable sort, filter and paging state for a <see cref="Kit.DataGrid{T, TColumn}"/>.
/// Applications map route query parameters to and from this record and execute queries themselves.
/// </summary>
/// <typeparam name="TColumn">An enum identifying columns in the grid.</typeparam>
public sealed record GridQuery<TColumn>
    where TColumn : struct, Enum
{
    private static readonly IReadOnlyDictionary<TColumn, string> EmptyFilters = new Dictionary<TColumn, string>();

    /// <summary>The active sort column and direction, or <see langword="null"/> when unsorted.</summary>
    public GridSort<TColumn>? Sort { get; init; }

    /// <summary>Raw filter text keyed by column. The application parses and validates each value.</summary>
    public IReadOnlyDictionary<TColumn, string> Filters { get; init; } = EmptyFilters;

    /// <summary>The requested page number, page size and optional opaque cursor.</summary>
    public GridPage Page { get; init; } = new();

    /// <summary>
    /// Cycles sorting for <paramref name="column"/> between ascending, descending and none.
    /// Selecting a different column starts ascending. Always resets the page number and cursor.
    /// </summary>
    public GridQuery<TColumn> WithSort(TColumn column)
    {
        GridSort<TColumn>? next = Sort is { } current && EqualityComparer<TColumn>.Default.Equals(current.Column, column)
            ? current.Direction switch
            {
                SortDirection.Ascending => new GridSort<TColumn>(column, SortDirection.Descending),
                SortDirection.Descending => null,
                _ => new GridSort<TColumn>(column, SortDirection.Ascending),
            }
            : new GridSort<TColumn>(column, SortDirection.Ascending);

        return this with
        {
            Sort = next,
            Page = Page with { Number = 1, Cursor = null },
        };
    }

    /// <summary>
    /// Sets or clears raw filter text for <paramref name="column"/>.
    /// Passing <see langword="null"/> or an empty string removes the filter. Always resets the page number and cursor.
    /// </summary>
    public GridQuery<TColumn> WithFilter(TColumn column, string? value)
    {
        var copy = new Dictionary<TColumn, string>(Filters);
        if (string.IsNullOrEmpty(value))
            copy.Remove(column);
        else
            copy[column] = value;

        return this with
        {
            Filters = copy.Count == 0 ? EmptyFilters : copy,
            Page = Page with { Number = 1, Cursor = null },
        };
    }

    /// <summary>Changes the page size and resets the page number to 1 while clearing any cursor.</summary>
    public GridQuery<TColumn> WithPageSize(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        return this with { Page = new GridPage(1, size, null) };
    }

    /// <summary>Moves to the given 1-based page number and clears any cursor.</summary>
    public GridQuery<TColumn> WithPage(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        return this with { Page = Page with { Number = number, Cursor = null } };
    }

    /// <summary>Moves to the given opaque cursor and resets the page number to 1.</summary>
    public GridQuery<TColumn> WithCursor(string? cursor) =>
        this with { Page = Page with { Number = 1, Cursor = string.IsNullOrEmpty(cursor) ? null : cursor } };
}

/// <summary>
/// Wraps a <see cref="DataColumn{T}"/> with an enum key and optional grid sort and filter metadata.
/// Lists and grids share the same header, cell, width and sticky settings through <see cref="Column"/>.
/// </summary>
/// <typeparam name="T">The row type.</typeparam>
/// <typeparam name="TColumn">An enum identifying columns in the grid.</typeparam>
public sealed record GridColumn<T, TColumn>(TColumn Key, DataColumn<T> Column)
    where TColumn : struct, Enum
{
    /// <summary>Optional builder for a column filter control bound to a GET form.</summary>
    public Func<GridFilter, Widget>? Filter { get; init; }

    /// <summary>Marks whether the column allows sorting.</summary>
    public bool Sortable { get; init; }

    /// <summary>Key extractor used only by <see cref="GridLocal.Apply{T, TColumn}"/> for in-memory sorting.</summary>
    public Func<T, IComparable?>? Sort { get; init; }
}

/// <summary>Metadata supplied by the application for rendering a column's filter control and validation errors.</summary>
public sealed record GridFilter(string Name, string? Attempt, IReadOnlyList<string> Errors);

/// <summary>Page-scoped row selection keys and bulk action controls for a grid.</summary>
public sealed record GridSelection(IReadOnlySet<string> Keys, string FieldName, Widget Actions);

/// <summary>Pagination metadata returned with a page of grid rows.</summary>
public sealed record GridPaging
{
    private GridPaging(GridPagingKind kind, int? totalCount, bool hasNext, string? nextCursor, string? previousCursor)
    {
        Kind = kind;
        TotalCount = totalCount;
        HasNext = hasNext;
        NextCursor = nextCursor;
        PreviousCursor = previousCursor;
    }

    /// <summary>The kind of pagination metadata represented by this instance.</summary>
    public GridPagingKind Kind { get; }

    /// <summary>The total number of matching rows when <see cref="Kind"/> is <see cref="GridPagingKind.Total"/>.</summary>
    public int? TotalCount { get; }

    /// <summary>Whether another page follows the current one.</summary>
    public bool HasNext { get; }

    /// <summary>Opaque token for the next page when <see cref="Kind"/> is <see cref="GridPagingKind.Cursor"/>.</summary>
    public string? NextCursor { get; }

    /// <summary>Opaque token for the previous page when <see cref="Kind"/> is <see cref="GridPagingKind.Cursor"/>.</summary>
    public string? PreviousCursor { get; }

    /// <summary>Creates paging metadata with a known total row count.</summary>
    public static GridPaging Total(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return new(GridPagingKind.Total, count, false, null, null);
    }

    /// <summary>Creates paging metadata when only whether a next page exists is known.</summary>
    public static GridPaging Unknown(bool hasNext) =>
        new(GridPagingKind.Unknown, null, hasNext, null, null);

    /// <summary>Creates paging metadata backed by opaque forward and backward cursors.</summary>
    public static GridPaging Cursor(string? next, string? previous) =>
        new(GridPagingKind.Cursor, null, !string.IsNullOrEmpty(next), next, previous);
}

/// <summary>The rows for the current page alongside their pagination metadata.</summary>
/// <typeparam name="T">The row type.</typeparam>
public sealed record GridResult<T>(IReadOnlyList<T> Rows, GridPaging Paging);

/// <summary>Helper for applying a <see cref="GridQuery{TColumn}"/> to an in-memory sequence.</summary>
public static class GridLocal
{
    /// <summary>
    /// Filters, sorts and pages <paramref name="source"/> in memory using the delegates defined on
    /// <paramref name="columns"/> and <paramref name="filter"/>.
    /// </summary>
    public static GridResult<T> Apply<T, TColumn>(
        IEnumerable<T> source,
        GridQuery<TColumn> query,
        IReadOnlyList<GridColumn<T, TColumn>> columns,
        Func<T, TColumn, string, bool>? filter = null)
        where TColumn : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Page.Number, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Page.Size, 1);

        var items = source;
        if (query.Filters.Count > 0)
        {
            ArgumentNullException.ThrowIfNull(filter);
            items = items.Where(item => query.Filters.All(pair => filter(item, pair.Key, pair.Value)));
        }

        if (query.Sort is { Direction: not SortDirection.None } sort)
        {
            GridColumn<T, TColumn>? column = null;
            foreach (var candidate in columns)
            {
                if (EqualityComparer<TColumn>.Default.Equals(candidate.Key, sort.Column))
                {
                    column = candidate;
                    break;
                }
            }

            if (column is null || !column.Sortable || column.Sort is null)
                throw new InvalidOperationException($"Column '{sort.Column}' is not configured for local sorting.");

            var keySelector = column.Sort;
            var comparer = NullableComparableComparer.Instance;
            items = sort.Direction == SortDirection.Descending
                ? items.OrderByDescending(keySelector, comparer)
                : items.OrderBy(keySelector, comparer);
        }

        var list = items.ToList();
        var skip = (query.Page.Number - 1L) * query.Page.Size;
        var pageRows = skip >= list.Count ? [] : list.Skip((int)skip).Take(query.Page.Size).ToList();
        return new GridResult<T>(pageRows, GridPaging.Total(list.Count));
    }

    private sealed class NullableComparableComparer : IComparer<IComparable?>
    {
        public static readonly NullableComparableComparer Instance = new();

        public int Compare(IComparable? x, IComparable? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x is null) return -1;
            if (y is null) return 1;
            return x.CompareTo(y);
        }
    }
}

public static partial class Kit
{
    /// <summary>
    /// Renders a keyed data grid by delegating table markup, native headers, custom cells, sticky columns and
    /// narrow card reflow to <see cref="DataList{T}"/>. A non-blank, unique <paramref name="rowKey"/> is required
    /// for stable patching and focus identity.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <typeparam name="TColumn">An enum identifying columns in the grid.</typeparam>
    public static Widget DataGrid<T, TColumn>(
        IReadOnlyList<T> rows,
        IReadOnlyList<GridColumn<T, TColumn>> columns,
        GridQuery<TColumn> query,
        Func<GridQuery<TColumn>, IRoute> link,
        Func<T, string> rowKey,
        GridPaging paging,
        Widget? empty = null,
        Key? key = null,
        Length? maxHeight = null)
        where TColumn : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(rowKey);
        ArgumentNullException.ThrowIfNull(paging);
        if (columns.Count == 0)
            throw new ArgumentException("DataGrid needs at least one column.", nameof(columns));

        var seen = new HashSet<string>(rows.Count, StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var id = rowKey(row);
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Every grid row must have a non-empty row key.", nameof(rowKey));
            if (!seen.Add(id))
                throw new ArgumentException($"Duplicate grid row key '{id}'.", nameof(rowKey));
        }

        var headerCells = new Widget?[columns.Count];
        var headerSort = new string?[columns.Count];
        for (var i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            if (!col.Sortable) continue;

            var direction = query.Sort is { } active && EqualityComparer<TColumn>.Default.Equals(active.Column, col.Key)
                ? active.Direction
                : SortDirection.None;
            headerSort[i] = direction switch
            {
                SortDirection.Ascending => "ascending",
                SortDirection.Descending => "descending",
                _ => "none",
            };
            Widget indicator = direction switch
            {
                SortDirection.Ascending => Icon(IconName.ArrowUp, 12),
                SortDirection.Descending => Icon(IconName.ArrowDown, 12),
                _ => Text("\u2195").Class("ui-grid-sort-idle").Attr("aria-hidden", "true"),
            };
            headerCells[i] = Link(
                link(query.WithSort(col.Key)),
                Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 4, children: [
                    Label(col.Column.Header),
                    indicator,
                ]))
                .Class("ui-grid-sort")
                .Part("data-grid-sort");
        }

        var list = new Nodes.DataList<T>(rows, [.. columns.Select(c => c.Column)])
        {
            RowKey = rowKey,
            Empty = empty,
            MaxHeight = maxHeight,
            HeaderCells = headerCells,
            HeaderSort = headerSort,
        };
        var showPager = paging.Kind != GridPagingKind.Total
            || paging.TotalCount > query.Page.Size
            || query.Page.Number > 1;
        Widget content = showPager
            ? Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [list, Pager(query, paging, link)])
            : list;
        return Container(key: key, child: content).Class("ui-grid").Attr("data-hw", "data-grid");
    }
}
