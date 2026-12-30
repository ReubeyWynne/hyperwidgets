namespace Hyper.UI.Nodes;

/// <summary>
/// The rows and columns of <see cref="Kit.DataList{T}"/>. The list is a native <c>table</c> that CSS turns into a grid,
/// and each row is a subgrid of it, so every cell lines up with its header. The row groups use <c>display: contents</c>,
/// and every element also carries its ARIA role, because browsers can drop the table semantics of a table whose
/// display isn't a table value. The wrapper is a size container, so the narrow form depends on the space
/// that the list gets, not on the viewport.
/// </summary>
internal sealed record DataList<T>(IReadOnlyList<T> Rows, IReadOnlyList<DataColumn<T>> Columns) : Widget
{
    public Func<T, string>? RowKey { get; init; }

    /// <summary>What to show when there are no rows.</summary>
    public Widget? Empty { get; init; }

    /// <summary>
    /// Makes the list a scroll region of this height, with the header row pinned to its top edge. A list that is wider
    /// than its container scrolls sideways in the same region, and a sticky column stays at the start edge.
    /// </summary>
    public Length? MaxHeight { get; init; }

    internal IReadOnlyList<Widget?>? HeaderCells { get; init; }

    internal IReadOnlyList<string?>? HeaderSort { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth)
            throw ctx.Error("DataList has an unbounded width. Inside a Row, wrap it in Expanded.");
        if (Columns.Count == 0) throw ctx.Error("DataList needs at least one column.");

        var fill = ctx.Layout.Fill(Expands(ctx));
        var wrap = ctx.Element("div", Key, fill).Class("ui-dl-wrap").Class("hw-cq");
        if (MaxHeight is { } maxHeight) wrap.Class("ui-dl-scroll").Style("max-height", maxHeight.Css);
        wrap.Open();

        var inner = ctx.Child(ctx.Layout.SingleChild(fill));
        if (Rows.Count == 0 && Empty is not null)
        {
            RenderChild(Empty, inner);
            wrap.Close();
            return;
        }

        var table = inner.Element("table", null, (true, false)).Class("ui-dl").Attr("role", "table")
            .Style("--ui-dl-cols", string.Join(' ', Columns.Select(c => c.Width.Css)));
        table.Open();

        var rowContext = ctx.Child(new LayoutContext { Parent = ParentKind.Grid, BoundedWidth = true, TightWidth = true, BoundedHeight = false });
        var cellContext = ctx.Child(new LayoutContext { Parent = ParentKind.Grid, BoundedWidth = true, BoundedHeight = false });
        var contentContext = ctx.Child(new LayoutContext { BoundedWidth = true, BoundedHeight = false });

        var thead = rowContext.Element("thead", null, (false, false)).Class("ui-dl-group").Attr("role", "rowgroup");
        thead.Open();
        var head = rowContext.Element("tr", null, (true, false)).Class("ui-dl-row").Class("ui-dl-head").Attr("role", "row");
        head.Open();
        for (var i = 0; i < Columns.Count; i++)
        {
            var column = Columns[i];
            var cell = cellContext.Element("th", null, (false, false)).Class("ui-dl-cell")
                .Attr("scope", "col").Attr("role", "columnheader");
            if (column.AlignEnd) cell.Class("ui-end");
            if (column.Sticky) cell.Class("ui-sticky");
            if (HeaderSort is { } sorts && i < sorts.Count && sorts[i] is { } sortAttr)
                cell.Attr("aria-sort", sortAttr);
            cell.Open();
            var header = HeaderCells is { } headers && i < headers.Count && headers[i] is { } custom
                ? custom
                : Kit.Label(column.Header);
            RenderChild(header, contentContext);
            cell.Close();
        }
        head.Close();
        thead.Close();

        var tbody = rowContext.Element("tbody", null, (false, false)).Class("ui-dl-group").Attr("role", "rowgroup");
        tbody.Open();
        foreach (var item in Rows)
        {
            var row = rowContext.Element("tr", RowKey?.Invoke(item), (true, false)).Class("ui-dl-row").Attr("role", "row");
            row.Open();
            foreach (var column in Columns)
            {
                var cell = cellContext.Element("td", null, (false, false)).Class("ui-dl-cell")
                    .Attr("role", "cell").Attr("data-label", column.Header);
                if (column.AlignEnd) cell.Class("ui-end");
                if (column.Sticky) cell.Class("ui-sticky");
                cell.Open();
                RenderChild(column.Cell(item), contentContext);
                cell.Close();
            }
            row.Close();
        }
        tbody.Close();

        table.Close();
        wrap.Close();
    }
}
