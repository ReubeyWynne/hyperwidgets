using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Benchmarks;

enum ArticleMode { Buffered, DeferredAll, Groups, Chain }

/// <summary>A long article with known text and a producer that takes a while for each section.</summary>
sealed class Article(int sections, int latencyMs)
{
    public int Sections { get; } = sections;
    public int LatencyMs { get; } = latencyMs;

    /// <summary>The index of a section whose producer throws, or -1.</summary>
    public int FailAt { get; set; } = -1;

    public long T0;
    private readonly List<double> starts = [];
    public int Started;
    public int Finished;

    public void Reset() { lock (starts) { starts.Clear(); Started = 0; Finished = 0; } FailAt = -1; }

    public int StartedBefore(double ms) { lock (starts) return starts.Count(s => s <= ms); }

    /// <summary>The producer: a backend call that takes between a quarter and 1¾ times the latency, which scrambles completion order.</summary>
    public async Task<string[]> Fetch(int index, CancellationToken ct)
    {
        lock (starts) { Started++; starts.Add(Stopwatch.GetElapsedTime(T0).TotalMilliseconds); }
        var jitter = (index * 2654435761u >> 7) % 1000 / 1000.0; // deterministic in 0..1
        var delay = (int)(LatencyMs * (0.25 + 1.5 * jitter));
        await Task.Delay(delay, ct).ConfigureAwait(false);
        if (index == FailAt) throw new InvalidOperationException($"The producer failed for section {index}.");
        Interlocked.Increment(ref Finished);
        return Paragraphs(index);
    }

    public async Task<string[][]> FetchAll(CancellationToken ct) =>
        await Task.WhenAll(Enumerable.Range(0, Sections).Select(i => Fetch(i, ct)));

    /// <summary>Four paragraphs of about 600 characters. The last one ends with a marker that names the section.</summary>
    public static string[] Paragraphs(int index)
    {
        var p = new string[4];
        for (var k = 0; k < p.Length; k++)
        {
            var sb = new StringBuilder();
            while (sb.Length < 560) sb.Append("The quick brown fox jumps over the lazy dog while the long article carries on about nothing in particular. ");
            if (k == p.Length - 1) sb.Append($"[end {index:D4}]");
            p[k] = sb.ToString();
        }
        return p;
    }

    /// <summary>The byte offset after each section's end marker in a response, or int.MaxValue when a section is missing.</summary>
    public int[] EndOffsets(byte[] html)
    {
        var offsets = new int[Sections];
        for (var i = 0; i < Sections; i++)
        {
            var marker = Encoding.UTF8.GetBytes($"[end {i:D4}]");
            var at = html.AsSpan().IndexOf(marker);
            offsets[i] = at < 0 ? int.MaxValue : at + marker.Length;
        }
        return offsets;
    }
}

sealed record ArticlePage(Article Article, ArticleMode Mode, int Size = 0, string[][]? Data = null) : Page
{
    public override string Title => "A long article";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 16, children: [
            Text("A long article", style: TextStyle.Headline),
            .. Body(),
            Text("The end of the article."),
        ]);

    private IEnumerable<Widget> Body()
    {
        switch (Mode)
        {
            case ArticleMode.Buffered:
                for (var i = 0; i < Article.Sections; i++) yield return Section(i, Data![i]);
                break;
            case ArticleMode.DeferredAll:
                for (var i = 0; i < Article.Sections; i++)
                {
                    var n = i;
                    yield return Deferred($"s{n}", async ct => Section(n, await Article.Fetch(n, ct), keyed: false), Placeholder());
                }
                break;
            case ArticleMode.Groups:
                for (var first = 0; first < Article.Sections; first += Size)
                {
                    var f = first;
                    yield return Deferred($"g{f}", async ct =>
                        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min,
                            spacing: 16, children: await FetchRange(f, ct)), Placeholder());
                }
                break;
            case ArticleMode.Chain:
                yield return Link(0);
                break;
        }
    }

    private Task<Widget[]> FetchRange(int first, CancellationToken ct) =>
        Task.WhenAll(Enumerable.Range(first, Math.Min(Size, Article.Sections - first)).Select(i => FetchSection(i, ct)));

    private async Task<Widget> FetchSection(int index, CancellationToken ct)
    {
        string[] paragraphs;
        try
        {
            paragraphs = await Article.Fetch(index, ct);
        }
        catch (InvalidOperationException) when (!ct.IsCancellationRequested)
        {
            return Column(key: $"s{index}", mainAxisSize: MainAxisSize.Min, children: [Text($"Section {index} failed to load.")]);
        }
        return Section(index, paragraphs);
    }

    private Widget Link(int first)
    {
        var next = first + Size;
        Widget Tail() => next < Article.Sections ? Link(next) : SizedBox();
        return Deferred($"c{first}",
            async ct => (Widget)Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 16,
                children: [.. await FetchRange(first, ct), Tail()]),
            Placeholder(),
            onError: _ => Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 16,
                children: [Text("These sections failed to load."), Tail()]));
    }

    private static Widget Placeholder() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, children: [Text("Loading")]);

    private static Widget Section(int index, string[] paragraphs, bool keyed = true) =>
        Column(key: keyed ? $"s{index}" : null, crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
            Text($"Section {index:D4}", style: TextStyle.Title),
            .. paragraphs.Select(p => Text(p)),
        ]);
}

