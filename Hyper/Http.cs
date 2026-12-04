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
/// An SSE response that updates part of the current page. Both kinds of patch re-render the page inside
/// its layouts. That way, every element gets the same layout context, and therefore the same CSS,
/// that it had in the full page.
/// </summary>
public sealed class Patch : IResult
{
    private readonly Page page;
    private readonly string[]? keys;
    private readonly Dictionary<string, object?> signals = [];
    private readonly List<string> scripts = [];
    private readonly List<Insertion> inserts = [];
    private readonly List<string> removals = [];

    private Patch(Page page, string[]? keys)
    {
        this.page = page;
        this.keys = keys;
    }

    /// <summary>Sends only the elements with these keys. Datastar morphs each one into place by id.</summary>
    public static Patch Keys(Page page, params string[] keys) => new(page, keys);

    /// <summary>Sends the whole app. The morph leaves unchanged elements, focus and scroll position alone.</summary>
    public static Patch Morph(Page page) => new(page, null);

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

    /// <summary>Removes the element with this key from the page.</summary>
    public Patch Remove(string key)
    {
        removals.Add(key);
        return this;
    }

    private Patch Insert(string itemKey, string targetKey, string mode)
    {
        if (keys is null) throw new InvalidOperationException("Patch.Morph sends the whole app, so it has no separate inserts.");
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

    public async Task ExecuteAsync(HttpContext http)
    {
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

        var sse = SseWriter.Start(http);
        sse.UseViewTransition = viewTransition;
        if (app is not null) await sse.PatchElements(app);
        else await SendAll(sse, fragments);
        sse.UseViewTransition = false;
        await Finish(sse);
    }

    /// <summary>
    /// Sends the elements at once with the placeholders of their deferred sections, then each section as it loads.
    /// The page renders before the response starts, so a layout error in it still becomes a 500. A section that fails
    /// later shows its error in place, as it does on a full page load.
    /// </summary>
    private async Task StreamKeys(HttpContext http, string[] keys)
    {
        var capture = keys.ToHashSet();
        var shared = PageRenderer.Render(PageRenderer.Compose(page, http), http, capture);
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
                        ?? throw new InvalidOperationException($"{page.GetType().Name} rendered no element with the key '{key}'."));
                }
            }

            var sse = SseWriter.Start(http);
            await SendAll(sse, fragments);
            await Finish(sse);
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

    private async Task Finish(SseWriter sse)
    {
        // A morph of the whole app already leaves out removed elements.
        if (keys is not null)
            foreach (var key in removals)
                await sse.RemoveElements(SseWriter.IdSelector(key));
        if (signals.Count > 0)
            await sse.PatchSignals(HyperJson.Serialize(signals, HyperJson.Plain));
        foreach (var js in scripts)
            await sse.Script(js);
    }

    /// <summary>
    /// Keeps the response open and lets the handler send patches over time, for example while a job runs.
    /// The stream ends when the handler returns or the browser disconnects.
    /// </summary>
    public static IResult Stream(Func<PatchStream, CancellationToken, Task> run) => new StreamResult(run);

    /// <summary>
    /// Keeps a page live. The response stays open. After each change that <paramref name="feed"/> publishes, it renders
    /// the page that <paramref name="page"/> returns, once, and sends the parts that <see cref="Page.Live"/> names whose
    /// HTML changed. A burst of changes costs one render, because each render uses the latest state. The stream ends
    /// when the browser disconnects or <paramref name="page"/> returns null.
    /// </summary>
    public static LiveResult Live(ChangeFeed feed, Func<Page?> page) => new(feed, page);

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
    private readonly Dictionary<string, Fragment> sent = [];
    private readonly Dictionary<string, string[]> lists = [];

    internal PatchStream(HttpContext http, SseWriter sse)
    {
        this.http = http;
        this.sse = sse;
    }

    /// <summary>What this stream has rendered and sent so far.</summary>
    public PatchStreamStats Stats { get; } = new();

    /// <summary>Re-renders the page inside its layouts and sends the elements with these keys.</summary>
    public async Task Keys(Page page, params string[] keys)
    {
        var fragments = await Render(page, keys);
        for (var i = 0; i < keys.Length; i++)
        {
            sent[keys[i]] = fragments[i];
            await Send(fragments[i]);
        }
    }

    /// <summary>
    /// Re-renders the page inside its layouts and sends only the keyed elements whose HTML differs from what this stream
    /// sent last. Returns how many elements it sent.
    /// </summary>
    public Task<int> Changed(Page page, params string[] keys) => Update(page, Changes.All, keys);

    /// <summary>
    /// Keeps a keyed list in step with the page. <paramref name="itemKeys"/> are the keys of the list's items in the
    /// order that the page renders them. The first call sends the whole list. Each later call removes the items that
    /// left, inserts each new item after the item before it, and sends the existing items whose HTML changed.
    /// When the items that stayed change their order, the call sends the whole list again. Returns how many patches it sent.
    /// </summary>
    /// <remarks>
    /// Don't pass the list's key or its items' keys to <see cref="Changed"/> on the same stream, because the two
    /// methods would each send the same elements. To update keyed elements and lists together, call
    /// <see cref="Update"/>, which renders the page once for both.
    /// </remarks>
    public Task<int> List(Page page, string listKey, IEnumerable<string> itemKeys) =>
        Update(page, Changes.All, [], new LiveList(listKey, itemKeys));

    /// <summary>
    /// Renders the page once and sends what changed. Each key in <paramref name="keys"/> is sent when its HTML differs
    /// from what this stream sent last. Each list removes the items that left and inserts the new ones. Of the items
    /// that stayed, the call renders only the ones that <paramref name="changes"/> names, so a change to one row sends
    /// that row alone. Returns how many patches it sent.
    /// </summary>
    public Task<int> Update(Page page, Changes changes, IReadOnlyList<string> keys, params LiveList[] lists) =>
        Update(page, changes, new LiveParts(keys, lists));

    /// <summary>
    /// Sends what changed in the page's live parts. A region or list that can build its own widget renders on its own,
    /// in the layout context that it had in the last full render of the page, so a change costs the regions and rows
    /// that it touches rather than the whole page. The stream renders the whole page only when a part has no builder or
    /// no recorded context yet, such as on the first update. Returns how many patches it sent.
    /// </summary>
    public async Task<int> Update(Page page, Changes changes, LiveParts parts)
    {
        // Work out each list's patches first, so that one pass renders every key that they need.
        var plans = new List<ListPlan>(parts.Lists.Count);
        var wanted = new List<string>();
        var seen = new HashSet<string>();
        var builders = new Dictionary<string, Func<Widget>>();
        void Want(string key)
        {
            if (seen.Add(key)) wanted.Add(key);
        }

        foreach (var region in parts.Regions)
        {
            Want(region.Key);
            builders[region.Key] = region.Build;
        }
        foreach (var key in parts.Keys) Want(key);
        foreach (var list in parts.Lists)
        {
            var items = list.Items.ToArray();
            if (items.Distinct().Count() != items.Length)
                throw new ArgumentException($"The items of '{list.Key}' have duplicate keys.", nameof(parts));
            if (list.Build is { } buildList) builders[list.Key] = buildList;
            if (list.BuildItem is { } buildItem)
                foreach (var item in items) builders[item] = () => buildItem(item);

            this.lists.TryGetValue(list.Key, out var previous);
            var moved = previous is null ? null : Moves(previous, items);
            if (previous is null || moved!.Count * 2 > items.Length)
            {
                // The first update, or an order that changed too much to move rows one at a time: the whole list goes.
                plans.Add(new ListPlan(list.Key, items, null, []));
                Want(list.Key);
                foreach (var item in items) Want(item);
                continue;
            }
            plans.Add(new ListPlan(list.Key, items, previous, moved));
            var before = previous.ToHashSet();
            // A list that builds its items renders the items whose data differs from last time, and a list of keys alone
            // renders the items that the change names.
            foreach (var item in items)
                if (!before.Contains(item) || moved.Contains(item)
                    || (list.SourceOf is { } source ? !sources.TryGetValue(item, out var last) || !Equals(last, source(item)) : changes.Includes(item)))
                    Want(item);
        }

        var signalCount = await SendSignals(parts.Signals);
        var removals = plans.Where(p => p.Previous is not null).Sum(p => p.Previous!.Except(p.Items).Count());
        if (wanted.Count == 0 && removals == 0) return signalCount;

        var fragments = wanted.Count == 0 ? [] : await Render(page, [.. wanted], builders, plans);

        var count = signalCount;
        foreach (var key in parts.Regions.Select(r => r.Key).Concat(parts.Keys))
            if (await SendIfChanged(key, fragments[key])) count++;

        // Remember each item's data, so that the next update can skip the items whose data stayed the same.
        foreach (var list in parts.Lists)
            if (list.SourceOf is { } source)
                foreach (var item in list.Items) sources[item] = source(item);

        foreach (var (listKey, items, previous, moved) in plans)
        {
            this.lists[listKey] = items;
            if (previous is null)
            {
                foreach (var item in items) sent[item] = fragments[item];
                if (await SendIfChanged(listKey, fragments[listKey])) count++;
                continue;
            }

            var current = items.ToHashSet();
            foreach (var key in previous)
            {
                if (current.Contains(key)) continue;
                sent.Remove(key);
                sources.Remove(key);
                built.Remove(key);
                contexts.Remove(key);
                await sse.RemoveElements(SseWriter.IdSelector(key));
                Stats.AddPatch(0);
                count++;
            }

            var before = previous.ToHashSet();
            for (var i = 0; i < items.Length; i++)
            {
                var key = items[i];
                if (!fragments.TryGetValue(key, out var fragment)) continue;
                var isMoved = moved.Contains(key);
                if (!before.Contains(key) || isMoved)
                {
                    // The item before this one is already in place, because the loop goes in order.
                    if (isMoved)
                    {
                        await sse.RemoveElements(SseWriter.IdSelector(key));
                        Stats.AddPatch(0);
                        count++;
                    }
                    var (selector, mode) = i == 0 ? (SseWriter.IdSelector(listKey), "prepend") : (SseWriter.IdSelector(items[i - 1]), "after");
                    sent[key] = fragment;
                    Stats.AddPatch(fragment.Html.Length);
                    await sse.PatchElements(fragment.Html, fragment.Svg, selector, mode);
                    count++;
                }
                else if (await SendIfChanged(key, fragment)) count++;
            }
        }
        return count;
    }

    private sealed record ListPlan(string Key, string[] Items, string[]? Previous, HashSet<string> Moved);

    private readonly Dictionary<string, object?> sources = [];
    private readonly Dictionary<string, Dictionary<string, string>> signalValues = [];

    /// <summary>Sends the entries of each signal group that changed since the last call, in one patch. A removed entry becomes null.</summary>
    private async Task<int> SendSignals(IReadOnlyList<LiveSignals> groups)
    {
        if (groups.Count == 0) return 0;
        var changed = new List<KeyValuePair<string, string>>();
        foreach (var group in groups)
        {
            if (!signalValues.TryGetValue(group.Name, out var last)) signalValues[group.Name] = last = [];
            var diff = new List<(string Key, string? Value)>();
            foreach (var (key, value) in group.Values)
                if (!last.TryGetValue(key, out var old) || old != value) diff.Add((key, value));
            foreach (var key in last.Keys)
                if (!group.Values.ContainsKey(key)) diff.Add((key, null));
            if (diff.Count == 0) continue;
            foreach (var (key, value) in diff)
                if (value is null) last.Remove(key); else last[key] = value;
            changed.Add(new(group.Name, WriteGroup(diff)));
        }
        if (changed.Count == 0) return 0;
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (name, group) in changed)
            {
                writer.WritePropertyName(name);
                writer.WriteRawValue(group, skipInputValidation: true);
            }
            writer.WriteEndObject();
        }
        var json = Encoding.UTF8.GetString(buffer.WrittenSpan);
        Stats.AddPatch(json.Length);
        await sse.PatchSignals(json);
        return 1;
    }

    private static string WriteGroup(List<(string Key, string? Value)> entries)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            foreach (var (key, value) in entries)
                if (value is null) json.WriteNull(key); else json.WriteString(key, value);
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private async Task<bool> SendIfChanged(string key, Fragment fragment)
    {
        if (sent.TryGetValue(key, out var previous) && previous.Html.AsSpan().SequenceEqual(fragment.Html)) return false;
        sent[key] = fragment;
        await Send(fragment);
        return true;
    }

    /// <summary>
    /// The items that stayed but must move to match the new order: every item that stayed, except the longest run
    /// that keeps its old relative order. Moving only those sends the fewest rows.
    /// </summary>
    internal static HashSet<string> Moves(string[] previous, string[] current)
    {
        var oldIndex = new Dictionary<string, int>(previous.Length);
        for (var i = 0; i < previous.Length; i++) oldIndex[previous[i]] = i;
        var stayed = current.Where(oldIndex.ContainsKey).ToArray();

        // The longest increasing run of old positions, by patience sorting.
        var tails = new List<int>();
        var tailAt = new List<int>();
        var parent = new int[stayed.Length];
        for (var i = 0; i < stayed.Length; i++)
        {
            var value = oldIndex[stayed[i]];
            int lo = 0, hi = tails.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (tails[mid] < value) lo = mid + 1; else hi = mid;
            }
            parent[i] = lo > 0 ? tailAt[lo - 1] : -1;
            if (lo == tails.Count) { tails.Add(value); tailAt.Add(i); }
            else { tails[lo] = value; tailAt[lo] = i; }
        }
        var keep = new HashSet<string>();
        for (var i = tailAt.Count > 0 ? tailAt[^1] : -1; i >= 0; i = parent[i]) keep.Add(stayed[i]);
        return [.. stayed.Where(k => !keep.Contains(k))];
    }

    /// <summary>Sets a signals group in the browser, for values that change too often to be worth a render.</summary>
    public Task Signals(ClientSignals values) => sse.PatchSignals(values.ToJson());

    /// <summary>Sets signals in the browser, for values that change too often to be worth a render.</summary>
    public Task Signals(object values) => sse.PatchSignals(HyperJson.Serialize(values, HyperJson.Plain));

    private async Task<List<Fragment>> Render(Page page, string[] keys)
    {
        var started = Stopwatch.GetTimestamp();
        var fragments = await PageRenderer.FragmentsAsync(page, http, keys);
        Stats.AddRender(Stopwatch.GetElapsedTime(started));
        Stats.PageRenders++;
        return fragments;
    }

    // The layout context of each part in the last full render, and of the items of each list, for parts that render alone.
    private readonly Dictionary<string, RenderContext> contexts = [];
    private readonly Dictionary<string, RenderContext> itemContexts = [];
    private readonly Dictionary<string, Widget> built = [];

    /// <summary>
    /// Renders the keys on their own when every one of them has a builder and a recorded context, and otherwise renders
    /// the whole page once and records the context of each key for next time.
    /// </summary>
    private async Task<Dictionary<string, Fragment>> Render(Page page, string[] keys, Dictionary<string, Func<Widget>> builders, List<ListPlan> plans)
    {
        var started = Stopwatch.GetTimestamp();
        var listOf = new Dictionary<string, string>();
        foreach (var plan in plans)
            foreach (var item in plan.Items) listOf[item] = plan.Key;
        RenderContext? ContextOf(string key) =>
            contexts.TryGetValue(key, out var c) ? c
            : listOf.TryGetValue(key, out var list) && itemContexts.TryGetValue(list, out var item) ? item
            : null;

        var result = new Dictionary<string, Fragment>(keys.Length);
        if (keys.All(k => builders.ContainsKey(k) && ContextOf(k) is not null))
        {
            foreach (var key in keys)
            {
                var widget = builders[key]();
                if (widget.RegionKey != key)
                    throw new InvalidOperationException(
                        $"The live part '{key}' built a widget with the key '{widget.RegionKey}'. Return the widget that the page renders with that key.");
                // A component is a record of its data, so an equal one renders the same HTML as last time.
                if (widget is Component && sent.TryGetValue(key, out var last) && built.TryGetValue(key, out var before) && widget.Equals(before))
                {
                    result[key] = last;
                    Stats.Skipped++;
                    continue;
                }
                built[key] = widget;
                result[key] = await PageRenderer.RegionAsync(widget, key, ContextOf(key)!, http);
                Stats.RegionRenders++;
            }
        }
        else
        {
            var recorded = new Dictionary<string, RenderContext>();
            var fragments = await PageRenderer.FragmentsAsync(page, http, keys, recorded);
            for (var i = 0; i < keys.Length; i++) result[keys[i]] = fragments[i];
            foreach (var (key, context) in recorded)
                if (!key.EndsWith(RenderShared.ItemsKey(""), StringComparison.Ordinal)) contexts[key] = context;
            // Remember the components that the page rendered, so that the next update can skip the ones that stay equal.
            foreach (var key in keys)
                if (builders.TryGetValue(key, out var build) && build() is Component component) built[key] = component;
                else built.Remove(key);
            foreach (var plan in plans)
                if (recorded.GetValueOrDefault(RenderShared.ItemsKey(plan.Key)) is { } context)
                    itemContexts[plan.Key] = context;
            Stats.PageRenders++;
        }
        Stats.AddRender(Stopwatch.GetElapsedTime(started));
        return result;
    }

    private Task Send(Fragment fragment)
    {
        Stats.AddPatch(fragment.Html.Length);
        return sse.PatchElements(fragment.Html, fragment.Svg);
    }
}

