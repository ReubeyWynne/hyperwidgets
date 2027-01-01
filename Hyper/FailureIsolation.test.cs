using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Verifies that runtime failures never leak exception details in production and remain resumable across streams.</summary>
public sealed class FailureIsolationTests
{
    private const string CommandSecret = "SECRET_COMMAND_DB_PASSWORD";
    private const string PageSecret = "SECRET_PAGE_TOKEN";
    private const string RegionSecret = "SECRET_REGION_SECRET";
    private const string DeferredSecret = "SECRET_DEFERRED_SECRET";
    private const string StreamSecret = "SECRET_STREAM_SECRET";

    private sealed record TestPage(Func<Widget> Body, bool Stream = false) : Page
    {
        public override string Title => "Failure test";
        public override bool? StreamSections => Stream;
        protected override Widget Scaffold() => Body();
    }

    private sealed partial record FailingRegion : Region
    {
        protected override string DefaultKey => "regions-isolation-fail";
        protected override string RefreshUrl => "/regions/failing";
        protected override Widget Placeholder() => Text("Loading...");
        protected override Task<Widget> LoadInRequestAsync(HttpContext http, CancellationToken ct) =>
            Task.FromException<Widget>(new InvalidOperationException(RegionSecret));

        public Task<Patch> HandleLoadAsync(HttpContext http) =>
            ReplaceLoadAsync(http, ct => LoadInRequestAsync(http, ct));
    }

    private static Widget BrokenTree() =>
        Wrap(children: [Expanded(Text("Bad layout"))]);

    private static void AssertNoLeak(string body, string secret)
    {
        Assert.DoesNotContain(secret, body);
        Assert.DoesNotContain("InvalidOperationException", body);
        Assert.DoesNotContain("LayoutException", body);
        Assert.DoesNotContain("at Hyper.", body);
        Assert.DoesNotContain(".cs:line", body);
        Assert.DoesNotContain("FailureIsolation.test.cs", body);
    }

