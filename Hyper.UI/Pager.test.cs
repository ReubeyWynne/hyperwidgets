using System.Text;
using Hyper.UI;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class PagerTests
{
    private enum Col { Name }

    private sealed record StubRoute(string Url) : IRoute
    {
        public string Method => "GET";
    }

    private static string Html(Widget widget)
    {
        var result = PageRenderer.Render(widget, Hosts.Context(Hosts.For(false)));
        try
        {
            return Encoding.UTF8.GetString(result.Out.Written);
        }
        finally
        {
            result.Out.Dispose();
        }
    }

    [Fact]
    public void TotalModeRendersFirstMiddleLastAndEllipsisWindow()
    {
        var first = Html(Kit.Pager(new GridPage(1, 2), GridPaging.Total(6), p => new StubRoute($"/p/{p.Number}/{p.Size}"), key: "pg"));
        Assert.Contains("data-hw=\"pager\"", first);
        Assert.Contains("Page 1 of 3 (6 items)", first);
        Assert.Contains("aria-disabled=\"true\" aria-label=\"Previous page\"", first);
        Assert.Contains("href=\"/p/2/2\"", first);
        Assert.Contains("aria-current=\"page\"", first);

        var last = Html(Kit.Pager(new GridPage(3, 2), GridPaging.Total(6), p => new StubRoute($"/p/{p.Number}/{p.Size}")));
        Assert.Contains("Page 3 of 3 (6 items)", last);
        Assert.Contains("href=\"/p/2/2\"", last);
        Assert.Contains("aria-disabled=\"true\" aria-label=\"Next page\"", last);

        var large = Html(Kit.Pager(new GridPage(12, 10), GridPaging.Total(250), p => new StubRoute($"/p/{p.Number}")));
        Assert.Contains("Page 12 of 25 (250 items)", large);
        Assert.Contains("...", large);
        Assert.Contains("href=\"/p/1\"", large);
        Assert.Contains("href=\"/p/11\"", large);
        Assert.Contains("href=\"/p/13\"", large);
        Assert.Contains("href=\"/p/25\"", large);
    }

    [Fact]
    public void UnknownTotalModeOmitsTotalAndDisablesBoundaries()
    {
        var first = Html(Kit.Pager(new GridPage(1, 10), GridPaging.Unknown(hasNext: true), p => new StubRoute($"/u/{p.Number}")));
        Assert.Contains("Page 1", first);
        Assert.DoesNotContain(" of ", first);
        Assert.Contains("aria-disabled=\"true\" aria-label=\"Previous page\"", first);
        Assert.Contains("href=\"/u/2\"", first);

        var last = Html(Kit.Pager(new GridPage(4, 10), GridPaging.Unknown(hasNext: false), p => new StubRoute($"/u/{p.Number}")));
        Assert.Contains("Page 4", last);
        Assert.DoesNotContain(" of ", last);
        Assert.Contains("href=\"/u/3\"", last);
        Assert.Contains("aria-disabled=\"true\" aria-label=\"Next page\"", last);
    }

    [Fact]
    public void CursorModePreservesOpaqueTokensVerbatim()
    {
        var first = Html(Kit.Pager(new GridPage(1, 20), GridPaging.Cursor("tok:2/a+b", null),
            p => new StubRoute($"/c?cursor={Uri.EscapeDataString(p.Cursor ?? "")}")));
        Assert.Contains("aria-disabled=\"true\" aria-label=\"Previous page\"", first);
        Assert.Contains(Uri.EscapeDataString("tok:2/a+b"), first);

        var middle = Html(Kit.Pager(new GridPage(1, 20, "tok:2/a+b"), GridPaging.Cursor("tok:3/c", "tok:1/z"),
            p => new StubRoute($"/c?cursor={p.Cursor}")));
        Assert.Contains("href=\"/c?cursor=tok:1/z\"", middle);
        Assert.Contains("href=\"/c?cursor=tok:3/c\"", middle);

        var last = Html(Kit.Pager(new GridPage(1, 20, "tok:3/c"), GridPaging.Cursor(null, "tok:2/a+b"),
            p => new StubRoute($"/c?cursor={p.Cursor}")));
        Assert.Contains("href=\"/c?cursor=tok:2/a+b\"", last);
        Assert.Contains("aria-disabled=\"true\" aria-label=\"Next page\"", last);
    }

    [Fact]
    public void QueryOverloadResetsPageAndCursorOnSizeChangeWhileKeepingSortAndFilters()
    {
        var query = new GridQuery<Col>()
            .WithSort(Col.Name)
            .WithFilter(Col.Name, "alpha")
            .WithCursor("opaque-cur")
            .WithPage(3);

        var html = Html(Kit.Pager(query, GridPaging.Total(100), q =>
            new StubRoute($"/g?s={q.Sort?.Direction}&f={q.Filters[Col.Name]}&p={q.Page.Number}&sz={q.Page.Size}&c={q.Page.Cursor}"),
            pageSizes: [25, 50]));

        Assert.Contains("data-hw-part=\"pager-sizes\"", html);
        Assert.Contains("href=\"/g?s=Ascending&amp;f=alpha&amp;p=1&amp;sz=50&amp;c=\"", html);
    }

    [Fact]
    public void DataGridShowsPagerOnlyWhenMultiplePagesOrNonTotal()
    {
        var cols = new[] { new GridColumn<string, Col>(Col.Name, new DataColumn<string>("Name", s => Text(s))) };
        var single = Html(Kit.DataGrid(["a", "b"], cols, new GridQuery<Col>(), _ => new StubRoute("/g"), s => s, GridPaging.Total(2)));
        Assert.DoesNotContain("data-hw=\"pager\"", single);

        var multi = Html(Kit.DataGrid(["a"], cols, new GridQuery<Col>().WithPageSize(1), _ => new StubRoute("/g"), s => s, GridPaging.Total(2)));
        Assert.Contains("data-hw=\"pager\"", multi);
        Assert.Contains("Page 1 of 2 (2 items)", multi);
    }

    [Fact]
    public void PagerValidatesArguments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Kit.Pager(new GridPage(0, 10), GridPaging.Total(10), _ => new StubRoute("/")));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Kit.Pager(new GridPage(1, 0), GridPaging.Total(10), _ => new StubRoute("/")));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Kit.Pager(new GridPage(1, 10), GridPaging.Total(10), _ => new StubRoute("/"), pageSizes: [0]));
    }

    [Fact]
    public void LargeTotalsAndUnknownPageBoundariesDoNotOverflow()
    {
        static IRoute LinkTo(GridPage page) => new StubRoute($"/p/{page.Number}");
        var total = Html(Kit.Pager(new GridPage(1, 2), GridPaging.Total(int.MaxValue), LinkTo));
        Assert.Contains("Page 1 of 1073741824", total);
        var last = Html(Kit.Pager(new GridPage(int.MaxValue, 1), GridPaging.Unknown(true), LinkTo));
        Assert.DoesNotContain("/p/-", last);
    }
}