/// <summary>Counts what one patch stream has rendered and sent.</summary>
public sealed class PatchStreamStats
{
    /// <summary>How many times the stream rendered, whole pages and parts together.</summary>
    public int Renders { get; private set; }

    /// <summary>How many of the renders were of the whole page.</summary>
    public int PageRenders { get; internal set; }

    /// <summary>How many live parts and list items rendered on their own, without the page around them.</summary>
    public int RegionRenders { get; internal set; }

    /// <summary>How many live parts skipped their render, because their component equalled the one that rendered last time.</summary>
    public int Skipped { get; internal set; }

    public int Patches { get; private set; }
    public long Bytes { get; private set; }
    public TimeSpan RenderTime { get; private set; }
    public TimeSpan LastRender { get; private set; }

    internal void AddRender(TimeSpan time)
    {
        Renders++;
        RenderTime += time;
        LastRender = time;
    }

    internal void AddPatch(int bytes)
    {
        Patches++;
        Bytes += bytes;
    }
}

/// <summary>
/// A keyed list on a live page: the list's key, and its items' keys in the order that the page renders them.
/// A list from <see cref="Of{T}"/> can also build its items, so that a change renders the items that it names and
/// nothing else.
/// </summary>
public sealed record LiveList(string Key, IEnumerable<string> Items)
{
    /// <summary>Builds the list's own widget, which the stream sends when the list is new or its order changed a lot.</summary>
    public Func<Widget>? Build { get; init; }

