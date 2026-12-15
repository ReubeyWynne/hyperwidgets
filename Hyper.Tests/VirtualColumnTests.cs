using System.Text;
using System.Text.RegularExpressions;
using Hyper.UI;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>The rows that a virtual column sends: the first window, and the rows that a request lacks.</summary>
public sealed class VirtualColumnTests
{
    private const int Total = 1000;

    private static VirtualColumn<int> List(string key = "vc") =>
        new(key, n => Text($"Row {n}"), 40, new TestRoute("GET", "/range?q=a"));

    private static IReadOnlyList<int> Read(int offset, int count) => [.. Enumerable.Range(offset, Math.Min(count, Total - offset))];

    private static string Html(Widget tree)
    {
        var shared = PageRenderer.Render(tree, Hosts.Context(Hosts.Templates));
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

    private static int[] Indexes(string text) =>
        [.. Regex.Matches(text, "data-vi=\"(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value))];

    [Fact]
    public void TheFirstRenderMountsOnlyTheInitialWindow()
    {
        var reads = new List<(int, int)>();
        var html = Html(List().First(Total, (o, c) => { reads.Add((o, c)); return Read(o, c); }));
        Assert.Equal(Enumerable.Range(0, 40), Indexes(html));
        Assert.Equal([(0, 40)], reads);
        Assert.Contains("data-ui-virtual-total=\"1000\"", html);
        Assert.Contains("data-ui-virtual-url=\"/range?q=a\"", html);
        Assert.Contains("aria-setsize=\"1000\"", html);
        Assert.Contains("aria-posinset=\"1\"", html);
        Assert.Contains("data-vtop", html);
        Assert.Contains("data-vbottom", html);
    }

    [Fact]
    public void TheSpacersGiveTheListItsFullHeight()
    {
        var html = Html(List().First(Total, Read));
        Assert.Matches("data-vbottom[^>]*style=\"[^\"]*height:38400px|style=\"[^\"]*height:38400px[^\"]*\"[^>]*data-vbottom", html);
    }

    [Fact]
    public async Task ARequestBelowTheHeldRowsSendsOnlyTheNewOnes()
    {
        var reads = new List<(int, int)>();
        var sse = await Run(List().Next(first: 10, count: 60, from: 0, have: 40, Total, (o, c) => { reads.Add((o, c)); return Read(o, c); }));
        Assert.Equal(Enumerable.Range(40, 30), Indexes(sse));
        Assert.Equal([(40, 30)], reads);
        Assert.Contains($"vc-{Digest("")}-r39", sse);
    }

    [Fact]
    public async Task ARequestAboveTheHeldRowsSendsOnlyTheNewOnesAfterTheTopSpacer()
    {
        var sse = await Run(List().Next(first: 80, count: 40, from: 100, have: 40, Total, Read));
        Assert.Equal(Enumerable.Range(80, 20), Indexes(sse));
        Assert.Contains($"vc-{Digest("")}-top", sse);
    }

    [Fact]
    public async Task ARequestOnBothSidesSendsBothSets()
    {
        var sse = await Run(List().Next(first: 90, count: 100, from: 100, have: 40, Total, Read));
        Assert.Equal(Enumerable.Range(90, 10).Concat(Enumerable.Range(140, 50)).Order(), Indexes(sse).Order());
    }

    [Fact]
    public async Task ARequestForRowsThatAreAlreadyHeldSendsNothing()
    {
        Assert.True(List().Next(first: 110, count: 20, from: 100, have: 40, Total, Read).IsEmpty);
        Assert.Equal("", await Run(Patch.None));
    }

    [Theory]
    [InlineData(500, 60, 0, 40)]
    [InlineData(500, 60, 0, 0)]
    [InlineData(0, 60, 500, 40)]
    public async Task ARequestThatDoesNotTouchTheHeldRowsGetsTheWholeWindow(int first, int count, int from, int have)
    {
        var sse = await Run(List().Next(first, count, from, have, Total, Read));
        Assert.Equal(Enumerable.Range(first, count), Indexes(sse));
        Assert.Contains("data-vtop", sse);
        Assert.Contains("data-ui-virtual", sse);
    }

    [Fact]
    public async Task TheLastRowsAreClampedToTheTotal()
    {
        var sse = await Run(List().Next(first: 980, count: 100, from: 0, have: 40, Total, Read));
        Assert.Equal(Enumerable.Range(980, 20), Indexes(sse));
    }

    [Fact]
    public void ADifferentVersionGivesTheRowsOtherKeys()
    {
        var a = Html(List().First(Total, Read, "a"));
        var b = Html(List().First(Total, Read, "b"));
        Assert.Contains($"vc-{Digest("a")}-r0", a);
        Assert.DoesNotContain($"vc-{Digest("a")}-r0", b);
    }

    [Fact]
    public void ARouteThatIsNotGetIsRejected() =>
        Assert.Throws<ArgumentException>(() => (List() with { Load = new TestRoute("POST", "/x") }).First(Total, Read));

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a\"b")]
    public void AKeyThatCouldBreakTheMarkupIsRejected(string key) =>
        Assert.Throws<ArgumentException>(() => List(key).First(Total, Read));

    private static string Digest(string version) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(version)), 0, 4).ToLowerInvariant();
}
