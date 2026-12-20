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
    public async Task MeasuredRowsUseTheEstimateOnlyForUnseenRows()
    {
        var list = List() with { VariableHeight = true };
        var html = Html(list.First(Total, Read));
        Assert.Contains("data-ui-virtual-sizing=\"measured\"", html);
        Assert.Contains("height:38400px", html);
        Assert.DoesNotContain("height:40px", html);
        var response = await Run(list.Next(100, 3, 7, Total, Read));
        Assert.Contains("vc-measured-", response);
        Assert.DoesNotContain("height:40px", response);
    }

    [Fact]
    public void TheSpacersGiveTheListItsFullHeight()
    {
        var html = Html(List().First(Total, Read));
        Assert.Matches("data-vbottom[^>]*style=\"[^\"]*height:38400px|style=\"[^\"]*height:38400px[^\"]*\"[^>]*data-vbottom", html);
    }

    [Fact]
    public async Task ResponsesTargetOnlyTheRequestedVersionAndRequest()
    {
        var reads = new List<(int, int)>();
        var patch = List().Next(980, 128, 17, Total, (o, c) => { reads.Add((o, c)); return Read(o, c); }, "a");
        var sse = await Run(patch);
        Assert.Equal([(980, 20)], reads);
        Assert.Equal(Enumerable.Range(980, 20), Indexes(sse));
        Assert.Contains($"vc-{Digest("a")}-request-17", sse);
        Assert.DoesNotContain($"vc-{Digest("b")}-request-17", sse);
        Assert.DoesNotContain("id=\"vc\"", sse);
        Assert.DoesNotContain("data-vtop", sse);
    }

    [Theory]
    [InlineData(-1, 2, 1)]
    [InlineData(1000, 2, 1)]
    [InlineData(0, 0, 1)]
    [InlineData(0, 129, 1)]
    [InlineData(0, int.MaxValue, 1)]
    [InlineData(0, 1, 0)]
    public void InvalidRequestsNeverReadTheSource(int first, int count, int request) =>
        Assert.True(List().Next(first, count, request, Total, (_, _) => throw new InvalidOperationException()).IsEmpty);

    [Fact]
    public void AnEmptyListNeverReadsTheSource() =>
        Assert.Empty(Indexes(Html(List().First(0, (_, _) => throw new InvalidOperationException()))));

    [Fact]
    public void AShortReadRequiresARefresh() =>
        Assert.Throws<InvalidOperationException>(() => List().Next(0, 5, 1, Total, (_, _) => [1]));

    [Fact]
    public void InvalidWindowSizesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => (List() with { Overscan = -1 }).First(Total, Read));
        Assert.Throws<ArgumentOutOfRangeException>(() => (List() with { InitialCount = 0 }).First(Total, Read));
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
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(version)), 0, 12).ToLowerInvariant();
}
