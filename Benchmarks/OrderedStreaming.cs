using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.IO.Pipelines;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Benchmarks;

/// <summary>
/// Compares ways to send a long article whose sections come from a slow asynchronous producer. Every variant renders the
/// same 'N' sections with the same text. The response goes through a pipe with Kestrel's 64 KiB write limit, and a client
/// task reads the pipe at a fixed bandwidth, so a producer that runs ahead of the client has to wait, as it would on a slow link.
/// Run it with: <c>dotnet run -c Release -- ordered [sections] [latencyMs] [kbPerSecond] [runs]</c>.
/// </summary>
static class OrderedStreaming
{
    public static async Task Run(string[] args)
    {
        var sections = args.Length > 1 ? int.Parse(args[1]) : 300;
        var latency = args.Length > 2 ? int.Parse(args[2]) : 20;
        var kbps = args.Length > 3 ? int.Parse(args[3]) : 512;
        var runs = args.Length > 4 ? int.Parse(args[4]) : 5;
        var only = args.Length > 5 ? args[5] : null;
        var article = new Article(sections, latency);

        Console.WriteLine($"sections={sections} producer={latency}ms±{latency * 3 / 4}ms client={kbps} KiB/s runs={runs} (medians)");
        Console.WriteLine($"{"variant",-16} {"1st byte",8} {"1st screen",10} {"50%",7} {"100%",7} {"inversions",10} {"peak buffered",13} {"alloc",9} {"started@50%",12} {"bytes",9}");
        foreach (var variant in Variants(article))
        {
            if (only is not null && !variant.Name.StartsWith(only, StringComparison.Ordinal)) continue;
            var results = new List<Result>();
            for (var i = 0; i < runs + 1; i++)
            {
                var r = await Measure(article, variant, kbps);
                if (i > 0) results.Add(r); // the first run warms up the JIT
            }
            Result M(Func<Result, double> f) => results.OrderBy(f).ElementAt(results.Count / 2);
            double Med(Func<Result, double> f) => f(M(f));
            Console.WriteLine(
                $"{variant.Name,-16} {Med(r => r.FirstByte),6:N0}ms {Med(r => r.FirstScreen),8:N0}ms {Med(r => r.Half),5:N0}ms {Med(r => r.Last),5:N0}ms " +
                $"{Med(r => r.Inversions),10:N0} {Med(r => r.PeakBuffered) / 1024,10:N0} KiB {Med(r => r.Allocated) / 1024,6:N0} KiB {Med(r => r.StartedByHalf),12:N0} {Med(r => r.Bytes) / 1024,6:N0} KiB");
        }

        Console.WriteLine();
        Console.WriteLine("Failure and cancellation");
        foreach (var variant in Variants(article).Where(v => v.Name is "deferred-all" or "chain-1" or "chain-10" or "ordered-w4"))
            await Cases.Run(article, variant);
    }

    internal sealed record Variant(string Name, Func<Article, Task<Page>> Page, Func<Page, HttpContext, Task>? Execute = null);

    internal static IEnumerable<Variant> Variants(Article a)
    {
        yield return new("buffered", async a => new ArticlePage(a, ArticleMode.Buffered, 0, await a.FetchAll(CancellationToken.None)));
        yield return new("deferred-all", a => Task.FromResult<Page>(new ArticlePage(a, ArticleMode.DeferredAll)));
        yield return new("groups-10", a => Task.FromResult<Page>(new ArticlePage(a, ArticleMode.Groups, 10)));
        foreach (var k in new[] { 1, 5, 10, 25 })
            yield return new($"chain-{k}", a => Task.FromResult<Page>(new ArticlePage(a, ArticleMode.Chain, k)));
        foreach (var w in new[] { 1, 4, 16 })
            yield return new($"ordered-w{w}", a => Task.FromResult<Page>(new ArticlePage(a, ArticleMode.DeferredAll)), (page, http) => OrderedWriter.WriteAsync(page, http, w));
    }

    internal sealed record Result(double FirstByte, double FirstScreen, double Half, double Last, int Inversions, long PeakBuffered, long Allocated, int StartedByHalf, int Bytes);

    static readonly IServiceProvider Services = new ServiceCollection().AddHyper().BuildServiceProvider();

    /// <summary>A response that ends in a pipe, which a client task reads at a fixed bandwidth.</summary>
    internal sealed class Exchange : IDisposable
    {
        public readonly DefaultHttpContext Http;
        public readonly Pipe Pipe = new(new PipeOptions(pauseWriterThreshold: 64 * 1024, resumeWriterThreshold: 32 * 1024, useSynchronizationContext: false));
        public readonly CancellationTokenSource Abort = new();
        public readonly MemoryStream Received = new();
        public readonly List<(int Bytes, double Ms)> Arrivals = [];
        public readonly Stopwatch Clock = Stopwatch.StartNew();

