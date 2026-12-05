using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class PageMetadataTests
{
    private sealed record TestPage(PageMetadata? Info, bool Stream) : Page
    {
        public override string Title => "A \"title\" & <tag>";
        public override PageMetadata? Metadata => Info;
        public override bool? StreamSections => Stream;
        protected override Widget Build(BuildContext context) =>
            Deferred("later", _ => Task.FromResult<Widget>(Text("Loaded section")), Text("Waiting for section"));
    }

    private static async Task<string> Load(Page page, IServiceProvider services, bool datastar = false, string? nonce = null)
    {
        var http = Hosts.Context(services);
        http.Request.Host = new HostString("request.example");
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        if (nonce is not null) http.SetScriptNonce(nonce);
        using var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    private static string Head(string html) => html[..html.IndexOf("</head>", StringComparison.Ordinal)];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFullDocumentEscapesMetadataBeforeRenderingDeferredSections(bool stream)
    {
        var page = new TestPage(new PageMetadata(
            "A \"description\" & <tag>",
            "https://site.example/page?a=1&b=2",
            "https://site.example/\"image\".png"), stream);
        var html = await Load(page, Hosts.Templates, nonce: "first");
        var head = Head(html);

        Assert.Contains("<title>A \"title\" &amp; &lt;tag&gt;</title>", head);
        Assert.Contains("<meta name=\"description\" content=\"A &quot;description&quot; &amp; &lt;tag&gt;\">", head);
        Assert.Contains("<link rel=\"canonical\" href=\"https://site.example/page?a=1&amp;b=2\">", head);
        Assert.Contains("<meta property=\"og:title\" content=\"A &quot;title&quot; &amp; &lt;tag&gt;\">", head);
        Assert.Contains("<meta property=\"og:description\" content=\"A &quot;description&quot; &amp; &lt;tag&gt;\">", head);
        Assert.Contains("<meta property=\"og:url\" content=\"https://site.example/page?a=1&amp;b=2\">", head);
        Assert.Contains("<meta property=\"og:image\" content=\"https://site.example/&quot;image&quot;.png\">", head);
        Assert.Contains("<script nonce=\"first\" type=\"importmap\">", head);
        Assert.Contains("Loaded section", html);
        Assert.Equal(stream, html.Contains("<template>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DocumentsOnTheSameHostKeepTheirMetadataAndNoncesSeparate()
    {
        var services = Hosts.Services();
        var populated = Head(await Load(new TestPage(new PageMetadata("First description"), false), services, nonce: "first"));
        var partial = Head(await Load(new TestPage(new PageMetadata(), false), services, nonce: "second"));
        var optedOut = Head(await Load(new TestPage(null, false), services));

        Assert.Contains("First description", populated);
        Assert.Contains("property=\"og:title\"", partial);
        Assert.Contains("<script nonce=\"second\" type=\"importmap\">", partial);
        Assert.DoesNotContain("nonce=\"first\"", partial);
        Assert.DoesNotContain("nonce=", optedOut);
        Assert.DoesNotContain("property=\"og:", optedOut);
        foreach (var head in new[] { partial, optedOut })
        {
            Assert.DoesNotContain("name=\"description\"", head);
            Assert.DoesNotContain("rel=\"canonical\"", head);
            Assert.DoesNotContain("property=\"og:description\"", head);
            Assert.DoesNotContain("property=\"og:url\"", head);
            Assert.DoesNotContain("property=\"og:image\"", head);
            Assert.DoesNotContain("request.example", head);
        }
    }

    [Fact]
    public async Task NavigationPatchesKeepTheTitleUpdateWithoutDocumentMetadata()
    {
        var patch = await Load(new TestPage(new PageMetadata("Document only"), false), Hosts.Templates, datastar: true);

        Assert.Contains("document.title =", patch);
        Assert.DoesNotContain("Document only", patch);
        Assert.DoesNotContain("og:title", patch);
    }
}