    /// <summary>Builds the widget of the item with a key.</summary>
    public Func<string, Widget>? BuildItem { get; init; }

    /// <summary>The data of the item with a key. The stream builds and renders an item only when its data changed.</summary>
    public Func<string, object?>? SourceOf { get; init; }

    /// <summary>
    /// A list whose items render on their own. <paramref name="list"/> builds the list's element and <paramref name="item"/>
    /// builds one item, each the same widget that the page renders with that key. Each item's value is its data: after
    /// a change, the stream builds only the items whose value no longer equals the last one, renders only those whose
    /// widget changed too, and sends only those whose HTML changed. Use records, so that equal data compares equal.
    /// </summary>
    public static LiveList Of<T>(string key, Func<Widget> list, IEnumerable<T> items, Func<T, string> itemKey, Func<T, Widget> item)
    {
        var byKey = new Dictionary<string, T>();
        var keys = new List<string>();
        foreach (var value in items)
        {
            var k = itemKey(value);
            byKey.TryAdd(k, value);
            keys.Add(k);
        }
        return new LiveList(key, keys) { Build = list, BuildItem = k => item(byKey[k]), SourceOf = k => byKey[k] };
    }
}

/// <summary>
/// A group of string signals that a live stream keeps in step with the server, for small values that change often,
/// such as counts. After each change the stream sends only the entries whose values changed, as one signals patch,
/// so the browser updates the text that reads them without a patch of any element. Put the group on the page with
/// <see cref="WidgetModifiers.Signals(Widget, LiveSignals, bool)"/>, so that it has its values before the stream opens.
/// </summary>
public sealed record LiveSignals(string Name, IReadOnlyDictionary<string, string> Values)
{
    /// <summary>The group's values as a JSON object, for the page's <c>data-signals</c> attribute.</summary>
    public string Json => Write(Values);

