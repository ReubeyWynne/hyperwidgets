namespace Hyper.Nodes;

/// <summary>
/// An unstyled native table. The header cells are <c>th scope="col"</c> in a <c>thead</c>, and the rows sit in a
/// <c>tbody</c>, so a keyed row patches without touching the header.
/// </summary>
internal sealed record RawTable(IReadOnlyList<Widget?> Headers, IReadOnlyList<IReadOnlyList<Widget?>> Rows) : Widget
{
    public IReadOnlyList<string?>? RowKeys { get; init; }

    public string? Caption { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (Headers.Count == 0) throw ctx.Error("RawTable needs at least one column.");
        if (RowKeys is not null && RowKeys.Count != Rows.Count)
            throw ctx.Error($"RawTable has {Rows.Count} rows but {RowKeys.Count} row keys.");

        var table = ctx.Element(SemanticTag.Table.Tag, Key, (false, false));
        table.Open();

        var parts = ctx.Child(new LayoutContext { Parent = ParentKind.Grid, BoundedWidth = false, BoundedHeight = false });
        var content = ctx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });

        if (Caption is not null)
        {
            var caption = parts.Element("caption", null, (false, false));
            caption.Open();
            RenderChild(new Text { Value = Caption }, content);
            caption.Close();
        }

        var head = parts.Element(SemanticTag.TableHead.Tag, null, (false, false));
        head.Open();
        var headRow = parts.Element(SemanticTag.TableRow.Tag, null, (false, false));
        headRow.Open();
        foreach (var header in Headers)
        {
            var cell = parts.Element(SemanticTag.TableHeaderCell.Tag, null, (false, false)).Attr("scope", "col");
            cell.Open();
            if (header is not null) RenderChild(header, content);
            cell.Close();
        }
        headRow.Close();
        head.Close();

        var body = parts.Element(SemanticTag.TableBody.Tag, null, (false, false));
        body.Open();
        for (var i = 0; i < Rows.Count; i++)
        {
            var cells = Rows[i];
            if (cells.Count != Headers.Count)
                throw ctx.Error($"RawTable row {i} has {cells.Count} cells but the table has {Headers.Count} columns.");
            var row = parts.Element(SemanticTag.TableRow.Tag, RowKeys?[i], (false, false));
            row.Open();
            foreach (var cellContent in cells)
            {
                var cell = parts.Element(SemanticTag.TableCell.Tag, null, (false, false));
                cell.Open();
                if (cellContent is not null) RenderChild(cellContent, content);
                cell.Close();
            }
            row.Close();
        }
        body.Close();
        table.Close();
    }
}
