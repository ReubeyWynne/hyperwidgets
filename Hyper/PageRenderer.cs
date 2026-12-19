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
        Widget tree = page.AsRenderable();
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
        var key = widget.RegionKey!.Value;
        var capture = new HashSet<string> { key };
        var shared = new RenderShared(capture);
        var ctx = new RenderContext { Shared = shared, Request = new RenderRequest(http), Layout = LayoutContext.Patch };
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
        var ctx = new RenderContext { Shared = shared, Request = new RenderRequest(http) };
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

    /// <summary>The text that a layout error shows when <see cref="HyperOptions.ShowLayoutErrorDetails"/> is off.</summary>
    internal const string GenericLayoutError = "Something went wrong while rendering this page.";

    /// <summary>
    /// The text of a layout error for this request: the rule that broke and where in a host that shows details, and a
    /// generic message elsewhere. It logs the full error either way.
    /// </summary>
    internal static string LayoutErrorText(LayoutException e, HttpContext http)
    {
        http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Layout")
            .LogError(e, "A layout error at {WidgetPath}.", e.WidgetPath);
        return HyperOptions.For(http).ShowLayoutErrorDetails
            ? $"Layout error: {e.Reason}\n\nat {e.WidgetPath}"
            : GenericLayoutError;
    }

    /// <summary>
    /// Like Flutter's red error screen: the rule that broke and where, as the <c>app</c> element, or a generic message
    /// when the host does not show details. A page load and a patch stream both show it, so a layout error is visible in
    /// the page and does not end the response.
    /// </summary>
    public static byte[] LayoutErrorHtml(LayoutException e, HttpContext http) =>
        Encoding.UTF8.GetBytes($"""<div id="app" class="w" style="padding:24px"><div class="w layout-error">{Html.Text(LayoutErrorText(e, http))}</div></div>""");

    /// <summary>
    /// Renders the page inside its layouts and sends the whole <c>app</c> element as one element event. This is the one
    /// implementation of that step, for <see cref="Patch.WholePage"/> and for a page that a Datastar request returns.
    /// </summary>
    /// <param name="existing">The writer of a response that has started, or null to start the response once the page has
    /// rendered.</param>
    /// <param name="stream">Whether to send the placeholders of deferred sections at once and each section as it loads.
    /// Otherwise every section loads first and the element goes out finished.</param>
    /// <param name="viewTransition">Whether Datastar applies the element inside a view transition.</param>
    /// <param name="viewTransitionScope">The key of the element that the transition runs on, or null for the document.</param>
    /// <param name="script">Code to run in the browser straight after the element, before the sections, or null.</param>
    /// <param name="showLayoutError">Whether a layout error becomes the in-page error screen. Otherwise it propagates.</param>
    /// <param name="stats">Counts what this call renders and sends, or null.</param>
    /// <returns>The writer, which starts here when <paramref name="existing"/> is null.</returns>
    public static async Task<SseWriter> SendAppAsync(Page page, HttpContext http, SseWriter? existing, bool stream, bool viewTransition, string? viewTransitionScope, string? script, bool showLayoutError, PatchStreamStats? stats)
    {
        var started = Stopwatch.GetTimestamp();
        RenderShared? shared = null;
        byte[]? error = null;
        try
        {
            shared = Render(Compose(page, http), http);
        }
        catch (LayoutException e) when (showLayoutError)
        {
            error = LayoutErrorHtml(e, http);
        }

        try
        {
            var pending = shared is { Pending.Count: > 0 };
            byte[]? assembled = null;
            if (pending && !stream)
            {
                using var resolver = new Resolver(null, http.RequestAborted);
                assembled = await Sections.Assemble(shared!, 0, shared!.Out.Length, resolver);
            }
            stats?.AddRender(Stopwatch.GetElapsedTime(started));

            var sse = existing ?? SseWriter.Start(http);
            sse.UseViewTransition = viewTransition;
            sse.ViewTransitionScope = viewTransitionScope;
            if (error is not null)
            {
                stats?.AddPatches(error.Length);
                await sse.PatchElements(error);
            }
            else if (assembled is not null)
            {
                stats?.AddPatches(assembled.Length);
                await sse.PatchElements(assembled);
            }
            else
            {
                stats?.AddPatches(shared!.Out.Written.Length);
                await sse.PatchElements(shared!.Out.Written);
            }
            sse.UseViewTransition = false;
            sse.ViewTransitionScope = null;
            if (script is not null)
            {
                stats?.AddPatches(0);
                await sse.Script(script);
            }

            // Each section patches its placeholder by id as soon as it has loaded.
            if (pending && stream)
            {
                await foreach (var (_, content) in Sections.Stream(shared!.Pending, http.RequestAborted))
                {
                    try
                    {
                        stats?.AddPatches(content.Out.Written.Length);
                        await sse.PatchElements(content.Out.Written);
                    }
                    finally { content.Out.Dispose(); }
                }
            }
            return sse;
        }
        finally
        {
            shared?.Out.Dispose();
        }
    }

    public static async Task WritePageAsync(Page page, HttpContext http)
    {
        if (IsDatastarRequest(http))
        {
            // A link click: morph the new page into the old one, then update the title and the URL.
            // A Back or Forward fetch already shows its URL, so the comparison stops it from adding an entry.
            var url = ClientJson.String(PageUrl(http.Request));
            var script =
                $"document.title = {ClientJson.String(page.Title)}; window.hyperUrl = {url}; " +
                $"if (location.pathname + location.search !== {url}) {{ const previousUrl = location.href; history.pushState(null, '', {url}); " +
                "window.hyperCurrentUrl = location.href; window.dispatchEvent(new CustomEvent('hyper:navigate', {detail: {type: 'push', previousUrl, url: window.hyperCurrentUrl}})); }";
            try
            {
                await SendAppAsync(page, http, null, page.StreamSections ?? HyperOptions.For(http).StreamSections,
                    viewTransition: false, viewTransitionScope: null, script, showLayoutError: true, stats: null);
            }
            catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
            {
                // The browser left before every section had loaded.
            }
            return;
        }

        RenderShared? shared = null;
        byte[]? error = null;
        http.Response.StatusCode = page.StatusCode;
        try
        {
            shared = Render(Compose(page, http), http);
        }
        catch (LayoutException e)
        {
            http.Response.StatusCode = StatusCodes.Status500InternalServerError;
            error = LayoutErrorHtml(e, http);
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

            // The rendered HTML is already UTF-8, so it is copied to the response without another encoding pass.
            http.Response.ContentType = "text/html; charset=utf-8";
            var w = new Utf8Writer(http.Response.BodyWriter);
            var head = DocumentHead.For(HyperOptions.For(http), RenderRequest.ReadThemeMode(http));
            w.WriteBytes(head.BeforeTitle);
            var title = page.Title;
            w.WriteEscaped(title, attribute: false);
            w.Write("</title>\n");
            if (page.Metadata is { } metadata) WriteMetadata(w, title, metadata);
            var nonce = http.GetScriptNonce();
            w.WriteBytes(head.AfterTitleFor(nonce));
            if (error is not null) w.WriteBytes(error);
            else if (assembled is not null) w.WriteBytes(assembled);
            else if (stream) DocumentHead.WriteWithMarkers(w, shared!.Out.Written, shared.Pending);
            else w.WriteBytes(shared!.Out.Written);

            if (stream)
            {
                // The shell goes out now, with each placeholder between <?start> and <?end>. Each section follows in a
                // template for that placeholder. A browser with out-of-order streaming swaps it in while it parses, and
                // other browsers use the fallback in hyper.js.
                await w.FlushAsync();
                await foreach (var (section, content) in Sections.Stream(shared!.Pending, http.RequestAborted))
                {
                    try
                    {
                        w.WriteBytes("\n<template for=\""u8);
                        w.WriteEscaped(section.Key, attribute: true);
                        w.WriteBytes("\">"u8);
                        DocumentHead.WriteWithMarkers(w, content.Out.Written, content.Pending);
                        w.WriteBytes("</template>\n"u8);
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

    private static void WriteMetadata(Utf8Writer w, string title, PageMetadata metadata)
    {
        var (description, canonicalUrl, socialImage) = metadata;
        if (description is not null)
            WriteTag("<meta name=\"description\" content=\""u8, description);
        if (canonicalUrl is not null)
            WriteTag("<link rel=\"canonical\" href=\""u8, canonicalUrl);
        WriteTag("<meta property=\"og:title\" content=\""u8, title);
        if (description is not null)
            WriteTag("<meta property=\"og:description\" content=\""u8, description);
        if (canonicalUrl is not null)
            WriteTag("<meta property=\"og:url\" content=\""u8, canonicalUrl);
        if (socialImage is not null)
            WriteTag("<meta property=\"og:image\" content=\""u8, socialImage);

        void WriteTag(ReadOnlySpan<byte> prefix, string value)
        {
            w.WriteBytes(prefix);
            w.WriteEscaped(value, attribute: true);
            w.Write("\">\n");
        }
    }
}

/// <summary>
/// The document head as UTF-8 bytes. It only changes when <see cref="HyperOptions.DatastarUrl"/>, the asset prefix
/// or the themes change, so it is encoded once for each theme mode instead of on every request.
/// The renderer writes the title and optional page metadata between the cached parts.
/// </summary>
internal sealed record DocumentHead(string DatastarUrl, AssetFile Stylesheet, string? AssetPrefix, byte[] BeforeTitle, byte[] AfterTitle)
{
    public IReadOnlyList<string> Modules { get; init; } = [];

    /// <summary>The language, direction, integrity value and extra head markup that this head was built from.</summary>
    public string Settings { get; init; } = "";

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
        var lang = options.Language;
        var dir = options.Direction;
        var integrity = options.DatastarIntegrity;
        var extra = options.HeadElements;
        var settings = string.Join('\u0001', [lang ?? "\u0002", dir ?? "\u0002", integrity ?? "\u0002", .. extra]);
        var css = options.StylesheetAsset;
        var prefix = options.AssetPrefix;
        var modules = options.Modules;
        var sheets = options.Stylesheets;
        if (options.Heads[(int)mode] is { } c
            && c.DatastarUrl == url
            && c.Settings == settings
            && ReferenceEquals(c.Stylesheet, css)
            && ReferenceEquals(c.Script, options.ClientScriptAsset)
            && c.AssetPrefix == prefix
            && ReferenceEquals(c.Modules, modules)
            && ReferenceEquals(c.Stylesheets, sheets))
            return c;

        var attributes = (lang is null ? "" : $" lang=\"{Html.Attr(lang)}\"") + (dir is null ? "" : $" dir=\"{Html.Attr(dir)}\"");
        var (html, scheme) = mode switch
        {
            ThemeMode.Light => ($"<html{attributes} data-theme=\"light\">", "light"),
            ThemeMode.Dark => ($"<html{attributes} data-theme=\"dark\">", "dark"),
            _ => ($"<html{attributes}>", "light dark"),
        };
        var sri = integrity is null ? "" : $" integrity=\"{Html.Attr(integrity)}\" crossorigin=\"anonymous\"";
        var before = $$"""
            <!doctype html>
            {{html}}
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1, interactive-widget=resizes-content">
            <meta name="text-scale" content="scale">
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
        var regionAsset = RegionAsset;
        var regionModule = prefix is not null
            ? $"""
              <link{NonceMarker} rel="modulepreload" href="{Html.Attr(url)}"{sri}>
              <script{NonceMarker} type="module" async src="{Html.Attr(prefix)}/hyper-regions.js?v={regionAsset.Hash}"></script>
              """
            : $"""
              <script{NonceMarker} type="module" async src="{Html.Attr(url)}"{sri}></script>
              <script{NonceMarker} type="module" async>{regionAsset.Text}</script>
              """;
        var viewerModule = !options.ViewerEnabled ? "" : prefix is null
            ? $"""<script{NonceMarker} type="module">{Viewer.Module.Asset.Text}</script>"""
            : $"""<script{NonceMarker} type="module" src="{Html.Attr(prefix)}/hyper-viewer.js?v={Viewer.Module.Asset.Hash}"></script>""";
        var after = $$"""
            {{string.Concat(extra.Select(e => e + "\n"))}}{{styleAndScript}}
            {{string.Concat(sheets.Select(u => $"<style>@import url({HyperJson.String(u)}) layer(hw.app);</style>\n"))}}
            <script{{NonceMarker}} type="importmap">{{importMap}}</script>
            {{regionModule}}{{viewerModule}}
            {{string.Concat(modules.Select(m => $"<script{NonceMarker} type=\"module\" src=\"{Html.Attr(m)}\"></script>\n"))}}</head>
            <body data-on:popstate__window="{{Html.Attr(PopState)}}">
            """;
        var head = new DocumentHead(url, css, prefix, Encoding.UTF8.GetBytes(before), Encoding.UTF8.GetBytes(after.Replace(NonceMarker, "")))
        {
            Modules = modules,
            Settings = settings,
            Stylesheets = sheets,
            Script = js,
            AfterTitleText = after,
        };
        options.Heads[(int)mode] = head;
        return head;
    }

    /// <summary>
    /// Writes rendered HTML with each outermost placeholder between <c>&lt;?start name="key"&gt;</c> and <c>&lt;?end&gt;</c>,
    /// which is what a <c>&lt;template for="key"&gt;</c> replaces. A browser without support parses the markers as comments.
    /// </summary>
    internal static void WriteWithMarkers(Utf8Writer w, ReadOnlySpan<byte> html, IEnumerable<PendingSection> pending)
    {
        var at = 0;
        foreach (var p in Sections.TopLevel(pending))
        {
            w.WriteBytes(html[at..(p.Start)]);
            w.WriteBytes("<?start name=\""u8);
            w.WriteEscaped(p.Key, attribute: true);
            w.WriteBytes("\">"u8);
            w.WriteBytes(html[(p.Start)..(p.End)]);
            w.WriteBytes("<?end>"u8);
            at = p.End;
        }
        w.WriteBytes(html[at..]);
    }

    internal static AssetFile RegionAsset { get; } =
        AssetFile.FromResource(typeof(DocumentHead).Assembly, "Hyper.Scripts.hyper-regions.js", "text/javascript; charset=utf-8");

    /// <summary>
    /// Fills streamed deferred sections in browsers without out-of-order streaming, client-only theme selection (<c>hyperTheme</c>),
    /// and the URL that Back and Forward compare against. Served as <c>hyper.js</c> when <see cref="HyperEndpointExtensions.MapHyperAssets"/>
    /// is called, or inlined otherwise.
    /// </summary>
    internal const string ClientScript = """
        {
          // Browsers without out-of-order streaming leave each streamed template in the page and parse the
          // range markers as comments. Move the content into the placeholder that has the template's id.
          const fill = () => {
            for (const template of document.querySelectorAll('template[for]')) {
              // The template is complete once something follows it, or once the document has been parsed.
              if (!template.nextSibling && document.readyState === 'loading') continue;
              document.getElementById(template.getAttribute('for'))?.replaceWith(template.content);
              template.remove();
            }
          };
          new MutationObserver(fill).observe(document, { childList: true, subtree: true });
          document.addEventListener('DOMContentLoaded', fill);
        }
        window.hyperCurrentUrl = location.href;
        window.addEventListener('popstate', () => {
          const previousUrl = window.hyperCurrentUrl ?? location.href;
          window.hyperCurrentUrl = location.href;
          window.dispatchEvent(new CustomEvent('hyper:navigate', {
            detail: { type: 'pop', previousUrl, url: window.hyperCurrentUrl }
          }));
        });
        window.hyperTheme = {
          set(next) {
            if (!['system', 'light', 'dark'].includes(next)) return;
            const html = document.documentElement;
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
          cycle() {
            const html = document.documentElement;
            const next = { light: 'dark', dark: 'system' }[html.dataset.theme] ?? 'light';
            this.set(next);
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

    public void WriteEscaped(string text, bool attribute)
    {
        var span = text.AsSpan();
        var special = attribute ? "&<>\"" : "&<>";
        while (true)
        {
            var i = span.IndexOfAny(special);
            if (i < 0)
            {
                Write(span);
                return;
            }
            Write(span[..i]);
            Write(span[i] switch { '&' => "&amp;", '<' => "&lt;", '>' => "&gt;", _ => "&quot;" });
            span = span[(i + 1)..];
        }
    }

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

    /// <summary>The key of the element that a view transition runs on. Null runs it on the document. It applies only while <see cref="UseViewTransition"/> is true.</summary>
    public string? ViewTransitionScope { get; set; }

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
        WriteElements(w, html.AsSpan(), selector, mode, UseViewTransition ? Transition : null, last: true);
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
        if (UseViewTransition) WriteTransition(w);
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

    private static void WriteElements(Utf8Writer w, ReadOnlySpan<char> html, string? selector, string? mode, string? transition, bool last)
    {
        w.Write("event: datastar-patch-elements\n");
        if (selector is not null) { w.Write("data: selector "); w.Write(selector); w.Write("\n"); }
        if (mode is not null) { w.Write("data: mode "); w.Write(mode); w.Write("\n"); }
        if (transition is not null) w.Write(transition);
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

    /// <summary>The event lines that ask Datastar for a view transition, on the scope element when there is one.</summary>
    private string Transition => ViewTransitionScope is { } scope
        ? $"data: useViewTransition true\ndata: viewTransitionSelector {IdSelector(scope)}\n"
        : "data: useViewTransition true\n";

    private void WriteTransition(Utf8Writer w) => w.Write(Transition);

    /// <summary>Removes the elements that match a CSS selector.</summary>
    public Task RemoveElements(string selector)
    {
        var w = new Utf8Writer(response.BodyWriter);
        w.Write("event: datastar-patch-elements\ndata: selector ");
        w.Write(selector);
        w.Write("\ndata: mode remove\n");
        if (UseViewTransition) w.Write(Transition);
        w.Write("\n");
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