    internal static string Write(IEnumerable<KeyValuePair<string, string>> values)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            foreach (var (key, value) in values) json.WriteString(key, value);
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}

/// <summary>
/// A keyed element on a live page that builds its own widget: the same widget, modifiers included, that the page
/// renders with this key. The stream renders it on its own, in the layout context that it had in the page.
/// </summary>
public sealed record LiveRegion(string Key, Func<Widget> Build);

/// <summary>
/// The parts of a page that a live stream keeps up to date: keyed elements, which it sends when their HTML changes,
/// and keyed lists, whose rows it inserts, removes, moves and sends when a change names them. Regions and lists that
/// build their own widgets render on their own. Plain keys need a render of the whole page.
/// </summary>
public sealed record LiveParts
{
    /// <summary>Keyed elements that the stream finds by rendering the whole page.</summary>
    public LiveParts(IReadOnlyList<string> keys, params LiveList[] lists)
    {
        Keys = keys;
        Lists = lists;
    }

    /// <summary>Keyed elements that build their own widgets, so that the stream can render each one alone.</summary>
    public LiveParts(IReadOnlyList<LiveRegion> regions, params LiveList[] lists)
    {
        Regions = regions;
        Lists = lists;
    }

    public IReadOnlyList<string> Keys { get; } = [];
    public IReadOnlyList<LiveRegion> Regions { get; } = [];
    public IReadOnlyList<LiveList> Lists { get; }

