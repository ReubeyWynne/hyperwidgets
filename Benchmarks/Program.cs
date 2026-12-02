using System.Buffers;
using System.Diagnostics;
using System.Text;
using Benchmarks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

// Modes:
//   render                       micro-benchmarks of rendering, in process
//   serve [url]                  a server for load tests
//   sse <url> <conns> <ticks> <intervalMs>   opens SSE streams and counts patches
var mode = args.FirstOrDefault() ?? "render";
HyperConfig.CompiledTemplates = Environment.GetEnvironmentVariable("HYPER_TEMPLATES") != "0";
HyperConfig.VerifyTemplates = Environment.GetEnvironmentVariable("HYPER_VERIFY") == "1";
switch (mode)
{
    case "render": await RenderBench.Run(); break;
    case "phases": await Phases.Run(); break;
    case "check": await Check.Run(); break;
    case "serve": Server.Run(args.Length > 1 ? args[1] : "http://localhost:5090"); break;
    case "sse": await SseClient.Run(args[1], int.Parse(args[2]), int.Parse(args[3]), int.Parse(args[4])); break;
    default: Console.Error.WriteLine($"Unknown mode {mode}"); break;
}

static class RenderBench
{
    private static readonly Endpoint WithShell = new(
        null, new EndpointMetadataCollection(new LayoutMetadata(Scenarios.Layout)), "bench");

    private static readonly MemoryStream Sink = new();

    private static HttpContext NewContext(bool datastar)
    {
        Sink.SetLength(0);
        var http = new DefaultHttpContext();
        http.SetEndpoint(WithShell);
        http.Request.Method = datastar ? "POST" : "GET";
        http.Request.Path = "/bench";
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = Sink;
        return http;
    }

    public static async Task Run()
    {
        Console.WriteLine($".NET {Environment.Version}, {Environment.ProcessorCount} cores, server GC: {System.Runtime.GCSettings.IsServerGC}, templates: {HyperConfig.CompiledTemplates}");
        Console.WriteLine();
        Console.WriteLine($"{"Scenario",-26}{"Elements",9}{"Output KB",10}{"Median µs",11}{"p95 µs",9}{"ns/elem",9}{"Alloc KB",10}{"B/elem",8}{"Gen0/1k",9}{"Gen1/1k",9}{"Gen2/1k",9}");

        foreach (var page in new Page[]
                 {
                     new SmallPage(10), new TablePage(100), new TablePage(1000), new TablePage(5000),
                     new DeepPage(50), new DeepPage(200), new DeepPage(800),
                 })
        {
            await Report($"page {Describe(page)}", page, () => page.ExecuteAsync(NewContext(false)));
        }

        Console.WriteLine();
        foreach (var (page, key) in new (Page, string)[]
                 {
                     (new SmallPage(10), "todo-5"), (new TablePage(1000), "row-500"), (new TablePage(5000), "row-2500"),
                 })
        {
            await Report($"patch {Describe(page)} 1 key", page, () => Patch.Keys(page, key).ExecuteAsync(NewContext(true)));
        }

        Console.WriteLine();

    }

    private static string Describe(Page page) => page switch
    {
        SmallPage s => $"small ({s.Items} items)",
        TablePage t => $"table {t.Rows} rows",
        DeepPage d => $"deep {d.Depth}",
        _ => page.GetType().Name,
    };

    private static async Task Report(string name, Page page, Func<Task> op)
    {
        // Count the elements in the full page once, so every row reports cost per element of the same tree.
        await page.ExecuteAsync(NewContext(false));
        var html = Encoding.UTF8.GetString(Sink.ToArray());
        var elements = CountOf(html, "class=\"w");

        await op();
        var outputKb = Sink.Length / 1024.0;

        var s = await Measure(op);
        Console.WriteLine(
            $"{name,-26}{elements,9:N0}{outputKb,10:N1}{s.MedianNs / 1000,11:N1}{s.P95Ns / 1000,9:N1}" +
            $"{s.MedianNs / elements,9:N0}{s.AllocBytes / 1024.0,10:N1}{s.AllocBytes / elements,8:N0}" +
            $"{s.Gen0Per1k,9:N1}{s.Gen1Per1k,9:N1}{s.Gen2Per1k,9:N1}");
    }

    private static int CountOf(string text, string value)
    {
        int count = 0, i = 0;
        while ((i = text.IndexOf(value, i, StringComparison.Ordinal)) >= 0) { count++; i += value.Length; }
        return count;
    }

    private record Stats(double MedianNs, double P95Ns, double AllocBytes, double Gen0Per1k, double Gen1Per1k, double Gen2Per1k);

