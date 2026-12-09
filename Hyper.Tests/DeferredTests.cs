using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Hyper.UI;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Deferred sections: streaming, assembling, patches and failures.</summary>
public sealed partial class DeferredTests
{
    private sealed record TestPage(Func<Widget> Body, bool Stream = true) : Page
    {
        public override string Title => "Test";
        public override bool? StreamSections => Stream;
        protected override Widget Scaffold() => Body();
    }

    private static Widget Slow(string key, int delay, string text, Action? loaded = null) =>
        Deferred(key, async ct =>
        {
            await Task.Delay(delay, ct);
            loaded?.Invoke();
            return Text(text);
        }, Text("…"));

    private static async Task<string> Load(IResult page)
    {
        var http = new DefaultHttpContext();
        var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    private static string App(string document)
    {
        var start = document.IndexOf("<div id=\"app\"", StringComparison.Ordinal);
        var end = Fill(document).LastIndexOf("</div>", StringComparison.Ordinal);
        return Fill(document)[start..(end + "</div>".Length)];
    }

    /// <summary>Does what the browser does with the streamed templates: moves each one into its placeholder.</summary>
    private static string Fill(string document)
    {
        while (FillPattern().Match(document) is { Success: true } m)
        {
            document = document.Remove(m.Index, m.Length);
            var key = m.Groups["key"].Value;
            var (start, end) = Element(document, key);
            document = document[..start] + m.Groups["content"].Value + document[end..];
        }
        return document;
    }

    /// <summary>The start and end of the element with an id. Widget output nests its tags properly.</summary>
    private static (int Start, int End) Element(string html, string id)
    {
        var at = html.IndexOf($"id=\"{id}\"", StringComparison.Ordinal);
        var start = html.LastIndexOf('<', at);
        var tag = Regex.Match(html[(start + 1)..], "^[a-z]+").Value;
        var depth = 0;
        for (var i = start; i < html.Length; i++)
        {
            if (string.CompareOrdinal(html, i, $"<{tag}", 0, tag.Length + 1) == 0 && !char.IsLetter(html[i + tag.Length + 1])) depth++;
            else if (string.CompareOrdinal(html, i, $"</{tag}>", 0, tag.Length + 3) == 0 && --depth == 0) return (start, i + tag.Length + 3);
        }
        throw new InvalidOperationException($"The element '{id}' isn't closed.");
    }

    [GeneratedRegex("""\n<template>(?<content>.*?)</template><script>hyperFill\("(?<key>[^"]+)"\)</script>""", RegexOptions.Singleline)]
    private static partial Regex FillPattern();

    private static Widget TwoSections() => Column(children: [
        Text("Shell"),
        Slow("slow", 80, "Slow content"),
        Slow("fast", 1, "Fast content"),
    ]);

    private sealed record RefreshRoute : IRoute
    {
        public string Method => "GET";
        public string Url => "/lists/_regions/items";
    }

    [Fact]
    public async Task APageRegionFlushesItsScaffoldWhileItsDataReadIsPending()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource<Widget>(TaskCreationOptions.RunContinuationsAsynchronously);
        var region = new PageRegion("items", new RefreshRoute(), ct =>
        {
            started.SetResult();
            return ready.Task.WaitAsync(ct);
        });

        var http = new DefaultHttpContext { RequestAborted = TestContext.Current.CancellationToken };
        using var body = new MemoryStream();
        http.Response.Body = body;
        var page = new TestPage(() => Column(children: [Text("Scaffold"), region.Mount(Text("Waiting for data"))]));
        var response = page.ExecuteAsync(http);

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), http.RequestAborted);
            var scaffold = Encoding.UTF8.GetString(body.ToArray());
            Assert.Contains("Scaffold", scaffold);
            Assert.Contains("Waiting for data", scaffold);
            Assert.DoesNotContain("Loaded row", scaffold);
        }
        finally
        {
            ready.SetResult(Text("Loaded row"));
            await response;
        }

        var complete = Encoding.UTF8.GetString(body.ToArray());
        Assert.Contains("Loaded row", complete);
        Assert.Contains("hyperFill(\"items-content\")", complete);
    }

    [Fact]
    public async Task AFixedHeightRegionCanMountAndRefreshScrollableContent()
    {
        var region = new PageRegion("items", new RefreshRoute(), _ => Task.FromResult(Scroll(Text("First row"))), height: 100);
        var document = await Load(new TestPage(() => region.Mount(Text("Waiting"))));
        var refresh = await Load(region.Replace(Scroll(Text("Refreshed row"))));

        Assert.Contains("hw-sy", App(document));
        Assert.Contains("First row", App(document));
        Assert.Contains("hw-sy", refresh);
        Assert.Contains("Refreshed row", refresh);
    }

    [Fact]
    public async Task AStreamedPageEndsTheSameAsAPageThatWaited()
    {
        var streamed = await Load(new TestPage(TwoSections));
        var waited = await Load(new TestPage(TwoSections, Stream: false));

        Assert.Equal(App(waited), App(streamed));
        Assert.Contains("Slow content", App(streamed));
        Assert.DoesNotContain("<template>", waited);
    }

    [Fact]
    public async Task SectionsArriveInTheOrderThatTheyFinish()
    {
        var html = await Load(new TestPage(TwoSections));
        Assert.True(html.IndexOf("hyperFill(\"fast\")", StringComparison.Ordinal) < html.IndexOf("hyperFill(\"slow\")", StringComparison.Ordinal));
        Assert.True(html.IndexOf("hyperFill(\"", StringComparison.Ordinal) > html.IndexOf("Shell", StringComparison.Ordinal));
        Assert.EndsWith("</html>\n", html);
    }

    [Fact]
    public async Task TheContentTakesThePlaceholdersLayoutAndKey()
    {
        var page = new TestPage(() => Row(children: [Expanded(Deferred("wide", _ => Task.FromResult(Text("x")), Text("…")))]));
        var html = App(await Load(page));
        Assert.Matches("""<span id="wide" class="w hw-f1 hw-t">x</span>""", html);
    }

    [Fact]
    public async Task ANestedSectionLoadsAfterItsParent()
    {
        var page = new TestPage(() => Deferred("outer", async ct =>
        {
            await Task.Delay(5, ct);
            return Column(children: [Text("Outer"), Slow("inner", 5, "Inner")]);
        }, Column(children: [Text("…")])));
        var html = App(await Load(page));
        Assert.Contains("Outer", html);
        Assert.Contains("Inner", html);
        Assert.DoesNotContain("…", html);
    }

    [Fact]
    public async Task AFailedLoadShowsAnErrorInPlace()
    {
        var page = new TestPage(() => Column(children: [
            Deferred("broken", _ => Task.FromException<Widget>(new InvalidOperationException("no")), Text("…")),
            Text("After"),
        ]));
        var html = App(await Load(page));
        Assert.Contains("id=\"broken\"", html);
        Assert.Contains("This section failed to load.", html);
        Assert.Contains("After", html);
    }

    [Fact]
    public async Task ContentThatFillsDifferentAxesFromItsPlaceholderIsALayoutError()
    {
        var page = new TestPage(() => Row(children: [Expanded(Deferred("grow", _ => Task.FromResult(Kit.TextField(new Signal<string>("q"))), Text("…")))]));
        var html = App(await Load(page));
        Assert.Contains("fills the width, but its placeholder fills neither axis", html);
    }

    [Fact]
    public async Task APatchLoadsOnlyTheSectionsInsideTheRequestedElements()
    {
        var loads = 0;
        var page = new TestPage(() => Column(children: [
            Column(key: "panel", children: [Slow("inside", 1, "Inside", () => Interlocked.Increment(ref loads))]),
            Slow("outside", 1, "Outside", () => Interlocked.Increment(ref loads)),
        ]));
        var fragments = await PageRenderer.FragmentsAsync(page, new DefaultHttpContext(), ["panel"]);

        Assert.Contains("Inside", Encoding.UTF8.GetString(fragments[0].Html));
        Assert.Equal(1, loads);
    }

    [Fact]
    public async Task APatchSendsThePlaceholderFirstAndThenTheSection()
    {
        var page = new TestPage(() => Column(key: "panel", children: [Slow("inside", 1, "Inside")]));
        var sse = await Load(Patch.PageElements(page, "panel"));

        var placeholder = sse.IndexOf("…", StringComparison.Ordinal);
        var content = sse.IndexOf("""<span id="inside" class="w hw-t">Inside</span>""", StringComparison.Ordinal);
        Assert.True(placeholder >= 0 && content > placeholder);
    }

    [Fact]
    public async Task APatchThatDoesNotStreamSendsTheFinishedElement()
    {
        var page = new TestPage(() => Column(key: "panel", children: [Slow("inside", 1, "Inside")]), Stream: false);
        var sse = await Load(Patch.PageElements(page, "panel"));
        Assert.DoesNotContain("…", sse);
        Assert.Contains("Inside", sse);
    }

    [Fact]
    public async Task APatchFindsAKeyInsideASection()
    {
        var page = new TestPage(() => Deferred("section", _ => Task.FromResult(Column(children: [Text("Deep", key: "deep")])), Column(children: [])));
        var fragments = await PageRenderer.FragmentsAsync(page, new DefaultHttpContext(), ["deep"]);
        Assert.Equal("""<span id="deep" class="w hw-t">Deep</span>""", Encoding.UTF8.GetString(fragments[0].Html));
    }

    [Fact]
    public async Task AShapeWithAnIdIsPatchedInTheSvgNamespace()
    {
        var page = new TestPage(() => Svg(10, 10, [SvgNode.Group([SvgNode.Circle(5, 5, 2)], ("id", "dot"))], key: "drawing"));
        var sse = await Load(Patch.PageElements(page, "dot", "drawing"));
        Assert.Contains("event: datastar-patch-elements\ndata: namespace svg\ndata: elements <g id=\"dot\"><circle", sse);
        Assert.Contains("event: datastar-patch-elements\ndata: elements <svg id=\"drawing\"", sse);
    }

}