    /// <summary>Signal groups whose changed entries the stream sends after each change.</summary>
    public IReadOnlyList<LiveSignals> Signals { get; init; } = [];

    /// <summary>A region for <see cref="LiveParts(IReadOnlyList{LiveRegion}, LiveList[])"/>.</summary>
    public static LiveRegion Region(string key, Func<Widget> build) => new(key, build);
}

/// <summary>
/// A live page over one SSE stream, from <see cref="Patch.Live"/>. Each method returns a changed copy, so a handler
/// can describe the stream in one expression.
/// </summary>
public sealed record LiveResult(ChangeFeed Feed, Func<Page?> Page) : IResult
{
    private TimeSpan interval;
    private Func<IDisposable>? open;
    private Func<PatchStream, Task>? sent;

    /// <summary>Renders at most once in each interval. Changes in between merge into the next render.</summary>
    public LiveResult AtMostEvery(TimeSpan interval) => this with { interval = interval };

    /// <summary>Holds what <paramref name="open"/> returns for as long as the stream is open, such as a presence count.</summary>
    public LiveResult While(Func<IDisposable> open) => this with { open = open };

    /// <summary>Runs after each render that sent something, for example to update a meter in the browser.</summary>
    public LiveResult OnSent(Func<PatchStream, Task> sent) => this with { sent = sent };

