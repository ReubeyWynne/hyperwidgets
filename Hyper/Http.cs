using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.IO.Pipelines;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hyper;

internal sealed record AssetFile(string Text, byte[] Utf8, string Hash, string ETag, string ContentType)
{
    public static AssetFile Create(string text, string contentType)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        var hash = Convert.ToHexStringLower(SHA256.HashData(utf8).AsSpan(0, 4));
        return new(text, utf8, hash, $"\"{hash}\"", contentType);
    }

    public Task WriteAsync(HttpContext http)
    {
        http.Response.Headers.ETag = ETag;
        http.Response.Headers.CacheControl = http.Request.Query["v"] == Hash
            ? "public, max-age=31536000, immutable"
            : "no-cache";
        if (http.Request.Headers.IfNoneMatch.Contains(ETag))
        {
            http.Response.StatusCode = StatusCodes.Status304NotModified;
            return Task.CompletedTask;
        }
        http.Response.ContentType = ContentType;
        return http.Response.Body.WriteAsync(Utf8, http.RequestAborted).AsTask();
    }
}

/// <summary>Wraps a page body in a layout. The page is passed too, so a layout can show its title.</summary>
public delegate Widget LayoutBuilder(Widget body, Page page);

public sealed record LayoutMetadata(LayoutBuilder Build);

public static class HyperEndpointExtensions
{
    /// <summary>
    /// Wraps every page in this route group (or endpoint) in a layout. Nested groups nest their layouts,
    /// so <c>/settings</c> pages get the site shell and then the settings sidebar.
    /// </summary>
    public static TBuilder WithLayout<TBuilder>(this TBuilder builder, LayoutBuilder layout)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new LayoutMetadata(layout));

    /// <summary>
    /// Maps cacheable, content-hashed endpoints for Hyper's stylesheet (<c>styles.css</c>) and head script
    /// (<c>hyper.js</c>). Once mapped, pages link to these URLs instead of inlining them in <c>&lt;head&gt;</c>.
    /// </summary>
    public static IEndpointRouteBuilder MapHyperAssets(this IEndpointRouteBuilder endpoints, string prefix = "/_hyper")
    {
        var clean = "/" + prefix.Trim('/');
        if (clean == "/") clean = "";
        var options = endpoints.ServiceProvider.GetService<HyperOptions>()
            ?? throw new InvalidOperationException("Call builder.Services.AddHyper() before MapHyperAssets.");
        options.AssetPrefix = clean;
        endpoints.MapGet($"{clean}/styles.css", (HttpContext http) => options.StylesheetAsset.WriteAsync(http));
        endpoints.MapGet($"{clean}/hyper.js", (HttpContext http) => options.ClientScriptAsset.WriteAsync(http));
        return endpoints;
    }
}

/// <summary>
/// A set of changes to the current page, sent as Datastar events. There are two kinds:
/// <list type="bullet">
/// <item>A patch of widgets, such as <see cref="Replace"/> or <see cref="Append(string, Widget)"/>, renders each widget on
/// its own and sends it. The app decides what changed and which elements show it, so nothing renders twice and nothing is
/// compared. A patched widget must render the same alone as inside the page: see the "Patches" section of the docs.</item>
/// <item>A patch of keys, from <see cref="Keys"/>, renders the whole page inside its layouts and sends the elements with
/// those keys.</item>
/// </list>
/// Patches combine with <c>+</c>, and apply in order.
/// </summary>
public sealed class Patch : IResult
{
    private readonly Page? page;
    private readonly string[]? keys;
    private readonly Dictionary<string, object?> signals = [];
    private readonly List<string> scripts = [];
    private readonly List<Insertion> inserts = [];
    private readonly List<Op> ops = [];

    private Patch(Page? page, string[]? keys)
    {
        this.page = page;
        this.keys = keys;
    }

    /// <summary>A patch that changes nothing.</summary>
    public static Patch None => new(null, []);

    /// <summary>Sends only the elements with these keys. Datastar morphs each one into place by id.</summary>
    public static Patch Keys(Page page, params string[] keys) => new(page, keys);

    /// <summary>Sends the whole app. The morph leaves unchanged elements, focus and scroll position alone.</summary>
    public static Patch Morph(Page page) => new(page, null);

    /// <summary>Renders a keyed widget on its own and morphs it into the element with the same key.</summary>
    public static Patch Replace(Widget widget) => None.With(new Op(OpKind.Replace, null, widget));

    /// <summary>Renders a keyed widget and adds it at the end of the element with <paramref name="listKey"/>.</summary>
    public static Patch Append(string listKey, Widget item) => None.With(new Op(OpKind.Append, listKey, item));

    /// <summary>Renders a keyed widget and adds it at the start of the element with <paramref name="listKey"/>.</summary>
    public static Patch Prepend(string listKey, Widget item) => None.With(new Op(OpKind.Prepend, listKey, item));

    /// <summary>Renders a keyed widget and adds it straight after its sibling with <paramref name="afterKey"/>.</summary>
    public static Patch After(string afterKey, Widget item) => None.With(new Op(OpKind.After, afterKey, item));

    /// <summary>Removes the element with this key from the page.</summary>
    public static Patch Remove(string key) => None.With(new Op(OpKind.Remove, key, null));

