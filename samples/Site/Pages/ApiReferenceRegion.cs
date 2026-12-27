using System.Text.Json;
using Site.Docs;

namespace Site.Pages;

[Region("/regions/api-ref/{Slug}")]
public sealed partial record ApiReferenceRegion(string Slug, string? Q = null, string? Cat = null, bool ShowBoilerplate = false, string? Expand = null) : Region
{
    public static readonly Signal<string> QuerySignal = new("apiFilterQuery");

    private static readonly string[] MemberKindOrder = ["Constructor", "Property", "Operator", "Method", "Enum value"];

    public override Key? Key => $"api-ref-{Slug}";

    private string ExplorerKey => $"api-explorer-{Slug}";

    protected override Widget Placeholder() => Text("Loading API reference...", style: TextStyle.Muted);

    [Load]
    public Widget Load()
    {
        var api = ApiReference.Load(Slug) ?? throw new InvalidOperationException($"Unknown API slug '{Slug}'.");
        return RenderRoot(api, Q, Cat, ShowBoilerplate);
    }

    [Command("POST /filter")]
    public Patch Filter(Signals signals)
    {
        var api = ApiReference.Load(Slug) ?? throw new InvalidOperationException($"Unknown API slug '{Slug}'.");
        var raw = signals.Get(QuerySignal)?.Trim();
        var query = string.IsNullOrEmpty(raw) ? null : raw;
        return Patch.Widgets(RenderExplorer(api, query, Cat, ShowBoilerplate));
    }

    [Route("GET /api-details/{Slug}/{TypeId}")]
    public sealed partial record ReadDetails(string Slug, string TypeId, bool ShowGenerated = false)
    {
        public static Patch Handle(ReadDetails route)
        {
            if (route.Slug is not ("hyper-api" or "hyper-ui-api")) return Patch.None;
            if (ApiReference.Load(route.Slug)?.FindType(route.TypeId) is not { } type) return Patch.None;

            var explorer = new ApiReferenceRegion(route.Slug);
            return Patch.Widgets(explorer.RenderDetails(type, route.ShowGenerated));
        }
    }

    [Command("POST /clear")]
    public Patch Clear()
    {
        var api = ApiReference.Load(Slug) ?? throw new InvalidOperationException($"Unknown API slug '{Slug}'.");
        return Replace(RenderRoot(api, null, null, false)) + Patch.Signals(QuerySignal, "");
    }

