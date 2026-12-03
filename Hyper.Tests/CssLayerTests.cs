using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>CSS layers, variable bridging, token value types, and versioned stylesheet/script assets.</summary>
[Collection(nameof(HyperConfig))]
public sealed class CssLayerTests
{
    private sealed record SimplePage(Widget Body) : Page
    {
        public override string Title => "Layers";
        protected override Widget Build(BuildContext context) => Body;
    }

    private static string Html(Widget tree)
    {
        var shared = PageRenderer.Render(tree, new DefaultHttpContext());
        try { return Encoding.UTF8.GetString(shared.Out.Written); }
        finally { shared.Out.Dispose(); }
    }

    [Fact]
    public void StylesheetDeclaresAllLayersInCascadeOrder()
    {
        var css = ThemeCss.Build(ThemeData.Default, [], null, ".pkg-btn{padding:4px}\n", ".app-card{background:red}\n");

        Assert.StartsWith("@layer hw.reset, hw.tokens, hw.layout, hw.components, hw.app;\n", css);
        var iReset = css.IndexOf("@layer hw.reset{", StringComparison.Ordinal);
        var iTokens = css.IndexOf("@layer hw.tokens{", StringComparison.Ordinal);
        var iLayout = css.IndexOf("@layer hw.layout{", StringComparison.Ordinal);
        var iComponents = css.IndexOf("@layer hw.components{", StringComparison.Ordinal);
        var iApp = css.IndexOf("@layer hw.app{", StringComparison.Ordinal);

        Assert.True(iReset >= 0 && iTokens > iReset && iLayout > iTokens && iComponents > iLayout && iApp > iComponents);
        Assert.Contains(".pkg-btn{padding:4px}", css[iComponents..iApp]);
        Assert.Contains(".app-card{background:red}", css[iApp..]);
    }

    [Fact]
    public void FlexAndBoxEmitLayoutClassesInsteadOfInlineFlexAndColors()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: Space.Md, children: [
            Row(mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                Expanded(Text("Left")),
                Container(color: Colors.Primary, radius: Radius.Lg, border: new BorderSide(Colors.Outline), child: Text("Right")),
            ]),
        ]));

        Assert.Contains("hw-row hw-ai-c hw-jc-sb", html);
        Assert.Contains("hw-f1", html);
        Assert.Contains("hw-bg hw-fg hw-rad hw-bd", html);
        Assert.Contains("--hw-bg:var(--hw-primary);--hw-fg:var(--hw-on-primary);--hw-rad:var(--hw-radius-lg);--hw-bd:1px solid var(--hw-outline)", html);
        Assert.Contains("gap:var(--hw-space-md)", html);
        Assert.DoesNotContain("flex-direction:", html);
        Assert.DoesNotContain("align-items:", html);
        Assert.DoesNotContain("justify-content:", html);
    }

    [Fact]
    public void ValueTypesFormatPixelsAndThemeTokens()
    {
        Assert.Equal("16px", ((Length)16).Css);
        Assert.True(Length.Infinity.IsInfinity);
        Assert.Equal("var(--hw-space-md)", Space.Md.Css);
        Assert.Equal("12px", ((Space)12).Css);
        Assert.Equal("var(--hw-radius-md)", Radius.Md.Css);
        Assert.Equal("9999px", Radius.Full.Css);
        Assert.Equal("var(--hw-space-sm) var(--hw-space-lg)", EdgeInsets.Symmetric(horizontal: Space.Lg, vertical: Space.Sm).Css);
    }

    [Fact]
    public async Task ExternalAssetPrefixLinksToHashedStylesheetAndScript()
    {
        var previousPrefix = HyperConfig.AssetPrefix;
        try
        {
            HyperConfig.AssetPrefix = "/_hyper";
            var http = new DefaultHttpContext();
            var body = new MemoryStream();
            http.Response.Body = body;
            await new SimplePage(Text("Hello")).ExecuteAsync(http);
            var doc = Encoding.UTF8.GetString(body.ToArray());

            Assert.Contains($"<link rel=\"stylesheet\" href=\"/_hyper/styles.css?v={HyperConfig.StylesheetAsset.Hash}\">", doc);
            Assert.Contains($"<script src=\"/_hyper/hyper.js?v={HyperConfig.ClientScriptAsset.Hash}\"></script>", doc);
            Assert.DoesNotContain("<style>", doc);
            Assert.DoesNotContain("window.hyperTheme", doc);
        }
        finally
        {
            HyperConfig.AssetPrefix = previousPrefix;
        }
    }

    [Fact]
    public async Task AssetFileWritesImmutableHeadersAndSupports304()
    {
        var asset = HyperConfig.StylesheetAsset;

        // Matching ?v=<hash> gets immutable caching.
        var matching = new DefaultHttpContext();
        matching.Request.QueryString = new QueryString($"?v={asset.Hash}");
        var body = new MemoryStream();
        matching.Response.Body = body;
        await asset.WriteAsync(matching);
        Assert.Equal("text/css; charset=utf-8", matching.Response.ContentType);
        Assert.Equal(asset.ETag, matching.Response.Headers.ETag.ToString());
        Assert.Equal("public, max-age=31536000, immutable", matching.Response.Headers.CacheControl.ToString());
        Assert.Equal(asset.Utf8, body.ToArray());

        // Missing or mismatched ?v= gets no-cache.
        var unversioned = new DefaultHttpContext();
        unversioned.Response.Body = new MemoryStream();
        await asset.WriteAsync(unversioned);
        Assert.Equal("no-cache", unversioned.Response.Headers.CacheControl.ToString());

        // Matching If-None-Match returns 304 Not Modified with empty body.
        var conditional = new DefaultHttpContext();
        conditional.Request.Headers.IfNoneMatch = asset.ETag;
        var emptyBody = new MemoryStream();
        conditional.Response.Body = emptyBody;
        await asset.WriteAsync(conditional);
        Assert.Equal(StatusCodes.Status304NotModified, conditional.Response.StatusCode);
        Assert.Empty(emptyBody.ToArray());
    }

    [Fact]
    public void StylesheetHashChangesWhenThemeChanges()
    {
        var before = HyperConfig.Theme;
        try
        {
            var hash1 = HyperConfig.StylesheetAsset.Hash;
            HyperConfig.Theme = before with { Radii = new Radii(1, 2, 3) };
            var hash2 = HyperConfig.StylesheetAsset.Hash;
            Assert.NotEqual(hash1, hash2);
        }
        finally
        {
            HyperConfig.Theme = before;
        }
    }
}