    private static async Task<Stats> Measure(Func<Task> op)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(1)) await op();

        // Batch operations so that each sample takes at least 20 ms.
        var batch = 1;
        while (true)
        {
            sw.Restart();
            for (var i = 0; i < batch; i++) await op();
            if (sw.Elapsed.TotalMilliseconds >= 20) break;
            batch *= 2;
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var alloc0 = GC.GetTotalAllocatedBytes(precise: true);
        int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
        long ops = 0;
        var samples = new List<double>();
        var total = Stopwatch.StartNew();
        while (total.Elapsed < TimeSpan.FromSeconds(3) || samples.Count < 15)
        {
            sw.Restart();
            for (var i = 0; i < batch; i++) await op();
            samples.Add(sw.Elapsed.TotalNanoseconds / batch);
            ops += batch;
        }
        var alloc = (GC.GetTotalAllocatedBytes(precise: true) - alloc0) / (double)ops;
        samples.Sort();
        return new Stats(
            samples[samples.Count / 2],
            samples[(int)(samples.Count * 0.95)],
            alloc,
            (GC.CollectionCount(0) - g0) * 1000.0 / ops,
            (GC.CollectionCount(1) - g1) * 1000.0 / ops,
            (GC.CollectionCount(2) - g2) * 1000.0 / ops);
    }
}

static class Server
{
    public static void Run(string url)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(url);
        if (Environment.GetEnvironmentVariable("HYPER_INLINE") == "1")
            builder.WebHost.UseSockets(o => o.UnsafePreferInlineScheduling = true);
        var app = builder.Build();

        // Baselines: the cost of Kestrel and routing alone, and of sending the same bytes as /small without rendering.
        app.MapGet("/plain", () => Results.Text("hello"));
        var smallHtml = RenderOnce(new SmallPage(10));
        app.MapGet("/static-small", () => Results.Content(smallHtml, "text/html; charset=utf-8"));

        // The ceiling for compile-time templates: the same bytes as /small, written as UTF-8 literals with holes
        // for the data, which is what a source generator could emit for this page.
        var template = SmallTemplate.From(smallHtml);
        app.MapGet("/small-template", (HttpContext http) => template.WriteAsync(http, items: 10));

        var site = app.MapGroup("").WithLayout(Scenarios.Layout);
        site.MapGet("/small", () => new SmallPage(10));
        site.MapGet("/table/{rows:int}", (int rows) => new TablePage(rows));
        site.MapPost("/patch/small", () => Patch.Keys(new SmallPage(10), "todo-5"));
        site.MapPost("/patch/table/{rows:int}", (int rows) => Patch.Keys(new TablePage(rows), $"row-{rows / 2}"));
        site.MapGet("/stream", (int ticks, int interval) => Patch.Stream(async (stream, ct) =>
        {
            for (var i = 0; i < ticks; i++)
            {
                await stream.Keys(new TickPage(i), "panel");
                if (interval > 0) await Task.Delay(interval, ct);
            }
        }));