    private static async Task<WebApplication> StartHostAsync(string environmentName, CancellationToken ct)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environmentName });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHyper();

        var app = builder.Build();
        if (environmentName == "Production")
        {
            app.UseExceptionHandler(errApp => errApp.Run(async ctx =>
            {
                var id = ErrorCorrelation.IdFor(ctx);
                ErrorCorrelation.AttachHeader(ctx, id);
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                ctx.Response.ContentType = "text/plain; charset=utf-8";
                await ctx.Response.WriteAsync(ErrorCorrelation.FormatMessage("An unexpected error occurred.", ctx, id), ctx.RequestAborted);
            }));
        }
        else
        {
            app.UseDeveloperExceptionPage();
        }

        app.MapPost("/cmd/throw", IResult () => throw new InvalidOperationException(CommandSecret));
        app.MapPost("/cmd/layout-patch", () => Patch.PageElements(new TestPage(BrokenTree), "x"));

        app.MapGet("/page/layout-error", () => new TestPage(BrokenTree));
        app.MapGet("/page/unexpected-error", () => new TestPage(() => throw new InvalidOperationException(PageSecret)));
        app.MapGet("/page/deferred-fail", (bool stream = false) => new TestPage(
            () => Deferred("sec", _ => Task.FromException<Widget>(new InvalidOperationException(DeferredSecret)), Text("...")),
            Stream: stream));

        app.MapGet("/regions/failing", async Task<IResult> (HttpContext http) => await new FailingRegion().HandleLoadAsync(http));

        app.MapGet("/stream/fail", () => Patch.Stream(static _ => ThrowingFeed()));

        app.MapGet("/stream/resumable", () => Patch.Stream(static req => ResumableFeed(req)));

        await app.StartAsync(ct);
        return app;
    }

    private static async IAsyncEnumerable<Patch> ThrowingFeed()
    {
        await Task.Yield();
        yield return Patch.Widgets(Text("initial-ok", key: "status")).WithId("1");
        throw new InvalidOperationException(StreamSecret);
    }

    private static async IAsyncEnumerable<Patch> ResumableFeed(StreamRequest req)
    {
        await Task.Yield();
        if (req.LastEventId is null)
        {
            // End cleanly after a complete event so the test can reconnect from Last-Event-ID.
            yield return Patch.Widgets(Text("step-1", key: "status")).WithId("1");
            yield break;
        }
        if (req.LastEventId == "1")
        {
            yield return Patch.Widgets(Text("step-2", key: "status")).WithId("2");
        }
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, bool datastar, string? lastEventId, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(method, path);
        if (datastar) req.Headers.Add("Datastar-Request", "true");
        if (lastEventId is not null) req.Headers.Add("Last-Event-ID", lastEventId);
        return await client.SendAsync(req, ct);
    }

    [Fact]
    public async Task ProductionNeverLeaksExceptionDetailsAcrossFailureSurfaces()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = await StartHostAsync("Production", ct);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        // 1. Command throw and command returning a broken layout patch.
        using (var resp = await SendAsync(client, HttpMethod.Post, "/cmd/throw", datastar: true, null, ct))
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            Assert.Equal(HttpStatusCode.InternalServerError, resp.StatusCode);
            Assert.True(resp.Headers.TryGetValues(ErrorCorrelation.HeaderName, out var ids));
            var id = Assert.Single(ids);
            Assert.Contains("An unexpected error occurred.", body);
            Assert.Contains($"Reference: {id}", body);
            Assert.DoesNotContain("data-hyper-retry", body);
            Assert.DoesNotContain("datastar-patch-signals", body);
            AssertNoLeak(body, CommandSecret);
        }

        using (var resp = await SendAsync(client, HttpMethod.Post, "/cmd/layout-patch", datastar: true, null, ct))
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            Assert.Equal(HttpStatusCode.InternalServerError, resp.StatusCode);
            Assert.True(resp.Headers.TryGetValues(ErrorCorrelation.HeaderName, out var ids));
            var id = Assert.Single(ids);
            Assert.Contains($"Reference: {id}", body);
            Assert.DoesNotContain("data-hyper-retry", body);
            AssertNoLeak(body, "Expanded must be a direct child");
        }

        // 2. Page render throws (LayoutException and unexpected exception) for both plain and Datastar requests.
        foreach (var datastar in new[] { false, true })
        {
            using (var resp = await SendAsync(client, HttpMethod.Get, "/page/layout-error", datastar, null, ct))
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                // Datastar navigation answers 200 so the browser renders the in-page error instead of dropping a 500 body.
                Assert.Equal(datastar ? HttpStatusCode.OK : HttpStatusCode.InternalServerError, resp.StatusCode);
                Assert.True(resp.Headers.TryGetValues(ErrorCorrelation.HeaderName, out var ids));
                var id = Assert.Single(ids);
                Assert.Contains(PageRenderer.GenericLayoutError, body);
                Assert.Contains($"Reference: {id}", body);
                AssertNoLeak(body, "Expanded must be a direct child");
            }

            using (var resp = await SendAsync(client, HttpMethod.Get, "/page/unexpected-error", datastar, null, ct))
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                Assert.Equal(HttpStatusCode.InternalServerError, resp.StatusCode);
                Assert.True(resp.Headers.TryGetValues(ErrorCorrelation.HeaderName, out var ids));
                var id = Assert.Single(ids);
                Assert.Contains("An unexpected error occurred.", body);
                Assert.Contains($"Reference: {id}", body);
                AssertNoLeak(body, PageSecret);
            }
        }

        // 3. Region [Load] throw.
        using (var resp = await SendAsync(client, HttpMethod.Get, "/regions/failing", datastar: true, null, ct))
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.True(resp.Headers.TryGetValues(ErrorCorrelation.HeaderName, out var ids));
            var id = Assert.Single(ids);
            Assert.Contains("This section failed to load.", body);
            Assert.Contains($"Reference: {id}", body);
            Assert.Contains("""<button type="button" class="w layout-error-retry" data-hyper-retry""", body);
            AssertNoLeak(body, RegionSecret);
        }

        // 4. Deferred section throw (both assembled and streamed).
        foreach (var stream in new[] { false, true })
        {
            using (var resp = await SendAsync(client, HttpMethod.Get, $"/page/deferred-fail?stream={stream}", datastar: false, null, ct))
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
                if (!stream)
                {
                    Assert.True(resp.Headers.TryGetValues(ErrorCorrelation.HeaderName, out var ids));
                    var id = Assert.Single(ids);
                    Assert.Contains($"Reference: {id}", body);
                }
                else
                {
                    // Streamed sections flush the shell headers before loading, so the ID appears in the body only.
                    Assert.Contains("Reference:", body);
                }
                Assert.Contains("This section failed to load.", body);
                Assert.Contains("""<button type="button" class="w layout-error-retry" data-hyper-retry""", body);
                AssertNoLeak(body, DeferredSecret);
            }
        }

        // 5. Stream feed throw after an initial valid patch.
        using (var resp = await SendAsync(client, HttpMethod.Get, "/stream/fail", datastar: true, null, ct))
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Contains("initial-ok", body);
            Assert.Contains(PageRenderer.GenericLayoutError, body);
            Assert.Contains("Reference:", body);
            AssertNoLeak(body, StreamSecret);
        }
    }

    [Fact]
    public async Task DevelopmentShowsErrorDetailsForLayoutAndUnhandledExceptions()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = await StartHostAsync("Development", ct);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        // Command throw shows details in Development.
        using (var resp = await SendAsync(client, HttpMethod.Post, "/cmd/throw", datastar: true, null, ct))
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            Assert.Equal(HttpStatusCode.InternalServerError, resp.StatusCode);
            Assert.Contains(CommandSecret, body);
        }

        // Layout error shows detailed message in Development for both plain and Datastar requests.
        foreach (var datastar in new[] { false, true })
        {
            using (var resp = await SendAsync(client, HttpMethod.Get, "/page/layout-error", datastar, null, ct))
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                Assert.Equal(datastar ? HttpStatusCode.OK : HttpStatusCode.InternalServerError, resp.StatusCode);
                Assert.Contains("Layout error:", body);
                Assert.Contains("Expanded must be a direct child", body);
            }

            using (var resp = await SendAsync(client, HttpMethod.Get, "/page/unexpected-error", datastar, null, ct))
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                Assert.Equal(HttpStatusCode.InternalServerError, resp.StatusCode);
                Assert.Contains(PageSecret, body);
            }
        }

        // Section and stream errors still never leak internal secrets in Development.
        using (var resp = await SendAsync(client, HttpMethod.Get, "/regions/failing", datastar: true, null, ct))
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            Assert.Contains("This section failed to load.", body);
            Assert.Contains("Reference:", body);
            AssertNoLeak(body, RegionSecret);
        }

        using (var resp = await SendAsync(client, HttpMethod.Get, "/page/deferred-fail?stream=true", datastar: false, null, ct))
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            Assert.Contains("This section failed to load.", body);
            Assert.Contains("Reference:", body);
            AssertNoLeak(body, DeferredSecret);
        }

        using (var resp = await SendAsync(client, HttpMethod.Get, "/stream/fail", datastar: true, null, ct))
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            Assert.Contains("initial-ok", body);
            Assert.Contains(PageRenderer.GenericLayoutError, body);
            AssertNoLeak(body, StreamSecret);
        }
    }

    [Fact]
    public async Task InterruptedStreamDeliversCompleteEventAndResumesFromLastEventId()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = await StartHostAsync("Production", ct);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        using (var first = await SendAsync(client, HttpMethod.Get, "/stream/resumable", datastar: true, null, ct))
        {
            var body = await first.Content.ReadAsStringAsync(ct);
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Contains("step-1", body);
            Assert.Contains("id: 1\n\n", body);
            Assert.DoesNotContain("step-2", body);
        }

        using (var second = await SendAsync(client, HttpMethod.Get, "/stream/resumable", datastar: true, "1", ct))
        {
            var body = await second.Content.ReadAsStringAsync(ct);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            Assert.DoesNotContain("step-1", body);
            Assert.Contains("step-2", body);
            Assert.Contains("id: 2\n\n", body);
        }
    }
}