    /// <summary>Merges values into a signals group in the browser. A null value removes that entry.</summary>
    public static Patch Signals(string group, IReadOnlyDictionary<string, string?> values)
    {
        var patch = None;
        patch.signals[group] = new Dictionary<string, string?>(values);
        return patch;
    }

    /// <summary>Sets a whole signals group in the browser.</summary>
    public static Patch Signals(ClientSignals values)
    {
        var patch = None;
        patch.signals[values.SignalName] = new RawJson(values.ToJson(), values.SignalName);
        return patch;
    }

    /// <summary>The patches one after the other, as one patch.</summary>
    public static Patch Combine(IEnumerable<Patch> patches)
    {
        Patch? result = null;
        foreach (var patch in patches) result = result is null ? patch : result + patch;
        return result ?? None;
    }

    /// <summary>
    /// The two patches one after the other. At most one of them can render a page: combine a patch of keys with patches
    /// of widgets, or patches of widgets with each other.
    /// </summary>
    public static Patch operator +(Patch first, Patch second)
    {
        if (first.page is not null && second.page is not null)
            throw new InvalidOperationException("Only one of the patches can render a page.");
        var result = new Patch(first.page ?? second.page, first.page is not null ? first.keys : second.keys);
        foreach (var p in (ReadOnlySpan<Patch>)[first, second])
        {
            result.ops.AddRange(p.ops);
            result.inserts.AddRange(p.inserts);
            result.scripts.AddRange(p.scripts);
            foreach (var (name, value) in p.signals) result.MergeSignal(name, value);
            result.viewTransition |= p.viewTransition;
        }
        return result;
    }

    private void MergeSignal(string name, object? value)
    {
        if (value is Dictionary<string, string?> entries && signals.GetValueOrDefault(name) is Dictionary<string, string?> earlier)
        {
            var merged = new Dictionary<string, string?>(earlier);
            foreach (var (k, v) in entries) merged[k] = v;
            signals[name] = merged;
        }
        else signals[name] = value;
    }

    /// <summary>Whether the patch sends nothing.</summary>
    public bool IsEmpty => page is null && ops.Count == 0 && signals.Count == 0 && scripts.Count == 0;

    private Patch With(Op op)
    {
        if (op.Widget is { } widget && widget.RegionKey is null)
            throw new ArgumentException($"A patched widget needs a key, so that later patches can find its element. {widget.DisplayName} has none.");
        ops.Add(op);
        return this;
    }

    /// <summary>Sets a signal in the browser, for example to clear an input after a submit.</summary>
    public Patch Set<T>(Signal<T> signal, T value)
    {
        signals[signal.Name] = value;
        return this;
    }

    public Patch Script(string js)
    {
        scripts.Add(js);
        return this;
    }

    /// <summary>
    /// Adds the element with <paramref name="itemKey"/> to the end of the element with <paramref name="listKey"/>.
    /// The item renders inside the page like any other key, so it gets the same CSS as in the full page.
    /// </summary>
    public Patch Append(string listKey, string itemKey) => Insert(itemKey, listKey, "append");

    /// <summary>Adds the element with <paramref name="itemKey"/> to the start of the element with <paramref name="listKey"/>.</summary>
    public Patch Prepend(string listKey, string itemKey) => Insert(itemKey, listKey, "prepend");

    /// <summary>Adds the element with <paramref name="itemKey"/> straight after its sibling with <paramref name="afterKey"/>.</summary>
    public Patch InsertAfter(string afterKey, string itemKey) => Insert(itemKey, afterKey, "after");

    /// <summary>
    /// Asks Datastar to apply the keyed elements inside one view transition. Elements that carry a
    /// <see cref="WidgetModifiers.ViewTransition"/> name animate from their old box to their new one. Browsers without
    /// view transitions, and users who prefer reduced motion, get the patch without animation.
    /// </summary>
    /// <remarks>
    /// Every event with a transition starts a new one and cancels the one before, so the keyed elements go out as one
    /// event. Inserts and removals are separate events, so they apply at once, before the transition captures the old
    /// state, and don't animate. To animate a new or removed item, patch its whole list by key instead.
    /// </remarks>
    public Patch WithViewTransition()
    {
        viewTransition = true;
        return this;
    }

    private bool viewTransition;

    private Patch Insert(string itemKey, string targetKey, string mode)
    {
        if (page is null || keys is null) throw new InvalidOperationException("Only a patch of keys inserts elements by key. Pass the widget instead.");
        inserts.Add(new Insertion(itemKey, SseWriter.IdSelector(targetKey), mode));
        return this;
    }

    private string[] RenderKeys => inserts.Count == 0 ? keys! : [.. keys!, .. inserts.Select(i => i.Key)];

    private Task Send(SseWriter sse, int index, Fragment fragment) =>
        index < keys!.Length
            ? sse.PatchElements(fragment.Html, fragment.Svg)
            : sse.PatchElements(fragment.Html, fragment.Svg, inserts[index - keys.Length].Selector, inserts[index - keys.Length].Mode);

