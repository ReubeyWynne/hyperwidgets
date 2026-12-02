using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Hyper;

public static class HyperConfig
{
    /// <summary>The URL of the Datastar script that every page loads.</summary>
    public static string DatastarUrl { get; set; } =
        "https://cdn.jsdelivr.net/gh/starfederation/datastar@1.0.2/bundles/datastar.js";

    /// <summary>Renders generated components from cached templates. Turn off to compare against normal rendering.</summary>
    public static bool CompiledTemplates { get; set; } = true;

    /// <summary>
    /// Renders every templated component both ways and throws if the output differs. This doubles the cost of rendering,
    /// so use it in development and tests only.
    /// </summary>
    public static bool VerifyTemplates { get; set; }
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

    public async Task ExecuteAsync(HttpContext http)
    {
        // Render everything before the response starts, so that a layout error can still become a 500.
        HtmlBuffer? app = null;
        List<byte[]> fragments = [];
        if (keys is null) app = PageRenderer.Render(PageRenderer.Compose(page, http), http).Out;
        else fragments = PageRenderer.Fragments(page, http, keys);

        var sse = SseWriter.Start(http);
        if (app is not null)
        {
            try
            {
                await sse.PatchElements(app.Written);
            }
            finally
            {
                app.Dispose();
            }
        }
        foreach (var html in fragments)
            await sse.PatchElements(html);
        if (signals.Count > 0)
            await sse.PatchSignals(JsonSerializer.Serialize(signals));
        foreach (var js in scripts)
            await sse.Script(js);
    }

    /// <summary>
    /// Keeps the response open and lets the handler send patches over time, for example while a job runs.
    /// The stream ends when the handler returns or the browser disconnects.
    /// </summary>
    public static IResult Stream(Func<PatchStream, CancellationToken, Task> run) => new StreamResult(run);

    private sealed class StreamResult(Func<PatchStream, CancellationToken, Task> run) : IResult
    {
        public async Task ExecuteAsync(HttpContext http)
        {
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

    /// <summary>Re-renders the page inside its layouts and sends the elements with these keys.</summary>
    public async Task Keys(Page page, params string[] keys)
    {
        foreach (var html in PageRenderer.Fragments(page, http, keys))
            await sse.PatchElements(html);
    }
}

internal static class PageRenderer
{
    public static bool IsDatastarRequest(HttpContext http) =>
        http.Request.Headers["Datastar-Request"] == "true";

    /// <summary>Wraps the page in the layouts of its endpoint, innermost first.</summary>
    public static Widget Compose(Page page, HttpContext http)
    {
        var layouts = http.GetEndpoint()?.Metadata.GetOrderedMetadata<LayoutMetadata>() ?? [];
        Widget tree = page;
        for (var i = layouts.Count - 1; i >= 0; i--)
            tree = layouts[i].Build(tree, page);
        return tree;
    }