    private Widget RenderRoot(ApiAssemblyDoc api, string? query, string? category, bool showBoilerplate)
    {
        var initialQuery = JsonSerializer.Serialize(query ?? "", SiteJson.Default.String);
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: [
            AutoGrid(Length.Rem(10), spacing: Space.Lg, runSpacing: Space.Sm, children: [
                Metric(api.Types.Count.ToString(), "Types", api.AssemblyName, useMono: false),
                Metric(api.TotalMembers.ToString("N0"), "Declared members", "Public and protected signatures", useMono: false),
                Metric("net11.0", "Target framework", "Native AOT compatible", useMono: true),
            ]),
            Row(spacing: 8, children: [
                Expanded(TextField(
                    QuerySignal,
                    type: InputType.Search,
                    placeholder: "Filter types or members",
                    name: "apiFilter",
                    onSubmit: Actions.Filter())
                    .On("input__debounce.150ms", Actions.Filter())),
                Button("Filter", onPressed: Actions.Filter()),
                Button("Clear", onPressed: Actions.Clear(), variant: ButtonVariant.Outline),
            ]),
            RenderExplorer(api, query, category, showBoilerplate),
        ]).Signals($"{{apiFilterQuery: {initialQuery}}}", ifMissing: true);
    }

    private Widget RenderExplorer(ApiAssemblyDoc api, string? query, string? category, bool showBoilerplate)
    {
        var filtered = api.Filter(query, category);
        var activeCat = string.IsNullOrWhiteSpace(category) ? null : category;
        var countNote = activeCat is null && string.IsNullOrWhiteSpace(query)
            ? $"Showing all {api.Types.Count} types"
            : $"Showing {filtered.Count} of {api.Types.Count} types";

        var catButtons = new List<Widget>
        {
            Button($"All ({api.Types.Count})",
                onPressed: Actions.Refresh(this with { Q = query, Cat = null, ShowBoilerplate = showBoilerplate }),
                variant: activeCat is null ? ButtonVariant.Primary : ButtonVariant.Outline)
                .Attr("aria-pressed", activeCat is null ? "true" : "false").Class("site-api-chip"),
        };

        foreach (var cat in api.Categories)
        {
            var selected = string.Equals(activeCat, cat.Name, StringComparison.OrdinalIgnoreCase);
            catButtons.Add(
                Button($"{cat.Name} ({cat.Count})",
                    onPressed: Actions.Refresh(this with { Q = query, Cat = cat.Name, ShowBoilerplate = showBoilerplate }),
                    variant: selected ? ButtonVariant.Primary : ButtonVariant.Outline)
                    .Attr("aria-pressed", selected ? "true" : "false").Class("site-api-chip"));
        }

        Widget mainContent;
        if (filtered.Count == 0)
        {
            mainContent = Panel("No matching types", Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
                Text("No exported types or members match the current filter and category.", style: TextStyle.Muted),
                Button("Reset filter", onPressed: Actions.Clear(), variant: ButtonVariant.Outline),
            ]));
        }
        else
        {
            var typeWidgets = new List<Widget>(filtered.Count + 2);
            foreach (var type in filtered)
                typeWidgets.Add(RenderType(type, showBoilerplate, expanded: string.Equals(type.AnchorId, Expand, StringComparison.Ordinal)));

            if (activeCat is null && string.IsNullOrWhiteSpace(query) && api.TrailingBlocks.Count > 0)
            {
                typeWidgets.Add(Rule());
                typeWidgets.Add(DocMarkdown.RenderBlocks(api.TrailingBlocks));
            }

            var typeList = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 22, children: typeWidgets)
                .Class("site-doc-prose");

            var sidebar = RenderSidebar(api, filtered);
            mainContent = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
                Text("Members load as you scroll. Use Open full details to load a type directly.", style: TextStyle.Muted),
                new CompactOutline($"Types ({filtered.Count})", SidebarGroups(api, filtered)),
                Split(Breakpoint.Md, primary: typeList, secondary: sidebar, secondaryWidth: Length.Rem(15), spacing: Space.Xl),
            ]);
        }

        return Column(key: ExplorerKey, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Wrap(spacing: Space.Xs, runSpacing: Space.Xs, children: catButtons),
            Wrap(spacing: Space.Md, runSpacing: Space.Xs, alignment: MainAxisAlignment.SpaceBetween, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Tabular(countNote, style: TextStyle.Muted),
                Button(showBoilerplate ? "Hide record boilerplate" : "Show record boilerplate",
                    onPressed: Actions.Refresh(this with { Q = query, Cat = activeCat, ShowBoilerplate = !showBoilerplate }),
                    variant: showBoilerplate ? ButtonVariant.Primary : ButtonVariant.Outline)
                    .Attr("aria-pressed", showBoilerplate ? "true" : "false"),
            ]),
            mainContent,
        ]);
    }

    private static Widget RenderSidebar(ApiAssemblyDoc api, IReadOnlyList<ApiTypeDoc> filtered) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            Label($"Types ({filtered.Count})"),
            SidebarGroups(api, filtered),
        ]).Class("site-toc-wrap");

    private static Widget SidebarGroups(ApiAssemblyDoc api, IReadOnlyList<ApiTypeDoc> filtered)
    {
        var byCategory = filtered.GroupBy(t => t.Category, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);

        var groups = new List<Widget>();
        foreach (var cat in api.Categories)
        {
            if (!byCategory.TryGetValue(cat.Name, out var list) || list.Length == 0)
                continue;

            groups.Add(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
                Text(cat.Name, style: TextStyle.Small).Class("site-toc-group-label"),
                .. list.Select(t =>
                    Link($"#{t.AnchorId}", Text(t.ShortName), navigation: LinkNavigation.Document).Class("site-toc-link")),
            ]).Class("site-toc-group"));
        }

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: groups)
            .Class("site-toc");
    }

    private static Key DetailsKey(ApiTypeDoc type) => Key.From($"{type.AnchorId}-details");

    private string TypeUrl(ApiTypeDoc type, string? fragment = null) =>
        $"/docs/{Slug}?type={Uri.EscapeDataString(type.AnchorId)}#{fragment ?? type.AnchorId}";

    private Widget RenderType(ApiTypeDoc type, bool showBoilerplate, bool expanded)
    {
        var primary = type.PrimaryMembers;
        var boilerplate = type.BoilerplateMembers;
        var countLabel = boilerplate.Count > 0
            ? $"{primary.Count} member{(primary.Count == 1 ? "" : "s")} (+{boilerplate.Count} boilerplate)"
            : $"{primary.Count} member{(primary.Count == 1 ? "" : "s")}";

        var children = new List<Widget>
        {
            Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
                Flexible(Heading(HeadingLevel.H2, type.FullName, style: TextStyle.Title)
                    .Class("ui-heading site-doc-heading")
                    .Attr("id", type.AnchorId)),
                Link($"#{type.AnchorId}", Text("#"), navigation: LinkNavigation.Document)
                    .Class("site-anchor").Attr("data-copy-href")
                    .Attr("aria-label", $"Link to {type.FullName}"),
            ]).Class("site-heading-row"),
            Wrap(spacing: Space.Md, runSpacing: Space.Xs, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Text(type.Category, style: TextStyle.Small),
                Tabular(countLabel, style: TextStyle.Muted),
                type.GuideSlug is not null && type.GuideTitle is not null
                    ? Link(new DocPage.Show(type.GuideSlug), Text($"Guide: {type.GuideTitle}"), navigation: LinkNavigation.Document)
                        .Class("site-anchor")
                    : null,
            ]),
        };

        if (!string.IsNullOrWhiteSpace(type.Summary))
            children.Add(DocMarkdown.RenderInlineMarkdown(type.Summary).Class("site-api-summary"));

        children.Add(expanded ? RenderDetails(type, showBoilerplate) : RenderPlaceholder(type, showBoilerplate));

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: children)
            .Class("site-api-type");
    }

    /// <summary>
    /// Stands in for a type's members until the placeholder scrolls into view. The link loads the
    /// same details without JavaScript, and it retries a request that failed.
    /// </summary>
    private Widget RenderPlaceholder(ApiTypeDoc type, bool showBoilerplate) =>
        Row(key: DetailsKey(type), crossAxisAlignment: CrossAxisAlignment.Center, children: [
            Link(TypeUrl(type, DetailsKey(type).Value), Text("Open full details"), navigation: LinkNavigation.Document)
                .Class("site-anchor"),
        ])
            .Class("site-api-lazy")
            // Listen stops the read when the reader leaves the page before it ends.
            .Attr("data-on-intersect__once", Listen(new ReadDetails(Slug, type.AnchorId, showBoilerplate)));

    private Widget RenderDetails(ApiTypeDoc type, bool showBoilerplate)
    {
        var primary = type.PrimaryMembers;
        var boilerplate = type.BoilerplateMembers;
        var children = new List<Widget>();

        if (!string.IsNullOrWhiteSpace(type.Remarks))
            children.Add(DocMarkdown.RenderInlineMarkdown(type.Remarks).Class("site-api-remarks"));

        children.Add(new CodeBlock(type.Declaration, "csharp", ShowCopy: true, Title: type.ShortName));

        if (primary.Count > 0)
        {
            var rows = new List<Widget>(primary.Count);
            foreach (var kind in MemberKindOrder)
            {
                foreach (var member in primary)
                {
                    if (!string.Equals(member.Kind, kind, StringComparison.Ordinal)) continue;
                    rows.Add(RenderMemberRow(member, type, TypeUrl(type, member.AnchorId)));
                }
            }
            children.Add(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: rows).Class("site-api-members"));
        }

        if (boilerplate.Count > 0)
            children.Add(new ApiBoilerplateDetails(boilerplate, showBoilerplate, type, TypeUrl(type)));

        return Column(key: DetailsKey(type), crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: children)
            .Class("site-api-details-body");
    }

    internal static Widget RenderMemberRow(ApiMemberDoc member, ApiTypeDoc type, string memberUrl)
    {
        var guide = GuideSectionFor(type, member);
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            Wrap(spacing: Space.Sm, runSpacing: Space.Xs, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Text(member.Kind).Class("site-api-kind"),
                Site.Docs.CodeBlock.HighlightInline(member.Signature, "csharp"),
                Link(memberUrl, Text("#"), navigation: LinkNavigation.Document)
                    .Class("site-anchor")
                    .Attr("aria-label", $"Link to {type.ShortName}.{member.Name}"),
            ]),
            !string.IsNullOrWhiteSpace(member.Summary)
                ? DocMarkdown.RenderInlineMarkdown(member.Summary).Class("site-api-member-summary")
                : null,
            guide is not null && type.GuideSlug is not null
                ? Link($"/docs/{type.GuideSlug}#{guide.Id}", Text($"Guide: {guide.Title}"), navigation: LinkNavigation.Document)
                    .Class("site-anchor site-api-member-guide")
                : null,
        ]).Class("site-api-member-row").Attr("id", member.AnchorId);
    }

    /// <summary>Finds a heading in the type's guide that names the member, so common operations link to a worked explanation.</summary>
    private static DocHeading? GuideSectionFor(ApiTypeDoc type, ApiMemberDoc member)
    {
        if (type.GuideSlug is null || member.Name.Length < 4 || member.Kind is "Constructor" or "Operator" or "Enum value")
            return null;

        var headings = GuideHeadings.GetOrAdd(type.GuideSlug, slug => DocCatalog.Load(slug)?.Outline ?? []);
        foreach (var heading in headings)
        {
            if (heading.Level < 2) continue;
            var at = heading.Title.IndexOf(member.Name, StringComparison.Ordinal);
            if (at < 0) continue;
            var before = at == 0 || !char.IsLetterOrDigit(heading.Title[at - 1]);
            var afterAt = at + member.Name.Length;
            var after = afterAt >= heading.Title.Length || !char.IsLetterOrDigit(heading.Title[afterAt]);
            if (before && after) return heading;
        }
        return null;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyList<DocHeading>> GuideHeadings = new(StringComparer.Ordinal);

    private static Widget Metric(string value, string label, string note, bool useMono) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 0, children: [
            Rule(),
            Padding(EdgeInsets.Symmetric(vertical: 12), Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 4, children: [
                useMono ? Mono(value).Class("site-metric-value") : Tabular(value).Class("site-metric-value"),
                Text(label).Class("site-metric-label"),
                Text(note, style: TextStyle.Small),
            ])),
        ]);
}

internal sealed record ApiBoilerplateDetails(IReadOnlyList<ApiMemberDoc> Members, bool Open, ApiTypeDoc Type, string TypeUrl) : Widget
{
    protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected override void RenderCore(RenderContext ctx)
    {
        var details = ctx.Element("details", Key, ctx.Layout.Fill((true, false))).Class("site-api-details");
        if (Open) details.Attr("open", "");
        details.Open();

        var innerCtx = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
        var summary = innerCtx.Element("summary", null, (true, false));
        summary.Open();
        RenderChild(Text($"Synthesised record boilerplate ({Members.Count} member{(Members.Count == 1 ? "" : "s")})").Class("hw-t"), innerCtx);
        summary.Close();

        var list = innerCtx.Element("div", null, (true, false)).Class("site-api-members");
        list.Open();
        foreach (var member in Members)
            RenderChild(ApiReferenceRegion.RenderMemberRow(member, Type, TypeUrl[..TypeUrl.IndexOf('#')] + "#" + member.AnchorId), innerCtx);
        list.Close();

        details.Close();
    }
}
