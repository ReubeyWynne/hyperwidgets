using System.Security;
using System.Text;

namespace Site.Docs;

public static class SiteEndpoints
{
    private static readonly string[] StaticRoutes =
    [
        "/",
        "/showcase",
        "/clockwork",
        "/kit",
        "/layout",
        "/forms",
        "/streams",
        "/benchmarks",
        "/search",
        "/docs",
    ];

    private static readonly Lazy<string> CachedLlmsFull = new(BuildLlmsFullTxt);

    public static void MapSiteDiscoveryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/robots.txt", HandleRobots);
        endpoints.MapGet("/sitemap.xml", HandleSitemap);
        endpoints.MapGet("/llms.txt", HandleLlmsTxt);
        endpoints.MapGet("/llms-full.txt", HandleLlmsFullTxt);
        endpoints.MapGet("/docs/{slug}.md", HandleDocMarkdown);
    }

    public static string BuildRobotsTxt(SiteOrigin origin) =>
        $"""
        User-agent: *
        Allow: /

        Sitemap: {origin.Url("/sitemap.xml")}
        """;

    public static string BuildSitemapXml(SiteOrigin origin)
    {
        var sb = new StringBuilder();
        sb.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        sb.AppendLine("""<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">""");
        foreach (var path in StaticRoutes)
            sb.Append("  <url><loc>").Append(SecurityElement.Escape(origin.Url(path))).AppendLine("</loc></url>");
        foreach (var entry in DocCatalog.All)
            sb.Append("  <url><loc>").Append(SecurityElement.Escape(origin.Url($"/docs/{entry.Slug}"))).AppendLine("</loc></url>");
        sb.AppendLine("</urlset>");
        return sb.ToString();
    }

    public static string BuildLlmsTxt(SiteOrigin origin)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# hyperwidgets");
        sb.AppendLine();
        sb.AppendLine("> Flutter-style declarative C# UI widget library rendered on ASP.NET Core to semantic HTML5, layered CSS, and Datastar SSE patches, with Native AOT compatibility.");
        sb.AppendLine();
        sb.AppendLine("## Interactive demos");
        sb.AppendLine();
        sb.AppendLine($"- [Overview and workbench]({origin.Url("/")}): Live Region patches, overlays, scoped theming, and translated browser lambdas.");
        sb.AppendLine($"- [Showcase]({origin.Url("/showcase")}): Production samples including Skirmish multiplayer war game and Fieldwork Studio.");
        sb.AppendLine($"- [No. 7 Clockwork House]({origin.Url("/clockwork")}): Standalone full-viewport SVG cutaway house with pneumatic mail tubes, tape deck switchboard, boiler whistle, cat, blackout switch and star notes.");
        sb.AppendLine($"- [Kit gallery]({origin.Url("/kit")}): Hyper.UI controls, DataList tables, and native invoker overlays.");
        sb.AppendLine($"- [Layout lab]({origin.Url("/layout")}): Constraint layout, Split, AutoGrid, and live LayoutException traces.");
        sb.AppendLine($"- [Forms]({origin.Url("/forms")}): Client constraints, Signal binding, file uploads, and accessible Field errors.");
        sb.AppendLine($"- [Streams and patches]({origin.Url("/streams")}): Deferred SSR streaming, Patch.Stream jobs, and keyed list edits.");
        sb.AppendLine($"- [Benchmarks]({origin.Url("/benchmarks")}): Compiled template throughput, allocations, and HTTP/2 fan-out.");
        sb.AppendLine();
        sb.AppendLine("## Guides");
        sb.AppendLine();
        foreach (var entry in DocCatalog.All.Where(d => d.Group == DocGroup.Guides))
            sb.AppendLine($"- [{entry.Title}]({origin.Url($"/docs/{entry.Slug}.md")}): {entry.Summary}");
        sb.AppendLine();
        sb.AppendLine("## Reference");
        sb.AppendLine();
        foreach (var entry in DocCatalog.All.Where(d => d.Group == DocGroup.Reference))
            sb.AppendLine($"- [{entry.Title}]({origin.Url($"/docs/{entry.Slug}.md")}): {entry.Summary}");
        sb.AppendLine();
        sb.AppendLine("## Full plain-text documentation");
        sb.AppendLine();
        sb.AppendLine($"- [Complete documentation corpus]({origin.Url("/llms-full.txt")}): Single combined Markdown document of all guides, diagnostics, and source map.");
        return sb.ToString();
    }

    public static string BuildLlmsFullTxt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# hyperwidgets complete documentation");
        sb.AppendLine();
        foreach (var entry in DocCatalog.All)
        {
            sb.Append("<!-- source: /docs/").Append(entry.Slug).AppendLine(".md -->");
            sb.AppendLine();
            sb.AppendLine(DocCatalog.ReadRawMarkdown(entry).TrimEnd());
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static Task HandleRobots(HttpContext http)
    {
        var origin = http.RequestServices.GetRequiredService<SiteOrigin>();
        http.Response.ContentType = "text/plain; charset=utf-8";
        return http.Response.WriteAsync(BuildRobotsTxt(origin), http.RequestAborted);
    }

    private static Task HandleSitemap(HttpContext http)
    {
        var origin = http.RequestServices.GetRequiredService<SiteOrigin>();
        http.Response.ContentType = "application/xml; charset=utf-8";
        return http.Response.WriteAsync(BuildSitemapXml(origin), http.RequestAborted);
    }

    private static Task HandleLlmsTxt(HttpContext http)
    {
        var origin = http.RequestServices.GetRequiredService<SiteOrigin>();
        http.Response.ContentType = "text/plain; charset=utf-8";
        return http.Response.WriteAsync(BuildLlmsTxt(origin), http.RequestAborted);
    }

    private static Task HandleLlmsFullTxt(HttpContext http)
    {
        http.Response.ContentType = "text/plain; charset=utf-8";
        return http.Response.WriteAsync(CachedLlmsFull.Value, http.RequestAborted);
    }

    private static Task HandleDocMarkdown(HttpContext http)
    {
        var slug = http.Request.RouteValues["slug"]?.ToString();
        if (string.IsNullOrEmpty(slug) || DocCatalog.FindEntry(slug) is not { } entry)
        {
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            http.Response.ContentType = "text/plain; charset=utf-8";
            return http.Response.WriteAsync("Documentation slug not found.", http.RequestAborted);
        }

        http.Response.ContentType = "text/markdown; charset=utf-8";
        return http.Response.WriteAsync(DocCatalog.ReadRawMarkdown(entry), http.RequestAborted);
    }
}