    private async Task SendAll(SseWriter sse, List<Fragment> fragments)
    {
        var merged = viewTransition ? MergedHtml(fragments) : null;
        if (merged is not null)
        {
            // Datastar morphs each top-level element of one event into the element with the same id.
            sse.UseViewTransition = true;
            await sse.PatchElements(merged);
        }
        sse.UseViewTransition = false;
        for (var i = 0; i < fragments.Count; i++)
            if (merged is null || i >= keys!.Length || fragments[i].Svg)
                await Send(sse, i, fragments[i]);
    }

    /// <summary>The HTML of the keyed elements as one event, or null when there is nothing to merge.</summary>
    private byte[]? MergedHtml(List<Fragment> fragments)
    {
        var html = fragments.Take(keys!.Length).Where(f => !f.Svg).Select(f => f.Html).ToArray();
        return html.Length == 0 ? null : [.. html.SelectMany(h => h)];
    }

    private sealed record Insertion(string Key, string Selector, string Mode);

    private enum OpKind { Replace, Append, Prepend, After, Remove }

    private sealed record Op(OpKind Kind, string? Target, Widget? Widget);

    /// <summary>A signals group that is already JSON, such as a <see cref="ClientSignals"/> object.</summary>
    private sealed record RawJson(string Json, string Name);

    /// <summary>Renders each widget of the patch on its own, in the order of the operations.</summary>
    internal async Task<List<Fragment>> RenderWidgets(HttpContext http)
    {
        var fragments = new List<Fragment>();
        foreach (var op in ops)
            if (op.Widget is { } widget)
                fragments.Add(await PageRenderer.AloneAsync(widget, http));
        return fragments;
    }

    /// <summary>Writes the operations, signals and scripts. Returns the bytes of HTML and JSON and the number of events.</summary>
    internal async Task<(int Bytes, int Events)> Write(SseWriter sse, List<Fragment> fragments)
    {
        int bytes = 0, events = 0, next = 0;
        foreach (var op in ops)
        {
            events++;
            if (op.Kind == OpKind.Remove)
            {
                await sse.RemoveElements(SseWriter.IdSelector(op.Target!));
                continue;
            }
            var fragment = fragments[next++];
            bytes += fragment.Html.Length;
            var (selector, mode) = op.Kind switch
            {
                OpKind.Append => (SseWriter.IdSelector(op.Target!), "append"),
                OpKind.Prepend => (SseWriter.IdSelector(op.Target!), "prepend"),
                OpKind.After => (SseWriter.IdSelector(op.Target!), "after"),
                _ => ((string?)null, (string?)null),
            };
            await sse.PatchElements(fragment.Html, fragment.Svg, selector, mode);
        }
        if (signals.Count > 0)
        {
            var json = SignalsJson();
            bytes += json.Length;
            events++;
            await sse.PatchSignals(json);
        }
        foreach (var js in scripts)
        {
            events++;
            await sse.Script(js);
        }
        return (bytes, events);
    }

    private string SignalsJson()
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var w = new System.Text.Json.Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            foreach (var (name, value) in signals)
            {
                w.WritePropertyName(name);
                switch (value)
                {
                    case Dictionary<string, string?> entries:
                        w.WriteStartObject();
                        foreach (var (k, v) in entries)
                            if (v is null) w.WriteNull(k);
                            else w.WriteString(k, v);
                        w.WriteEndObject();
                        break;
                    case RawJson raw:
                        // ToJson writes the group inside an object named after it.
                        using (var doc = System.Text.Json.JsonDocument.Parse(raw.Json))
                            (doc.RootElement.TryGetProperty(raw.Name, out var inner) ? inner : doc.RootElement).WriteTo(w);
                        break;
                    default:
                        w.WriteRawValue(HyperJson.Serialize(value, HyperJson.Plain));
                        break;
                }
            }
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public async Task ExecuteAsync(HttpContext http)
    {
        if (page is null)
        {
            var widgets = await RenderWidgets(http);
            var writer = SseWriter.Start(http);
            await Write(writer, widgets);
            return;
        }

        if (keys is not null && (page.StreamSections ?? HyperOptions.For(http).StreamSections))
        {
            await StreamKeys(http, RenderKeys);
            return;
        }

        // Render and load everything before the response starts, so that an error can still become a 500.
        byte[]? app = null;
        List<Fragment> fragments = [];
        if (keys is null) app = await PageRenderer.AssembledAsync(page, http);
        else fragments = await PageRenderer.FragmentsAsync(page, http, RenderKeys);
        var alone = await RenderWidgets(http);

        var sse = SseWriter.Start(http);
        sse.UseViewTransition = viewTransition;
        if (app is not null) await sse.PatchElements(app);
        else await SendAll(sse, fragments);
        sse.UseViewTransition = false;
        await Write(sse, alone);
    }

