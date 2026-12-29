using System.Buffers;
using System.Diagnostics;
using System.Text;
using Benchmarks;
using BenchmarkDotNet.Running;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

// Modes:
//   serve [url]                              a server for load tests
//   sse <url> <conns> <ticks> <intervalMs>   opens SSE streams and counts patches
//   ordered [sections] [latencyMs] [KiB/s] [runs] [variant prefix]
//                                            ordered HTML streaming against buffering, on a slow client
//   anything else                            BenchmarkDotNet, for example: --filter '*PageBenchmarks*'
var mode = args.FirstOrDefault();
switch (mode)
{
    case "serve": Server.Run(args.Length > 1 ? args[1] : "http://localhost:5090"); break;
    case "ordered": await OrderedStreaming.Run(args); break;
    case "sse": await SseClient.Run(args[1], int.Parse(args[2]), int.Parse(args[3]), int.Parse(args[4])); break;
    default: BenchmarkSwitcher.FromAssembly(typeof(PageBenchmarks).Assembly).Run(args); break;
}

static class Server
{
    public static void Run(string url)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(url);
        builder.Services.AddHyper(options =>
        {
            options.UseHyperUI();
            options.CompiledTemplates = Environment.GetEnvironmentVariable("HYPER_TEMPLATES") != "0";
            options.VerifyTemplates = Environment.GetEnvironmentVariable("HYPER_VERIFY") == "1";
        });
        if (Environment.GetEnvironmentVariable("HYPER_INLINE") == "1")
            builder.WebHost.UseSockets(o => o.UnsafePreferInlineScheduling = true);
        var app = builder.Build();
        app.MapHyperAssets();

        // Baselines: the cost of Kestrel and routing alone, and of sending the same bytes as /small without rendering.
        app.MapGet("/plain", () => Results.Text("hello"));
        var smallHtml = RenderOnce(new SmallPage(10), app.Services);
        app.MapGet("/static-small", () => Results.Content(smallHtml, "text/html; charset=utf-8"));

        // The ceiling for compile-time templates: the same bytes as /small, written as UTF-8 literals with holes
        // for the data, which is what a source generator could emit for this page.
        var template = SmallTemplate.From(smallHtml);
        app.MapGet("/small-template", (HttpContext http) => template.WriteAsync(http, items: 10));

        var site = app.MapGroup("").WithLayout(Scenarios.Layout);
        site.MapGet("/small", () => new SmallPage(10));
        site.MapGet("/table/{rows:int}", (int rows) => new TablePage(rows));
        site.MapPost("/patch/small", () => Patch.PageElements(new SmallPage(10), "todo-5"));
        site.MapPost("/patch/table/{rows:int}", (int rows) => Patch.PageElements(new TablePage(rows), $"row-{rows / 2}"));
        site.MapGet("/stream", (int ticks, int interval) => Patch.Stream(request => Ticks(ticks, interval, request.Aborted)));

        app.MapGet("/articles", () => new ArticleLinksPage());

        // Long articles for the ordered streaming checks in tests/browser: /article/{variant}?sections=300&latency=20
        app.MapGet("/article/{variant}", async (string variant, HttpContext http, int sections = 300, int latency = 20) =>
        {
            var article = new Article(sections, latency) { T0 = System.Diagnostics.Stopwatch.GetTimestamp() };
            var v = OrderedStreaming.Variants(article).First(v => v.Name == variant);
            var page = await v.Page(article);
            await (v.Execute?.Invoke(page, http) ?? page.ExecuteAsync(http));
        });

        app.Run();
    }

    private static async IAsyncEnumerable<Patch> Ticks(int ticks, int interval, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        for (var i = 0; i < ticks; i++)
        {
            yield return Patch.PageElements(new TickPage(i), "panel");
            if (interval > 0) await Task.Delay(interval, ct);
        }
    }

    private static string RenderOnce(Page page, IServiceProvider services)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new LayoutMetadata(Scenarios.Layout)), "once"));
        var body = new MemoryStream();
        http.Response.Body = body;
        page.ExecuteAsync(http).GetAwaiter().GetResult();
        return Encoding.UTF8.GetString(body.ToArray());
    }
}

