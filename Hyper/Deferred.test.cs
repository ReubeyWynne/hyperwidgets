using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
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

    private static async Task<string> Load(IResult page, bool details = false, MemoryStream? body = null)
    {
        var http = new DefaultHttpContext();
        if (details)
            http.RequestServices = new ServiceCollection().AddHyper(o => o.ShowLayoutErrorDetails = true).BuildServiceProvider();
        body ??= new MemoryStream();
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

    /// <summary>Does what a browser with out-of-order streaming does: each template replaces the range that its markers enclose.</summary>
    private static string Fill(string document)
    {
        while (FillPattern().Match(document) is { Success: true } m)
        {
            document = document.Remove(m.Index, m.Length);
            var key = m.Groups["key"].Value;
            var start = document.IndexOf($"<?start name=\"{key}\">", StringComparison.Ordinal);
            var end = document.IndexOf("<?end>", start, StringComparison.Ordinal) + "<?end>".Length;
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

    [GeneratedRegex("""\n<template for="(?<key>[^"]+)">(?<content>.*?)</template>\n""", RegexOptions.Singleline)]
    private static partial Regex FillPattern();

    private static Widget TwoSections() => Column(children: [
        Text("Shell"),
        Slow("slow", 80, "Slow content"),
        Slow("fast", 1, "Fast content"),
    ]);

    [Fact]
    public async Task AStreamedPageEndsTheSameAsAPageThatWaited()
    {
        var streamed = await Load(new TestPage(TwoSections));
        var waited = await Load(new TestPage(TwoSections, Stream: false));

        Assert.Equal(App(waited), App(streamed));
        Assert.Contains("Slow content", App(streamed));
        Assert.DoesNotContain("<template", waited);
        Assert.DoesNotContain("<?start", waited);
    }

    [Fact]
    public async Task EachPlaceholderSitsBetweenStartAndEndMarkers()
    {
        var html = await Load(new TestPage(TwoSections));
        Assert.Matches("""<\?start name="slow"><span id="slow"[^>]*>…</span><\?end>""", html);
        Assert.Matches("""<\?start name="fast"><span id="fast"[^>]*>…</span><\?end>""", html);
    }

    private sealed class StreamingBody(TaskCompletionSource<Widget> slow) : MemoryStream
    {
        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (GetBuffer().AsSpan(0, (int)Length).IndexOf("<template for=\"fast\">"u8) >= 0)
                slow.TrySetResult(Text("Slow content"));
            return base.FlushAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task SectionsArriveInTheOrderThatTheyFinish()
    {
        var slow = new TaskCompletionSource<Widget>(TaskCreationOptions.RunContinuationsAsynchronously);
        var html = await Load(new TestPage(() => Column(children: [
            Text("Shell"),
            Deferred("slow", ct => slow.Task.WaitAsync(TimeSpan.FromSeconds(10), ct), Text("…")),
            Deferred("fast", _ => Task.FromResult<Widget>(Text("Fast content")), Text("…")),
        ])), body: new StreamingBody(slow));
        Assert.Contains("Slow content", html);
        Assert.Contains("Fast content", html);
        Assert.True(html.IndexOf("<template for=\"fast\">", StringComparison.Ordinal) < html.IndexOf("<template for=\"slow\">", StringComparison.Ordinal));
        Assert.True(html.IndexOf("<template for=", StringComparison.Ordinal) > html.IndexOf("Shell", StringComparison.Ordinal));
        Assert.DoesNotContain("hyperFill", html[html.IndexOf("</head>", StringComparison.Ordinal)..]);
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
        Assert.Contains("fills the width, but its placeholder fills neither axis", App(await Load(page, details: true)));
        Assert.DoesNotContain("placeholder fills", App(await Load(page)));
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

    [Fact]
    public async Task SkeletonIsReplacedWithoutHidingTheLoadedSection()
    {
        var page = new TestPage(() => Deferred("summary", _ => Task.FromResult(Text("Ready")), Skeleton(Text("Example"))));
        var streamed = await Load(page);
        Assert.Contains("aria-busy=\"true\"", streamed);
        Assert.Contains("aria-hidden=\"true\"", streamed);
        Assert.DoesNotContain("Example", streamed);
        Assert.Matches("id=\"summary\"[^>]*>Ready</span>", App(streamed));
        Assert.DoesNotContain("aria-busy", App(streamed));
        Assert.DoesNotContain("aria-hidden", App(streamed));
    }

    [Fact]
    public async Task DeferredPlaceholderCarriesAriaBusyUntilReplaced()
    {
        var streamed = await Load(new TestPage(() => Column(children: [Slow("lazy", 1, "Ready")])));
        var waited = await Load(new TestPage(() => Column(children: [Slow("lazy", 1, "Ready")]), Stream: false));

        Assert.Contains("id=\"lazy\" class=\"w hw-t\" aria-busy=\"true\">…", streamed);
        Assert.Contains("id=\"lazy\" class=\"w hw-t\">Ready", App(streamed));
        Assert.Contains("id=\"lazy\" class=\"w hw-t\">Ready", App(waited));
        Assert.DoesNotContain("aria-busy", App(streamed));
        Assert.DoesNotContain("aria-busy", App(waited));
    }

}
