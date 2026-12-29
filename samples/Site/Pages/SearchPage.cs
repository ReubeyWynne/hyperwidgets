using System.Text.Json;
using Site.Docs;

namespace Site.Pages;

public static class SearchSignals
{
    public static readonly Signal<string> ModalQuery = new("siteSearchQuery");
    public static readonly Signal<string> ModalScope = new("siteSearchScope");
    public static readonly Signal<string> PageQuery = new("pageSearchQuery");
    public static readonly Signal<string> PageScope = new("pageSearchScope");

    public static IReadOnlyList<string> Scopes { get; } = ["All", "Guides", "API", "Diagnostics", "Playground"];
}

public sealed partial record SiteSearchDialog : Component
{
    protected override Widget Build() =>
        Dialog("site-search", "Search documentation",
            body: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Row(spacing: 8, children: [
                    Expanded(TextField(
                        SearchSignals.ModalQuery,
                        type: InputType.Search,
                        placeholder: "Search guides, API types, diagnostics (e.g. DataList, HWR107)...",
                        name: "modalSearchQuery",
                        onSubmit: Call(new SearchPage.Query(Target: "modal"), SignalFilter.Only(SearchSignals.ModalQuery, SearchSignals.ModalScope)))
                        .On("input__debounce.150ms", Call(new SearchPage.Query(Target: "modal"), SignalFilter.Only(SearchSignals.ModalQuery, SearchSignals.ModalScope)))
                        .Attr("data-search-input", "")
                        .Attr("role", "combobox")
                        .Attr("aria-autocomplete", "list")
                        .Attr("aria-controls", "site-search-modal-options")
                        .Attr("aria-expanded", "true")
                        .Attr("autofocus", "")),
                    Button("Search", onPressed: Call(new SearchPage.Query(Target: "modal"), SignalFilter.Only(SearchSignals.ModalQuery, SearchSignals.ModalScope))),
                ]),
                new SiteSearchScopes("All", "modal"),
                new SiteSearchResults("", "All", 16, "modal"),
                Wrap(spacing: Space.Md, runSpacing: Space.Xs, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    HintPair("↑ ↓", "navigate"),
                    HintPair("Enter", "open"),
                    HintPair("Esc", "close"),
                ]).Class("site-search-hints"),
            ]).Signals(SearchSignals.ModalQuery, "", ifMissing: true).Signals(SearchSignals.ModalScope, "All", ifMissing: true),
            actions: [
                Link(new SearchPage.Show(), Text("Open full search")).Class("ui-btn ui-outline"),
                Button("Close", variant: ButtonVariant.Ghost, command: Command.Close("site-search")),
            ])
        .Class("site-search-dialog")
        .Attr("data-search-dialog", "");

    private static Widget HintPair(string key, string label) =>
        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 5, children: [
            Mono(key).Class("site-kbd"),
            Text(label, style: TextStyle.Small),
        ]);
}

public sealed partial record SiteSearchScopes(string ActiveScope, string Target) : Component
{
    public override Key? Key => $"site-search-{Target}-scopes";

    protected override Widget Build() =>
        Wrap(spacing: Space.Xs, runSpacing: Space.Xs, children: [
            .. SearchSignals.Scopes.Select(scope =>
                Button(scope,
                    onPressed: Call(new SearchPage.Query(scope, Target),
                        SignalFilter.Only(Target == "page" ? SearchSignals.PageQuery : SearchSignals.ModalQuery)),
                    variant: string.Equals(ActiveScope, scope, StringComparison.OrdinalIgnoreCase)
                        ? ButtonVariant.Primary
                        : ButtonVariant.Outline)),
        ]);
}

public sealed partial record SiteSearchResults(string Query, string Scope, int Limit, string Target) : Component
{
    public override Key? Key => $"site-search-{Target}-results";

    protected override Widget Build() => RenderHits();

