using System.Text;
using System.Text.RegularExpressions;
using Hyper.UI;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Site;
using Site.Docs;
using Site.Layouts;
using Site.Pages;

namespace Hyper.Tests;

public sealed partial class SiteDocsTests
{
    private static readonly string[] IgnoredFiles = ["AssemblyInfo.cs"];

    [Fact]
    public void EveryMarkdownFileInDocsIsRegisteredInDocCatalog()
    {
        var docsDir = Path.Combine(Repo.Root, "docs");
        var diskSlugs = Directory.GetFiles(docsDir, "*.md")
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var catalogSlugs = DocCatalog.All
            .Select(d => d.Slug)
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.Equal(diskSlugs, catalogSlugs);

        foreach (var entry in DocCatalog.All)
        {
            var doc = DocCatalog.Load(entry.Slug);
            Assert.NotNull(doc);
            Assert.NotEmpty(doc!.Blocks);
        }
    }

    [Fact]
    public void EveryLibrarySourceFileAppearsInSourceMap()
    {
        var sourceMap = File.ReadAllText(Path.Combine(Repo.Root, "docs", "source-map.md"));
        var projects = new[] { "Hyper", "Hyper.UI", "Hyper.Generators" };
        var missing = new List<string>();

        foreach (var project in projects)
        {
            var projectDir = Path.Combine(Repo.Root, project);
            foreach (var file in Directory.EnumerateFiles(projectDir, "*.cs", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(projectDir, file).Replace('\\', '/');
                if (rel.StartsWith("bin/", StringComparison.OrdinalIgnoreCase)
                    || rel.StartsWith("obj/", StringComparison.OrdinalIgnoreCase))
                    continue;

                var fileName = Path.GetFileName(file);
                if (IgnoredFiles.Contains(fileName, StringComparer.OrdinalIgnoreCase)
                    || fileName.EndsWith(".test.cs", StringComparison.OrdinalIgnoreCase)
                    || fileName.EndsWith(".contract.cs", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!sourceMap.Contains(fileName, StringComparison.OrdinalIgnoreCase))
                    missing.Add($"{project}/{rel}");
            }
        }

        Assert.True(missing.Count == 0, $"Source files missing from docs/source-map.md:\n{string.Join('\n', missing)}");
    }

    [Fact]
    public void EveryShippedDiagnosticAppearsInDiagnosticsDoc()
    {
        var shipped = File.ReadAllText(Path.Combine(Repo.Root, "Hyper.Generators", "AnalyzerReleases.Shipped.md"));
        var doc = File.ReadAllText(Path.Combine(Repo.Root, "docs", "diagnostics.md"));

        var ids = DiagnosticIdRegex()
            .Matches(shipped)
            .Select(m => m.Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        Assert.NotEmpty(ids);
        foreach (var id in ids)
            Assert.Contains(id, doc, StringComparison.Ordinal);
    }

    [Fact]
    public void DocsHaveNoBrokenInternalLinksAnchorsOrImages()
    {
        var headingsBySlug = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var docs = DocCatalog.All.Select(e => DocCatalog.Load(e.Slug)!).ToArray();

        foreach (var doc in docs)
        {
            var ids = new HashSet<string>(
                doc.Blocks.OfType<HeadingBlock>().Select(h => h.Id),
                StringComparer.OrdinalIgnoreCase);

            var raw = DocCatalog.ReadRawMarkdown(doc.Entry);
            foreach (Match m in RawAnchorRegex().Matches(raw))
                ids.Add(m.Groups[1].Value);

            headingsBySlug[doc.Entry.Slug] = ids;
        }

        var errors = new List<string>();
        foreach (var doc in docs)
        {
            foreach (var block in doc.Blocks)
            {
                if (block is ImageBlock img)
                {
                    var relPath = img.Src.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                    var docImagePath = Path.Combine(Repo.Root, "docs", relPath);
                    var assetPath = Path.Combine(Repo.Root, "assets", relPath);
                    if (!File.Exists(docImagePath) && !File.Exists(assetPath))
                        errors.Add($"{doc.Entry.Slug}: missing image {img.Src}");
                }

                foreach (var link in CollectLinks(block))
                {
                    var href = link.Href;
                    if (href.StartsWith('#'))
                    {
                        var anchor = href[1..];
                        if (!headingsBySlug[doc.Entry.Slug].Contains(anchor))
                            errors.Add($"{doc.Entry.Slug}: broken same-doc anchor #{anchor}");
                    }
                    else if (href.StartsWith("/docs/", StringComparison.Ordinal))
                    {
                        var target = href["/docs/".Length..];
                        var hash = target.IndexOf('#');
                        var slug = hash >= 0 ? target[..hash] : target;
                        var anchor = hash >= 0 ? target[(hash + 1)..] : null;
                        if (!headingsBySlug.TryGetValue(slug, out var targetAnchors))
                            errors.Add($"{doc.Entry.Slug}: broken doc link {href}");
                        else if (!string.IsNullOrEmpty(anchor) && !targetAnchors.Contains(anchor))
                            errors.Add($"{doc.Entry.Slug}: broken doc anchor {href}");
                    }
                }
            }
        }

        var pagesDir = Path.Combine(Repo.Root, "samples", "Site", "Pages");
        foreach (var file in Directory.EnumerateFiles(pagesDir, "*.cs"))
        {
            var source = File.ReadAllText(file);
            foreach (Match m in SiteDocAnchorRegex().Matches(source))
            {
                var slug = m.Groups[1].Value;
                var anchor = m.Groups[2].Value;
                if (!headingsBySlug.TryGetValue(slug, out var targetAnchors) || !targetAnchors.Contains(anchor))
                    errors.Add($"{Path.GetFileName(file)}: broken UI doc link /docs/{slug}#{anchor}");
            }
        }

        Assert.True(errors.Count == 0, string.Join('\n', errors));
    }

    [Fact]
    public async Task DocMarkdownHandlesEdgeCasesAndMultiLanguageCodeBlocks()
    {
        var entry = new DocEntry("test", "Test", "Test doc", "none", DocGroup.Guides);
        const string markdown = """
            # Title

            Intro paragraph with **`Patch.Widgets`** inline.

            ---

            ![Unknown image alt](images/does-not-exist.png)

            | Column | Notes |
            |---|---|
            | `Alpha` | Works cleanly |
            """;

        var doc = DocMarkdown.Parse(entry, markdown);
        Assert.Contains(doc.Blocks, b => b is RuleBlock);
        Assert.Contains(doc.Blocks, b => b is TableBlock);
        Assert.Contains(doc.Blocks, b => b is ParagraphBlock p && p.Parts.Any(part => part is BoldCodeInline { Text: "Patch.Widgets" }));
        Assert.Contains(doc.Blocks, b => b is ParagraphBlock p && p.Parts.Any(part => part is PlainInline { Text: "Unknown image alt" }));

        using var provider = CreateSiteServices(verifyTemplates: false);
        var rendered = await RenderPageAsync(provider, new WidgetTestPage(Hyper.Widgets.Column(children: [
            DocMarkdown.RenderDocument(doc),
            new CodeBlock("var count = 42;\n// comment\nvar s = \"ok\";", "csharp"),
            new CodeBlock("dotnet test --configuration Release", "sh"),
            new CodeBlock("@layer hw.app { .card { color: #111213; } }", "css"),
            new CodeBlock("<link rel=\"icon\" href=\"/favicon.svg\">", "html"),
        ])));

        Assert.Contains("data-hw-part=\"code-block-copy\"", rendered.Html);
        Assert.Contains("tok-kw", rendered.Html);
        Assert.Contains("tok-num", rendered.Html);
        Assert.Contains("tok-cmt", rendered.Html);
        Assert.Contains("tok-str", rendered.Html);
        Assert.Contains("C#", rendered.Html);
        Assert.Contains("Shell", rendered.Html);
        Assert.Contains("CSS", rendered.Html);
        Assert.Contains("HTML", rendered.Html);
    }

    [Fact]
    public void HighlighterKeepsTheTextAndColoursItWithTheGrammars()
    {
        const string code = "// c\npublic record Row(int Id);\nvar s = $\"n {Id:N0}\";";

        var runs = Highlighter.Highlight(code, "source.cs");

        Assert.Equal(code, string.Concat(runs.Select(run => run.Text)));
        Assert.Contains(("// c", "tok-cmt"), runs);
        Assert.Contains(("Row", "tok-type"), runs);
        Assert.Contains(runs, run => run.Class == "tok-kw" && run.Text.Contains("record"));
        // The expression inside an interpolated string is code, not string.
        Assert.DoesNotContain(runs, run => run.Class == "tok-str" && run.Text.Contains("Id"));
    }

    [Fact]
    public void HighlighterColoursALonePropertySignature()
    {
        var runs = Highlighter.Highlight("public static TextStyle Muted { get; }", "source.cs", "class Member {");

        Assert.Contains(("TextStyle", "tok-type"), runs);
    }

    [Theory]
    [InlineData("source.css", ".card { margin: 2px; } /* c */")]
    [InlineData("text.xml", "<a href=\"/x\"><!-- c --></a>")]
    public void HighlighterLoadsEveryShippedGrammar(string scope, string code)
    {
        var runs = Highlighter.Highlight(code, scope);

        Assert.Equal(code, string.Concat(runs.Select(run => run.Text)));
        Assert.Contains(runs, run => run.Class == "tok-cmt");
    }

    [Fact]
    public async Task DocMarkdownParsesCalloutsNestedListsFenceTitlesAndReadingTime()
    {
        var entry = new DocEntry("test", "Test", "Test doc", "none", DocGroup.Guides);
        const string markdown = """
            # Sample guide

            > [!NOTE]
            > First note about Hyper architecture.

            > [!WARNING]
            > Keep [Routes](routes.md) keys deterministic.

            - Parent bullet
              - Nested bullet one
              - Nested bullet [two](kit.md)

            ```csharp title="Sample.cs"
            var ok = true;
            ```
            """;

        var doc = DocMarkdown.Parse(entry, markdown);
        Assert.True(doc.ReadingMinutes >= 1);
        Assert.Contains(doc.Blocks, b => b is CalloutBlock { Kind: "note" });
        Assert.Contains(doc.Blocks, b => b is CalloutBlock { Kind: "warning" });
        Assert.Contains(doc.Blocks, b => b is CodeFenceBlock { Title: "Sample.cs", Language: "csharp" });
        var list = Assert.Single(doc.Blocks.OfType<ListBlock>());
        var item = Assert.Single(list.Items);
        Assert.Equal(2, item.Children.Count);

        using var provider = CreateSiteServices(verifyTemplates: false);
        var rendered = await RenderPageAsync(provider, new WidgetTestPage(DocMarkdown.RenderDocument(doc)));
        Assert.Contains("site-callout-note", rendered.Html);
        Assert.Contains("site-callout-warning", rendered.Html);
        Assert.Contains("data-hw-part=\"code-block-title\"", rendered.Html);
        Assert.Contains("Sample.cs", rendered.Html);
        Assert.Equal(2, rendered.Html.Split("<ul", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void XmlDocIndexLoadsAndResolvesInheritDocAndMembers()
    {
        var hyperXml = XmlDocIndex.ForSlug("hyper-api");
        var uiXml = XmlDocIndex.ForSlug("hyper-ui-api");

        Assert.True(hyperXml.TypeCount > 30, $"Expected > 30 documented Hyper types, got {hyperXml.TypeCount}");
        Assert.True(hyperXml.MemberCount > 100, $"Expected > 100 documented Hyper members, got {hyperXml.MemberCount}");
        Assert.True(uiXml.TypeCount > 5, $"Expected > 5 documented Hyper.UI types, got {uiXml.TypeCount}");

        var patchType = hyperXml.GetTypeDoc("Hyper.Patch");
        Assert.NotNull(patchType);
        Assert.False(string.IsNullOrWhiteSpace(patchType!.Summary));

        var viewTransitionDoc = hyperXml.GetMemberDoc("Hyper.Patch", "WithViewTransition", "public Patch WithViewTransition()", "Method");
        Assert.NotNull(viewTransitionDoc);
        Assert.False(string.IsNullOrWhiteSpace(viewTransitionDoc!.Summary));

        var mutedProp = uiXml.GetMemberDoc("Hyper.UI.TextStyles", "Muted", "public static TextStyle Muted { get; }", "Property");
        Assert.NotNull(mutedProp);
        Assert.False(string.IsNullOrWhiteSpace(mutedProp!.Summary));
    }

    [Fact]
    public void ApiReferenceParsesBothAssembliesAndFilters()
    {
        var hyper = ApiReference.Load("hyper-api");
        var ui = ApiReference.Load("hyper-ui-api");

        Assert.NotNull(hyper);
        Assert.NotNull(ui);
        Assert.True(hyper!.Types.Count > 60, $"Expected > 60 Hyper types, got {hyper.Types.Count}");
        Assert.True(ui!.Types.Count >= 12, $"Expected >= 12 Hyper.UI types, got {ui.Types.Count}");

        var patchDoc = Assert.Single(hyper.Types, t => t.FullName == "Hyper.Patch" && t.AnchorId == "hyper-patch");
        Assert.False(string.IsNullOrWhiteSpace(patchDoc.Summary));
        Assert.NotEmpty(patchDoc.PrimaryMembers);

        var metadataDoc = Assert.Single(hyper.Types, t => t.FullName == "Hyper.PageMetadata");
        Assert.NotEmpty(metadataDoc.BoilerplateMembers);
        Assert.Contains(metadataDoc.BoilerplateMembers, m => m.Name is "Equals" or "Deconstruct" or "EqualityContract");

        Assert.Contains(ui.Types, t => t.FullName == "Hyper.UI.Kit" && t.AnchorId == "hyper-ui-kit");

        var filtered = hyper.Filter("WithViewTransition", null);
        Assert.Contains(filtered, t => t.FullName == "Hyper.Patch");

        var byCategory = hyper.Filter(null, "Patches and streams");
        Assert.Contains(byCategory, t => t.FullName == "Hyper.Patch");
    }

    [Fact]
    public void ApiMemberAnchorsAreUniqueAndTellOverloadsApart()
    {
        foreach (var slug in new[] { "hyper-api", "hyper-ui-api" })
        {
            var api = ApiReference.Load(slug)!;
            var anchors = api.Types.SelectMany(t => t.MemberDocs.Select(m => m.AnchorId)).ToList();
            Assert.Equal(anchors.Count, anchors.Distinct(StringComparer.Ordinal).Count());
            foreach (var type in api.Types)
                Assert.All(type.MemberDocs, m => Assert.StartsWith(type.AnchorId + "--", m.AnchorId, StringComparison.Ordinal));
        }

        var patch = ApiReference.Load("hyper-api")!.Types.Single(t => t.FullName == "Hyper.Patch");
        var withViewTransition = patch.MemberDocs.Where(m => m.Name == "WithViewTransition").Select(m => m.AnchorId).ToList();
        Assert.Equal(3, withViewTransition.Count);
        Assert.Contains("hyper-patch--withviewtransition-string", withViewTransition);
        Assert.Contains("hyper-patch--withviewtransition", withViewTransition);
        Assert.Contains("hyper-patch--withviewtransition-region", withViewTransition);
        Assert.Equal("hyper-patch--widgets-ienumerable-widget", patch.MemberDocs.Single(m => m.Name == "Widgets").AnchorId);
    }

    [Fact]
    public void ApiSearchLinksMembersWithTheirOwnAnchor()
    {
        var hit = DocSearch.Search("WithViewTransition", "api", limit: 30)
            .First(h => h.Href.Contains("--withviewtransition-region", StringComparison.Ordinal));
        Assert.Equal("/docs/hyper-api?type=hyper-patch#hyper-patch--withviewtransition-region", hit.Href);
    }

    [Theory]
    [InlineData("WithViewTransition", "Hyper.Patch")]
    [InlineData("DataList", "DataList")]
    [InlineData("HWR107", "Diagnostics")]
    [InlineData("HW0004", "Diagnostics")]
    [InlineData("HWP100", "Diagnostics")]
    [InlineData("Layout lab", "Layout lab")]
    [InlineData("Showcase", "Showcase")]
    [InlineData("Architecture", "Architecture")]
    [InlineData("Cookbook", "Cookbook")]
    public void DocSearchFindsGuidesSectionsApiDiagnosticsAndPlaygrounds(string query, string expectedTitleOrSection)
    {
        var hits = DocSearch.Search(query, limit: 15);
        Assert.NotEmpty(hits);
        Assert.Contains(hits, h =>
            h.Title.Contains(expectedTitleOrSection, StringComparison.OrdinalIgnoreCase)
            || h.Section.Contains(expectedTitleOrSection, StringComparison.OrdinalIgnoreCase)
            || h.Snippet.Contains(expectedTitleOrSection, StringComparison.OrdinalIgnoreCase));

        if (query == "WithViewTransition")
        {
            var patchHit = hits.First(h => h.Title == "Hyper.Patch");
            Assert.Contains("WithViewTransition", patchHit.Snippet, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void DiscoveryEndpointsBuildValidRobotsSitemapAndLlmsCorpus()
    {
        var origin = new SiteOrigin(new Uri("https://example.test"));

        var robots = SiteEndpoints.BuildRobotsTxt(origin);
        Assert.Contains("Sitemap: https://example.test/sitemap.xml", robots);

        var sitemap = SiteEndpoints.BuildSitemapXml(origin);
        Assert.Contains("https://example.test/showcase", sitemap);
        foreach (var entry in DocCatalog.All)
            Assert.Contains($"https://example.test/docs/{entry.Slug}", sitemap);

        var llms = SiteEndpoints.BuildLlmsTxt(origin);
        Assert.Contains("https://example.test/llms-full.txt", llms);
        Assert.Contains("https://example.test/docs/architecture.md", llms);
        Assert.Contains("https://example.test/docs/testing.md", llms);
        Assert.Contains("https://example.test/docs/cookbook.md", llms);

        var full = SiteEndpoints.BuildLlmsFullTxt();
        foreach (var entry in DocCatalog.All)
            Assert.Contains($"<!-- source: /docs/{entry.Slug}.md -->", full);
    }

    [Fact]
    public async Task EverySitePageRendersWithVerifyTemplatesEnabled()
    {
        using var provider = CreateSiteServices(verifyTemplates: true);
        var origin = provider.GetRequiredService<SiteOrigin>();

        var home = await RenderPageAsync(provider, new HomePage(origin));
        Assert.Equal(200, home.StatusCode);
        Assert.Contains("Interactive workbench", home.Html);
        Assert.Contains("Team and invites", home.Html);
        Assert.Contains("Browser-only form", home.Html);

        var showcase = await RenderPageAsync(provider, new ShowcasePage(origin));
        Assert.Equal(200, showcase.StatusCode);
        Assert.Contains("Skirmish multiplayer war table", showcase.Html);
        Assert.Contains("Fieldwork Studio portfolio", showcase.Html);

        var docsIndex = await RenderPageAsync(provider, new DocsIndexPage(origin));
        Assert.Equal(200, docsIndex.StatusCode);
        Assert.Contains("Documentation", docsIndex.Html);

        foreach (var entry in DocCatalog.All)
        {
            var doc = DocCatalog.Load(entry.Slug)!;
            var res = await RenderPageAsync(provider, new DocPage(doc, origin));
            Assert.Equal(200, res.StatusCode);
            Assert.Contains($"<link rel=\"canonical\" href=\"https://example.test/docs/{entry.Slug}\">", res.Html);
            Assert.Contains($"data-copy-url=\"/docs/{entry.Slug}.md\"", res.Html);
            if (entry.Slug == "hyper-api")
            {
                Assert.Contains("site-api-summary", res.Html);
                Assert.Contains("data-on-intersect__once", res.Html);
                Assert.Contains("Open full details", res.Html);
                Assert.DoesNotContain("site-api-details-body", res.Html);
                Assert.Contains("Show record boilerplate", res.Html);

                var expanded = await RenderPageAsync(provider, new DocPage(doc, origin, "hyper-alignment"));
                Assert.Contains("site-api-details-body", expanded.Html);
                Assert.Contains("id=\"hyper-alignment--deconstruct-double-double\"", expanded.Html);
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(expanded.Html, "id=\"hyper-alignment-details\""));
            }
            if (entry.Slug == "architecture")
            {
                Assert.Contains("site-callout", res.Html);
                Assert.Contains("min read", res.Html);
            }
        }

        var notFound = await RenderPageAsync(provider, new NotFoundDocPage("missing-slug"));
        Assert.Equal(404, notFound.StatusCode);
        Assert.Contains("Guide not found", notFound.Html);

        var kit = await RenderPageAsync(provider, new KitGalleryPage(origin));
        Assert.Equal(200, kit.StatusCode);
        Assert.Contains("Public-site layouts", kit.Html);
        Assert.Contains("marketing-hero-split", kit.Html);

        var layoutLab = await RenderPageAsync(provider, new LayoutLabPage(origin));
        Assert.Equal(200, layoutLab.StatusCode);
        Assert.Contains("LayoutException caught on server", layoutLab.Html);

        var forms = await RenderPageAsync(provider, new FormsPage(origin));
        Assert.Equal(200, forms.StatusCode);
        Assert.Contains("Validation flow", forms.Html);

        var streams = await RenderPageAsync(provider, new StreamsPage(origin));
        Assert.Equal(200, streams.StatusCode);
        Assert.Contains("Streamed after initial HTML shell", streams.Html);

        var benchmarks = await RenderPageAsync(provider, new BenchmarksPage(origin));
        Assert.Equal(200, benchmarks.StatusCode);
        Assert.Contains("Compiled templates", benchmarks.Html);

        var searchEmpty = await RenderPageAsync(provider, new SearchPage(origin));
        Assert.Equal(200, searchEmpty.StatusCode);
        Assert.Contains("Search documentation", searchEmpty.Html);

        var searchHit = await RenderPageAsync(provider, new SearchPage(origin, "DataList", "API"));
        Assert.Equal(200, searchHit.StatusCode);
        Assert.Contains("site-mark", searchHit.Html);

        var shellPage = await RenderPageAsync(provider, new ShellTestPage());
        Assert.Equal(200, shellPage.StatusCode);
        Assert.Contains("id=\"site-search\"", shellPage.Html);
        Assert.Contains("href=\"/showcase\"", shellPage.Html);
        Assert.Contains("href=\"/layout\"", shellPage.Html);
        Assert.Contains("href=\"/llms.txt\"", shellPage.Html);
    }

    private static IEnumerable<LinkInline> CollectLinks(DocBlock block) => block switch
    {
        ParagraphBlock p => p.Parts.OfType<LinkInline>(),
        QuoteBlock q => q.Parts.OfType<LinkInline>(),
        CalloutBlock c => c.Parts.OfType<LinkInline>(),
        ListBlock l => l.Items.SelectMany(i => i.Parts.OfType<LinkInline>()
            .Concat(i.Children.SelectMany(c => c.OfType<LinkInline>()))),
        TableBlock t => t.Headers.SelectMany(h => h.OfType<LinkInline>())
            .Concat(t.Rows.SelectMany(r => r.SelectMany(c => c.OfType<LinkInline>()))),
        _ => [],
    };

    private static ServiceProvider CreateSiteServices(bool verifyTemplates)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TeamStore>();
        services.AddSingleton<TodosDemoStore>();
        services.AddSingleton<StreamJobs>();
        services.AddSingleton(new SiteOrigin(new Uri("https://example.test")));
        services.AddHyper(options =>
        {
            SiteUi.Configure(options);
            options.AddJsonTypes(SiteJson.Default);
            options.VerifyTemplates = verifyTemplates;
        });
        return services.BuildServiceProvider();
    }

    private static async Task<(int StatusCode, string Html)> RenderPageAsync(IServiceProvider provider, Page page)
    {
        var http = new DefaultHttpContext { RequestServices = provider };
        http.Request.Method = "GET";
        http.Request.Path = "/";
        using var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return (http.Response.StatusCode, Encoding.UTF8.GetString(body.ToArray()));
    }

    private sealed record WidgetTestPage(Widget Content) : Page
    {
        public override string Title => "Widget test";
        protected override Widget Scaffold() => Content;
    }

    private sealed record ShellTestPage : Page
    {
        public override bool DocumentScroll => false;
        public override string Title => "Shell test";
        protected override Widget Scaffold() => new SiteShell(Hyper.Widgets.Text("Shell body"));
    }

    [GeneratedRegex(@"^(HW|HWR|HWP)\d+", RegexOptions.Multiline)]
    private static partial Regex DiagnosticIdRegex();

    [GeneratedRegex(@"<a id=""([^""]+)""></a>")]
    private static partial Regex RawAnchorRegex();

    [GeneratedRegex(@"""/docs/([a-z0-9-]+)#([a-z0-9-]+)""")]
    private static partial Regex SiteDocAnchorRegex();
}