    public Task ExecuteAsync(HttpContext http) => new Patch.StreamResult(async (stream, ct) =>
    {
        using var held = open?.Invoke();
        await foreach (var changes in Feed.Watch(ct))
        {
            if (Page() is not { } page) return;
            var parts = page.Live
                ?? throw new InvalidOperationException($"{page.GetType().Name} has no live parts. Override Page.Live to name them.");
            if (await stream.Update(page, changes, parts) > 0 && sent is not null) await sent(stream);
            if (interval > TimeSpan.Zero) await Task.Delay(interval, ct);
        }
    }).ExecuteAsync(http);
}

/// <summary>
/// What changed since a watcher last looked: the keys of the elements whose data changed, or everything.
/// <see cref="PatchStream.Update"/> renders only the list items that it names.
/// </summary>
public sealed class Changes
{
    private readonly IReadOnlySet<string>? keys;

    private Changes(long revision, IReadOnlySet<string>? keys)
    {
        Revision = revision;
        this.keys = keys;
    }

    /// <summary>Changes that may touch any element, such as the first look at a page.</summary>
    public static Changes All { get; } = new(0, null);

    /// <summary>Changes to the elements with these keys alone, for a source of changes other than a <see cref="ChangeFeed"/>.</summary>
    public static Changes Only(params IEnumerable<string> keys) => new(0, keys.ToFrozenSet());

    internal static Changes Everything(long revision) => new(revision, null);

    internal static Changes Of(long revision, IReadOnlySet<string> keys) => new(revision, keys);

    /// <summary>The feed's revision when the watcher looked.</summary>
    public long Revision { get; }

    /// <summary>Whether the changes may touch any element.</summary>
    public bool IsAll => keys is null;

    /// <summary>The keys that changed. Empty when <see cref="IsAll"/> is true.</summary>
    public IReadOnlySet<string> Keys => keys ?? FrozenSet<string>.Empty;

    /// <summary>Whether the element with this key may have changed.</summary>
    public bool Includes(string key) => keys is null || keys.Contains(key);
}

