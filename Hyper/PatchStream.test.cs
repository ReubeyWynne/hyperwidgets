using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Patch streams: the pump behind <c>Patch.Stream</c> with a sequence of patches, and pages sent as patches.</summary>
public sealed class PatchStreamTests
{
    private sealed record TestPage(Func<Widget> Body, bool Stream = true) : Page
    {
        public override string Title => "Test";
        public override bool? StreamSections => Stream;
        protected override Widget Scaffold() => Body();
    }

    private static Widget Slow(string key, int delay, string text) =>
        Deferred(key, async ct =>
        {
            await Task.Delay(delay, ct);
            return Text(text);
        }, Text("…"));

    private static Page PanelPage(bool stream = true) =>
        new TestPage(() => Column(key: "panel", children: [Slow("inside", 20, "Inside")]), stream);

    private static Page BrokenPage() =>
        new TestPage(() => Wrap(children: [Expanded(Text("Bad"))]));

    private static (DefaultHttpContext Http, MemoryStream Body) Context(CancellationToken? aborted = null, string? lastEventId = null, bool details = false)
    {
        var http = new DefaultHttpContext();
        var body = new MemoryStream();
        http.Response.Body = body;
        http.RequestAborted = aborted ?? TestContext.Current.CancellationToken;
        if (lastEventId is not null) http.Request.Headers["Last-Event-ID"] = lastEventId;
        if (details)
            http.RequestServices = new ServiceCollection().AddHyper(o => o.ShowLayoutErrorDetails = true).BuildServiceProvider();
        return (http, body);
    }

    private static string Sent(MemoryStream body) => Encoding.UTF8.GetString(body.ToArray());

    private static async Task<string> Run(IResult result, CancellationToken? aborted = null, string? lastEventId = null, bool details = false)
    {
        var (http, body) = Context(aborted, lastEventId, details);
        await result.ExecuteAsync(http);
        return Sent(body);
    }

    private static async IAsyncEnumerable<Patch> Feed(params Patch[] patches)
    {
        foreach (var patch in patches)
        {
            await Task.Yield();
            yield return patch;
        }
    }

    private static int At(string text, string value)
    {
        var index = text.IndexOf(value, StringComparison.Ordinal);
        Assert.True(index >= 0, $"'{value}' is not in the output:\n{text}");
        return index;
    }

    [Fact]
    public async Task IdsAppearInTheOrderOfThePatches()
    {
        var sse = await Run(Patch.Stream(_ => Feed(
            Patch.Widgets(Text("one", key: "a")).WithId("1"),
            Patch.Widgets(Text("two", key: "b")).WithId("2"),
            Patch.Widgets(Text("three", key: "c")).WithId("3"))));

        var order = new[] { "id=\"a\"", "id: 1\n\n", "id=\"b\"", "id: 2\n\n", "id=\"c\"", "id: 3\n\n" }.Select(v => At(sse, v)).ToArray();
        Assert.Equal(order.Order(), order);
    }

    [Fact]
    public async Task APatchWithADeferredSectionStreamsItBeforeTheNextPatchIsWritten()
    {
        string? seenWhenNextWasProduced = null;
        var (http, body) = Context();

        async IAsyncEnumerable<Patch> Patches()
        {
            yield return Patch.PageElements(PanelPage(), "panel").WithId("1");
            await Task.Yield();
            seenWhenNextWasProduced = Sent(body);
            yield return Patch.Widgets(Text("next", key: "next")).WithId("2");
        }

        await Patch.Stream(_ => Patches()).ExecuteAsync(http);
        var sse = Sent(body);

        Assert.NotNull(seenWhenNextWasProduced);
        Assert.Contains("""<span id="inside" class="w hw-t">Inside</span>""", seenWhenNextWasProduced);
        Assert.Contains("id: 1\n\n", seenWhenNextWasProduced);
        Assert.DoesNotContain("id=\"next\"", seenWhenNextWasProduced);
        Assert.True(At(sse, "…") < At(sse, "Inside"));
        Assert.True(At(sse, "Inside") < At(sse, "id: 1\n\n"));
        Assert.True(At(sse, "id: 1\n\n") < At(sse, "id=\"next\""));
        Assert.True(At(sse, "id=\"next\"") < At(sse, "id: 2\n\n"));
    }

    [Fact]
    public async Task TheWholePageInAStreamWaitsForItsSections()
    {
        var sse = await Run(Patch.Stream(_ => Feed(Patch.WholePage(PanelPage()).WithId("1"))));

        Assert.DoesNotContain("…", sse);
        Assert.True(At(sse, "Inside") < At(sse, "id: 1\n\n"));
    }

