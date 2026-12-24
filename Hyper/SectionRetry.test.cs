using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Verifies retry controls, timeouts, correlation IDs, and write safety for failed deferred sections and regions.</summary>
public sealed class SectionRetryTests
{
    private sealed record LogEntry(string Category, Exception? Exception, string? CorrelationId);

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
                    entries.Add(new LogEntry(category, exception, correlationId));
            }
        }
    }

    private sealed record TestPage(Func<Widget> Body, bool Stream = false) : Page
    {
        public override string Title => "Test";
        public override bool? StreamSections => Stream;
        protected override Widget Scaffold() => Body();
    }

    private sealed record TestRegion(Func<HttpContext, CancellationToken, Task<Widget>> Loader,
        Func<Exception, Widget?>? ErrorHandler = null,
        Func<HttpContext, Task<bool>>? Authorizer = null,
        Func<Widget?>? UnauthorizedHandler = null) : Region
    {
        protected override string DefaultKey => "regions-retry-test";
        protected override string RefreshUrl => "/regions/retry-test?tab=open";
        protected override Widget Placeholder() => Text("Loading...");
        protected override Task<Widget> LoadInRequestAsync(HttpContext http, CancellationToken ct) => Loader(http, ct);
        protected override Widget? OnError(Exception error) => ErrorHandler?.Invoke(error);
        protected override Task<bool> AuthorizeInRequestAsync(HttpContext http) => Authorizer?.Invoke(http) ?? Task.FromResult(true);
        protected override Widget? OnUnauthorized() => UnauthorizedHandler?.Invoke();

        public Task<Patch> RunLoad(HttpContext http, Func<CancellationToken, Task<Widget>> load) => ReplaceLoadAsync(http, load);
    }

    private static (DefaultHttpContext Http, MemoryStream Body, CapturingLoggerProvider Logs) CreateContext(
        string method = "GET",
        string path = "/orders",
        string query = "",
        string traceId = "retry-trace-1",
        TimeSpan? sectionTimeout = null)
    {
        var logs = new CapturingLoggerProvider();
        var services = new ServiceCollection()
            .AddLogging(b => b.ClearProviders().AddProvider(logs))
            .AddHyper(o =>
            {
                if (sectionTimeout is { } t) o.SectionTimeout = t;
            })
            .BuildServiceProvider();

        var http = new DefaultHttpContext
        {
            RequestServices = services,
            TraceIdentifier = traceId,
            RequestAborted = TestContext.Current.CancellationToken,
        };
        http.Request.Method = method;
        http.Request.Path = path;
        http.Request.QueryString = new QueryString(query);
        var body = new MemoryStream();
        http.Response.Body = body;
        return (http, body, logs);
    }

    private static string TextOf(MemoryStream body) => Encoding.UTF8.GetString(body.ToArray());

    private static string AppHtml(string document)
    {
        var idx = document.IndexOf("<div id=\"app\"", StringComparison.Ordinal);
        return idx >= 0 ? document[idx..] : document;
    }

    [Fact]
    public async Task DeferredFailureOnGetRendersRetryAndCorrelationId()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (http, body, logs) = CreateContext("GET", "/orders", "?tab=open", "def-get-1");
            var page = new TestPage(() => Deferred("orders", _ => Task.FromException<Widget>(new InvalidOperationException("secret")), Text("...")));

            await page.ExecuteAsync(http);
            var html = AppHtml(TextOf(body));

            Assert.Contains("role=\"alert\"", html);
            Assert.Contains("This section failed to load.\nReference: def-get-1", html);
            Assert.Contains("data-hyper-retry", html);
            Assert.Contains("@get(&quot;/orders?tab=open&quot;, {retry: 'never', retryMaxCount: 0})", html);
            Assert.DoesNotContain("secret", html);
            Assert.Equal("def-get-1", Assert.Single(logs.Entries, e => e.Category == "Hyper.Deferred").CorrelationId);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task DeferredFailureOnPostOmitsRetryButton()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (http, body, logs) = CreateContext("POST", "/orders", "", "def-post-1");
            var page = new TestPage(() => Deferred("orders", _ => Task.FromException<Widget>(new InvalidOperationException("secret")), Text("...")));

            await page.ExecuteAsync(http);
            var html = AppHtml(TextOf(body));

            Assert.Contains("role=\"alert\"", html);
            Assert.Contains("This section failed to load.\nReference: def-post-1", html);
            Assert.DoesNotContain("data-hyper-retry", html);
            Assert.DoesNotContain("Retry</button>", html);
            Assert.Equal("def-post-1", Assert.Single(logs.Entries, e => e.Category == "Hyper.Deferred").CorrelationId);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task DeferredTimeoutOnGetRendersRetryAndTimeoutMessage()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (http, body, logs) = CreateContext("GET", "/orders", "", "def-timeout-1", TimeSpan.FromMilliseconds(20));
            var page = new TestPage(() => Deferred("slow", async ct =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return Text("never");
            }, Text("...")));

            await page.ExecuteAsync(http);
            var html = TextOf(body);

            Assert.Contains("role=\"alert\"", html);
            Assert.Contains("This section took too long to load.\nReference: def-timeout-1", html);
            Assert.Contains("data-hyper-retry", html);
            Assert.Equal("def-timeout-1", Assert.Single(logs.Entries, e => e.Category == "Hyper.Deferred").CorrelationId);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task RegionSsrFailureAndTimeoutRenderRetryTargetingRefreshUrl()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var (failHttp, failBody, _) = CreateContext("GET", "/page", "", "reg-ssr-fail");
            var failRegion = new TestRegion((_, _) => Task.FromException<Widget>(new InvalidOperationException("boom")));
            await new TestPage(() => failRegion).ExecuteAsync(failHttp);
            var failHtml = TextOf(failBody);

            Assert.Contains("role=\"alert\"", failHtml);
            Assert.Contains("This section failed to load.\nReference: reg-ssr-fail", failHtml);
            Assert.Contains("data-hyper-retry", failHtml);
            Assert.Contains("@hyperRegion(&quot;regions-retry-test&quot;, &quot;get&quot;, &quot;/regions/retry-test?tab=open&quot;, false)", failHtml);

            var (timeoutHttp, timeoutBody, _) = CreateContext("GET", "/page", "", "reg-ssr-timeout", TimeSpan.FromMilliseconds(20));
            var timeoutRegion = new TestRegion(async (_, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return Text("never");
            });
            await new TestPage(() => timeoutRegion).ExecuteAsync(timeoutHttp);
            var timeoutHtml = TextOf(timeoutBody);

            Assert.Contains("This section took too long to load.\nReference: reg-ssr-timeout", timeoutHtml);
            Assert.Contains("data-hyper-retry", timeoutHtml);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task RegionReplaceLoadAsyncHandlesExceptionTimeoutCustomOnErrorAndRecovery()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var attempts = 0;
            var region = new TestRegion((_, _) => Task.FromResult(Text("unused")));

            // Exception returns SSE error patch with retry, correlation ID, header, and log.
            var (failHttp, failBody, failLogs) = CreateContext("GET", "/regions/retry-test", "?tab=open", "reg-refresh-1");
            var failPatch = await region.RunLoad(failHttp, _ =>
            {
                attempts++;
                return Task.FromException<Widget>(new InvalidOperationException("db down"));
            });
            await failPatch.ExecuteAsync(failHttp);
            var failSse = TextOf(failBody);

            Assert.Equal(StatusCodes.Status200OK, failHttp.Response.StatusCode);
            Assert.Equal("reg-refresh-1", failHttp.Response.Headers[ErrorCorrelation.HeaderName].ToString());
            Assert.Contains("role=\"alert\"", failSse);
            Assert.Contains("This section failed to load.", failSse);
            Assert.Contains("Reference: reg-refresh-1", failSse);
            Assert.Contains("data-hyper-retry", failSse);
            Assert.DoesNotContain("db down", failSse);
            Assert.Equal("reg-refresh-1", Assert.Single(failLogs.Entries, e => e.Category == "Hyper.Deferred").CorrelationId);

            // Timeout returns timeout message with retry.
            var (timeoutHttp, timeoutBody, timeoutLogs) = CreateContext("GET", "/regions/retry-test", "?tab=open", "reg-timeout-1", TimeSpan.FromMilliseconds(20));
            var timeoutPatch = await region.RunLoad(timeoutHttp, async ct =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return Text("never");
            });
            await timeoutPatch.ExecuteAsync(timeoutHttp);
            var timeoutSse = TextOf(timeoutBody);

            Assert.Contains("This section took too long to load.", timeoutSse);
            Assert.Contains("Reference: reg-timeout-1", timeoutSse);
            Assert.Contains("data-hyper-retry", timeoutSse);
            Assert.Equal("reg-timeout-1", Assert.Single(timeoutLogs.Entries, e => e.Category == "Hyper.Deferred").CorrelationId);

            // Custom OnError overrides the default error widget.
            var customRegion = new TestRegion((_, _) => Task.FromResult(Text("unused")),
                ErrorHandler: _ => Text("Custom fallback"));
            var (customHttp, customBody, _) = CreateContext("GET", "/regions/retry-test", "?tab=open", "reg-custom-1");
            var customPatch = await customRegion.RunLoad(customHttp, _ => Task.FromException<Widget>(new InvalidOperationException("x")));
            await customPatch.ExecuteAsync(customHttp);
            var customSse = TextOf(customBody);

            Assert.Contains("Custom fallback", customSse);
            Assert.DoesNotContain("data-hyper-retry", customSse);

            // Subsequent retry succeeds with normal content.
            var (okHttp, okBody, _) = CreateContext("GET", "/regions/retry-test", "?tab=open", "reg-ok-1");
            var okPatch = await region.RunLoad(okHttp, _ =>
            {
                attempts++;
                return Task.FromResult(Text("Recovered content"));
            });
            await okPatch.ExecuteAsync(okHttp);
            var okSse = TextOf(okBody);

            Assert.Equal(2, attempts);
            Assert.Contains("Recovered content", okSse);
            Assert.DoesNotContain("data-hyper-retry", okSse);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public async Task RegionUnauthorizedDoesNotRenderRetryButton()
    {
        var (http, body, _) = CreateContext("GET", "/page", "", "reg-unauth-1");
        var region = new TestRegion(
            (_, _) => Task.FromResult(Text("secret")),
            Authorizer: _ => Task.FromResult(false),
            UnauthorizedHandler: () => Text("Sign in required"));

        await new TestPage(() => region).ExecuteAsync(http);
        var html = AppHtml(TextOf(body));

        Assert.Contains("Sign in required", html);
        Assert.DoesNotContain("data-hyper-retry", html[..html.IndexOf("data-hyper-error", StringComparison.Ordinal)]);
    }
}
