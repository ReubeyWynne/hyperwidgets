using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Verifies that runtime errors emit matching correlation IDs in logs, headers, and rendered error output.</summary>
public sealed class ErrorCorrelationTests
{
    private sealed record LogEntry(string Category, Exception? Exception, string Message, string? CorrelationId);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<LogEntry> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Entries);

        public void Dispose() { }

        private sealed class CapturingLogger(string category, List<LogEntry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                string? correlationId = null;
                if (state is IEnumerable<KeyValuePair<string, object?>> props)
                {
                    foreach (var (k, v) in props)
                    {
                        if (k == "CorrelationId") correlationId = v?.ToString();
                    }
                }
                lock (entries)
                    entries.Add(new LogEntry(category, exception, formatter(state, exception), correlationId));
            }
        }
    }

    private sealed record TestPage(Func<Widget> Body, bool Stream = false) : Page
    {
        public override string Title => "Test";
        public override bool? StreamSections => Stream;
        protected override Widget Scaffold() => Body();
    }

    private sealed partial record FailingRegion : Region
    {
        protected override string DefaultKey => "regions-corr-fail";
        protected override string RefreshUrl => "/regions/corr-fail";
        protected override Widget Placeholder() => Text("Loading...");
        protected override Task<Widget> LoadInRequestAsync(HttpContext http, CancellationToken ct) =>
            Task.FromException<Widget>(new InvalidOperationException("region boom secret"));
    }

    private static Widget BrokenTree() =>
        Wrap(children: [Expanded(Text("Bad layout"))]);

    private static (DefaultHttpContext Http, MemoryStream Body, CapturingLoggerProvider Logs) CreateContext(
        string? traceIdentifier = "req-trace-123",
        bool details = false,
        bool showCorrelationId = true,
        TimeSpan? sectionTimeout = null)
    {
        var logs = new CapturingLoggerProvider();
        var services = new ServiceCollection()
            .AddLogging(b => b.ClearProviders().AddProvider(logs))
            .AddHyper(o =>
            {
                o.ShowLayoutErrorDetails = details;
                o.ShowErrorCorrelationId = showCorrelationId;
                if (sectionTimeout is { } t) o.SectionTimeout = t;
            })
            .BuildServiceProvider();

        var http = new DefaultHttpContext
        {
            RequestServices = services,
            TraceIdentifier = traceIdentifier ?? "",
            RequestAborted = TestContext.Current.CancellationToken,
        };
        var body = new MemoryStream();
        http.Response.Body = body;
        return (http, body, logs);
    }

    private static string BodyText(MemoryStream body) => Encoding.UTF8.GetString(body.ToArray());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LayoutErrorIncludesMatchingCorrelationIdInPageHeaderAndLog(bool details)
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (http, body, logs) = CreateContext("trace-layout-42", details: details);
            await new TestPage(BrokenTree).ExecuteAsync(http);
            var html = BodyText(body);

            Assert.Equal(StatusCodes.Status500InternalServerError, http.Response.StatusCode);
            Assert.Equal("trace-layout-42", http.Response.Headers[ErrorCorrelation.HeaderName].ToString());
            Assert.Contains("Reference: trace-layout-42", html);

            if (details) Assert.Contains("Layout error:", html);
            else Assert.Contains(PageRenderer.GenericLayoutError, html);

            var entry = Assert.Single(logs.Entries, e => e.Category == "Hyper.Layout");
            Assert.IsType<LayoutException>(entry.Exception);
            Assert.Equal("trace-layout-42", entry.CorrelationId);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task DeferredAndRegionFailuresShareOneCorrelationIdPerRequest()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (http, body, logs) = CreateContext("trace-deferred-7");
            var page = new TestPage(() => Column(children: [
                Deferred("first", _ => Task.FromException<Widget>(new InvalidOperationException("first secret")), Text("...")),
                new FailingRegion(),
            ]));

            await page.ExecuteAsync(http);
            var html = BodyText(body);

            Assert.Equal("trace-deferred-7", http.Response.Headers[ErrorCorrelation.HeaderName].ToString());
            Assert.Contains("This section failed to load.\nReference: trace-deferred-7", html);
            Assert.DoesNotContain("first secret", html);
            Assert.DoesNotContain("region boom secret", html);

            var entries = logs.Entries.Where(e => e.Category == "Hyper.Deferred").ToList();
            Assert.Equal(2, entries.Count);
            Assert.All(entries, e => Assert.Equal("trace-deferred-7", e.CorrelationId));
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task DeferredTimeoutLogsCorrelationIdAndShowsReference()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (http, body, logs) = CreateContext("trace-timeout-9", sectionTimeout: TimeSpan.FromMilliseconds(20));
            var page = new TestPage(() => Deferred("slow", async ct =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return Text("never");
            }, Text("...")));

            await page.ExecuteAsync(http);
            var html = BodyText(body);

            Assert.Contains("This section took too long to load.\nReference: trace-timeout-9", html);
            var entry = Assert.Single(logs.Entries, e => e.Category == "Hyper.Deferred");
            Assert.IsAssignableFrom<OperationCanceledException>(entry.Exception);
            Assert.Equal("trace-timeout-9", entry.CorrelationId);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public void CorrelationIdPrefersActivityThenTraceIdentifierThenGeneratedHex()
    {
        var previous = Activity.Current;
        try
        {
            using (var activity = new Activity("test").Start())
            {
                Activity.Current = activity;
                var (http, _, _) = CreateContext("fallback-trace");
                var id = ErrorCorrelation.IdFor(http);
                Assert.Equal(activity.TraceId.ToString(), id);
            }

            Activity.Current = null;
            var (httpTrace, _, _) = CreateContext("http-trace-id");
            Assert.Equal("http-trace-id", ErrorCorrelation.IdFor(httpTrace));

            var (httpEmpty, _, _) = CreateContext("");
            var generated = ErrorCorrelation.IdFor(httpEmpty);
            Assert.Matches("^[0-9a-f]{16}$", generated);
            Assert.Equal(generated, ErrorCorrelation.IdFor(httpEmpty));
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task PatchFailureLogsCorrelationIdBeforeResponseStartsAndInsideStream()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (preHttp, _, preLogs) = CreateContext("trace-patch-pre");
            await Assert.ThrowsAsync<LayoutException>(() => Patch.PageElements(new TestPage(BrokenTree), "x").ExecuteAsync(preHttp));
            Assert.Equal("trace-patch-pre", preHttp.Response.Headers[ErrorCorrelation.HeaderName].ToString());
            var preEntry = Assert.Single(preLogs.Entries, e => e.Category == "Hyper.Patch");
            Assert.IsType<LayoutException>(preEntry.Exception);
            Assert.Equal("trace-patch-pre", preEntry.CorrelationId);

            var (streamHttp, streamBody, streamLogs) = CreateContext("trace-patch-stream");
            static async IAsyncEnumerable<Patch> BrokenFeed()
            {
                await Task.Yield();
                yield return Patch.PageElements(new TestPage(BrokenTree), "x");
            }
            await Patch.Stream(_ => BrokenFeed()).ExecuteAsync(streamHttp);
            var sse = BodyText(streamBody);
            Assert.Contains("Reference: trace-patch-stream", sse);
            var layoutEntry = Assert.Single(streamLogs.Entries, e => e.Category == "Hyper.Layout");
            Assert.Equal("trace-patch-stream", layoutEntry.CorrelationId);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task ThrowingStreamFeedLogsCorrelationIdAndDoesNotLeakDetails()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (http, body, logs) = CreateContext("trace-stream-boom");
            static async IAsyncEnumerable<Patch> ThrowingFeed()
            {
                await Task.Yield();
                throw new InvalidOperationException("super-secret-connection-string");
#pragma warning disable CS0162
                yield break;
#pragma warning restore CS0162
            }

            await Patch.Stream(_ => ThrowingFeed()).ExecuteAsync(http);
            var sse = BodyText(body);

            Assert.Contains(PageRenderer.GenericLayoutError, sse);
            Assert.Contains("Reference: trace-stream-boom", sse);
            Assert.DoesNotContain("super-secret-connection-string", sse);
            Assert.DoesNotContain("InvalidOperationException", sse);

            var entry = Assert.Single(logs.Entries, e => e.Category == "Hyper.Stream");
            Assert.IsType<InvalidOperationException>(entry.Exception);
            Assert.Equal("trace-stream-boom", entry.CorrelationId);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task DisablingShowErrorCorrelationIdHidesReferenceButKeepsLogsAndHeader()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (layoutHttp, layoutBody, layoutLogs) = CreateContext("hidden-layout", showCorrelationId: false);
            await new TestPage(BrokenTree).ExecuteAsync(layoutHttp);
            Assert.DoesNotContain("Reference:", BodyText(layoutBody));
            Assert.Equal("hidden-layout", layoutHttp.Response.Headers[ErrorCorrelation.HeaderName].ToString());
            Assert.Equal("hidden-layout", Assert.Single(layoutLogs.Entries, e => e.Category == "Hyper.Layout").CorrelationId);

            var (deferredHttp, deferredBody, deferredLogs) = CreateContext("hidden-deferred", showCorrelationId: false);
            var deferredPage = new TestPage(() => Column(children: [
                Deferred("d", _ => Task.FromException<Widget>(new InvalidOperationException("boom")), Text("...")),
                new FailingRegion(),
            ]));
            await deferredPage.ExecuteAsync(deferredHttp);
            var deferredHtml = BodyText(deferredBody);
            Assert.DoesNotContain("Reference:", deferredHtml);
            Assert.Equal("hidden-deferred", deferredHttp.Response.Headers[ErrorCorrelation.HeaderName].ToString());
            Assert.All(deferredLogs.Entries.Where(e => e.Category == "Hyper.Deferred"), e => Assert.Equal("hidden-deferred", e.CorrelationId));

            var (streamHttp, streamBody, streamLogs) = CreateContext("hidden-stream", showCorrelationId: false);
            static async IAsyncEnumerable<Patch> ThrowingFeed()
            {
                await Task.Yield();
                throw new InvalidOperationException("hidden boom");
#pragma warning disable CS0162
                yield break;
#pragma warning restore CS0162
            }
            await Patch.Stream(_ => ThrowingFeed()).ExecuteAsync(streamHttp);
            var sse = BodyText(streamBody);
            Assert.Contains(PageRenderer.GenericLayoutError, sse);
            Assert.DoesNotContain("Reference:", sse);
            Assert.DoesNotContain("hidden boom", sse);
            Assert.Equal("hidden-stream", Assert.Single(streamLogs.Entries, e => e.Category == "Hyper.Stream").CorrelationId);
        }
        finally
        {
            Activity.Current = previous;
        }
    }
}