    private Widget RenderHits()
    {
        var effectiveLimit = Target == "modal" && string.IsNullOrWhiteSpace(Query) ? Math.Min(Limit, 6) : Limit;
        var hits = DocSearch.Search(Query, Scope, effectiveLimit);
        var trimmed = Query.Trim();
        var summary = trimmed.Length == 0
            ? (Scope == "All" ? "Popular destinations" : $"{hits.Count} entries in {Scope}")
            : $"{hits.Count} result{(hits.Count == 1 ? "" : "s")} for \"{trimmed}\"{(Scope == "All" ? "" : $" in {Scope}")}";

        var hitsList = new List<Widget>();

        if (hits.Count == 0)
        {
            hitsList.Add(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Text("No matching documentation found. Try a type name like Patch or DataList, a diagnostic like HWR107, or a guide topic.",
                    style: TextStyle.Muted),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Link(new DocPage.Show("hyper-api"), Text("Browse Hyper API"), navigation: LinkNavigation.Document).Class("ui-btn ui-outline"),
                    Link(new DocPage.Show("diagnostics"), Text("Browse diagnostics"), navigation: LinkNavigation.Document).Class("ui-btn ui-outline"),
                ]),
            ]));
        }
        else
        {
            var index = 0;
            foreach (var hit in hits)
            {
                var link = Link(
                    hit.Href,
                    Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 2, children: [
                        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [
                            Flexible(new HighlightedText(hit.Title, trimmed).Class("site-search-hit-title")),
                            Text(hit.Section).Class("site-search-hit-meta"),
                        ]),
                        new HighlightedText(hit.Snippet, trimmed).Class("site-search-hit-snippet"),
                    ]),
                    navigation: LinkNavigation.Document).Class("site-search-hit");
                if (Target == "modal")
                    link = link.Attr("id", $"site-search-option-{index++}")
                        .Attr("role", "option")
                        .Attr("aria-selected", "false");
                hitsList.Add(link);
            }
        }

        var options = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: hitsList);
        if (Target == "modal")
            options = options.Attr("id", "site-search-modal-options")
                .Attr("role", "listbox")
                .Attr("aria-label", "Search results");
        var status = Tabular(summary, style: TextStyle.Muted)
            .Attr("role", "status")
            .Attr("aria-live", "polite")
            .Attr("aria-atomic", "true");
        var col = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [status, options]);
        return Target == "modal" ? col.Class("site-search-results") : col;
    }
}

public sealed record HighlightedText(string Content, string Query) : Widget
{
    protected override void RenderCore(RenderContext ctx)
    {
        var el = ctx.Element("span", Key, ctx.Layout.Fill((false, false))).Class("hw-t").Class("site-hl");
        el.Open();

        if (string.IsNullOrEmpty(Content))
        {
            el.Close();
            return;
        }

        var innerCtx = ctx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
        var spans = FindMatchRanges(Content, Query);
        if (spans.Count == 0)
        {
            RenderChild(Text(Content), innerCtx);
            el.Close();
            return;
        }

        var cursor = 0;
        foreach (var (start, end) in spans)
        {
            if (start > cursor)
                RenderChild(Text(Content[cursor..start]), innerCtx);

            var mark = innerCtx.Element("mark", null, (false, false)).Class("site-mark");
            mark.Open();
            RenderChild(Text(Content[start..end]), innerCtx);
            mark.Close();
            cursor = end;
        }

        if (cursor < Content.Length)
            RenderChild(Text(Content[cursor..]), innerCtx);

        el.Close();
    }

    private static List<(int Start, int End)> FindMatchRanges(string text, string query)
    {
        var ranges = new List<(int Start, int End)>();
        if (string.IsNullOrWhiteSpace(query)) return ranges;

        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(t => t.Length >= 2)
            .OrderByDescending(t => t.Length)
            .ToArray();
        if (terms.Length == 0) return ranges;

        foreach (var term in terms)
        {
            var idx = 0;
            while (idx < text.Length)
            {
                var found = text.IndexOf(term, idx, StringComparison.OrdinalIgnoreCase);
                if (found < 0) break;
                ranges.Add((found, found + term.Length));
                idx = found + term.Length;
            }
        }

        if (ranges.Count <= 1) return ranges;

        ranges.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : b.End.CompareTo(a.End));
        var merged = new List<(int Start, int End)>(ranges.Count) { ranges[0] };
        for (var i = 1; i < ranges.Count; i++)
        {
            var last = merged[^1];
            var cur = ranges[i];
            if (cur.Start <= last.End)
                merged[^1] = (last.Start, Math.Max(last.End, cur.End));
            else
                merged.Add(cur);
        }
        return merged;
    }
}