    /// <summary>
    /// Sends the elements at once with the placeholders of their deferred sections, then each section as it loads.
    /// The page renders before the response starts, so a layout error in it still becomes a 500. A section that fails
    /// later shows its error in place, as it does on a full page load.
    /// </summary>
    private async Task StreamKeys(HttpContext http, string[] keys)
    {
        var capture = keys.ToHashSet();
        var shared = PageRenderer.Render(PageRenderer.Compose(page!, http), http, capture);
        using var resolver = new Resolver(capture, http.RequestAborted);
        try
        {
            // A key that is inside a section can only be found by loading sections, so that key waits.
            var fragments = new List<Fragment>();
            var later = new List<PendingSection>();
            foreach (var key in keys)
            {
                if (shared.CapturedRanges.TryGetValue(key, out var range))
                {
                    fragments.Add(new Fragment(shared.Out.ToArray(range.Start, range.End - range.Start), shared.SvgCaptured.Contains(key)));
                    later.AddRange(shared.Pending.Where(p => p.Start >= range.Start && p.End <= range.End));
                }
                else
                {
                    fragments.Add(await Sections.Find(shared, key, resolver)
                        ?? throw new InvalidOperationException($"{page!.GetType().Name} rendered no element with the key '{key}'."));
                }
            }
            var alone = await RenderWidgets(http);

            var sse = SseWriter.Start(http);
            await SendAll(sse, fragments);
            await Write(sse, alone);
            await foreach (var (_, content) in Sections.Stream(later.Distinct(), http.RequestAborted))
            {
                try { await sse.PatchElements(content.Out.Written); }
                finally { content.Out.Dispose(); }
            }
        }
        catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
        {
            // The browser left before every section had loaded.
        }
        finally
        {
            shared.Out.Dispose();
        }
    }

    /// <summary>
    /// Keeps the response open and lets the handler send patches over time, for example while a job runs.
    /// The stream ends when the handler returns or the browser disconnects.
    /// </summary>
    public static IResult Stream(Func<PatchStream, CancellationToken, Task> run) => new StreamResult(run);

    internal sealed class StreamResult(Func<PatchStream, CancellationToken, Task> run) : IResult
    {
        public async Task ExecuteAsync(HttpContext http)
        {
            NoteHttp1(http);
            var stream = new PatchStream(http, SseWriter.Start(http));
            try
            {
                await run(stream, http.RequestAborted);
            }
            catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
            {
                // The browser went away. The work that the stream was watching carries on.
            }
        }

        /// <summary>
        /// Logs once for each host when a stream runs over HTTP/1.1. A browser opens at most six HTTP/1.1 connections
        /// to one site, and each open stream holds one of them, so a seventh tab with a stream can't load.
        /// </summary>
        private static void NoteHttp1(HttpContext http)
        {
            if (!HttpProtocol.IsHttp10(http.Request.Protocol) && !HttpProtocol.IsHttp11(http.Request.Protocol)) return;
            var options = HyperOptions.For(http);
            if (Interlocked.Exchange(ref options.NotedHttp1, 1) == 1) return;
            http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Streams").LogInformation(
                "A stream is running over {Protocol}. Browsers open at most six HTTP/1.1 connections to a site, and each " +
                "open stream holds one, so a seventh tab with a stream can't load. Serve the app over HTTPS, where " +
                "browsers use HTTP/2, or behind a proxy that speaks HTTP/2 to browsers.", http.Request.Protocol);
        }
    }
}

/// <summary>An open SSE response that a handler writes patches to.</summary>
public sealed class PatchStream
{
    private readonly HttpContext http;
    private readonly SseWriter sse;

    internal PatchStream(HttpContext http, SseWriter sse)
    {
        this.http = http;
        this.sse = sse;
    }

    /// <summary>What this stream has rendered and sent so far.</summary>
    public PatchStreamStats Stats { get; } = new();

    /// <summary>
    /// The id of the last event that the browser received before it reconnected, from the <c>Last-Event-ID</c> header,
    /// or null on a first connection. Send each patch with an id, such as the revision of the state that it shows, and
    /// a stream that reconnects can resume from that point.
    /// </summary>
    public string? LastEventId => http.Request.Headers["Last-Event-ID"] is { Count: > 0 } id ? id.ToString() : null;

    /// <summary>
    /// Renders each widget of the patch on its own and sends the patch. <paramref name="id"/> becomes the SSE event id,
    /// which the browser sends back as <see cref="LastEventId"/> when it reconnects.
    /// </summary>
    public async Task Send(Patch patch, string? id = null)
    {
        if (patch.IsEmpty)
        {
            if (id is not null) await sse.Id(id);
            return;
        }
        var started = Stopwatch.GetTimestamp();
        var fragments = await patch.RenderWidgets(http);
        if (fragments.Count > 0) Stats.AddRender(Stopwatch.GetElapsedTime(started));
        Stats.AddPatches(await patch.Write(sse, fragments));
        if (id is not null) await sse.Id(id);
    }

    /// <summary>Sends several patches as one batch, in order.</summary>
    public Task Send(IEnumerable<Patch> patches, string? id = null) => Send(Patch.Combine(patches), id);

    /// <summary>Re-renders the page inside its layouts and sends the elements with these keys.</summary>
    public async Task Keys(Page page, params string[] keys)
    {
        var started = Stopwatch.GetTimestamp();
        var fragments = await PageRenderer.FragmentsAsync(page, http, keys);
        Stats.AddRender(Stopwatch.GetElapsedTime(started));
        foreach (var fragment in fragments)
        {
            Stats.AddPatches(fragment.Html.Length);
            await sse.PatchElements(fragment.Html, fragment.Svg);
        }
    }

    /// <summary>Sets a signals group in the browser, for values that change too often to be worth a render.</summary>
    public Task Signals(ClientSignals values) => sse.PatchSignals(values.ToJson());
}