    [Fact]
    public async Task CancellingTheRequestEndsThePumpWithoutThrowing()
    {
        using var cts = new CancellationTokenSource();
        var waiting = new TaskCompletionSource();

        async IAsyncEnumerable<Patch> Patches([EnumeratorCancellation] CancellationToken ct = default)
        {
            yield return Patch.Widgets(Text("first", key: "a")).WithId("1");
            waiting.SetResult();
            await Task.Delay(Timeout.Infinite, ct);
            yield return Patch.Widgets(Text("never", key: "b"));
        }

        var (http, body) = Context(cts.Token);
        var pump = Patch.Stream(_ => Patches()).ExecuteAsync(http);
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        cts.Cancel();
        await pump.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var sse = Sent(body);
        Assert.Contains("id: 1\n\n", sse);
        Assert.DoesNotContain("never", sse);
    }

    [Fact]
    public async Task AnEmptyPatchWritesNothing()
    {
        var sse = await Run(Patch.Stream(_ => Feed(Patch.None, Patch.Widgets(), Patch.Remove(), Patch.None.WithViewTransition())));

        Assert.Equal("", sse);
    }

    [Fact]
    public async Task AnEmptyPatchWithAnIdWritesJustTheId()
    {
        var sse = await Run(Patch.Stream(_ => Feed(Patch.None.WithId("7"))));

        Assert.Equal("id: 7\n\n", sse);
    }

    [Fact]
    public async Task EndFlushesTheFinalPatchAndDisposesTheFeedWithoutAdvancing()
    {
        var disposed = false;
        async IAsyncEnumerable<Patch> Patches()
        {
            try
            {
                await Task.CompletedTask;
                yield return Patch.End(Patch.Remove("status").WithId("42"));
                throw new InvalidOperationException("The feed advanced past its terminal patch.");
            }
            finally
            {
                disposed = true;
            }
        }

        var sse = await Run(Patch.Stream(_ => Patches()));

        Assert.True(disposed);
        Assert.EndsWith($"id: {StreamCursor.Terminal}\n\n", sse);
        Assert.Contains("data: selector #status\ndata: mode remove\n", sse);
        Assert.DoesNotContain("id: 42", sse);
    }

    [Fact]
    [Verifies(typeof(Patch), nameof(Patch.End))]
    public async Task TerminalReconnectDoesNotOpenTheFeed()
    {
        var (http, body) = Context(lastEventId: StreamCursor.Terminal);
        var opened = false;

        await Patch.Stream(_ =>
        {
            opened = true;
            return Feed(Patch.None);
        }).ExecuteAsync(http);

        Assert.False(opened);
        Assert.Equal(StatusCodes.Status204NoContent, http.Response.StatusCode);
        Assert.Equal("no-store", http.Response.Headers.CacheControl.ToString());
        Assert.Null(http.Response.ContentType);
        Assert.Equal(0, body.Length);
    }

    [Fact]
    public async Task EndWithoutAPatchSendsOnlyTheTerminalCursor()
    {
        var sse = await Run(Patch.Stream(_ => Feed(Patch.End())));

        Assert.Equal($"id: {StreamCursor.Terminal}\n\n", sse);
    }

    [Fact]
    public async Task ALayoutErrorBecomesTheErrorScreenAndThePumpContinues()
    {
        var broken = BrokenPage();
        var sse = await Run(Patch.Stream(_ => Feed(
            Patch.WholePage(broken).WithId("1"),
            Patch.PageElements(broken, "x").WithId("2"),
            Patch.Widgets(Text("after", key: "after")).WithId("3"))), details: true);

        Assert.Contains("Layout error:", sse);
        Assert.Contains("class=\"w layout-error\"", sse);
        Assert.True(At(sse, "id: 1\n\n") < At(sse, "id: 2\n\n"));
        Assert.True(At(sse, "id: 2\n\n") < At(sse, "id=\"after\""));
        Assert.True(At(sse, "id=\"after\"") < At(sse, "id: 3\n\n"));
        Assert.Equal(2, CountOf(sse, "Layout error:"));
    }

    [Fact]
    public async Task ALayoutErrorHidesItsDetailsUnlessTheHostShowsThem()
    {
        var sse = await Run(Patch.Stream(_ => Feed(Patch.WholePage(BrokenPage()).WithId("1"))));

        Assert.Contains("class=\"w layout-error\"", sse);
        Assert.Contains(PageRenderer.GenericLayoutError, sse);
        Assert.DoesNotContain("Layout error:", sse);
        Assert.DoesNotContain("Expanded", sse);
    }

    [Fact]
    public async Task ALayoutErrorOutsideAStreamStillFails()
    {
        await Assert.ThrowsAsync<LayoutException>(() => Run(Patch.PageElements(BrokenPage(), "x")));
    }