    /// <summary>The UTF-8 HTML of the elements with the given keys.</summary>
    public static List<byte[]> Fragments(Page page, HttpContext http, string[] keys)
    {
        var shared = Render(Compose(page, http), http, keys.ToHashSet());
        shared.Out.Dispose();
        var captured = shared.Captured;
        var fragments = new List<byte[]>();
        foreach (var key in keys)
        {
            if (!captured.TryGetValue(key, out var html))
                throw new InvalidOperationException($"{page.GetType().Name} rendered no element with the key '{key}'.");
            fragments.Add(html);
        }
        return fragments;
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
        HtmlBuffer app;
        try
        {
            app = Render(Compose(page, http), http).Out;
        }
        catch (LayoutException e)
        {
            // Like Flutter's red error screen: show the rule that broke and where.
            if (!datastar) http.Response.StatusCode = StatusCodes.Status500InternalServerError;
            app = new HtmlBuffer().Append($"""<div id="app" class="w" style="padding:24px"><div class="w layout-error">Layout error: {Html.Text(e.Reason)}{"\n\n"}at {Html.Text(e.WidgetPath)}</div></div>""");
        }

        try
        {
            if (datastar)
            {
                // A link click: morph the new page into the old one, then update the title and the URL.
                var sse = SseWriter.Start(http);
                await sse.PatchElements(app.Written);
                var path = JsonSerializer.Serialize(http.Request.Path.Value ?? "/");
                await sse.Script(
                    $"document.title = {JsonSerializer.Serialize(page.Title)}; " +
                    $"if (location.pathname !== {path}) history.pushState(null, '', {path});");
                return;
            }

            // The rendered HTML is already UTF-8, so it is copied to the response without another encoding pass.
            http.Response.ContentType = "text/html; charset=utf-8";
            var w = new Utf8Writer(http.Response.BodyWriter);
            var head = DocumentHead.Current;
            w.WriteBytes(head.BeforeTitle);
            w.Write(Html.Text(page.Title));
            w.WriteBytes(head.AfterTitle);
            w.WriteBytes(app.Written);
            w.WriteBytes("</body>\n</html>\n"u8);
            await w.FlushAsync();
        }
        finally
        {
            app.Dispose();
        }
    }
}

/// <summary>
/// The document head as UTF-8 bytes. It only changes when <see cref="HyperConfig.DatastarUrl"/> changes,
/// so it is encoded once instead of on every request. Only the title varies between pages.
/// </summary>
internal sealed record DocumentHead(string DatastarUrl, byte[] BeforeTitle, byte[] AfterTitle)
{
    private static DocumentHead? current;

    public static DocumentHead Current
    {
        get
        {
            var url = HyperConfig.DatastarUrl;
            if (current is { } c && c.DatastarUrl == url) return c;
            var before = """
                <!doctype html>
                <html lang="en">
                <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>
                """;
            var after = $$"""
                </title>
                <style>{{Css.Reset}}</style>
                <script type="module" src="{{Html.Attr(url)}}"></script>
                <script>addEventListener('popstate', () => location.reload())</script>
                </head>
                <body>
                """;
            return current = new DocumentHead(url, Encoding.UTF8.GetBytes(before), Encoding.UTF8.GetBytes(after));
        }
    }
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
    public static SseWriter Start(HttpContext http)
    {
        http.Response.ContentType = "text/event-stream";
        http.Response.Headers.CacheControl = "no-cache";
        return new SseWriter(http.Response);
    }

    public Task PatchElements(string html, string? selector = null, string? mode = null)
    {
        var w = new Utf8Writer(response.BodyWriter);
        WriteElements(w, html.AsSpan(), selector, mode, last: true);
        return w.FlushAsync();
    }

    /// <summary>Sends HTML that is already UTF-8. Each new line needs its own "data: elements " prefix.</summary>
    public Task PatchElements(ReadOnlySpan<byte> html)
    {
        var w = new Utf8Writer(response.BodyWriter);
        w.WriteBytes("event: datastar-patch-elements\ndata: elements "u8);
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

    private static void WriteElements(Utf8Writer w, ReadOnlySpan<char> html, string? selector, string? mode, bool last)
    {
        w.Write("event: datastar-patch-elements\n");
        if (selector is not null) { w.Write("data: selector "); w.Write(selector); w.Write("\n"); }
        if (mode is not null) { w.Write("data: mode "); w.Write(mode); w.Write("\n"); }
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

    public Task PatchSignals(string json)
    {
        var w = new Utf8Writer(response.BodyWriter);
        w.Write("event: datastar-patch-signals\ndata: signals ");
        w.Write(json);
        w.Write("\n\n");
        return w.FlushAsync();
    }

    /// <summary>Runs a script by appending it to the body. The script removes itself after it runs.</summary>
    public Task Script(string js) =>
        PatchElements($"<script data-effect=\"el.remove()\">{js}</script>", selector: "body", mode: "append");
}
