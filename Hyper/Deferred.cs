using System.Threading.Channels;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace Hyper.Nodes
{

/// <summary>
/// A section of the page whose content loads after the rest of the page has rendered. The page renders the
/// placeholder at once. A full page load then sends the shell to the browser, keeps the response open, and
/// sends each section as soon as its content is ready, in whatever order the sections finish.
/// </summary>
/// <remarks>
/// The content renders with the layout context that the placeholder had, so its CSS is the same as in a page that
/// waited for everything. The placeholder and the content must therefore fill the same axes.
/// </remarks>
internal sealed record Deferred(Func<CancellationToken, Task<Widget>> Load, Widget Placeholder) : Widget
{
    /// <summary>The content to show when loading fails. The default shows a short error in place of the section.</summary>
    public Func<Exception, Widget>? OnError { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Placeholder.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (Key is null) throw ctx.Error("Deferred needs a key, because the content replaces the placeholder by its id.");
        // A template would store the placeholder as static text, and the section would never load.
        if (ctx.Shared.Recording is not null) throw new TemplateNotSupportedException("A template can't contain a Deferred section.");

        var keyed = ctx.WithRootId(Key!.Value);
        var start = ctx.Out.Length;
        Placeholder.Render(keyed.WithRootAttrs([("aria-busy", "true")], []));
        var snapped = keyed with { Node = ctx.SnapshotPath() };
        ctx.Shared.Pending.Add(new PendingSection(this, snapped, Placeholder.ExpandsCached(ctx), start, ctx.Out.Length));
    }
}

}

namespace Hyper
{
using Hyper.Nodes;

/// <summary>A placeholder in one render's output, and what is needed to render the content in its place.</summary>
internal sealed record PendingSection(Deferred Widget, RenderContext Context, (bool Width, bool Height) Expands, int Start, int End)
{
    public string Key => Widget.Key!.Value;
}

/// <summary>
/// Shows why a deferred section has no content, in the place of the content. With <c>ScriptRetry</c>, the Retry button
/// has no action of its own, because the region script wires it when it shows a copy of the alert.
/// </summary>
internal sealed record SectionError(string Message, (bool Width, bool Height) Fill, Expr? RetryAction = null, bool ScriptRetry = false) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Fill;

    protected internal override void RenderCore(RenderContext ctx)
    {
        var el = ctx.Element("div", Key, ctx.Layout.Fill(Fill))
            .Class("layout-error")
            .Attr("role", "alert");
        el.Open();
        ctx.Out.AppendUtf8("<span class=\"layout-error-message\">"u8);
        Html.AppendText(ctx.Out, Message);
        ctx.Out.AppendUtf8("</span>"u8);
        if (RetryAction is { } retry)
        {
            ctx.Out.AppendUtf8("<button type=\"button\" class=\"w ui-btn ui-outline layout-error-retry\" data-hyper-retry data-on:click=\""u8);
            Html.AppendAttr(ctx.Out, retry.Code);
            ctx.Out.AppendUtf8("\">Retry</button>"u8);
        }
        else if (ScriptRetry)
        {
            // The region script adds the click handler when it shows a clone of this alert, because it also knows the history option.
            ctx.Out.AppendUtf8("<button type=\"button\" class=\"w ui-btn ui-outline layout-error-retry\" data-hyper-retry-slot>Retry</button>"u8);
        }
        el.Close();
    }
}

/// <summary>Loads deferred sections and renders their content.</summary>
internal static class Sections
{
    /// <summary>
    /// Loads one section and renders its content into a render of its own. The result can hold placeholders
    /// of nested sections. Failures become an error in place of the section, because by then the response
    /// may already be on its way to the browser.
    /// </summary>
    public static async Task<RenderShared> Resolve(PendingSection pending, IReadOnlySet<string>? capture, CancellationToken ct)
    {
        Widget content;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(pending.Context.Request.Options.SectionTimeout);
            try
            {
                content = await pending.Widget.Load(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e)
            {
                var http = pending.Context.Request.Http;
                var correlationId = ErrorCorrelation.IdFor(http);
                ErrorCorrelation.AttachHeader(http, correlationId);
                Log(pending, e, correlationId);
                Expr? retry = HttpMethods.IsGet(http.Request.Method)
                    ? new Expr($"@get({ClientJson.String(PageRenderer.PageUrl(http.Request))}, {Widgets.NoRetry})")
                    : null;
                content = pending.Widget.OnError?.Invoke(e)
                    ?? new SectionError(ErrorCorrelation.SectionErrorMessage(e, http, correlationId), pending.Expands, retry);
            }
        }

        return Render(content, pending, capture);
    }

    private static RenderShared Render(Widget content, PendingSection pending, IReadOnlySet<string>? capture)
    {
        var shared = new RenderShared(capture);
        var ctx = pending.Context with { Shared = shared };
        try
        {
            var expands = content.ExpandsCached(ctx);
            if (expands != pending.Expands)
                throw ctx.Error(
                    $"The content of the deferred section '{pending.Key}' fills {Axes(expands)}, but its placeholder fills {Axes(pending.Expands)}. " +
                    "Give the placeholder the same size behaviour, so that the page keeps its layout when the content arrives.");
            content.Render(ctx);
            shared.ReleaseCaches();
            return shared;
        }
        catch (LayoutException e)
        {
            shared.ReleaseCaches();
            shared.Out.Dispose();
            var fallback = new RenderShared(capture);
            new SectionError(PageRenderer.LayoutErrorText(e, pending.Context.Request.Http), pending.Expands).Render(pending.Context with { Shared = fallback });
            fallback.ReleaseCaches();
            return fallback;
        }
    }