    [Fact]
    public async Task APageReturnedForADatastarRequestSetsTheTitleAndTheUrl()
    {
        var (http, body) = Context();
        http.Request.Headers["Datastar-Request"] = "true";
        http.Request.Path = "/orders";
        await new TestPage(() => Text("Orders", key: "orders")).ExecuteAsync(http);
        var sse = Sent(body);

        Assert.Contains("id=\"app\"", sse);
        Assert.Contains("document.title = &quot;Test&quot;", sse);
        Assert.Contains("window.hyperUrl = &quot;/orders&quot;", sse);
        Assert.Contains("history.pushState", sse);
    }

    [Fact]
    public async Task ADatastarPageSendsItsPlaceholdersThenTheTitleThenEachSection()
    {
        var (http, body) = Context();
        http.Request.Headers["Datastar-Request"] = "true";
        http.Request.Path = "/orders";
        await PanelPage().ExecuteAsync(http);
        var sse = Sent(body);

        Assert.True(At(sse, "…") < At(sse, "document.title"));
        Assert.True(At(sse, "document.title") < At(sse, "Inside"));
    }

    [Fact]
    public async Task ADatastarPageWithALayoutErrorShowsTheErrorAndStillSetsTheTitle()
    {
        var (http, body) = Context();
        http.Request.Headers["Datastar-Request"] = "true";
        http.RequestServices = new ServiceCollection().AddHyper(o => o.ShowLayoutErrorDetails = true).BuildServiceProvider();
        await BrokenPage().ExecuteAsync(http);
        var sse = Sent(body);

        Assert.Equal(StatusCodes.Status200OK, http.Response.StatusCode);
        Assert.Contains("Layout error:", sse);
        Assert.Contains("document.title = &quot;Test&quot;", sse);
    }

    [Fact]
    public async Task SeveralStandaloneInsertsKeepTheirOrder()
    {
        var sse = await Run(Patch.After("a", Text("b", key: "b"), Text("c", key: "c")));

        Assert.Contains("data: selector #a\ndata: mode after\ndata: elements <span id=\"b\"", sse);
        Assert.Contains("data: selector #b\ndata: mode after\ndata: elements <span id=\"c\"", sse);
    }

    [Fact]
    public async Task TheRequestOfAFeedCountsWhatThePumpRendersAndSends()
    {
        var seen = new List<(int Renders, int Patches, long Bytes)>();
        PatchStreamStats? given = null;

        async IAsyncEnumerable<Patch> Patches(PatchStreamStats stats)
        {
            given = stats;
            seen.Add((stats.Renders, stats.Patches, stats.Bytes));
            yield return Patch.Widgets(Text("one", key: "a"));
            seen.Add((stats.Renders, stats.Patches, stats.Bytes));
            yield return Patch.Widgets(Text("two", key: "b")) + Patch.Script("go()");
            seen.Add((stats.Renders, stats.Patches, stats.Bytes));
            yield return Patch.Script("again()");
            await Task.Yield();
            seen.Add((stats.Renders, stats.Patches, stats.Bytes));
        }

        await Run(Patch.Stream(request => Patches(request.Stats)));

        Assert.NotNull(given);
        Assert.Equal([(0, 0), (1, 1), (2, 3), (2, 4)], seen.Select(s => (s.Renders, s.Patches)));
        Assert.Equal(0, seen[0].Bytes);
        Assert.True(seen[1].Bytes > 0);
        Assert.True(seen[2].Bytes > seen[1].Bytes);
        Assert.Equal(seen[2].Bytes, seen[3].Bytes);
    }

    [Fact]
    public async Task TheRequestOfAFeedCarriesTheLastEventIdAndTheServices()
    {
        StreamRequest? seen = null;
        var services = new ServiceCollectionStub();
        var (http, body) = Context(lastEventId: "41");
        http.RequestServices = services;

        await Patch.Stream(request =>
        {
            seen = request;
            return Feed(Patch.Script("go()").WithId("42"));
        }).ExecuteAsync(http);

        Assert.Equal("41", seen!.LastEventId);
        Assert.Same(services, seen.Services);
        Assert.Contains("id: 42\n\n", Sent(body));
    }

    [Fact]
    public async Task AStreamedPageCountsInTheStats()
    {
        PatchStreamStats? stats = null;
        var sse = await Run(Patch.Stream(request =>
        {
            stats = request.Stats;
            return Feed(Patch.PageElements(PanelPage(), "panel").WithId("9"));
        }));

        Assert.Contains("Inside", sse);
        Assert.Contains("id: 9\n\n", sse);
        Assert.NotNull(stats);
        Assert.Equal(1, stats.Renders);
        Assert.Equal(2, stats.Patches);
        Assert.True(stats.Bytes > 0);
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal)) count++;
        return count;
    }

    private sealed class ServiceCollectionStub : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