/// <summary>Counts what one patch stream has rendered and sent.</summary>
public sealed class PatchStreamStats
{
    /// <summary>How many times the stream rendered widgets for a patch.</summary>
    public int Renders { get; private set; }

    /// <summary>How many SSE events the stream sent.</summary>
    public int Patches { get; private set; }

    /// <summary>The bytes of HTML and JSON that the stream sent, without the SSE framing.</summary>
    public long Bytes { get; private set; }

    public TimeSpan RenderTime { get; private set; }
    public TimeSpan LastRender { get; private set; }

    internal void AddRender(TimeSpan time)
    {
        Renders++;
        RenderTime += time;
        LastRender = time;
    }

    internal void AddPatches(int bytes, int events = 1)
    {
        Patches += events;
        Bytes += bytes;
    }

    internal void AddPatches((int Bytes, int Events) sent) => AddPatches(sent.Bytes, sent.Events);
}

internal static class PageRenderer
{
    public static bool IsDatastarRequest(HttpContext http) =>
        http.Request.Headers["Datastar-Request"] == "true";

    /// <summary>
    /// The address of the page that a request shows: its path and query string, without the <c>datastar</c>
    /// parameter, which carries the signals of a Datastar GET request.
    /// </summary>
    public static string PageUrl(HttpRequest request)
    {
        var path = request.PathBase.Add(request.Path).ToUriComponent() is { Length: > 0 } p ? p : "/";
        var query = request.QueryString.Value;
        if (string.IsNullOrEmpty(query)) return path;
        var kept = query[1..].Split('&').Where(part => part.Length > 0 && part != "datastar" && !part.StartsWith("datastar=", StringComparison.Ordinal));
        var rest = string.Join('&', kept);
        return rest.Length == 0 ? path : path + "?" + rest;
    }

    /// <summary>Wraps the page in the layouts of its endpoint, innermost first.</summary>
    public static Widget Compose(Page page, HttpContext http)
    {
        var layouts = http.GetEndpoint()?.Metadata.GetOrderedMetadata<LayoutMetadata>() ?? [];
        Widget tree = page;
        for (var i = layouts.Count - 1; i >= 0; i--)
            tree = layouts[i].Build(tree, page);
        return tree;
    }

    /// <summary>
    /// The UTF-8 HTML of the elements with the given keys, with every deferred section inside them loaded.
    /// A section outside the requested elements loads only when a key isn't found anywhere else.
    /// </summary>
    public static async Task<List<Fragment>> FragmentsAsync(Page page, HttpContext http, string[] keys)
    {
        var capture = keys.ToHashSet();
        var shared = Render(Compose(page, http), http, capture);
        using var resolver = new Resolver(capture, http.RequestAborted);
        try
        {
            var fragments = new List<Fragment>(keys.Length);
            foreach (var key in keys)
            {
                var fragment = await Sections.Find(shared, key, resolver)
                    ?? throw new InvalidOperationException($"{page.GetType().Name} rendered no element with the key '{key}'.");
                fragments.Add(fragment);
            }
            return fragments;
        }
        finally
        {
            shared.Out.Dispose();
        }
    }

    /// <summary>
    /// Renders one keyed widget on its own, in the layout context of a patch, and returns its HTML with every deferred
    /// section inside it loaded. No page renders around it, so the widget must render the same alone as in the page.
    /// </summary>
    public static async Task<Fragment> AloneAsync(Widget widget, HttpContext http)
    {
        var key = widget.RegionKey!;
        var capture = new HashSet<string> { key };
        var shared = new RenderShared(capture);
        var ctx = new RenderContext { Shared = shared, Build = new BuildContext(http), Layout = LayoutContext.Patch };
        try
        {
            widget.Render(ctx);
        }
        catch
        {
            shared.Out.Dispose();
            throw;
        }
        finally
        {
            shared.ReleaseCaches();
        }
        using var resolver = new Resolver(capture, http.RequestAborted);
        try
        {
            return await Sections.Find(shared, key, resolver)
                ?? throw new InvalidOperationException($"{widget.DisplayName} rendered no element with its key '{key}'.");
        }
        finally
        {
            shared.Out.Dispose();
        }
    }

    /// <summary>The whole app element, after every deferred section has loaded.</summary>
    public static async Task<byte[]> AssembledAsync(Page page, HttpContext http)
    {
        var shared = Render(Compose(page, http), http);
        using var resolver = new Resolver(null, http.RequestAborted);
        try
        {
            return await Sections.Assemble(shared, 0, shared.Out.Length, resolver);
        }
        finally
        {
            shared.Out.Dispose();
        }
    }

    /// <summary>Renders the tree inside the root element, which fills the viewport.</summary>
    public static RenderShared Render(Widget tree, HttpContext http, IReadOnlySet<string>? capture = null)
    {
        var shared = new RenderShared(capture);
        var ctx = new RenderContext { Shared = shared, Build = new BuildContext(http) };
        try
        {
            var root = ctx.Element("div", "app", (false, false));
            root.Open();
            tree.Render(ctx.Child(LayoutContext.Viewport));
            root.Close();
        }
        catch
        {
            shared.Out.Dispose();
            throw;
        }
        finally
        {
            shared.ReleaseCaches();
        }
        return shared;
    }