/// <summary>
/// Tells live pages that the app's state changed. The app publishes after it changes its state, with the keys of the
/// elements that the change touched, and each live page renders again with the latest state. A watcher that is busy
/// while several changes happen sees them as one, with the keys of all of them.
/// </summary>
public sealed class ChangeFeed
{
    private readonly Lock gate = new();
    private readonly List<Watcher> watchers = [];
    private long revision;

    private sealed class Watcher
    {
        public HashSet<string>? Keys = [];
        public TaskCompletionSource Signal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public long Revision
    {
        get { lock (gate) return revision; }
    }

    /// <summary>Publishes a change that may touch any element.</summary>
    public void Publish() => Publish(null);

    /// <summary>Publishes a change to the elements with these keys, such as the rows of a list whose data changed.</summary>
    public void Publish(IEnumerable<string> keys) => Publish(keys.ToArray());

    private void Publish(string[]? keys)
    {
        List<TaskCompletionSource> signals;
        lock (gate)
        {
            revision++;
            signals = new(watchers.Count);
            foreach (var w in watchers)
            {
                if (keys is null) w.Keys = null;
                else w.Keys?.UnionWith(keys);
                signals.Add(w.Signal);
            }
        }
        foreach (var signal in signals) signal.TrySetResult();
    }

    /// <summary>
    /// Yields everything at once, then the changes since the last item after each publish. Changes that happen while
    /// the caller is busy merge into the next item.
    /// </summary>
    public async IAsyncEnumerable<Changes> Watch([EnumeratorCancellation] CancellationToken ct)
    {
        var watcher = new Watcher();
        Changes first;
        lock (gate)
        {
            watchers.Add(watcher);
            first = Changes.Everything(revision);
        }
        try
        {
            yield return first;
            while (true)
            {
                Task signal;
                lock (gate) signal = watcher.Signal.Task;
                await signal.WaitAsync(ct);
                Changes next;
                lock (gate)
                {
                    next = watcher.Keys is null ? Changes.Everything(revision) : Changes.Of(revision, watcher.Keys.ToFrozenSet());
                    watcher.Keys = [];
                    watcher.Signal = new(TaskCreationOptions.RunContinuationsAsynchronously);
                }
                yield return next;
            }
        }
        finally
        {
            lock (gate) watchers.Remove(watcher);
        }
    }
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
    public static async Task<List<Fragment>> FragmentsAsync(Page page, HttpContext http, string[] keys,
        Dictionary<string, RenderContext>? contexts = null)
    {
        var capture = keys.ToHashSet();
        var shared = Render(Compose(page, http), http, capture, contexts);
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
    /// Renders one keyed widget on its own, in the context that its element had in an earlier render of the whole page,
    /// and returns its HTML with every deferred section inside it loaded.
    /// </summary>
    public static async Task<Fragment> RegionAsync(Widget widget, string key, RenderContext context, HttpContext http)
    {
        var capture = new HashSet<string> { key };
        var shared = new RenderShared(capture);
        try
        {
            widget.Render(context with { Shared = shared });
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
                ?? throw new InvalidOperationException($"The live part '{key}' rendered no element with its key.");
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
    public static RenderShared Render(Widget tree, HttpContext http, IReadOnlySet<string>? capture = null,
        Dictionary<string, RenderContext>? contexts = null)
    {
        var shared = new RenderShared(capture) { Contexts = contexts };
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
        if (options.Heads[(int)mode] is { } c
            && c.DatastarUrl == url
            && ReferenceEquals(c.Stylesheet, css)
            && ReferenceEquals(c.Script, options.ClientScriptAsset)
            && c.AssetPrefix == prefix
            && ReferenceEquals(c.Modules, modules))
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
            <script{{NonceMarker}} type="importmap">{{importMap}}</script>
            <script{{NonceMarker}} type="module" async src="{{Html.Attr(url)}}"></script>
            {{string.Concat(modules.Select(m => $"<script{NonceMarker} type=\"module\" src=\"{Html.Attr(m)}\"></script>\n"))}}</head>
            <body data-on:popstate__window="{{Html.Attr(PopState)}}">
            """;
        var head = new DocumentHead(url, css, prefix, Encoding.UTF8.GetBytes(before), Encoding.UTF8.GetBytes(after.Replace(NonceMarker, "")))
        {
            Modules = modules,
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
