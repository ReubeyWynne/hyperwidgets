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

    /// <summary>Sets the sort direction explicitly, or clears sorting for <see cref="SortDirection.None"/>. Resets paging.</summary>
    public GridQuery<TColumn> WithSort(TColumn column, SortDirection direction) => this with
    {
        Sort = direction switch
        {
            SortDirection.None => null,
            SortDirection.Ascending or SortDirection.Descending => new GridSort<TColumn>(column, direction),
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        },
        Page = Page with { Number = 1, Cursor = null },
    };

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

/// <summary>Helpers for joining, splitting and validating paired grid range filter values.</summary>
public static class GridFilterRange
{
    private const string Separator = "..";

    /// <summary>Joins two optional raw range bounds into a single attempt string, returning null when both are blank.</summary>
    public static string? Join(string? start, string? end)
    {
        var lo = string.IsNullOrWhiteSpace(start) ? "" : start.Trim();
        var hi = string.IsNullOrWhiteSpace(end) ? "" : end.Trim();
        return lo.Length == 0 && hi.Length == 0 ? null : lo + Separator + hi;
    }

    /// <summary>Splits a joined attempt string back into its start and end raw text values.</summary>
    public static (string? Start, string? End) Split(string? attempt)
    {
        if (string.IsNullOrEmpty(attempt)) return (null, null);
        var idx = attempt.IndexOf(Separator, StringComparison.Ordinal);
        if (idx < 0) return (attempt, null);
        var lo = attempt[..idx];
        var hi = attempt[(idx + Separator.Length)..];
        return (lo.Length == 0 ? null : lo, hi.Length == 0 ? null : hi);
    }

    /// <summary>Parses and validates an optional ISO date range filter (<c>yyyy-MM-dd</c>).</summary>
    public static bool TryParseDateRange(
        string? from,
        string? to,
        out DateOnly? start,
        out DateOnly? end,
        out IReadOnlyList<string> errors,
        DateOnly? min = null,
        DateOnly? max = null)
    {
        var fromOk = DateConstraints.TryParseOptionalIso(from, out start);
        var toOk = DateConstraints.TryParseOptionalIso(to, out end);
        if (!fromOk || !toOk)
        {
            errors = ["Enter dates in YYYY-MM-DD format."];
            return false;
        }
        var err = DateConstraints.ValidateRange(start, end, min: min, max: max,
            allowEqual: true, allowOpenStart: true, allowOpenEnd: true);
        if (err is not null)
        {
            errors = [err];
            return false;
        }
        errors = [];
        return true;
    }

    /// <summary>Parses and validates an optional invariant numeric range filter.</summary>
    public static bool TryParseNumericRange(
        string? minText,
        string? maxText,
        out decimal? min,
        out decimal? max,
        out IReadOnlyList<string> errors)
    {
        min = null;
        max = null;
        var minOk = true;
        var maxOk = true;
        if (!string.IsNullOrWhiteSpace(minText))
        {
            minOk = decimal.TryParse(minText.Trim(), System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var parsedMin);
            if (minOk) min = parsedMin;
        }
        if (!string.IsNullOrWhiteSpace(maxText))
        {
            maxOk = decimal.TryParse(maxText.Trim(), System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var parsedMax);
            if (maxOk) max = parsedMax;
        }
        if (!minOk || !maxOk)
        {
            errors = ["Enter valid numbers for the range."];
            return false;
        }
        if (min is { } lo && max is { } hi && lo > hi)
        {
            errors = ["Maximum must be greater than or equal to minimum."];
            return false;
        }
        errors = [];
        return true;
    }
}