    public static async Task WritePageAsync(Page page, HttpContext http)
    {
        bool datastar = IsDatastarRequest(http);
        RenderShared? shared = null;
        byte[]? error = null;
        try
        {
            shared = Render(Compose(page, http), http);
        }
        catch (LayoutException e)
        {
            // Like Flutter's red error screen: show the rule that broke and where.
            if (!datastar) http.Response.StatusCode = StatusCodes.Status500InternalServerError;
            error = Encoding.UTF8.GetBytes($"""<div id="app" class="w" style="padding:24px"><div class="w layout-error">Layout error: {Html.Text(e.Reason)}{"\n\n"}at {Html.Text(e.WidgetPath)}</div></div>""");
        }

        try
        {
            var stream = shared is { Pending.Count: > 0 } && (page.StreamSections ?? HyperOptions.For(http).StreamSections);
            byte[]? assembled = null;
            if (shared is { Pending.Count: > 0 } && !stream)
            {
                using var resolver = new Resolver(null, http.RequestAborted);
                assembled = await Sections.Assemble(shared, 0, shared.Out.Length, resolver);
            }

            if (datastar)
            {
                // A link click: morph the new page into the old one, then update the title and the URL.
                var sse = SseWriter.Start(http);
                if (error is not null) await sse.PatchElements(error);
                else if (assembled is not null) await sse.PatchElements(assembled);
                else await sse.PatchElements(shared!.Out.Written);
                // A Back or Forward fetch already shows its URL, so the comparison stops it from adding an entry.
                var url = ClientJson.String(PageUrl(http.Request));
                await sse.Script(
                    $"document.title = {ClientJson.String(page.Title)}; window.hyperUrl = {url}; " +
                    $"if (location.pathname + location.search !== {url}) history.pushState(null, '', {url});");
                // Each section patches its placeholder by id as soon as it has loaded.
                if (stream)
                {
                    await foreach (var (_, content) in Sections.Stream(shared!.Pending, http.RequestAborted))
                    {
                        try { await sse.PatchElements(content.Out.Written); }
                        finally { content.Out.Dispose(); }
                    }
                }
                return;
            }

            // The rendered HTML is already UTF-8, so it is copied to the response without another encoding pass.
            http.Response.ContentType = "text/html; charset=utf-8";
            var w = new Utf8Writer(http.Response.BodyWriter);
            var head = DocumentHead.For(HyperOptions.For(http), BuildContext.ReadThemeMode(http));
            w.WriteBytes(head.BeforeTitle);
            w.Write(Html.Text(page.Title));
            var nonce = http.GetScriptNonce();
            w.WriteBytes(head.AfterTitleFor(nonce));
            if (error is not null) w.WriteBytes(error);
            else if (assembled is not null) w.WriteBytes(assembled);
            else w.WriteBytes(shared!.Out.Written);

            if (stream)
            {
                // The shell goes out now. Each section follows in a template, and a script moves it into its placeholder.
                await w.FlushAsync();
                await foreach (var (section, content) in Sections.Stream(shared!.Pending, http.RequestAborted))
                {
                    try
                    {
                        w.WriteBytes("\n<template>"u8);
                        w.WriteBytes(content.Out.Written);
                        w.WriteBytes("</template><script"u8);
                        if (nonce is not null) w.Write($" nonce=\"{nonce}\"");
                        w.WriteBytes(">hyperFill("u8);
                        w.Write(HyperJson.String(section.Key));
                        w.WriteBytes(")</script>"u8);
                        await w.FlushAsync();
                    }
                    finally
                    {
                        content.Out.Dispose();
                    }
                }
            }
            w.WriteBytes("\n</body>\n</html>\n"u8);
            await w.FlushAsync();
        }
        catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
        {
            // The browser left before every section had loaded.
        }
        finally
        {
            shared?.Out.Dispose();
        }
    }
}

/// <summary>
/// The document head as UTF-8 bytes. It only changes when <see cref="HyperOptions.DatastarUrl"/>, the asset prefix
/// or the themes change, so it is encoded once for each theme mode instead of on every request. Only the title varies.
/// </summary>
internal sealed record DocumentHead(string DatastarUrl, AssetFile Stylesheet, string? AssetPrefix, byte[] BeforeTitle, byte[] AfterTitle)
{
    public IReadOnlyList<string> Modules { get; init; } = [];

    public IReadOnlyList<string> Stylesheets { get; init; } = [];

    public AssetFile? Script { get; init; }

    /// <summary>The text after the title, with <see cref="NonceMarker"/> where each script tag takes its nonce.</summary>
    private string AfterTitleText { get; init; } = "";

    // A control character can't come from a URL or a module path that the head writes.
    private const string NonceMarker = "\u0001nonce\u0001";

    /// <summary>The bytes after the title. A response with a nonce encodes them again, because each nonce is new.</summary>
    public byte[] AfterTitleFor(string? nonce) =>
        nonce is null ? AfterTitle : Encoding.UTF8.GetBytes(AfterTitleText.Replace(NonceMarker, $" nonce=\"{nonce}\""));