        app.Run();
    }

    private static string RenderOnce(Page page)
    {
        var http = new DefaultHttpContext();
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

static class Phases
{
    public static async Task Run()
    {
        var endpoint = new Endpoint(null, new EndpointMetadataCollection(new LayoutMetadata(Scenarios.Layout)), "phases");
        var page = new SmallPage(10);
        HttpContext NewContext()
        {
            var http = new DefaultHttpContext();
            http.SetEndpoint(endpoint);
            http.Request.Path = "/small";
            http.Response.Body = Stream.Null;
            return http;
        }

        var html = PageRenderer.Render(PageRenderer.Compose(page, NewContext()), NewContext()).Out;
        Console.WriteLine($"output: {html.Length:N0} chars, {Encoding.UTF8.GetByteCount(html.ToString()):N0} bytes");

        await Time("2. compose + render to StringBuilder (includes 1)", () => { GC.KeepAlive(PageRenderer.Render(PageRenderer.Compose(page, NewContext()), NewContext())); return Task.CompletedTask; });
        await Time("3. encode StringBuilder to UTF-8 pipe", async () =>
        {
            var w = new Utf8Writer(NewContext().Response.BodyWriter);
            foreach (var chunk in html.GetChunks()) w.Write(chunk.Span);
            await w.FlushAsync();
        });
        await Time("4. document head (interpolated, encoded)", async () =>
        {
            var w = new Utf8Writer(NewContext().Response.BodyWriter);
            w.Write($$"""
                <!doctype html>
                <html lang="en">
                <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>{{page.Title}}</title>
                <style>{{Css.Reset}}</style>
                <script type="module" src="{{HyperConfig.DatastarUrl}}"></script>
                <script>addEventListener('popstate', () => location.reload())</script>
                </head>
                <body>
                """);
            await w.FlushAsync();
        });
        await Time("5. whole page ExecuteAsync", () => page.ExecuteAsync(NewContext()));
        await Time("6. copy same bytes to pipe (floor)", async () =>
        {
            var bytes = StaticBytes ??= Encoding.UTF8.GetBytes(html.ToString());
            var pipe = NewContext().Response.BodyWriter;
            await pipe.WriteAsync(bytes);
        });
    }

    private static byte[]? StaticBytes;

    private static async Task Time(string name, Func<Task> op)
    {
        for (var i = 0; i < 20_000; i++) await op();
        var samples = new List<double>();
        GC.Collect();
        var alloc0 = GC.GetTotalAllocatedBytes(true);
        long ops = 0;
        var total = Stopwatch.StartNew();
        while (total.Elapsed < TimeSpan.FromSeconds(3))
        {
            var sw = Stopwatch.StartNew();
            for (var i = 0; i < 200; i++) await op();
            samples.Add(sw.Elapsed.TotalNanoseconds / 200);
            ops += 200;
        }
        samples.Sort();
        var alloc = (GC.GetTotalAllocatedBytes(true) - alloc0) / (double)ops;
        Console.WriteLine($"{name,-52} median {samples[samples.Count / 2] / 1000,7:N2} µs   alloc {alloc / 1024,7:N1} KB");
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

static class Check
{
    public static async Task Run()
    {
        var endpoint = new Endpoint(null, new EndpointMetadataCollection(new LayoutMetadata(Scenarios.Layout)), "check");
        async Task<string> Render(Func<HttpContext, Task> op, bool datastar)
        {
            var http = new DefaultHttpContext();
            http.SetEndpoint(endpoint);
            http.Request.Method = datastar ? "POST" : "GET";
            http.Request.Path = "/check";
            if (datastar) http.Request.Headers["Datastar-Request"] = "true";
            var body = new MemoryStream();
            http.Response.Body = body;
            await op(http);
            return Encoding.UTF8.GetString(body.ToArray());
        }

        var cases = new List<(string Name, Func<HttpContext, Task> Op, bool Datastar)>
        {
            ("small page", h => new SmallPage(10).ExecuteAsync(h), false),
            ("small page, 0 items", h => new SmallPage(0).ExecuteAsync(h), false),
            ("table 100", h => new TablePage(100).ExecuteAsync(h), false),
            ("deep 20 (not compiled)", h => new DeepPage(20).ExecuteAsync(h), false),
            ("small page via navigation", h => new SmallPage(3).ExecuteAsync(h), true),
            ("patch todo-5", h => Patch.Keys(new SmallPage(10), "todo-5").ExecuteAsync(h), true),
            ("patch list + nav", h => Patch.Keys(new SmallPage(10), "list", "nav").ExecuteAsync(h), true),
            ("patch row-50", h => Patch.Keys(new TablePage(100), "row-50").ExecuteAsync(h), true),
            ("morph table 10", h => Patch.Morph(new TablePage(10)).ExecuteAsync(h), true),
        };
        for (var t = 0; t < 205; t += 17)
        {
            var tick = t;
            cases.Add(($"tick {tick}", h => new TickPage(tick).ExecuteAsync(h), false));
        }

        var failures = 0;
        foreach (var (name, op, datastar) in cases)
        {
            HyperConfig.CompiledTemplates = false;
            var expected = await Render(op, datastar);
            HyperConfig.CompiledTemplates = true;
            var first = await Render(op, datastar);   // records templates
            var second = await Render(op, datastar);  // uses cached templates
            var ok = first == expected && second == expected;
            if (!ok) failures++;
            Console.WriteLine($"{(ok ? "same" : "DIFFERENT"),-10} {name} ({expected.Length:N0} chars)");
            if (!ok)
            {
                var actual = first == expected ? second : first;
                var at = 0;
                while (at < expected.Length && at < actual.Length && expected[at] == actual[at]) at++;
                Console.WriteLine($"  expected …{expected.Substring(Math.Max(0, at - 80), Math.Min(160, expected.Length - Math.Max(0, at - 80)))}");
                Console.WriteLine($"  actual   …{actual.Substring(Math.Max(0, at - 80), Math.Min(160, actual.Length - Math.Max(0, at - 80)))}");
            }
        }
        Console.WriteLine($"templates cached: {TemplateEngine.CachedTemplates}, failures: {failures}");
    }
}
