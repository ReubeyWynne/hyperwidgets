using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>
/// Live parts that build their own widgets: after the first update, a change renders the regions and rows that it
/// touches, in the layout that they had in the page, and sends only the rows and signals that changed.
/// </summary>
public sealed class LiveRegionTests
{
    private sealed record Item(string Id, string Text);

    private sealed record ItemRow(Item Item) : Component
    {
        public override string? Key => Item.Id;

        protected override Widget Build(BuildContext context) => Text(Item.Text);
    }

    private sealed record Heading(string Title) : Component
    {
        public override string? Key => "title";

        // The heading fills the width of the column and the height that Expanded gives it, so its CSS depends on its place.
        protected override Widget Build(BuildContext context) => Container(child: Text(Title)).Class("heading");
    }

    private sealed record BoardPage(string Heading, IReadOnlyList<Item> Items) : Page
    {
        public override string Title => "Board";

        protected override Widget Build(BuildContext context) =>
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                Expanded(new Heading(Heading)),
                List(),
            ]);

        private Widget List() => Column(key: "list", children: [.. Items.Select(i => new ItemRow(i))]).Class("rows");

        public override LiveParts Live => new(
            [LiveParts.Region("title", () => new Heading(Heading))],
            LiveList.Of("list", List, Items, i => i.Id, i => new ItemRow(i)));
    }

    private static BoardPage Make(string heading, params (string Id, string Text)[] items) =>
        new(heading, [.. items.Select(i => new Item(i.Id, i.Text))]);

    private static async Task<(string Sse, PatchStreamStats Stats, List<int> Counts)> Stream(params BoardPage[] pages)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers["Datastar-Request"] = "true";
        var body = new MemoryStream();
        http.Response.Body = body;
        PatchStreamStats? stats = null;
        var counts = new List<int>();
        await Patch.Stream(async (stream, ct) =>
        {
            stats = stream.Stats;
            foreach (var page in pages) counts.Add(await stream.Update(page, Changes.All, page.Live!));
        }).ExecuteAsync(http);
        return (Encoding.UTF8.GetString(body.ToArray()), stats!, counts);
    }

    /// <summary>The SSE events, each as its data lines without the "data: " prefix.</summary>
    private static List<string> Events(string sse) =>
        [.. sse.Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(e => string.Join("\n", e.Split('\n').Where(l => l.StartsWith("data: ")).Select(l => l["data: ".Length..])))];

    private static async Task<string> Fragment(BoardPage page, string key)
    {
        var http = new DefaultHttpContext();
        var fragments = await PageRenderer.FragmentsAsync(page, http, [key]);
        return Encoding.UTF8.GetString(fragments[0].Html);
    }

    [Fact]
    public async Task ARegionRendersAloneWithTheHtmlThatItHasInThePage()
    {
        var first = Make("One", ("a", "A"));
        var second = Make("Two", ("a", "A"));
        var (sse, stats, _) = await Stream(first, second);
        var events = Events(sse);

        Assert.Equal(1, stats.PageRenders);
        Assert.Equal("elements " + await Fragment(second, "title"), events[^1]);
        // The heading sits in an Expanded inside a stretched column, so its classes show that the layout carried over.
        Assert.Contains("hw-f1", events[^1]);
    }

    [Fact]
    public async Task AChangeToOneRowRendersAndSendsThatRowAlone()
    {
        var (sse, stats, counts) = await Stream(
            Make("T", ("a", "A"), ("b", "B"), ("c", "C")),
            Make("T", ("a", "A"), ("b", "B, changed"), ("c", "C")),
            Make("T", ("a", "A"), ("b", "B, changed"), ("c", "C")));
        var events = Events(sse);

        Assert.Equal([2, 1, 0], counts);
        Assert.Equal(1, stats.PageRenders);
        // The second update renders row b only: the heading and rows a and c equal the last ones. The third renders nothing.
        Assert.Equal(1, stats.RegionRenders);
        Assert.Equal(2, stats.Skipped);
        Assert.Equal("elements <span id=\"b\" class=\"w hw-t\">B, changed</span>", events[^1]);
    }

    [Fact]
    public async Task ANewOrderMovesOnlyTheRowsThatChangedPlace()
    {
        var (sse, stats, _) = await Stream(
            Make("T", ("a", "A"), ("b", "B"), ("c", "C"), ("d", "D"), ("e", "E")),
            Make("T", ("a", "A"), ("c", "C"), ("d", "D"), ("b", "B"), ("e", "E")));
        var events = Events(sse);

        // Row b moves from second to fourth: it is removed and inserted after row d. The other rows stay where they are.
        Assert.Equal(["selector #b\nmode remove", "selector #d\nmode after\nelements <span id=\"b\" class=\"w hw-t\">B</span>"], events[^2..]);
        Assert.Equal(1, stats.PageRenders);
    }

    [Fact]
    public void TheMovesAreTheRowsOutsideTheLongestRunInOrder()
    {
        Assert.Empty(PatchStream.Moves(["a", "b", "c"], ["a", "b", "c"]));
        Assert.Equal(["c"], PatchStream.Moves(["a", "b", "c"], ["c", "a", "b"]));
        Assert.Equal(["x"], PatchStream.Moves(["x", "a", "b"], ["a", "b", "y", "x"]));
        Assert.Equal(2, PatchStream.Moves(["a", "b", "c"], ["c", "b", "a"]).Count);
    }

    [Fact]
    public async Task ALiveSignalsGroupSendsOnlyTheEntriesThatChanged()
    {
        var http = new DefaultHttpContext();
        var body = new MemoryStream();
        http.Response.Body = body;
        var page = Make("T");
        LiveParts Parts(Dictionary<string, string> values) => new(Array.Empty<LiveRegion>()) { Signals = [new LiveSignals("_home", values)] };
        await Patch.Stream(async (stream, ct) =>
        {
            await stream.Update(page, Changes.All, Parts(new() { ["t1"] = "1k", ["t2"] = "2k" }));
            await stream.Update(page, Changes.All, Parts(new() { ["t1"] = "1k", ["t2"] = "3k" }));
            await stream.Update(page, Changes.All, Parts(new() { ["t1"] = "1k" }));
            await stream.Update(page, Changes.All, Parts(new() { ["t1"] = "1k" }));
        }).ExecuteAsync(http);
        var events = Events(Encoding.UTF8.GetString(body.ToArray()));

        Assert.Equal([
            "signals {\"_home\":{\"t1\":\"1k\",\"t2\":\"2k\"}}",
            "signals {\"_home\":{\"t2\":\"3k\"}}",
            "signals {\"_home\":{\"t2\":null}}",
        ], events);
    }

    [Fact]
    public async Task APartThatBuildsAWidgetWithAnotherKeyFails()
    {
        var page = Make("T");
        var parts = new LiveParts([LiveParts.Region("title", () => Text("x", key: "other"))]);
        var http = new DefaultHttpContext();
        http.Response.Body = new MemoryStream();
        Exception? error = null;
        await Patch.Stream(async (stream, ct) =>
        {
            await stream.Update(page, Changes.All, parts);
            error = await Record.ExceptionAsync(() => stream.Update(page, Changes.All, parts));
        }).ExecuteAsync(http);
        Assert.Contains("built a widget with the key 'other'", error?.Message);
    }
}