    /// <summary>
    /// Back and Forward fetch the page at the new URL as a patch, instead of loading a new document, so the
    /// signals in the browser stay. A change to the hash alone also fires popstate, so the URL is compared first.
    /// </summary>
    internal const string PopState =
        "const url = location.pathname + location.search; if (url !== window.hyperUrl) { window.hyperUrl = url; @get(url) }";

    /// <summary>
    /// The mode that the user picked goes into the first response, so the page never shows the other mode
    /// before a script runs.
    /// </summary>
    public static DocumentHead For(HyperOptions options, ThemeMode mode)
    {
        var url = options.DatastarUrl;
        var css = options.StylesheetAsset;
        var prefix = options.AssetPrefix;
        var modules = options.Modules;
        var sheets = options.Stylesheets;
        if (options.Heads[(int)mode] is { } c
            && c.DatastarUrl == url
            && ReferenceEquals(c.Stylesheet, css)
            && ReferenceEquals(c.Script, options.ClientScriptAsset)
            && c.AssetPrefix == prefix
            && ReferenceEquals(c.Modules, modules)
            && ReferenceEquals(c.Stylesheets, sheets))
            return c;

        var (html, scheme) = mode switch
        {
            ThemeMode.Light => ("<html lang=\"en\" data-theme=\"light\">", "light"),
            ThemeMode.Dark => ("<html lang=\"en\" data-theme=\"dark\">", "dark"),
            _ => ("<html lang=\"en\">", "light dark"),
        };
        var before = $$"""
            <!doctype html>
            {{html}}
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="color-scheme" content="{{scheme}}">
            <title>
            """;
        var js = options.ClientScriptAsset;
        var styleAndScript = prefix is not null
            ? $"""
              <link rel="stylesheet" href="{Html.Attr(prefix)}/styles.css?v={css.Hash}">
              <script{NonceMarker} src="{Html.Attr(prefix)}/hyper.js?v={js.Hash}"></script>
              """
            : $"""
              <style>{css.Text}</style>
              <script{NonceMarker}>{js.Text}</script>
              """;
        var importMap = "{\"imports\":{\"datastar\":" + HyperJson.String(url) + "}}";
        var after = $$"""
            </title>
            {{styleAndScript}}
            {{string.Concat(sheets.Select(u => $"<style>@import url({HyperJson.String(u)}) layer(hw.app);</style>\n"))}}
            <script{{NonceMarker}} type="importmap">{{importMap}}</script>
            <script{{NonceMarker}} type="module" async src="{{Html.Attr(url)}}"></script>
            {{string.Concat(modules.Select(m => $"<script{NonceMarker} type=\"module\" src=\"{Html.Attr(m)}\"></script>\n"))}}</head>
            <body data-on:popstate__window="{{Html.Attr(PopState)}}">
            """;
        var head = new DocumentHead(url, css, prefix, Encoding.UTF8.GetBytes(before), Encoding.UTF8.GetBytes(after.Replace(NonceMarker, "")))
        {
            Modules = modules,
            Stylesheets = sheets,
            Script = js,
            AfterTitleText = after,
        };
        options.Heads[(int)mode] = head;
        return head;
    }

    /// <summary>
    /// Handles streamed deferred sections (<c>hyperFill</c>), client-only theme cycling (<c>hyperTheme</c>),
    /// and the URL that Back and Forward compare against. Served as <c>hyper.js</c> when <see cref="HyperEndpointExtensions.MapHyperAssets"/>
    /// is called, or inlined otherwise.
    /// </summary>
    internal const string ClientScript = """
        window.hyperFill = (id) => {
          const script = document.currentScript, template = script.previousElementSibling;
          document.getElementById(id)?.replaceWith(template.content);
          template.remove();
          script.remove();
        };
        window.hyperTheme = {
          cycle() {
            const html = document.documentElement;
            const next = { light: 'dark', dark: 'system' }[html.dataset.theme] ?? 'light';
            const meta = document.querySelector('meta[name=color-scheme]');
            if (next === 'system') {
              delete html.dataset.theme;
              document.cookie = 'hw-theme=; path=/; max-age=0; samesite=lax';
            } else {
              html.dataset.theme = next;
              document.cookie = `hw-theme=${next}; path=/; max-age=31536000; samesite=lax`;
            }
            if (meta) meta.content = next === 'system' ? 'light dark' : next;
          },
        };
        window.hyperUrl = location.pathname + location.search;
        """;
}

/// <summary>Encodes text straight into the response's pipe, so that no intermediate strings are needed.</summary>
internal sealed class Utf8Writer(PipeWriter writer)
{
    private readonly Encoder encoder = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetEncoder();

    public void Write(ReadOnlySpan<char> text) => encoder.Convert(text, writer, flush: false, out _, out _);

    public void Write(string text) => Write(text.AsSpan());

    public void WriteBytes(ReadOnlySpan<byte> bytes) => writer.Write(bytes);

    public async Task FlushAsync()
    {
        encoder.Convert(ReadOnlySpan<char>.Empty, writer, flush: true, out _, out _);
        await writer.FlushAsync();
    }
}

/// <summary>Writes Datastar's two SSE event types. This is the whole server side of the protocol.</summary>
internal sealed class SseWriter(HttpResponse response)
{
    /// <summary>Whether Datastar applies each element patch inside a view transition.</summary>
    public bool UseViewTransition { get; set; }

