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
        HashSet<string>? capture = keys.Length == 1 ? null : keys.ToHashSet();
        var captureSingle = keys.Length == 1 ? keys[0] : null;
        var shared = Render(Compose(page, http), http, capture, captureSingle: captureSingle, documentScroll: page.DocumentScroll);
        if (!shared.HasPending)
        {
            try
            {
                var fragments = new List<Fragment>(keys.Length);
                foreach (var key in keys)
                {
                    if (!shared.TryGetCapturedRange(key, out var range))
                        throw new InvalidOperationException($"{page.GetType().Name} rendered no element with the key '{key}'.");
                    fragments.Add(new Fragment(shared.Out.ToArray(range.Start, range.End - range.Start), shared.IsSvgCaptured(key)));
                }
                return fragments;
            }
            finally
            {
                shared.Out.Dispose();
            }
        }
        capture ??= new HashSet<string> { captureSingle! };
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
    public static Task<Fragment> AloneAsync(Widget widget, HttpContext http, RenderRequest? request = null)
    {
        var key = widget.RegionKey!.Value;
        var shared = new RenderShared { CaptureSingle = key };
        var ctx = new RenderContext { Shared = shared, Request = request ?? new RenderRequest(http), Layout = LayoutContext.Patch };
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
        if (!shared.HasPending)
        {
            try
            {
                if (!shared.TryGetCapturedRange(key, out var range))
                    throw new InvalidOperationException($"{widget.DisplayName} rendered no element with its key '{key}'.");
                return Task.FromResult(new Fragment(shared.Out.ToArray(range.Start, range.End - range.Start), shared.IsSvgCaptured(key)));
            }
            finally
            {
                shared.Out.Dispose();
            }
        }
        return ResolveAloneAsync(shared, widget, key, http.RequestAborted);
    }

    private static async Task<Fragment> ResolveAloneAsync(RenderShared shared, Widget widget, string key, CancellationToken ct)
    {
        var capture = new HashSet<string> { key };
        using var resolver = new Resolver(capture, ct);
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
        var shared = Render(Compose(page, http), http, documentScroll: page.DocumentScroll);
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
    public static RenderShared Render(Widget tree, HttpContext http, IReadOnlySet<string>? capture = null, RenderRequest? request = null, string? captureSingle = null, bool withoutScript = false, bool documentScroll = false)
    {
        var shared = new RenderShared(capture) { CaptureSingle = captureSingle, WithoutScript = withoutScript };
        var ctx = new RenderContext { Shared = shared, Request = request ?? new RenderRequest(http) };
        try
        {
            var root = ctx.FastElement("div", "app", (false, false));
            if (documentScroll) root.Class("hw-document");
            root.Open();
            tree.Render(ctx.Child(documentScroll ? LayoutContext.Document : LayoutContext.Viewport));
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
        var correlationId = ErrorCorrelation.IdFor(http);
        ErrorCorrelation.AttachHeader(http, correlationId);
        http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Layout")
            .LogError(e, "A layout error at {WidgetPath} (CorrelationId: {CorrelationId}).", e.WidgetPath, correlationId);
        var message = HyperOptions.For(http).ShowLayoutErrorDetails
            ? $"Layout error: {e.Reason}\n\nat {e.WidgetPath}"
            : GenericLayoutError;
        return ErrorCorrelation.FormatMessage(message, http, correlationId);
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
    /// <param name="canWrite">Optional check run after rendering and before writing bytes to the response.</param>
    /// <param name="flushCancel">Optional cancellation token for waiting on a blocked flush.</param>
    /// <returns>The writer, which starts here when <paramref name="existing"/> is null, or null if <paramref name="canWrite"/> returned false.</returns>
    public static async Task<SseWriter?> SendAppAsync(Page page, HttpContext http, SseWriter? existing, bool stream, bool viewTransition, string? viewTransitionScope, string? script, bool showLayoutError, PatchStreamStats? stats, Func<bool>? canWrite = null, CancellationToken flushCancel = default)
    {
        var started = Stopwatch.GetTimestamp();
        RenderShared? shared = null;
        byte[]? error = null;
        try
        {
            shared = Render(Compose(page, http), http, documentScroll: page.DocumentScroll);
        }
        catch (LayoutException e) when (showLayoutError)
        {
            error = LayoutErrorHtml(e, http);
        }

        try
        {
            var pending = shared is { HasPending: true };
            byte[]? assembled = null;
            if (pending && !stream)
            {
                using var resolver = new Resolver(null, http.RequestAborted);
                assembled = await Sections.Assemble(shared!, 0, shared!.Out.Length, resolver);
            }
            stats?.AddRender(Stopwatch.GetElapsedTime(started));

            if (canWrite is not null && !canWrite()) return null;

            var sse = existing ?? SseWriter.Start(http);
            sse.UseViewTransition = viewTransition;
            sse.ViewTransitionScope = viewTransitionScope;
            if (error is not null)
            {
                stats?.AddPatches(error.Length);
                sse.WriteElements(error);
            }
            else if (assembled is not null)
            {
                stats?.AddPatches(assembled.Length);
                sse.WriteElements(assembled);
            }
            else
            {
                stats?.AddPatches(shared!.Out.Written.Length);
                sse.WriteElements(shared!.Out.Written);
            }
            sse.UseViewTransition = false;
            sse.ViewTransitionScope = null;
            if (script is not null)
            {
                stats?.AddPatches(0);
                sse.WriteScript(script);
            }
            if (flushCancel.CanBeCanceled)
            {
                var flush = sse.FlushAsync(http.RequestAborted);
                if (!flush.IsCompletedSuccessfully) await flush.WaitAsync(flushCancel);
            }
            else
            {
                await sse.FlushAsync();
            }

            // Each section patches its placeholder by id as soon as it has loaded.
            if (pending && stream)
            {
                await foreach (var (_, content) in Sections.Stream(shared!.Pending, http.RequestAborted))
                {
                    try
                    {
                        if (canWrite is not null && !canWrite()) return null;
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

    /// <summary>The script that records <paramref name="url"/> as the browser's address and adds a history entry when it differs.</summary>
    internal static string PushUrlScript(string url, bool pageNavigation = false)
    {
        var json = ClientJson.String(url);
        var scope = pageNavigation ? "page" : "patch";
        return $"window.hyperUrl = {json}; " +
            $"if (location.pathname + location.search !== {json}) {{ const previousUrl = location.href; history.pushState(null, '', {json}); " +
            $"window.hyperCurrentUrl = location.href; window.dispatchEvent(new CustomEvent('hyper:navigate', {{detail: {{type: 'push', scope: '{scope}', previousUrl, url: window.hyperCurrentUrl}}}})); }}";
    }

    public static async Task WritePageAsync(Page page, HttpContext http)
    {
        if (http.IsDatastarRequest())
        {
            // A link click: morph the new page into the old one, then update the title and the URL.
            // A Back or Forward fetch already shows its URL, so the comparison stops it from adding an entry.
            var script = $"document.title = {ClientJson.String(page.Title)}; " + PushUrlScript(PageUrl(http.Request), pageNavigation: true);
            try
            {
                await SendAppAsync(page, http, null, page.StreamSections ?? HyperOptions.For(http).StreamSections,
                    viewTransition: false, viewTransitionScope: null, script, showLayoutError: true, stats: null);
            }
            catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
            {
                // The browser left before every section had loaded.
            }
            catch (Exception e)
            {
                var correlationId = ErrorCorrelation.IdFor(http);
                ErrorCorrelation.AttachHeader(http, correlationId);
                http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Page")
                    .LogError(e, "A page render failed (CorrelationId: {CorrelationId}).", correlationId);
                throw;
            }
            return;
        }

        RenderShared? shared = null;
        byte[]? error = null;
        http.Response.StatusCode = page.StatusCode;
        var withoutScript = page.Scripts == PageScripts.None;
        try
        {
            shared = Render(Compose(page, http), http, withoutScript: withoutScript, documentScroll: page.DocumentScroll);
        }
        catch (LayoutException e)
        {
            http.Response.StatusCode = StatusCodes.Status500InternalServerError;
            error = LayoutErrorHtml(e, http);
        }
        catch (Exception e) when (!(e is OperationCanceledException && http.RequestAborted.IsCancellationRequested))
        {
            var correlationId = ErrorCorrelation.IdFor(http);
            ErrorCorrelation.AttachHeader(http, correlationId);
            http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Page")
                .LogError(e, "A page render failed (CorrelationId: {CorrelationId}).", correlationId);
            throw;
        }

        try
        {
            var hasPending = shared is { HasPending: true };
            // Out-of-order streaming needs script in browsers that lack it natively, so a page without script waits for every section.
            var stream = hasPending && !withoutScript && (page.StreamSections ?? HyperOptions.For(http).StreamSections);
            byte[]? assembled = null;
            if (hasPending && !stream)
            {
                using var resolver = new Resolver(null, http.RequestAborted);
                assembled = await Sections.Assemble(shared!, 0, shared!.Out.Length, resolver);
            }

            // The rendered HTML is already UTF-8, so it is copied to the response without another encoding pass.
            http.Response.ContentType = "text/html; charset=utf-8";
            var w = new Utf8Writer(http.Response.BodyWriter);
            var head = DocumentHead.For(HyperOptions.For(http), RenderRequest.ReadThemeMode(http), withoutScript);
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
    public string? Language { get; init; }
    public string? Direction { get; init; }
    public string? DatastarIntegrity { get; init; }
    public IReadOnlyList<string> HeadElements { get; init; } = [];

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

    private static bool SameStrings(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
        return true;
    }

    /// <summary>
    /// The mode that the user picked goes into the first response, so the page never shows the other mode
    /// before a script runs.
    /// </summary>
    private static bool IsValidIntegrity(string value)
    {
        var tokens = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return false;
        foreach (var token in tokens)
        {
            var dash = token.IndexOf('-');
            if (dash < 0) return false;
            var size = token[..dash] switch { "sha256" => 32, "sha384" => 48, "sha512" => 64, _ => 0 };
            if (size == 0) return false;
            try { if (Convert.FromBase64String(token[(dash + 1)..]).Length != size) return false; }
            catch (FormatException) { return false; }
        }
        return true;
    }

    public static DocumentHead For(HyperOptions options, ThemeMode mode, bool withoutScript = false)
    {
        var cache = withoutScript ? options.ScriptFreeHeads : options.Heads;
        var url = options.DatastarUrl;
        var lang = options.Language;
        var dir = options.Direction;
        var integrity = options.DatastarIntegrity;
        if (!withoutScript && (!url.StartsWith('/') || url.StartsWith("//", StringComparison.Ordinal) || url.Contains('\\')))
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var remote) || remote.Scheme != Uri.UriSchemeHttps
                || string.IsNullOrWhiteSpace(integrity) || !IsValidIntegrity(integrity))
                throw new InvalidOperationException("A remote Datastar URL requires HTTPS and a valid Subresource Integrity hash.");
        }
        var extra = options.HeadElements;
        var css = options.AssetPrefix is null ? options.CurrentStylesheetAsset : options.StylesheetAsset;
        var cssVersion = options.HasLiveStylesheet ? "" : $"?v={css.Hash}";
        var prefix = options.AssetPrefix;
        var modules = options.Modules;
        var sheets = options.Stylesheets;
        if (cache[(int)mode] is { } c
            && c.DatastarUrl == url
            && c.Language == lang
            && c.Direction == dir
            && c.DatastarIntegrity == integrity
            && ReferenceEquals(c.Stylesheet, css)
            && ReferenceEquals(c.Script, options.ClientScriptAsset)
            && c.AssetPrefix == prefix
            && ReferenceEquals(c.Modules, modules)
            && ReferenceEquals(c.Stylesheets, sheets)
            && SameStrings(c.HeadElements, extra))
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
              <link rel="stylesheet" href="{Html.Attr(prefix)}/styles.css{cssVersion}">
              <script{NonceMarker} src="{Html.Attr(prefix)}/hyper.js?v={js.Hash}"></script>
              """
            : $"""
              <style>{css.Text}</style>
              <script{NonceMarker}>{js.Text}</script>
              """;
        var importMap = "{\"imports\":{\"datastar\":" + HyperJson.String(url) + "}"
            + (integrity is null ? "" : ",\"integrity\":{" + HyperJson.String(url) + ":" + HyperJson.String(integrity) + "}") + "}";
        var regionAsset = RegionAsset;
        // Only the region module imports Datastar, so its actions exist before Datastar runs the first data-init.
        var regionScript = prefix is not null
            ? $"""<script{NonceMarker} type="module" async src="{Html.Attr(prefix)}/hyper-regions.js?v={regionAsset.Hash}"></script>"""
            : $"""<script{NonceMarker} type="module" async>{regionAsset.Text}</script>""";
        var regionModule = $"""
            <link{NonceMarker} rel="modulepreload" href="{Html.Attr(url)}"{sri}>
            {regionScript}
            """;
        var viewerModule = !options.ViewerEnabled ? "" : prefix is null
            ? $"""<script{NonceMarker} type="module">{Viewer.Module.Asset.Text}</script>"""
            : $"""<script{NonceMarker} type="module" src="{Html.Attr(prefix)}/hyper-viewer.js?v={Viewer.Module.Asset.Hash}"></script>""";
        var after = withoutScript
            ? $$"""
            {{string.Concat(extra.Select(e => e + "\n"))}}{{(prefix is not null ? $"<link rel=\"stylesheet\" href=\"{Html.Attr(prefix)}/styles.css{cssVersion}\">" : $"<style>{css.Text}</style>")}}
            {{string.Concat(sheets.Select(u => $"<style>@import url({HyperJson.String(u)}) layer(hw.app);</style>\n"))}}</head>
            <body>
            """
            : $$"""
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
            Language = lang,
            Direction = dir,
            DatastarIntegrity = integrity,
            HeadElements = extra,
            Stylesheets = sheets,
            Script = js,
            AfterTitleText = after,
        };
        cache[(int)mode] = head;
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
    internal static readonly string ClientScript = EmbeddedAsset.Read("Scripts.hyper-client.js");
}

/// <summary>Encodes text straight into the response's pipe, so that no intermediate strings or encoder objects are needed.</summary>
internal readonly struct Utf8Writer(PipeWriter writer)
{
    private static readonly SearchValues<char> AttrSpecial = SearchValues.Create("&<>\"");
    private static readonly SearchValues<char> TextSpecial = SearchValues.Create("&<>");

    public void Write(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty) return;
        while (!text.IsEmpty)
        {
            var dest = writer.GetSpan(Math.Min(Math.Max(text.Length, 16), 4096));
            var status = System.Text.Unicode.Utf8.FromUtf16(text, dest, out var read, out var written, replaceInvalidSequences: true, isFinalBlock: true);
            writer.Advance(written);
            if (status == OperationStatus.Done) return;
            text = text[read..];
            if (status == OperationStatus.DestinationTooSmall && read == 0)
            {
                dest = writer.GetSpan(4);
                System.Text.Unicode.Utf8.FromUtf16(text, dest, out read, out written, replaceInvalidSequences: true, isFinalBlock: true);
                writer.Advance(written);
                text = text[read..];
            }
        }
    }

    public void Write(string text) => Write(text.AsSpan());

    public void WriteEscaped(string text, bool attribute)
    {
        var span = text.AsSpan();
        var special = attribute ? AttrSpecial : TextSpecial;
        while (true)
        {
            var i = span.IndexOfAny(special);
            if (i < 0)
            {
                Write(span);
                return;
            }
            Write(span[..i]);
            WriteBytes(span[i] switch { '&' => "&amp;"u8, '<' => "&lt;"u8, '>' => "&gt;"u8, _ => "&quot;"u8 });
            span = span[(i + 1)..];
        }
    }

    public void WriteBytes(ReadOnlySpan<byte> bytes) => writer.Write(bytes);

    public Task FlushAsync()
    {
        var vt = writer.FlushAsync();
        return vt.IsCompletedSuccessfully ? Task.CompletedTask : vt.AsTask();
    }
}

/// <summary>Writes Datastar's two SSE event types. This is the whole server side of the protocol.</summary>
internal sealed class SseWriter(PipeWriter writer)
{
    /// <summary>Whether Datastar applies each element patch inside a view transition.</summary>
    public bool UseViewTransition { get; set; }

    /// <summary>The key of the element that a view transition runs on. Null runs it on the document. It applies only while <see cref="UseViewTransition"/> is true.</summary>
    public string? ViewTransitionScope { get; set; }

    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        var vt = writer.FlushAsync(cancellationToken);
        return vt.IsCompletedSuccessfully ? Task.CompletedTask : vt.AsTask();
    }

    /// <summary>
    /// Sets the last event id, in a block of its own after the events that it covers. The browser keeps the id and
    /// sends it as <c>Last-Event-ID</c> when it reconnects. A block with no data dispatches no event.
    /// </summary>
    public void WriteId(string id)
    {
        var w = new Utf8Writer(writer);
        w.WriteBytes("id: "u8);
        w.Write(id);
        w.WriteBytes("\n\n"u8);
    }

    public Task Id(string id)
    {
        WriteId(id);
        return FlushAsync();
    }

    public static SseWriter Start(HttpContext http)
    {
        http.Response.ContentType = "text/event-stream";
        http.Response.Headers.CacheControl = "no-cache";
        // Each event must reach the browser when it is flushed, even behind middleware that buffers responses.
        http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        return new SseWriter(http.Response.BodyWriter);
    }

    public Task PatchElements(string html, string? selector = null, string? mode = null)
    {
        var w = new Utf8Writer(writer);
        WriteElements(w, html.AsSpan(), selector, mode, UseViewTransition ? Transition : null, last: true);
        return FlushAsync();
    }

    /// <summary>
    /// Buffers HTML that is already UTF-8 without flushing. Each new line needs its own "data: elements " prefix.
    /// An SVG shape goes in the SVG namespace, because Datastar would otherwise parse a lone shape such as a <c>g</c> element as HTML.
    /// </summary>
    public void WriteElements(ReadOnlySpan<byte> html, bool svg = false, string? selector = null, string? mode = null)
    {
        var w = new Utf8Writer(writer);
        w.WriteBytes("event: datastar-patch-elements\n"u8);
        if (selector is not null) { w.WriteBytes("data: selector "u8); w.Write(selector); w.WriteBytes("\n"u8); }
        if (mode is not null) { w.WriteBytes("data: mode "u8); w.Write(mode); w.WriteBytes("\n"u8); }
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
    }

    public Task PatchElements(ReadOnlySpan<byte> html, bool svg = false, string? selector = null, string? mode = null)
    {
        WriteElements(html, svg, selector, mode);
        return FlushAsync();
    }

    private static void WriteElements(Utf8Writer w, ReadOnlySpan<char> html, string? selector, string? mode, string? transition, bool last)
    {
        w.WriteBytes("event: datastar-patch-elements\n"u8);
        if (selector is not null) { w.WriteBytes("data: selector "u8); w.Write(selector); w.WriteBytes("\n"u8); }
        if (mode is not null) { w.WriteBytes("data: mode "u8); w.Write(mode); w.WriteBytes("\n"u8); }
        if (transition is not null) w.Write(transition);
        w.WriteBytes("data: elements "u8);
        WriteLines(w, html);
        if (last) w.WriteBytes("\n\n"u8);
    }

    /// <summary>Writes HTML that may contain line breaks. Each new line needs its own "data: elements " prefix.</summary>
    private static void WriteLines(Utf8Writer w, ReadOnlySpan<char> html)
    {
        int i;
        while ((i = html.IndexOf('\n')) >= 0)
        {
            w.Write(html[..i].TrimEnd('\r'));
            w.WriteBytes("\ndata: elements "u8);
            html = html[(i + 1)..];
        }
        w.Write(html);
    }

    /// <summary>The event lines that ask Datastar for a view transition, on the scope element when there is one.</summary>
    private string Transition => ViewTransitionScope is { } scope
        ? $"data: useViewTransition true\ndata: viewTransitionSelector {IdSelector(scope)}\n"
        : "data: useViewTransition true\n";

    private void WriteTransition(Utf8Writer w)
    {
        if (ViewTransitionScope is { } scope)
        {
            w.WriteBytes("data: useViewTransition true\ndata: viewTransitionSelector "u8);
            w.Write(IdSelector(scope));
            w.WriteBytes("\n"u8);
        }
        else
        {
            w.WriteBytes("data: useViewTransition true\n"u8);
        }
    }

    /// <summary>Buffers removal of the elements that match a CSS selector without flushing.</summary>
    public void WriteRemoveElements(string selector)
    {
        var w = new Utf8Writer(writer);
        w.WriteBytes("event: datastar-patch-elements\ndata: selector "u8);
        w.Write(selector);
        w.WriteBytes("\ndata: mode remove\n"u8);
        if (UseViewTransition) WriteTransition(w);
        w.WriteBytes("\n"u8);
    }

    /// <summary>Removes the elements that match a CSS selector.</summary>
    public Task RemoveElements(string selector)
    {
        WriteRemoveElements(selector);
        return FlushAsync();
    }

    /// <summary>A CSS selector for the element with an id. Ids that aren't plain identifiers use an attribute selector.</summary>
    public static string IdSelector(string id)
    {
        var plain = id.Length > 0 && !char.IsAsciiDigit(id[0]) && id[0] != '-';
        foreach (var c in id) plain &= char.IsAsciiLetterOrDigit(c) || c is '-' or '_';
        return plain ? "#" + id : "[id=\"" + id.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\a ") + "\"]";
    }

    public void WriteSignals(string json)
    {
        var w = new Utf8Writer(writer);
        w.WriteBytes("event: datastar-patch-signals\ndata: signals "u8);
        w.Write(json);
        w.WriteBytes("\n\n"u8);
    }

    public Task PatchSignals(string json)
    {
        WriteSignals(json);
        return FlushAsync();
    }

    /// <summary>Buffers a script event without flushing.</summary>
    public void WriteScript(string js)
    {
        var w = new Utf8Writer(writer);
        WriteElements(w, $"<div hidden data-init=\"{Html.Attr(js + "; el.remove()")}\"></div>".AsSpan(), "body", "append", UseViewTransition ? Transition : null, last: true);
    }

    /// <summary>
    /// Runs code by appending an element to the body whose <c>data-init</c> runs it, then removes the element.
    /// Datastar evaluates the code, so it runs under a policy without <c>'unsafe-inline'</c>, which a script element
    /// patched into the page would need. Datastar reads <c>$name</c> and <c>@name(</c> in it as signals and actions.
    /// </summary>
    public Task Script(string js)
    {
        WriteScript(js);
        return FlushAsync();
    }
}