        public Exchange()
        {
            Http = new DefaultHttpContext { RequestServices = Services };
            Http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new LayoutMetadata((body, _) => body)), "ordered"));
            Http.Request.Method = "GET";
            Http.Request.Path = "/article";
            Http.Features.Set<IHttpResponseBodyFeature>(new PipeBody(Pipe.Writer));
            Http.RequestAborted = Abort.Token;
        }

        /// <summary>Reads like a client on a slow link. It stops after <paramref name="stopAfter"/> bytes, if given.</summary>
        public async Task Client(int kbps, int stopAfter = int.MaxValue)
        {
            var perMs = kbps * 1024.0 / 1000;
            var due = 0.0; // the time at which the bytes read so far would have arrived
            while (true)
            {
                var read = await Pipe.Reader.ReadAsync();
                var buffer = read.Buffer;
                var take = (int)Math.Min(buffer.Length, 16 * 1024);
                if (take > 0)
                {
                    var now = Clock.Elapsed.TotalMilliseconds;
                    due = Math.Max(due, now) + take / perMs;
                    var wait = due - now;
                    if (wait > 1) await Task.Delay(TimeSpan.FromMilliseconds(wait));
                    foreach (var segment in buffer.Slice(0, take)) Received.Write(segment.Span);
                    Arrivals.Add(((int)Received.Length, due));
                    Pipe.Reader.AdvanceTo(buffer.GetPosition(take));
                    if (Received.Length >= stopAfter) { Abort.Cancel(); Pipe.Reader.Complete(); return; }
                }
                else Pipe.Reader.AdvanceTo(buffer.End);
                if (read.IsCompleted && take == buffer.Length) { Pipe.Reader.Complete(); return; }
            }
        }

        /// <summary>The time at which the client has received the first <paramref name="offset"/> bytes.</summary>
        public double ArrivalOf(int offset)
        {
            foreach (var (bytes, ms) in Arrivals) if (bytes >= offset) return ms;
            return double.NaN;
        }

        public void Dispose() { Abort.Dispose(); }
    }

    sealed class PipeBody(PipeWriter writer) : IHttpResponseBodyFeature
    {
        public Stream Stream => writer.AsStream();
        public PipeWriter Writer => writer;
        public void DisableBuffering() { }
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendFileAsync(string path, long offset, long? count, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public async Task CompleteAsync() => await writer.CompleteAsync();
    }

    static async Task<Result> Measure(Article article, Variant variant, int kbps)
    {
        article.Reset();
        GC.Collect();
        using var pool = new PoolWatcher();
        var allocatedBefore = GC.GetTotalAllocatedBytes(true);
        using var exchange = new Exchange();
        var client = exchange.Client(kbps);
        article.T0 = Stopwatch.GetTimestamp();
        try
        {
            var page = await variant.Page(article);
            await (variant.Execute?.Invoke(page, exchange.Http) ?? page.ExecuteAsync(exchange.Http));
        }
        finally { await exchange.Pipe.Writer.CompleteAsync(); }
        await client;
        var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;

        var html = exchange.Received.ToArray();
        var ends = article.EndOffsets(html);
        var first = html.AsSpan().IndexOf("<body"u8);
        var screen = Math.Min(5, article.Sections);
        var firstScreen = Enumerable.Range(0, screen).Max(i => exchange.ArrivalOf(ends[i]));
        var half = exchange.ArrivalOf(ends[article.Sections / 2]);
        var arrivals = Enumerable.Range(0, article.Sections).Select(i => (Index: i, At: exchange.ArrivalOf(ends[i]))).ToArray();
        // A pair is inverted when a later section reaches the browser before an earlier one.
        var inversions = 0;
        for (var i = 0; i < arrivals.Length; i++)
            for (var j = i + 1; j < arrivals.Length; j++)
                if (arrivals[j].At < arrivals[i].At) inversions++;
        return new Result(exchange.Arrivals[0].Ms, firstScreen, half, exchange.Arrivals[^1].Ms, inversions, pool.Peak, allocated, article.StartedBefore(half), html.Length);
    }

    /// <summary>The largest sum of arrays that are rented from the shared pool and not yet returned. Hyper's output buffers are these arrays.</summary>
    internal sealed class PoolWatcher : EventListener
    {
        private readonly Dictionary<int, int> rented = [];
        private long live;
        public long Peak { get; private set; }

        protected override void OnEventSourceCreated(EventSource source)
        {
            if (source.Name == "System.Buffers.ArrayPoolEventSource") EnableEvents(source, EventLevel.Verbose);
        }

        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if (e.EventName is not ("BufferRented" or "BufferReturned") || e.Payload is null) return;
            var id = (int)e.Payload[e.PayloadNames!.IndexOf("bufferId")]!;
            var size = (int)e.Payload[e.PayloadNames!.IndexOf("bufferSize")]!;
            lock (this)
            {
                if (e.EventName == "BufferRented") { rented[id] = size; live += size; Peak = Math.Max(Peak, live); }
                else if (rented.Remove(id, out var s)) live -= s;
            }
        }

        public long Live { get { lock (this) return live; } }
    }
}