public static partial class Kit
{
    /// <summary>Renders a labelled text search filter input bound to a GET filter form.</summary>
    public static Widget GridTextFilter(GridFilter filter, string label, string? placeholder = null, string? formId = null)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentException.ThrowIfNullOrEmpty(label);
        return new GridTextFilterWidget(filter, label, placeholder, formId);
    }

    /// <summary>Renders a labelled enum select filter bound to a GET filter form.</summary>
    public static Widget GridEnumFilter(GridFilter filter, string label, IReadOnlyList<ChoiceOption> options,
        string allLabel = "All", string? formId = null)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentException.ThrowIfNullOrEmpty(label);
        ArgumentNullException.ThrowIfNull(options);
        return new GridEnumFilterWidget(filter, label, options, allLabel, formId);
    }

    /// <summary>Renders a paired ISO date range filter fieldset bound to a GET filter form.</summary>
    public static Widget GridDateRangeFilter(GridFilter filter, string label,
        string fromSuffix = "From", string toSuffix = "To", string? formId = null)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentException.ThrowIfNullOrEmpty(label);
        return new GridRangeFilterWidget(filter, label, IsDate: true, fromSuffix, toSuffix, null, null, formId);
    }

    /// <summary>Renders a paired numeric range filter fieldset retaining raw attempted text on error.</summary>
    public static Widget GridNumericRangeFilter(GridFilter filter, string label,
        string minSuffix = "Min", string maxSuffix = "Max",
        string? placeholderMin = "Min", string? placeholderMax = "Max", string? formId = null)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentException.ThrowIfNullOrEmpty(label);
        return new GridRangeFilterWidget(filter, label, IsDate: false, minSuffix, maxSuffix, placeholderMin, placeholderMax, formId);
    }

    /// <summary>
    /// Renders an external hidden GET <c>&lt;form&gt;</c> preserving sort and unrelated query values outside a POST bulk-action form.
    /// Associate grid filter controls and the Apply button with this form via <paramref name="formId"/>.
    /// </summary>
    public static Widget GridFilterForm<TColumn>(
        Key formId,
        GridQuery<TColumn> query,
        Func<GridQuery<TColumn>, IRoute> link,
        IReadOnlyDictionary<TColumn, GridFilter>? filters = null)
        where TColumn : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(link);
        var baseQuery = new GridQuery<TColumn>
        {
            Sort = query.Sort,
            Page = new GridPage(1, query.Page.Size, null),
        };
        var baseRoute = link(baseQuery);
        var (actionPath, queryPairs) = ParseRouteUrl(baseRoute.Url);
        var excluded = BuildExcludedFilterNames(filters?.Values);
        var hiddenInputs = new List<Widget>();
        foreach (var (paramKey, paramValue) in queryPairs)
        {
            if (!excluded.Contains(paramKey))
                hiddenInputs.Add(HiddenInput(paramKey, paramValue));
        }

        return Column(hiddenInputs, crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min,
            tag: SemanticTag.Form, key: formId)
            .Class("ui-form-hidden")
            .Attr("method", "get")
            .Attr("action", actionPath);
    }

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
        IReadOnlyDictionary<TColumn, GridFilter>? filters = null,
        GridSelection? selection = null,
        Widget? empty = null,
        Key? key = null,
        Length? maxHeight = null,
        string? filterFormId = null)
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

        HashSet<string>? selectedKeys = null;
        Widget? selectionBar = null;
        var dataColumns = new List<DataColumn<T>>(columns.Count + (selection is null ? 0 : 1));
        var colOffset = selection is null ? 0 : 1;
        if (selection is not null)
        {
            ArgumentNullException.ThrowIfNull(selection.Keys);
            ArgumentException.ThrowIfNullOrWhiteSpace(selection.FieldName);
            ArgumentNullException.ThrowIfNull(selection.Actions);

            selectedKeys = new HashSet<string>(selection.Keys.Where(seen.Contains), StringComparer.Ordinal);
            dataColumns.Add(new DataColumn<T>("Select", row =>
            {
                var id = rowKey(row);
                return new GridRowSelectWidget(selection.FieldName, id, selectedKeys.Contains(id));
            })
            {
                Width = ColumnWidth.Fixed(Length.Px(44)),
                Sticky = columns[0].Column.Sticky,
            });
            selectionBar = Wrap([
                Text($"{selectedKeys.Count} of {rows.Count} on this page selected", style: TextStyle.Muted)
                    .Class("ui-grid-selection-count")
                    .Attr("data-grid-selection-count")
                    .Attr("aria-live", "polite"),
                selection.Actions,
            ], spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center)
                .Class("ui-grid-selection")
                .Part("data-grid-selection")
                .Attr("data-grid-selection");
        }
        dataColumns.AddRange(columns.Select(c => c.Column));

        var headerCells = new Widget?[columns.Count + colOffset];
        var headerSort = new string?[columns.Count + colOffset];
        if (selection is not null)
            headerCells[0] = new GridSelectAllWidget(rows.Count, selectedKeys!.Count);

        for (var i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            if (!col.Sortable) continue;

            var direction = query.Sort is { } active && EqualityComparer<TColumn>.Default.Equals(active.Column, col.Key)
                ? active.Direction
                : SortDirection.None;
            headerSort[i + colOffset] = direction switch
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
            headerCells[i + colOffset] = Link(
                link(query.WithSort(col.Key)),
                Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 4, children: [
                    Label(col.Column.Header),
                    indicator,
                ]), navigation: LinkNavigation.Datastar)
                .Class("ui-grid-sort")
                .Part("data-grid-sort");
        }

        Widget? filterBar = null;
        if (filters is { Count: > 0 })
        {
            var entries = new List<(GridColumn<T, TColumn> Column, GridFilter Filter)>();
            foreach (var col in columns)
            {
                if (col.Filter is not null && filters.TryGetValue(col.Key, out var filter))
                    entries.Add((col, filter));
            }

            if (entries.Count > 0)
            {
                var rootId = key?.Value ?? "ui-grid";
                var baseQuery = new GridQuery<TColumn>
                {
                    Sort = query.Sort,
                    Page = new GridPage(1, query.Page.Size, null),
                };
                var baseRoute = link(baseQuery);
                var (actionPath, queryPairs) = ParseRouteUrl(baseRoute.Url);
                var external = !string.IsNullOrEmpty(filterFormId);

                var hiddenInputs = new List<Widget>();
                if (!external)
                {
                    var excluded = BuildExcludedFilterNames(entries.Select(e => e.Filter));
                    foreach (var (paramKey, paramValue) in queryPairs)
                    {
                        if (!excluded.Contains(paramKey))
                            hiddenInputs.Add(HiddenInput(paramKey, paramValue));
                    }
                }

                var fieldWidgets = entries
                    .Select(e => Container(child: e.Column.Filter!(e.Filter))
                        .Class("ui-grid-filter-item")
                        .Part("data-grid-filter"))
                    .ToList();

                var actionWidgets = new List<Widget>
                {
                    external
                        ? new GridFormSubmitWidget("Apply filters", filterFormId!)
                        : SubmitButton("Apply filters", variant: ButtonVariant.Primary),
                };
                var activeCount = 0;
                foreach (var (col, f) in entries)
                {
                    if (!query.Filters.ContainsKey(col.Key) && string.IsNullOrWhiteSpace(f.Attempt))
                        continue;
                    activeCount++;
                    actionWidgets.Add(
                        Link(link(query.WithFilter(col.Key, null)), Text($"Clear {col.Column.Header}"), navigation: LinkNavigation.Datastar)
                            .Class("ui-btn ui-outline ui-grid-filter-clear")
                            .Part("data-grid-filter-clear")
                            .Attr("aria-label", $"Clear {col.Column.Header} filter"));
                }
                if (activeCount >= 2)
                {
                    actionWidgets.Add(
                        Link(baseRoute, Text("Clear all"), navigation: LinkNavigation.Datastar)
                            .Class("ui-btn ui-ghost ui-grid-filter-clear"));
                }

                var formChildren = new List<Widget>(hiddenInputs.Count + 2);
                formChildren.AddRange(hiddenInputs);
                formChildren.Add(Wrap(fieldWidgets, spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.End)
                    .Class("ui-grid-filters-fields"));
                formChildren.Add(Wrap(actionWidgets, spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center)
                    .Class("ui-grid-filters-actions"));

                if (external)
                {
                    filterBar = Column(formChildren, crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min,
                        spacing: Space.Sm, key: new Key(rootId + "-filters"))
                        .Class("ui-grid-filters")
                        .Part("data-grid-filters");
                }
                else
                {
                    filterBar = Column(formChildren, crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min,
                        spacing: Space.Sm, tag: SemanticTag.Form, key: new Key(rootId + "-filters"))
                        .Class("ui-grid-filters")
                        .Part("data-grid-filters")
                        .Attr("method", "get")
                        .Attr("action", actionPath);
                }
            }
        }

        var list = new Nodes.DataList<T>(rows, dataColumns)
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
        var parts = new List<Widget>(4);
        if (filterBar is not null) parts.Add(filterBar);
        if (selectionBar is not null) parts.Add(selectionBar);
        parts.Add(list);
        if (showPager) parts.Add(Pager(query, paging, link));
        Widget content = parts.Count == 1
            ? list
            : Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: parts);
        return Container(key: key, child: content).Class("ui-grid").Attr("data-hw", "data-grid");
    }

    private static HashSet<string> BuildExcludedFilterNames(IEnumerable<GridFilter>? filters)
    {
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (filters is null) return excluded;
        foreach (var f in filters)
        {
            excluded.Add(f.Name);
            excluded.Add(f.Name + "From");
            excluded.Add(f.Name + "To");
            excluded.Add(f.Name + "Min");
            excluded.Add(f.Name + "Max");
        }
        return excluded;
    }

    private sealed record GridFormSubmitWidget(string Label, string FormId) : Widget
    {
        protected internal override void RenderCore(RenderContext ctx)
        {
            var btn = ctx.Element("button", null, (false, false))
                .Class("ui-btn ui-primary")
                .Attr("data-hw", "button")
                .Attr("data-hw-variant", "primary")
                .Attr("type", "submit")
                .Attr("form", FormId);
            btn.Open();
            RenderChild(Text(Label), ctx.Child(ctx.Layout.SingleChild((false, false))));
            btn.Close();
        }
    }

    private sealed record GridSelectAllWidget(int TotalCount, int SelectedCount) : Widget
    {
        protected internal override void RenderCore(RenderContext ctx)
        {
            var wrap = ctx.Element("label", null, (false, false)).Class("ui-grid-select-cell");
            wrap.Open();
            var input = ctx.Element("input", null, (false, false))
                .Class("ui-grid-select-all")
                .Attr("type", "checkbox")
                .Attr("data-grid-select-all")
                .Attr("aria-label", "Select all rows on this page");
            if (TotalCount == 0) input.Attr("disabled");
            if (TotalCount > 0 && SelectedCount == TotalCount) input.Attr("checked");
            if (SelectedCount > 0 && SelectedCount < TotalCount) input.Attr("data-indeterminate", "true");
            input.OpenVoid();
            wrap.Close();
        }
    }

    private sealed record GridRowSelectWidget(string FieldName, string RowKey, bool Selected) : Widget
    {
        protected internal override void RenderCore(RenderContext ctx)
        {
            var wrap = ctx.Element("label", null, (false, false)).Class("ui-grid-select-cell");
            wrap.Open();
            var input = ctx.Element("input", null, (false, false))
                .Class("ui-grid-select-row")
                .Attr("type", "checkbox")
                .Attr("data-hw-part", "data-grid-select")
                .Attr("data-grid-select-row")
                .Attr("name", FieldName)
                .Attr("value", RowKey)
                .Attr("aria-label", $"Select row {RowKey}");
            if (Selected) input.Attr("checked");
            input.OpenVoid();
            wrap.Close();
        }
    }

    private static (string Path, List<(string Key, string Value)> Query) ParseRouteUrl(string url)
    {
        var qIndex = url.IndexOf('?');
        if (qIndex < 0) return (url, []);
        var path = url[..qIndex];
        var rawQuery = url[(qIndex + 1)..];
        var pairs = new List<(string, string)>();
        foreach (var part in rawQuery.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = part.IndexOf('=');
            if (eq < 0)
                pairs.Add((Uri.UnescapeDataString(part.Replace('+', ' ')), ""));
            else
                pairs.Add((
                    Uri.UnescapeDataString(part[..eq].Replace('+', ' ')),
                    Uri.UnescapeDataString(part[(eq + 1)..].Replace('+', ' '))));
        }
        return (path, pairs);
    }

    private static string GridFilterId(string name) => "ui-grid-filter-" + Css.Ident(name);


    private sealed record GridTextFilterWidget(GridFilter Filter, string Label, string? Placeholder, string? FormId) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var id = GridFilterId(Filter.Name);
            var errId = id + "-error";
            var hasErrors = Filter.Errors.Count > 0;
            var wrap = ctx.Element("div", null, ctx.Layout.Fill(Expands(ctx))).Class("ui-grid-filter-field");
            wrap.Open();
            var inner = ctx.Child(new LayoutContext { BoundedWidth = true, BoundedHeight = false });
            var lbl = inner.Element("label", null, (false, false)).Class("ui-field-label").Attr("for", id);
            lbl.Open();
            RenderChild(Text(Label), inner);
            lbl.Close();

            var input = inner.Element("input", id, (true, false))
                .Class("ui-field")
                .Attr("data-hw", "field")
                .Attr("type", "search")
                .Attr("name", Filter.Name)
                .Attr("value", Filter.Attempt ?? "");
            if (Placeholder is not null) input.Attr("placeholder", Placeholder);
            if (FormId is not null) input.Attr("form", FormId);
            if (hasErrors)
                input.Attr("aria-invalid", "true").Attr("aria-describedby", errId);
            input.OpenVoid();

            if (hasErrors)
            {
                var err = inner.Element("span", errId, (false, false)).Class("ui-field-error").Attr("role", "alert");
                err.Open();
                RenderChild(Text(string.Join(" ", Filter.Errors)), inner);
                err.Close();
            }
            wrap.Close();
        }
    }

    private sealed record GridEnumFilterWidget(
        GridFilter Filter,
        string Label,
        IReadOnlyList<ChoiceOption> Options,
        string AllLabel,
        string? FormId) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var id = GridFilterId(Filter.Name);
            var errId = id + "-error";
            var hasErrors = Filter.Errors.Count > 0;
            var wrap = ctx.Element("div", null, ctx.Layout.Fill(Expands(ctx))).Class("ui-grid-filter-field");
            wrap.Open();
            var inner = ctx.Child(new LayoutContext { BoundedWidth = true, BoundedHeight = false });
            var lbl = inner.Element("label", null, (false, false)).Class("ui-field-label").Attr("for", id);
            lbl.Open();
            RenderChild(Text(Label), inner);
            lbl.Close();

            var sel = inner.Element("select", id, (true, false))
                .Class("ui-field ui-select")
                .Attr("data-hw", "field")
                .Attr("name", Filter.Name);
            if (FormId is not null) sel.Attr("form", FormId);
            if (hasErrors)
                sel.Attr("aria-invalid", "true").Attr("aria-describedby", errId);
            sel.Open();
            var optCtx = inner.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
            var allOpt = optCtx.Element("option", null, (false, false)).Attr("value", "");
            if (string.IsNullOrEmpty(Filter.Attempt)) allOpt.Attr("selected");
            allOpt.Open();
            RenderChild(Text(AllLabel), optCtx);
            allOpt.Close();
            foreach (var option in Options)
            {
                var opt = optCtx.Element("option", null, (false, false)).Attr("value", option.Value);
                if (string.Equals(Filter.Attempt, option.Value, StringComparison.OrdinalIgnoreCase))
                    opt.Attr("selected");
                opt.Open();
                RenderChild(Text(option.Label), optCtx);
                opt.Close();
            }
            sel.Close();

            if (hasErrors)
            {
                var err = inner.Element("span", errId, (false, false)).Class("ui-field-error").Attr("role", "alert");
                err.Open();
                RenderChild(Text(string.Join(" ", Filter.Errors)), inner);
                err.Close();
            }
            wrap.Close();
        }
    }

    private sealed record GridRangeFilterWidget(
        GridFilter Filter,
        string Label,
        bool IsDate,
        string StartSuffix,
        string EndSuffix,
        string? PlaceholderStart,
        string? PlaceholderEnd,
        string? FormId) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var id = GridFilterId(Filter.Name);
            var startName = Filter.Name + StartSuffix;
            var endName = Filter.Name + EndSuffix;
            var startId = id + "-start";
            var endId = id + "-end";
            var errId = id + "-error";
            var (startVal, endVal) = GridFilterRange.Split(Filter.Attempt);
            var hasErrors = Filter.Errors.Count > 0;

            var fs = ctx.Element("fieldset", null, ctx.Layout.Fill(Expands(ctx))).Class("ui-grid-filter-range");
            fs.Open();
            var inner = ctx.Child(new LayoutContext { BoundedWidth = true, BoundedHeight = false });
            var legend = inner.Element("legend", null, (false, false)).Class("ui-field-label");
            legend.Open();
            RenderChild(Text(Label), inner);
            legend.Close();

            var inputs = inner.Element("div", null, (true, false)).Class("ui-grid-filter-range-inputs");
            inputs.Open();
            var inputCtx = inner.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = true, BoundedHeight = false });
            RenderBound(inputCtx, startId, startName, IsDate ? $"{Label} from" : $"{Label} minimum", startVal, PlaceholderStart, errId, hasErrors);
            RenderBound(inputCtx, endId, endName, IsDate ? $"{Label} to" : $"{Label} maximum", endVal, PlaceholderEnd, errId, hasErrors);
            inputs.Close();

            if (hasErrors)
            {
                var err = inner.Element("span", errId, (false, false)).Class("ui-field-error").Attr("role", "alert");
                err.Open();
                RenderChild(Text(string.Join(" ", Filter.Errors)), inner);
                err.Close();
            }
            fs.Close();
        }

        private void RenderBound(
            RenderContext ctx,
            string id,
            string name,
            string ariaLabel,
            string? value,
            string? placeholder,
            string errId,
            bool hasErrors)
        {
            var input = ctx.Element("input", id, (true, false))
                .Class("ui-field")
                .Attr("data-hw", "field")
                .Attr("type", IsDate ? "date" : "text")
                .Attr("name", name)
                .Attr("aria-label", ariaLabel)
                .Attr("value", value ?? "");
            if (!IsDate) input.Attr("inputmode", "decimal");
            if (placeholder is not null) input.Attr("placeholder", placeholder);
            if (FormId is not null) input.Attr("form", FormId);
            if (hasErrors)
                input.Attr("aria-invalid", "true").Attr("aria-describedby", errId);
            input.OpenVoid();
        }
    }
}
