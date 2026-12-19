# Applications execute grid queries.

Status: proposed, awaiting review in [#158](https://github.com/ReubeyWynne/hyperwidgets/issues/158). Implementation follows in #162 to #168.

## Decision

The application owns the query and its execution. The kit renders columns, header controls, filters and pager links, and it builds each link through a function that the application supplies. The kit never sees a database, a provider expression or a reflection-based property name.

Route properties are flat scalars (see [routes](../../routes.md)), so a query cannot travel as one object. Each application route declares its own sort, filter and paging properties, and the grid maps them to and from a `GridQuery<TColumn>`.

## Public signatures

```csharp
// The application declares its columns as an enum. ASP.NET Core rejects an unknown value with a 400.
public enum ReleaseColumn { Name, Owner, Shipped }

public enum SortDirection { None, Ascending, Descending }

public sealed record GridSort<TColumn>(TColumn Column, SortDirection Direction) where TColumn : struct, Enum;

public sealed record GridPage(int Number = 1, int Size = 25, string? Cursor = null);

public sealed record GridQuery<TColumn> where TColumn : struct, Enum
{
    public GridSort<TColumn>? Sort { get; init; }
    public IReadOnlyDictionary<TColumn, string> Filters { get; init; }   // raw text, parsed by the application
    public GridPage Page { get; init; }

    public GridQuery<TColumn> WithSort(TColumn column);       // cycles ascending, descending, none; clears the page
    public GridQuery<TColumn> WithFilter(TColumn column, string? value);   // clears the page
    public GridQuery<TColumn> WithPageSize(int size);         // clears the page
    public GridQuery<TColumn> WithPage(int number);
    public GridQuery<TColumn> WithCursor(string cursor);
}

public sealed record GridColumn<T, TColumn>(TColumn Key, string Header, Func<T, Widget> Cell)
    : DataColumn<T>(Header, Cell) where TColumn : struct, Enum
{
    public bool Sortable { get; init; }
    public Func<T, IComparable?>? Sort { get; init; }          // used only by the local helper
}

public static Widget DataGrid<T, TColumn>(
    IReadOnlyList<T> rows,
    IReadOnlyList<GridColumn<T, TColumn>> columns,
    GridQuery<TColumn> query,
    Func<GridQuery<TColumn>, Route> link,                      // the application owns the URL shape
    Func<T, string> rowKey,                                    // required
    GridPaging paging,                                         // total known, unknown, or next cursor
    Widget? empty = null, Key? key = null) where TColumn : struct, Enum;

public static class GridLocal
{
    // Applies a query to an in-memory collection: sorts with GridColumn.Sort and pages by number.
    public static GridResult<T> Apply<T, TColumn>(IEnumerable<T> source, GridQuery<TColumn> query,
        IReadOnlyList<GridColumn<T, TColumn>> columns, Func<T, TColumn, string, bool>? filter = null);
}
```

`GridPaging` is one type with three constructors: `Total(int count)`, `Unknown(bool hasNext)` and `Cursor(string? next, string? previous)`.

## Rules

1. Any change to sort, filters or page size clears the page number and the cursor.
2. A cursor is opaque. The kit stores and returns it and never parses it.
3. `rowKey` is required. It is the identity for focus, selection and patches.
4. Selection holds the keys of rows on the current page only. A bulk action posts those keys, and the handler reauthorises each one. Selection across pages is out of scope for 1.0.
5. Filter values are raw text. The application parses and validates them, and an invalid value comes back as a form error on the filter control.
6. Local data and server data render through the same `DataGrid`. Only the way the application obtains `rows` differs.

## Consumer examples

Twelve local rows: the page calls `GridLocal.Apply(releases, query, columns)` and passes the result to `DataGrid`. Server page: the route handler runs its own query with `query.Sort`, `query.Filters` and `query.Page`, and passes one page of rows plus `GridPaging.Cursor(next, previous)`.

## Alternatives rejected

- **String column keys with an allow-list.** One route could serve many grids, but every grid would repeat the allow-list, and a typo would fail at runtime instead of at compile time.
- **A provider abstraction such as `IQueryable<T>`.** It couples the kit to a database and exposes provider expressions to the URL.
- **Selection across pages.** The handler would have to repeat the query to learn which rows "all" means, so it needs its own contract later.
- **A cached copy of the grid state in the kit.** It conflicts with the rule that Hyper keeps no copy of the page.

## Native AOT

Column keys are enum values and links are generated typed routes, so no reflection or runtime expression walking is involved. `GridLocal` takes delegates, never property names.

## Review

Record the reviewing pull request here when this decision is accepted.
