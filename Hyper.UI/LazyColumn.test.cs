using System.Text;
using Hyper.UI;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>The batches of a lazy column: how much of a source they read, the elements they render and the patch that answers a request.</summary>
public sealed class LazyColumnTests
{
    private static LazyColumn<int> List(string key = "feed") =>
        new(key, n => Text($"Row {n}", key: $"row-{n}"), cursor => new TestRoute("GET", "/more?cursor=" + cursor));

    private static string Html(Widget tree)
    {
        var http = Hosts.Context(Hosts.Templates);
        var shared = PageRenderer.Render(tree, http);
        try { return Encoding.UTF8.GetString(shared.Out.Written); }
        finally { shared.Out.Dispose(); }
    }

    private static async Task<string> Run(Patch patch)
    {
        var http = Hosts.Context(Hosts.Templates);
        http.Request.Method = "GET";
        http.Request.Headers["Datastar-Request"] = "true";
        var body = new MemoryStream();
        http.Response.Body = body;
        await patch.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    private sealed class Counted(int total) : IEnumerable<int>
    {
        public int Produced;
        public IEnumerator<int> GetEnumerator()
        {
            for (var i = 0; i < total; i++) { Produced++; yield return i; }
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void AnOffsetBatchReadsOnlyOneItemBeyondItself()
    {
        var source = new Counted(1_000_000);
        var batch = LazyBatch.Offset(source, 0, 20);
        Assert.Equal(Enumerable.Range(0, 20), batch.Items);
        Assert.Equal("20", batch.Cursor);
        Assert.Equal(21, source.Produced);
    }

    [Fact]
    public void ALaterOffsetBatchStartsAtItsCursor()
    {
        var batch = LazyBatch.Offset(Enumerable.Range(0, 100).ToList(), 40, 20);
        Assert.Equal(Enumerable.Range(40, 20), batch.Items);
        Assert.Equal("60", batch.Cursor);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(20, 20)]
    public void AShortOrExactSourceHasNoCursor(int total, int expected)
    {
        foreach (IEnumerable<int> source in new IEnumerable<int>[] { new Counted(total), Enumerable.Range(0, total).ToList() })
        {
            var batch = LazyBatch.Offset(source, 0, 20);
            Assert.Equal(expected, batch.Items.Count);
            Assert.Null(batch.Cursor);
        }
    }

    [Fact]
    public void ALastBatchPastTheEndIsEmpty()
    {
        var batch = LazyBatch.Offset(Enumerable.Range(0, 30).ToList(), 40, 20);
        Assert.Empty(batch.Items);
        Assert.Null(batch.Cursor);
    }

    [Fact]
    public void TheFirstRenderHasTheRowsAndOneButtonThatRequestsTheCursor()
    {
        var html = Html(List().First(LazyBatch.Offset(Enumerable.Range(0, 100).ToList(), 0, 3), "q"));
        Assert.Contains("id=\"feed\"", html);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(html, "id=\"row-").Count);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "id=\"feed-more-"));
        Assert.Contains("data-on-intersect=\"@get(&quot;/more?cursor=3&quot;, {filterSignals: {include: /(?!)/}})\"", html.Replace("\"@get(\\u0022", "\"@get(&quot;"));
    }

    [Fact]
    public void ALastBatchHasNoButton()
    {
        var html = Html(List().First(LazyBatch.Offset(Enumerable.Range(0, 3).ToList(), 0, 20)));
        Assert.DoesNotContain("feed-more-", html);
        Assert.DoesNotContain("data-on-intersect", html);
    }

    [Fact]
    public void AnEmptySourceShowsTheEmptyWidget()
    {
        var html = Html((List() with { Empty = Text("Nothing here", key: "none") }).First(LazyBatch.Offset(Array.Empty<int>(), 0, 20)));
        Assert.Contains("Nothing here", html);
        Assert.DoesNotContain("feed-more-", html);
    }

    [Fact]
    public async Task TheNextBatchReplacesTheSlotOfItsCursorOnly()
    {
        var sse = await Run(List().Next("20", LazyBatch.Offset(Enumerable.Range(0, 100).ToList(), 20, 20), "q"));
        Assert.Contains($"id=\"feed-slot-{SlotDigest("q", "20")}\"", sse);
        Assert.Contains("id=\"row-20\"", sse);
        Assert.Contains("id=\"row-39\"", sse);
        Assert.Contains($"id=\"feed-slot-{SlotDigest("q", "40")}\"", sse);
        Assert.DoesNotContain("id=\"feed\"", sse);
    }

    [Fact]
    public async Task TheLastBatchLeavesNoButton()
    {
        var sse = await Run(List().Next("40", LazyBatch.Offset(Enumerable.Range(0, 50).ToList(), 40, 20), "q"));
        Assert.Contains("id=\"row-49\"", sse);
        Assert.DoesNotContain("id=\"feed-more-", sse);
    }

    [Fact]
    public async Task TheNextPatchRestoresFocusOnlyForTheButtonThatWasPressed()
    {
        var sse = await Run(List().Next("20", LazyBatch.Offset(Enumerable.Range(0, 100).ToList(), 20, 20), "q"));
        Assert.Contains($"$_lazyFocus === &quot;feed-more-{SlotDigest("q", "20")}&quot;", sse);
        Assert.Contains($"getElementById(&quot;feed-more-{SlotDigest("q", "40")}&quot;)", sse);
    }

    [Fact]
    public async Task AfterTheLastBatchFocusGoesToTheList()
    {
        var sse = await Run(List().Next("40", LazyBatch.Offset(Enumerable.Range(0, 50).ToList(), 40, 20)));
        Assert.Contains("getElementById(&quot;feed&quot;)", sse);
    }

    [Fact]
    public void ADifferentVersionGivesTheButtonAnotherKey()
    {
        var batch = LazyBatch.Offset(Enumerable.Range(0, 100).ToList(), 0, 20);
        Assert.NotEqual(Html(List().First(batch, "a")), Html(List().First(batch, "b")));
        Assert.Contains($"feed-more-{SlotDigest("a", "20")}", Html(List().First(batch, "a")));
        Assert.NotEqual(SlotDigest("a", "20"), SlotDigest("b", "20"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a\"b")]
    [InlineData("a$b")]
    public void AKeyThatCouldBreakTheScriptIsRejected(string key) =>
        Assert.Throws<ArgumentException>(() => List(key).First(LazyBatch.Offset(Enumerable.Range(0, 100).ToList(), 0, 20)));

    // The key digest is part of the contract that a stale response relies on: the same query and cursor, the same key.
    private static string SlotDigest(string version, string cursor) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(version + "\0" + cursor)), 0, 6).ToLowerInvariant();
}