/// <summary>
/// A prototype of ordered streaming that uses only Hyper's internals. It renders the page with every section as a
/// <see cref="Widgets.Deferred"/> placeholder, writes the shell up to the first placeholder, and then writes each
/// section's content in document order in place of its placeholder, with no template element and no script. At most
/// <c>window</c> sections are loaded ahead of the one being written, and a write that the client has not accepted yet
/// holds the next section back, because the pipe stops flushing at 64 KiB.
/// </summary>
static class OrderedWriter
{
    public static async Task WriteAsync(Page page, HttpContext http, int window)
    {
        var shared = PageRenderer.Render(PageRenderer.Compose(page, http), http);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
        var running = new Queue<Task<RenderShared>>();
        var sections = Sections.TopLevel(shared.Pending).ToList();
        var next = 0;
        void Fill()
        {
            while (running.Count < window && next < sections.Count)
            {
                var p = sections[next++];
                running.Enqueue(Task.Run(() => Sections.Resolve(p, null, cts.Token), cts.Token));
            }
        }

        try
        {
            http.Response.ContentType = "text/html; charset=utf-8";
            var w = new Utf8Writer(http.Response.BodyWriter);
            var head = DocumentHead.For(HyperOptions.For(http), RenderRequest.ReadThemeMode(http));
            w.WriteBytes(head.BeforeTitle);
            w.WriteEscaped(page.Title, attribute: false);
            w.Write("</title>\n");
            w.WriteBytes(head.AfterTitleFor(http.GetScriptNonce()));

            var at = 0;
            Fill();
            foreach (var p in sections)
            {
                w.WriteBytes(shared.Out.Written[at..p.Start]);
                await w.FlushAsync();
                var content = await running.Dequeue();
                Fill(); // production for the next section starts while this one is written
                try
                {
                    w.WriteBytes(content.Out.Written);
                    await w.FlushAsync();
                }
                finally { content.Out.Dispose(); }
                at = p.End;
            }
            w.WriteBytes(shared.Out.Written[at..]);
            w.WriteBytes("\n</body>\n</html>\n"u8);
            await w.FlushAsync();
        }
        catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested) { }
        finally
        {
            cts.Cancel();
            foreach (var t in running) _ = t.ContinueWith(x => { if (x.IsCompletedSuccessfully) x.Result.Out.Dispose(); }, TaskScheduler.Default);
            shared.Out.Dispose();
        }
    }
}

/// <summary>Failure after the headers have gone out, and a client that leaves part of the way through.</summary>
static class Cases
{
    public static async Task Run(Article article, OrderedStreaming.Variant variant)
    {
        await Failure(article, variant);
        await Cancel(article, variant);
    }

    static async Task Failure(Article article, OrderedStreaming.Variant variant)
    {
        article.Reset();
        article.T0 = Stopwatch.GetTimestamp();
        article.FailAt = Math.Min(7, article.Sections - 1);
        using var exchange = new OrderedStreaming.Exchange();
        var client = exchange.Client(4096);
        try
        {
            var page = await variant.Page(article);
            await (variant.Execute is { } run ? run(page, exchange.Http) : page.ExecuteAsync(exchange.Http));
        }
        finally { await exchange.Pipe.Writer.CompleteAsync(); }
        await client;
        var html = Encoding.UTF8.GetString(exchange.Received.ToArray());
        var markers = System.Text.RegularExpressions.Regex.Matches(html, @"\[end (\d+)\]")
            .Select(m => int.Parse(m.Groups[1].Value)).Order();
        var expected = Enumerable.Range(0, article.Sections).Where(i => i != article.FailAt);
        if (!markers.SequenceEqual(expected) || !html.Contains("failed to load") || !html.TrimEnd().EndsWith("</html>", StringComparison.Ordinal))
            throw new InvalidOperationException($"{variant.Name} did not isolate the failure at section {article.FailAt}.");
        Console.WriteLine($"  {variant.Name,-14} section {article.FailAt} failed and all {article.Sections - 1} other sections arrived exactly once.");
    }

    static async Task Cancel(Article article, OrderedStreaming.Variant variant)
    {
        article.Reset();
        article.T0 = Stopwatch.GetTimestamp();
        using var pool = new OrderedStreaming.PoolWatcher();
        using var exchange = new OrderedStreaming.Exchange();
        var client = exchange.Client(512, stopAfter: 100_000);
        int? atAbort = null;
        using var registration = exchange.Abort.Token.Register(() => atAbort = Volatile.Read(ref article.Started));
        try
        {
            var page = await variant.Page(article);
            await (variant.Execute is { } run ? run(page, exchange.Http) : page.ExecuteAsync(exchange.Http));
        }
        catch (OperationCanceledException) { }
        finally { try { await exchange.Pipe.Writer.CompleteAsync(); } catch { } }
        var returnedAt = exchange.Clock.Elapsed.TotalMilliseconds;
        await client;
        if (atAbort is null)
        {
            Console.WriteLine($"  {variant.Name,-14} response too short to trigger cancellation.");
            return;
        }
        await Task.Delay(500);
        GC.Collect();
        Console.WriteLine($"  {variant.Name,-14} client leaves after 100 KB: loads started by then={atAbort}, 500 ms later={article.Started}, " +
            $"pooled bytes still rented={pool.Live / 1024} KiB, handler returned after {returnedAt:N0} ms");
    }
}

/// <summary>A page with links to the articles, so that a browser test can navigate to one with Datastar.</summary>
sealed record ArticleLinksPage : Page
{
    public override string Title => "Articles";

    protected override Widget Scaffold() =>
        Column(spacing: 8, children: [
            .. new[] { "buffered", "deferred-all", "chain-10" }.Select(v => Link($"/article/{v}?sections=300&latency=20", Text(v), navigation: LinkNavigation.Datastar)),
        ]);
}
