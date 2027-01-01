using Hyper;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace SampleMarketing;

internal static class Marketing
{
    internal static Widget SiteHeader(Widget brand, IReadOnlyList<(string Label, IRoute Route)> links) =>
        PagePath(path => Header(Column(children: [
            Container(child: brand).Class("marketing-brand"),
            Navigation(links, path).Class("marketing-nav-wide"),
            Details(Text("Menu"), Navigation(links, path).Class("marketing-nav-narrow")).Class("marketing-nav-disclosure"),
        ]).Class("marketing-measure marketing-bar")).Class("marketing-header"));

    private static Widget Navigation(IReadOnlyList<(string Label, IRoute Route)> links, string path) =>
        Nav(Column(tag: SemanticTag.UnorderedList, children: [.. links.Select(item =>
            Container(tag: SemanticTag.ListItem, child: NavigationLink(item.Label, item.Route.Url, path))
        )]).Class("marketing-links").Attr("role", "list")).Attr("aria-label", "Primary");

    private static Widget NavigationLink(string label, string href, string currentPath)
    {
        var link = Link(href, Text(label)).Class("marketing-link");
        if (!href.StartsWith('/') || href.StartsWith("//", StringComparison.Ordinal)) return link;

        var path = href.AsSpan();
        var end = path.IndexOfAny('?', '#');
        if (end >= 0) path = path[..end];
        if (path.Contains('%')) path = PathString.FromUriComponent(path.ToString()).Value.AsSpan();
        return path.TrimEnd('/').Equals(currentPath.AsSpan().TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
            ? link.Attr("aria-current", "page")
            : link;
    }

    internal static Widget SiteSection(Widget child, bool fullBleed = false) =>
        fullBleed
            ? Section(child).Class("marketing-section marketing-full-bleed")
            : Section(Measure(child)).Class("marketing-section");

    internal static Widget SiteFooter(Widget child) =>
        Footer(Measure(child)).Class("marketing-footer");

    internal static Widget SiteHero(Widget content, Widget media, bool overlay = false) =>
        Column(children: [
            Container(child: content).Class("marketing-hero-content"),
            Container(child: media).Class("marketing-hero-media"),
        ]).Class(overlay ? "marketing-hero marketing-hero-overlay" : "marketing-hero marketing-hero-split");

    internal static Widget SiteGallery(IReadOnlyList<Widget> items) =>
        Column(tag: SemanticTag.UnorderedList, children: [.. items.Select(item =>
            Container(child: item, tag: SemanticTag.ListItem)
        )]).Class("marketing-gallery").Attr("role", "list");

    private static Widget Measure(Widget child) => Container(child: child).Class("marketing-measure");
}