public sealed partial record SearchPage(SiteOrigin Origin, string? Q = null, string? Scope = null) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => string.IsNullOrWhiteSpace(Q) ? "Search | hyperwidgets" : $"Search: {Q.Trim()} | hyperwidgets";

    public override PageMetadata Metadata => MetadataFor(Origin, "/search",
        "Search hyperwidgets guides, API signatures, compiler diagnostics and interactive playgrounds.");

    protected override Widget Scaffold() => RenderBody();

    private Widget RenderBody()
    {
        var initialQuery = Q?.Trim() ?? "";
        var activeScope = DocSearch.NormalizeScope(Scope);
        var signalsJson = $$"""{pageSearchQuery: {{JsonSerializer.Serialize(initialQuery, SiteJson.Default.String)}}, pageSearchScope: {{JsonSerializer.Serialize(activeScope, SiteJson.Default.String)}}}""";
        var guideCount = DocCatalog.All.Count(d => d.Group == DocGroup.Guides);
        var refCount = DocCatalog.All.Count(d => d.Group == DocGroup.Reference);

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Link(new HomePage.Show(), Text("Overview")),
                    Text("/"),
                    Text("Search"),
                ]).Class("site-breadcrumbs"),
                Headline("Search documentation"),
                Text($"Searches across all {guideCount} guides, {refCount} reference documents, compiler diagnostics, live showcase demos and every public signature in Hyper and Hyper.UI.",
                    style: TextStyle.Muted),
            ]),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Row(spacing: 8, children: [
                    Expanded(TextField(
                        SearchSignals.PageQuery,
                        type: InputType.Search,
                        placeholder: "Search guides, API types, diagnostics (e.g. DataList, HWR107)...",
                        name: "pageSearchQuery",
                        onSubmit: Call(new Query(Target: "page"), SignalFilter.Only(SearchSignals.PageQuery, SearchSignals.PageScope)))
                        .On("input__debounce.150ms", Call(new Query(Target: "page"), SignalFilter.Only(SearchSignals.PageQuery, SearchSignals.PageScope)))),
                    Button("Search", onPressed: Call(new Query(Target: "page"), SignalFilter.Only(SearchSignals.PageQuery, SearchSignals.PageScope))),
                ]),
                new SiteSearchScopes(activeScope, "page"),
                new SiteSearchResults(initialQuery, activeScope, 40, "page"),
            ]).Signals(signalsJson),
        ]);
    }

    [Route("GET /search")]
    public sealed partial record Show(string? Q = null, string? Scope = null)
    {
        public static SearchPage Handle(Show route, SiteOrigin origin) => new(origin, route.Q, route.Scope);
    }

    [Route("POST /search/query")]
    public sealed partial record Query(string? Scope = null, string? Target = null)
    {
        public static Patch Handle(Query route, Signals signals)
        {
            var isPage = string.Equals(route.Target, "page", StringComparison.OrdinalIgnoreCase);
            var qSignal = isPage ? SearchSignals.PageQuery : SearchSignals.ModalQuery;
            var scopeSignal = isPage ? SearchSignals.PageScope : SearchSignals.ModalScope;
            var target = isPage ? "page" : "modal";
            var limit = isPage ? 40 : 16;

            var q = signals.Get(qSignal) ?? "";
            var activeScope = DocSearch.NormalizeScope(route.Scope ?? signals.Get(scopeSignal));

            return Patch.Widgets(
                    new SiteSearchScopes(activeScope, target),
                    new SiteSearchResults(q, activeScope, limit, target))
                + Patch.Signals(scopeSignal, activeScope);
        }
    }
}