static class SseClient
{
    public static async Task Run(string url, int connections, int ticks, int intervalMs)
    {
        using var client = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = int.MaxValue })
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        var target = $"{url}/stream?ticks={ticks}&interval={intervalMs}";
        long events = 0;
        var firstPatch = new double[connections];
        var sw = Stopwatch.StartNew();

        await Parallel.ForEachAsync(Enumerable.Range(0, connections), new ParallelOptions { MaxDegreeOfParallelism = connections }, async (i, ct) =>
        {
            var start = sw.Elapsed.TotalMilliseconds;
            using var response = await client.GetAsync(target, HttpCompletionOption.ResponseHeadersRead, ct);
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(ct));
            var seen = 0;
            while (await reader.ReadLineAsync(ct) is { } line)
            {
                if (!line.StartsWith("event: datastar-patch-elements", StringComparison.Ordinal)) continue;
                if (seen++ == 0) firstPatch[i] = sw.Elapsed.TotalMilliseconds - start;
                Interlocked.Increment(ref events);
            }
        });

        var seconds = sw.Elapsed.TotalSeconds;
        Array.Sort(firstPatch);
        Console.WriteLine(
            $"connections={connections} ticks={ticks} interval={intervalMs}ms patches={events:N0} " +
            $"expected={(long)connections * ticks:N0} wall={seconds:N2}s rate={events / seconds:N0}/s " +
            $"first-patch p50={firstPatch[connections / 2]:N0}ms p99={firstPatch[(int)(connections * 0.99)]:N0}ms");
    }
}

sealed class SmallTemplate
{
    private readonly byte[] prefix, suffix;
    private readonly byte[][] item;

    private SmallTemplate(byte[] prefix, byte[][] item, byte[] suffix) => (this.prefix, this.item, this.suffix) = (prefix, item, suffix);

    public static SmallTemplate From(string html)
    {
        int start = html.IndexOf("<div id=\"todo-1\"", StringComparison.Ordinal);
        int second = html.IndexOf("<div id=\"todo-2\"", StringComparison.Ordinal);
        int lastStart = html.IndexOf("<div id=\"todo-10\"", StringComparison.Ordinal);
        var item1 = html[start..second];
        var lastLength = item1.Length + 4; // "10" instead of "1" in four places
        var suffix = html[(lastStart + lastLength)..];
        var marked = item1.Replace("todo-1\"", "todo-\u0001\"").Replace("/todos/1/", "/todos/\u0001/").Replace("number 1<", "number \u0001<");
        var segments = marked.Split('\u0001').Select(Encoding.UTF8.GetBytes).ToArray();
        var t = new SmallTemplate(Encoding.UTF8.GetBytes(html[..start]), segments, Encoding.UTF8.GetBytes(suffix));

        var check = new MemoryStream();
        var http = new DefaultHttpContext { Response = { Body = check } };
        t.WriteAsync(http, 10).GetAwaiter().GetResult();
        if (Encoding.UTF8.GetString(check.ToArray()) != html) throw new InvalidOperationException("Template output differs from Hyper's output.");
        return t;
    }

    public Task WriteAsync(HttpContext http, int items)
    {
        http.Response.ContentType = "text/html; charset=utf-8";
        var w = http.Response.BodyWriter;
        w.Write(prefix);
        for (var i = 1; i <= items; i++)
        {
            for (var s = 0; s < item.Length; s++)
            {
                if (s > 0)
                {
                    var span = w.GetSpan(11);
                    System.Buffers.Text.Utf8Formatter.TryFormat(i, span, out var n);
                    w.Advance(n);
                }
                w.Write(item[s]);
            }
        }
        w.Write(suffix);
        return w.FlushAsync().AsTask();
    }
}
