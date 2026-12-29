namespace Site.Docs;

public enum DocGroup { Guides, Reference }

public sealed record DocEntry(string Slug, string Title, string Summary, string ResourceName, DocGroup Group);

public sealed record DocHeading(int Level, string Id, string Title);

public sealed record DocSection(string Id, string Title, int Level, string PlainText);

public sealed record DocListItem(IReadOnlyList<InlinePart> Parts, IReadOnlyList<IReadOnlyList<InlinePart>> Children);

public sealed record DocDocument(
    DocEntry Entry,
    string LeadText,
    int ReadingMinutes,
    IReadOnlyList<DocHeading> Outline,
    IReadOnlyList<DocBlock> Blocks);

public abstract record DocBlock;
public sealed record HeadingBlock(int Level, string Id, string Text) : DocBlock;
public sealed record ParagraphBlock(IReadOnlyList<InlinePart> Parts) : DocBlock;
public sealed record ListBlock(bool Ordered, IReadOnlyList<DocListItem> Items) : DocBlock;
public sealed record QuoteBlock(IReadOnlyList<InlinePart> Parts) : DocBlock;
public sealed record CalloutBlock(string Kind, IReadOnlyList<InlinePart> Parts) : DocBlock;
public sealed record CodeFenceBlock(string Code, string? Language, string? Title = null) : DocBlock;
public sealed record TableBlock(IReadOnlyList<IReadOnlyList<InlinePart>> Headers, IReadOnlyList<IReadOnlyList<IReadOnlyList<InlinePart>>> Rows) : DocBlock;
public sealed record ImageBlock(string Src, string Alt, int Width, int Height) : DocBlock;
public sealed record RuleBlock : DocBlock;

public abstract record InlinePart;
public sealed record PlainInline(string Text) : InlinePart;
public sealed record BoldInline(string Text) : InlinePart;
public sealed record BoldCodeInline(string Text) : InlinePart;
public sealed record ItalicInline(string Text) : InlinePart;
public sealed record CodeInline(string Text) : InlinePart;
public sealed record LinkInline(string Href, string Label) : InlinePart;

public static class DocCatalog
{
    public static IReadOnlyList<DocEntry> All { get; } =
    [
        new("getting-started", "Getting started", "Prerequisites, package install, minimal counter app and architecture.", "Site.Docs.getting-started.md", DocGroup.Guides),
        new("architecture", "Architecture", "How SSR, compiled templates, Datastar patches and layout constraints fit together, plus comparisons.", "Site.Docs.architecture.md", DocGroup.Guides),
        new("layout", "Layout", "Constraint model, CSS layers, responsive splits, grids and semantic primitives.", "Site.Docs.layout.md", DocGroup.Guides),
        new("patches-and-streams", "Patches and streams", "Patch.Widgets, Patch.PageElements, keyed list edits, Deferred sections and Patch.Stream.", "Site.Docs.patches-and-streams.md", DocGroup.Guides),
        new("ordered-streaming", "Ordered streaming", "Compare transfer time and DOM depth for long articles.", "Site.Docs.ordered-streaming.md", DocGroup.Guides),
        new("routes", "Routes", "Typed route records, request binding, nested layouts, External routes and prebuild endpoints.", "Site.Docs.routes.md", DocGroup.Guides),
        new("regions", "Regions", "Reusable interactive Region blocks with Load queries, Command writes and client concurrency.", "Site.Docs.regions.md", DocGroup.Guides),
        new("client-code", "Browser code", "Compile-time C# lambda translation, ClientSignals, InstanceKey and Datastar plugins.", "Site.Docs.client-code.md", DocGroup.Guides),
        new("kit", "The kit", "Hyper.UI buttons, forms, native invoker overlays, AppShell, DataList and public-site helpers.", "Site.Docs.kit.md", DocGroup.Guides),
        new("theming", "Theming", "Design tokens, ThemeData, scoped themes and browser-resolved light and dark modes.", "Site.Docs.theming.md", DocGroup.Guides),
        new("templates", "Compiled templates", "UTF-8 static template baking, structural values, holes and template verification.", "Site.Docs.templates.md", DocGroup.Guides),
        new("hosting", "Hosting", "AddHyper options, HTTP/2 streams, CSRF modes, script nonces, caching and Native AOT.", "Site.Docs.hosting.md", DocGroup.Guides),
        new("testing", "Testing", "Unit-testing pages, Patch.Ops, Signals, LayoutException, compiled templates and Playwright contrast checks.", "Site.Docs.testing.md", DocGroup.Guides),
        new("cookbook", "Cookbook", "Production recipes for authorisation, data loading, forms, streams, custom themes and deployment.", "Site.Docs.cookbook.md", DocGroup.Guides),
        new("hyper-api", "Hyper API", "Public and protected signatures for Hyper.", "Site.Docs.hyper-api.md", DocGroup.Reference),
        new("hyper-ui-api", "Hyper.UI API", "Public and protected signatures for Hyper.UI.", "Site.Docs.hyper-ui-api.md", DocGroup.Reference),
        new("diagnostics", "Diagnostics", "Compiler and analyser codes (HW*, HWR*, HWP*) with causes and fixes.", "Site.Docs.diagnostics.md", DocGroup.Reference),
        new("hyper-1.0-styling-architecture", "Hyper 1.0 styling architecture", "The approved Stage A design for contract-based theming.", "Site.Docs.hyper-1.0-styling-architecture.md", DocGroup.Reference),
        new("hyper-1.0-styling-proof", "Hyper 1.0 styling proof", "Consumer code and emitted HTML and CSS for Card, Button and Vault.", "Site.Docs.hyper-1.0-styling-proof.md", DocGroup.Reference),
        new("source-map", "Source map", "Source files in Hyper, Hyper.UI and Hyper.Generators and their types.", "Site.Docs.source-map.md", DocGroup.Reference),
    ];

    private static readonly Dictionary<string, DocEntry> BySlug = All.ToDictionary(d => d.Slug, StringComparer.OrdinalIgnoreCase);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DocDocument> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static DocEntry? FindEntry(string slug) => BySlug.GetValueOrDefault(slug);

    public static DocDocument? Load(string slug)
    {
        if (!BySlug.TryGetValue(slug, out var entry)) return null;
        return Cache.GetOrAdd(entry.Slug, _ => ParseEntry(entry));
    }

    public static string ReadRawMarkdown(DocEntry entry)
    {
        using var stream = typeof(DocCatalog).Assembly.GetManifestResourceStream(entry.ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded doc '{entry.ResourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static (DocEntry? Prev, DocEntry? Next) Neighbours(string slug)
    {
        for (var i = 0; i < All.Count; i++)
        {
            if (string.Equals(All[i].Slug, slug, StringComparison.OrdinalIgnoreCase))
                return (i > 0 ? All[i - 1] : null, i + 1 < All.Count ? All[i + 1] : null);
        }
        return (null, null);
    }

    private static DocDocument ParseEntry(DocEntry entry) => DocMarkdown.Parse(entry, ReadRawMarkdown(entry));
}