    private static string Axes((bool Width, bool Height) e) => e switch
    {
        (true, true) => "both axes",
        (true, false) => "the width",
        (false, true) => "the height",
        _ => "neither axis",
    };

    private static void Log(PendingSection pending, Exception e, string correlationId)
    {
        var logger = pending.Context.Request.Http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Deferred");
        logger?.LogError(e, "The deferred section {Key} failed to load (CorrelationId: {CorrelationId}).", pending.Key, correlationId);
    }

    /// <summary>
    /// Resolves sections and every section nested in their content, and yields each one as soon as it has rendered.
    /// The caller owns each yielded render and disposes its output.
    /// </summary>
    public static async IAsyncEnumerable<(PendingSection Section, RenderShared Content)> Stream(
        IEnumerable<PendingSection> sections, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var channel = Channel.CreateUnbounded<(PendingSection Section, RenderShared Content)>(
            new UnboundedChannelOptions { SingleReader = true });
        var pending = 0;
        var disposed = 0;

        void CompleteOne()
        {
            if (Interlocked.Decrement(ref pending) == 0)
                channel.Writer.TryComplete();
        }

        void Start(PendingSection p)
        {
            Interlocked.Increment(ref pending);
            _ = Task.Run(async () =>
            {
                try
                {
                    var content = await Resolve(p, null, ct).ConfigureAwait(false);
                    if (Volatile.Read(ref disposed) != 0 || !channel.Writer.TryWrite((p, content)))
                    {
                        content.Out.Dispose();
                        CompleteOne();
                    }
                }
                catch (Exception ex)
                {
                    channel.Writer.TryComplete(ex);
                    CompleteOne();
                }
            });
        }

        foreach (var p in TopLevel(sections)) Start(p);
        if (Volatile.Read(ref pending) == 0)
            channel.Writer.TryComplete();

        try
        {
            await foreach (var (section, content) in channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                // Start nested sections before completing the parent so pending cannot drop to zero early
                // and the parent is always yielded before its children.
                if (content.HasPending)
                    foreach (var nested in TopLevel(content.Pending)) Start(nested);
                CompleteOne();
                yield return (section, content);
            }
        }
        finally
        {
            Interlocked.Exchange(ref disposed, 1);
            channel.Writer.TryComplete();
            while (channel.Reader.TryRead(out var leftover))
                leftover.Content.Out.Dispose();
        }
    }

    /// <summary>
    /// A placeholder can contain a Deferred of its own. That section belongs to the placeholder, which the content
    /// replaces, so only the outermost sections count.
    /// </summary>
    public static IEnumerable<PendingSection> TopLevel(IEnumerable<PendingSection> sections)
    {
        var end = -1;
        foreach (var p in sections.OrderBy(p => p.Start).ThenByDescending(p => p.End))
        {
            if (p.Start < end) continue;
            end = p.End;
            yield return p;
        }
    }

    /// <summary>
    /// Waits for every section in a range of a render's output and returns the range with the content in place of the
    /// placeholders. The result is what the page would have been if every section had loaded before it rendered.
    /// </summary>
    public static async Task<byte[]> Assemble(RenderShared shared, int start, int end, Resolver resolver)
    {
        if (!shared.HasPending) return shared.Out.ToArray(start, end - start);
        var inside = TopLevel(shared.Pending.Where(p => p.Start >= start && p.End <= end)).ToList();
        if (inside.Count == 0) return shared.Out.ToArray(start, end - start);

        var contents = await Task.WhenAll(inside.Select(async p =>
        {
            var content = await resolver.Get(p).ConfigureAwait(false);
            return await Assemble(content, 0, content.Out.Length, resolver).ConfigureAwait(false);
        })).ConfigureAwait(false);

        var output = new HtmlBuffer(end - start + contents.Sum(c => c.Length));
        try
        {
            var at = start;
            for (var i = 0; i < inside.Count; i++)
            {
                output.AppendUtf8(shared.Out.Written[at..inside[i].Start]);
                output.AppendUtf8(contents[i]);
                at = inside[i].End;
            }
            output.AppendUtf8(shared.Out.Written[at..end]);
            return output.ToArray(0, output.Length);
        }
        finally
        {
            output.Dispose();
        }
    }

    /// <summary>
    /// Finds the element with a key, loading deferred sections only when the key isn't in the output that is already there.
    /// </summary>
    public static async Task<Fragment?> Find(RenderShared shared, string key, Resolver resolver)
    {
        if (shared.TryGetCapturedRange(key, out var range))
            return new Fragment(await Assemble(shared, range.Start, range.End, resolver).ConfigureAwait(false), shared.IsSvgCaptured(key));
        if (!shared.HasPending) return null;
        foreach (var p in TopLevel(shared.Pending))
        {
            var content = await resolver.Get(p).ConfigureAwait(false);
            if (await Find(content, key, resolver).ConfigureAwait(false) is { } found) return found;
        }
        return null;
    }
}

/// <summary>The HTML of one keyed element. An SVG shape must be patched in the SVG namespace.</summary>
internal sealed record Fragment(byte[] Html, bool Svg);

/// <summary>Loads each section of one response once, however many fragments need it, and owns the renders.</summary>
internal sealed class Resolver(IReadOnlySet<string>? capture, CancellationToken ct) : IDisposable
{
    private readonly Dictionary<PendingSection, Task<RenderShared>> loads = new(ReferenceEqualityComparer.Instance);
    private readonly Lock gate = new();

    public Task<RenderShared> Get(PendingSection pending)
    {
        lock (gate)
        {
            if (!loads.TryGetValue(pending, out var task))
                loads[pending] = task = Sections.Resolve(pending, capture, ct);
            return task;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            foreach (var task in loads.Values)
                _ = task.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Out.Dispose(); }, TaskScheduler.Default);
            loads.Clear();
        }
    }
}
}