    /// <summary>
    /// Sets the last event id, in a block of its own after the events that it covers. The browser keeps the id and
    /// sends it as <c>Last-Event-ID</c> when it reconnects. A block with no data dispatches no event.
    /// </summary>
    public Task Id(string id)
    {
        var w = new Utf8Writer(response.BodyWriter);
        w.Write("id: ");
        w.Write(id);
        w.Write("\n\n");
        return w.FlushAsync();
    }

    public static SseWriter Start(HttpContext http)
    {
        http.Response.ContentType = "text/event-stream";
        http.Response.Headers.CacheControl = "no-cache";
        // Each event must reach the browser when it is flushed, even behind middleware that buffers responses.
        http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        return new SseWriter(http.Response);
    }

    public Task PatchElements(string html, string? selector = null, string? mode = null)
    {
        var w = new Utf8Writer(response.BodyWriter);
        WriteElements(w, html.AsSpan(), selector, mode, UseViewTransition, last: true);
        return w.FlushAsync();
    }

    /// <summary>
    /// Sends HTML that is already UTF-8. Each new line needs its own "data: elements " prefix. An SVG shape goes in the
    /// SVG namespace, because Datastar would otherwise parse a lone shape such as a <c>g</c> element as HTML.
    /// </summary>
    public Task PatchElements(ReadOnlySpan<byte> html, bool svg = false, string? selector = null, string? mode = null)
    {
        var w = new Utf8Writer(response.BodyWriter);
        w.WriteBytes("event: datastar-patch-elements\n"u8);
        if (selector is not null) { w.Write("data: selector "); w.Write(selector); w.Write("\n"); }
        if (mode is not null) { w.Write("data: mode "); w.Write(mode); w.Write("\n"); }
        if (UseViewTransition) w.WriteBytes("data: useViewTransition true\n"u8);
        if (svg) w.WriteBytes("data: namespace svg\n"u8);
        w.WriteBytes("data: elements "u8);
        int i;
        while ((i = html.IndexOf((byte)'\n')) >= 0)
        {
            var line = html[..i];
            if (line is [.., (byte)'\r']) line = line[..^1];
            w.WriteBytes(line);
            w.WriteBytes("\ndata: elements "u8);
            html = html[(i + 1)..];
        }
        w.WriteBytes(html);
        w.WriteBytes("\n\n"u8);
        return w.FlushAsync();
    }

    private static void WriteElements(Utf8Writer w, ReadOnlySpan<char> html, string? selector, string? mode, bool viewTransition, bool last)
    {
        w.Write("event: datastar-patch-elements\n");
        if (selector is not null) { w.Write("data: selector "); w.Write(selector); w.Write("\n"); }
        if (mode is not null) { w.Write("data: mode "); w.Write(mode); w.Write("\n"); }
        if (viewTransition) w.Write("data: useViewTransition true\n");
        w.Write("data: elements ");
        WriteLines(w, html);
        if (last) w.Write("\n\n");
    }

    /// <summary>Writes HTML that may contain line breaks. Each new line needs its own "data: elements " prefix.</summary>
    private static void WriteLines(Utf8Writer w, ReadOnlySpan<char> html)
    {
        int i;
        while ((i = html.IndexOf('\n')) >= 0)
        {
            w.Write(html[..i].TrimEnd('\r'));
            w.Write("\ndata: elements ");
            html = html[(i + 1)..];
        }
        w.Write(html);
    }

    /// <summary>Removes the elements that match a CSS selector.</summary>
    public Task RemoveElements(string selector)
    {
        var w = new Utf8Writer(response.BodyWriter);
        w.Write("event: datastar-patch-elements\ndata: selector ");
        w.Write(selector);
        w.Write(UseViewTransition ? "\ndata: mode remove\ndata: useViewTransition true\n\n" : "\ndata: mode remove\n\n");
        return w.FlushAsync();
    }

    /// <summary>A CSS selector for the element with an id. Ids that aren't plain identifiers use an attribute selector.</summary>
    public static string IdSelector(string id)
    {
        var plain = id.Length > 0 && !char.IsAsciiDigit(id[0]) && id[0] != '-';
        foreach (var c in id) plain &= char.IsAsciiLetterOrDigit(c) || c is '-' or '_';
        return plain ? "#" + id : "[id=\"" + id.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\a ") + "\"]";
    }

    public Task PatchSignals(string json)
    {
        var w = new Utf8Writer(response.BodyWriter);
        w.Write("event: datastar-patch-signals\ndata: signals ");
        w.Write(json);
        w.Write("\n\n");
        return w.FlushAsync();
    }

    /// <summary>
    /// Runs code by appending an element to the body whose <c>data-init</c> runs it, then removes the element.
    /// Datastar evaluates the code, so it runs under a policy without <c>'unsafe-inline'</c>, which a script element
    /// patched into the page would need. Datastar reads <c>$name</c> and <c>@name(</c> in it as signals and actions.
    /// </summary>
    public Task Script(string js) =>
        PatchElements($"<div hidden data-init=\"{Html.Attr(js + "; el.remove()")}\"></div>", selector: "body", mode: "append");
}
