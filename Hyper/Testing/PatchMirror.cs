using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

namespace Hyper.Testing;

/// <summary>What one patch cost on the wire.</summary>
public sealed record PatchCost(int Events, int Bytes);

/// <summary>A patched page differs from a fresh render of it.</summary>
public sealed class PatchMismatchException(string message) : Exception(message);

/// <summary>
/// A browser tab for tests. It renders a page once, takes patches as the browser would, and then proves that the result
/// matches a fresh render. A patch that forgot something makes <see cref="AssertMatchesFreshRender"/> throw.
/// </summary>
public sealed class PatchMirror
{
    private readonly IServiceProvider services;
    private readonly Func<Page> page;
    private readonly TestDom dom;

    private PatchMirror(IServiceProvider services, Func<Page> page, string html)
    {
        (this.services, this.page) = (services, page);
        dom = new TestDom(html);
        Declare(dom.Root, dom.Signals);
    }

    /// <summary>Opens the page. <paramref name="page"/> must build it from the app's current state each time.</summary>
    /// <param name="services">Services with <c>AddHyper</c>, configured as the app configures it.</param>
    public static async Task<PatchMirror> Open(IServiceProvider services, Func<Page> page)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(page);
        return new PatchMirror(services, page, await Render(services, page()));
    }

    public async Task<PatchCost> Apply(Patch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        var body = new MemoryStream();
        await patch.ExecuteAsync(Context(services, body));
        var sse = Encoding.UTF8.GetString(body.ToArray());
        var events = dom.Apply(sse);
        // New elements declare their signals to the browser, as the first ones did.
        foreach (var block in sse.Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var html = string.Join('\n', block.Split('\n').Where(l => l.StartsWith("data: elements ", StringComparison.Ordinal)).Select(l => l["data: elements ".Length..]));
            if (html.Length == 0) continue;
            foreach (var element in TestDom.Parse(html).OfType<TestDom.Element>()) Declare(element, dom.Signals);
        }
        return new PatchCost(events, (int)body.Length);
    }

    /// <summary>Throws <see cref="PatchMismatchException"/> where the tab's HTML or signals differ from a fresh render.</summary>
    public async Task AssertMatchesFreshRender()
    {
        var fresh = new TestDom(await Render(services, page()));
        Declare(fresh.Root, fresh.Signals);
        static bool Skip(string name) => name.StartsWith("data-signals", StringComparison.Ordinal);
        var (have, want) = (dom.Html(Skip), fresh.Html(Skip));
        if (have != want)
        {
            var at = 0;
            while (at < have.Length && at < want.Length && have[at] == want[at]) at++;
            throw new PatchMismatchException(
                $"The patched page differs from a fresh render.\nPatched: {Around(have, at)}\nFresh:   {Around(want, at)}");
        }
        foreach (var (name, value) in fresh.Signals)
            if (!JsonNode.DeepEquals(dom.Signals[name], value))
                throw new PatchMismatchException($"Signal '{name}' is {dom.Signals[name]?.ToJsonString() ?? "missing"} after the patches, and {value?.ToJsonString()} in a fresh render.");
    }

    private static string Around(string html, int at) => html[Math.Max(0, at - 80)..Math.Min(html.Length, at + 80)];

    private static DefaultHttpContext Context(IServiceProvider services, Stream body)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Path = "/";
        http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = body;
        return http;
    }

    private static async Task<string> Render(IServiceProvider services, Page page)
    {
        var fragments = await PageRenderer.FragmentsAsync(page, Context(services, new MemoryStream()), ["app"]);
        return Encoding.UTF8.GetString(fragments[0].Html);
    }

    // Reads data-signals and data-signals:name attributes. Browser-only defaults (__ifmissing) are left alone.
    private static void Declare(TestDom.Element element, JsonObject into)
    {
        foreach (var (attribute, raw) in element.Attrs)
        {
            if (raw is null || !attribute.StartsWith("data-signals", StringComparison.Ordinal) || attribute.Contains("__ifmissing", StringComparison.Ordinal)) continue;
            JsonNode? value;
            try { value = JsonNode.Parse(WebUtility.HtmlDecode(raw)); }
            catch (JsonException) { continue; }
            var colon = attribute.IndexOf(':');
            if (colon < 0)
            {
                if (value is JsonObject all) TestDom.Merge(into, all);
                continue;
            }
            var name = Camel(attribute[(colon + 1)..].Split("__")[0]);
            TestDom.Merge(into, new JsonObject { [name] = value });
        }
        foreach (var child in element.Children.OfType<TestDom.Element>()) Declare(child, into);
    }

    private static string Camel(string kebab)
    {
        var text = new StringBuilder();
        var upper = false;
        foreach (var c in kebab)
        {
            if (c == '-') { upper = true; continue; }
            text.Append(upper ? char.ToUpperInvariant(c) : c);
            upper = false;
        }
        return text.ToString();
    }
}
