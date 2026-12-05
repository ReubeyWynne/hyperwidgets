using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.UI.Nodes;

internal abstract record SiteWidget : Widget
{
    protected static readonly LayoutContext ContentLayout = new() { TightWidth = true, BoundedHeight = false };

    protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected El SiteElement(RenderContext ctx, string tag, string cssClass) =>
        ctx.Element(tag, Key, ctx.Layout.Fill(Expands(ctx))).Class(cssClass);
}

internal sealed record SiteHeader(Widget Brand, IReadOnlyList<SiteLink> Links) : Component
{
    protected override Widget Build(BuildContext context) =>
        new SiteHeaderElement(Brand, Links, Links.Count > 0 ? context.PagePath : "");
}

internal sealed record SiteHeaderElement(Widget Brand, IReadOnlyList<SiteLink> Links, string CurrentPath) : SiteWidget
{
    private static readonly LayoutContext BrandLayout = new() { BoundedHeight = false };

    protected override void RenderCore(RenderContext ctx)
    {
        var header = SiteElement(ctx, "header", "ui-site-header");
        header.Open();
        var content = ctx.Child(ContentLayout);
        var bar = content.Element("div", null, (true, false)).Class("ui-site-measure").Class("ui-site-bar");
        bar.Open();
        var brand = content.Element("div", null, (false, false)).Class("ui-site-brand");
        brand.Open();
        RenderChild(Brand, content.Child(BrandLayout));
        brand.Close();
        if (Links.Count > 0)
        {
            RenderNavigation(content, "ui-site-nav-wide");

            // Separate copies let the wide navigation stay usable without overriding the semantics of closed details.
            var details = content.Element("details", null, (false, false)).Class("ui-site-nav-disclosure");
            details.Open();
            var summary = content.Element("summary", null, (false, false));
            summary.Open();
            RenderChild(Text("Menu"), content);
            summary.Close();
            RenderNavigation(content, "ui-site-nav-narrow");
            details.Close();
        }
        bar.Close();
        header.Close();
    }

    private void RenderNavigation(RenderContext ctx, string cssClass)
    {
        var nav = ctx.Element("nav", null, (false, false)).Class(cssClass).Attr("aria-label", "Primary");
        nav.Open();
        var list = ctx.Element("ul", null, (false, false)).Class("ui-site-links").Attr("role", "list");
        list.Open();
        foreach (var item in Links)
        {
            var entry = ctx.Element("li", null, (false, false));
            entry.Open();
            var href = item.Route.Url;
            var link = Link(href, Text(item.Label), navigation: LinkNavigation.Document).Class("ui-site-link");
            if (IsCurrentPage(href, CurrentPath)) link = link.Attr("aria-current", "page");
            RenderChild(link, ctx);
            entry.Close();
        }
        list.Close();
        nav.Close();
    }

    private static bool IsCurrentPage(string href, string currentPath)
    {
        if (!href.StartsWith('/') || href.StartsWith("//", StringComparison.Ordinal)) return false;

        var path = href.AsSpan();
        var end = path.IndexOfAny('?', '#');
        if (end >= 0) path = path[..end];
        if (path.Contains('%')) path = PathString.FromUriComponent(path.ToString()).Value.AsSpan();
        return path.TrimEnd('/').Equals(currentPath.AsSpan().TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed record SiteBand(string Tag, string CssClass, Widget Child, bool FullBleed) : SiteWidget
{
    protected override void RenderCore(RenderContext ctx)
    {
        var band = SiteElement(ctx, Tag, CssClass);
        if (FullBleed) band.Class("ui-site-full-bleed");
        band.Open();
        var content = ctx.Child(ContentLayout);
        if (FullBleed)
        {
            RenderChild(Child, content);
        }
        else
        {
            var measure = content.Element("div", null, (true, false)).Class("ui-site-measure");
            measure.Open();
            RenderChild(Child, content);
            measure.Close();
        }
        band.Close();
    }
}

internal sealed record SiteHero(Widget Content, Widget Media, HeroLayout Layout) : SiteWidget
{
    protected override void RenderCore(RenderContext ctx)
    {
        var hero = SiteElement(ctx, "div", "ui-hero").Class(Layout == HeroLayout.Overlay ? "ui-hero-overlay" : "ui-hero-split");
        hero.Open();
        var content = ctx.Child(ContentLayout);
        var copy = content.Element("div", null, (false, false)).Class("ui-hero-content");
        copy.Open();
        RenderChild(Content, content);
        copy.Close();
        var media = content.Element("div", null, (false, false)).Class("ui-hero-media");
        media.Open();
        RenderChild(Media, content);
        media.Close();
        hero.Close();
    }
}

internal sealed record SiteGallery(IReadOnlyList<Widget> Items) : SiteWidget
{
    protected override void RenderCore(RenderContext ctx)
    {
        var gallery = SiteElement(ctx, "ul", "ui-media-gallery").Attr("role", "list");
        gallery.Open();
        var content = ctx.Child(ContentLayout);
        foreach (var item in Items)
        {
            var cell = content.Element("li", null, (false, false));
            cell.Open();
            RenderChild(item, content);
            cell.Close();
        }
        gallery.Close();
    }
}
