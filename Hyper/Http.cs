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
        var tree = PageRenderer.Compose(page, http);
        List<string> fragments;
        if (keys is null)
        {
            fragments = [PageRenderer.Render(tree, http).Out.ToString()];
        }
        else
        {
            var captured = PageRenderer.Render(tree, http, keys.ToHashSet()).Captured;
            fragments = [];
            foreach (var key in keys)
            {
                if (!captured.TryGetValue(key, out var html))
                    throw new InvalidOperationException($"{page.GetType().Name} rendered no element with the key '{key}'.");
                fragments.Add(html);
            }
        }

        var sse = SseWriter.Start(http);
        foreach (var html in fragments)
            await sse.PatchElements(html);
        if (signals.Count > 0)
            await sse.PatchSignals(JsonSerializer.Serialize(signals));
        foreach (var js in scripts)
            await sse.Script(js);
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

    /// <summary>Renders the tree inside the root element, which fills the viewport.</summary>
    public static RenderShared Render(Widget tree, HttpContext http, IReadOnlySet<string>? capture = null)
    {
        var shared = new RenderShared(capture);
        var ctx = new RenderContext { Shared = shared, Build = new BuildContext(http) };
        var root = ctx.Element("div", "app", (false, false));
        root.Open();
        tree.Render(ctx.Child(LayoutContext.Viewport));
        root.Close();
        return shared;
    }

    public static async Task WritePageAsync(Page page, HttpContext http)
    {
        bool datastar = IsDatastarRequest(http);
        string app;
        try
        {
            app = Render(Compose(page, http), http).Out.ToString();
        }
        catch (LayoutException e)
        {
            // Like Flutter's red error screen: show the rule that broke and where.
            if (!datastar) http.Response.StatusCode = StatusCodes.Status500InternalServerError;
            app = $"""<div id="app" class="w" style="padding:24px"><div class="w layout-error">Layout error: {Html.Text(e.Reason)}{"\n\n"}at {Html.Text(e.WidgetPath)}</div></div>""";
        }

        if (datastar)
        {
            // A link click: morph the new page into the old one, then update the title and the URL.
            var sse = SseWriter.Start(http);
            await sse.PatchElements(app);
            var path = JsonSerializer.Serialize(http.Request.Path.Value ?? "/");
            await sse.Script(
                $"document.title = {JsonSerializer.Serialize(page.Title)}; " +
                $"if (location.pathname !== {path}) history.pushState(null, '', {path});");
            return;
        }

        http.Response.ContentType = "text/html; charset=utf-8";
        await http.Response.WriteAsync($$"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{Html.Text(page.Title)}}</title>
            <style>{{Css.Reset}}</style>
            <script type="module" src="{{Html.Attr(HyperConfig.DatastarUrl)}}"></script>
            <script>addEventListener('popstate', () => location.reload())</script>
            </head>
            <body>{{app}}</body>
            </html>
            """);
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
        var sb = new StringBuilder("event: datastar-patch-elements\n");
        if (selector is not null) sb.Append("data: selector ").Append(selector).Append('\n');
        if (mode is not null) sb.Append("data: mode ").Append(mode).Append('\n');
        foreach (var line in html.Split('\n'))
            sb.Append("data: elements ").Append(line.TrimEnd('\r')).Append('\n');
        return Send(sb.Append('\n'));
    }

    public Task PatchSignals(string json) =>
        Send(new StringBuilder("event: datastar-patch-signals\ndata: signals ").Append(json).Append("\n\n"));

    /// <summary>Runs a script by appending it to the body. The script removes itself after it runs.</summary>
    public Task Script(string js) =>
        PatchElements($"<script data-effect=\"el.remove()\">{js}</script>", selector: "body", mode: "append");

    private async Task Send(StringBuilder sb)
    {
        await response.WriteAsync(sb.ToString());
        await response.Body.FlushAsync();
    }
}
