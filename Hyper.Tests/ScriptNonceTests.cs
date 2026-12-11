using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Every script tag carries the response's nonce, and patches run their code without a script element.</summary>
public sealed partial class ScriptNonceTests
{
    private sealed record TestPage(Func<Widget> Body) : Page
    {
        public override string Title => "Test";
        protected override Widget Scaffold() => Body();
    }

    private static Widget Sections() => Column(children: [
        Text("Shell"),
        Deferred("later", async ct => { await Task.Delay(1, ct); return Text("Later"); }, Text("…")),
    ]);

    private static async Task<string> Load(IResult result, string? nonce, bool datastar = false, IServiceProvider? services = null)
    {
        var http = new DefaultHttpContext { RequestServices = services! };
        if (nonce is not null) http.SetScriptNonce(nonce);
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        var body = new MemoryStream();
        http.Response.Body = body;
        await result.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    [GeneratedRegex("<script[^>]*>")]
    private static partial Regex ScriptTag();

    [Fact]
    public async Task EveryScriptTagCarriesTheNonce()
    {
        var html = await Load(new TestPage(Sections), "abc123+/=");
        var tags = ScriptTag().Matches(html).Select(m => m.Value).ToList();

        Assert.Contains(tags, t => t.Contains("importmap"));
        Assert.Contains("<template for=\"later\">", html);
        Assert.All(tags, t => Assert.StartsWith("<script nonce=\"abc123+/=\"", t));
    }

    [Fact]
    public async Task MappedAssetsModulePreloadCarriesTheNonce()
    {
        var services = Hosts.Services(o => o.AssetPrefix = "/_hyper");
        var withNonce = await Load(new TestPage(Sections), "abc123+/=", services: services);
        var tags = ScriptTag().Matches(withNonce).Select(m => m.Value).ToList();

        Assert.Contains("<link nonce=\"abc123+/=\" rel=\"modulepreload\"", withNonce);
        Assert.Contains(tags, t => t.Contains("/_hyper/hyper-regions.js"));
        Assert.All(tags, t => Assert.StartsWith("<script nonce=\"abc123+/=\"", t));

        var withoutNonce = await Load(new TestPage(Sections), null, services: services);
        Assert.DoesNotContain("nonce=", withoutNonce);
        Assert.DoesNotContain("\u0001", withoutNonce, StringComparison.Ordinal);
        Assert.Contains("<link rel=\"modulepreload\"", withoutNonce);
    }

    [Fact]
    public async Task APageWithoutANonceHasNoNonceAttribute()
    {
        var html = await Load(new TestPage(Sections), null);
        Assert.DoesNotContain("nonce=", html);
        Assert.DoesNotContain("\u0001", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APatchRunsItsCodeThroughDatastar()
    {
        var sse = await Load(Patch.PageElements(new TestPage(() => Text("x", key: "x")), []) + Patch.Script("location.href = '/next'"), "n0nce", datastar: true);

        Assert.DoesNotContain("<script", sse);
        Assert.Contains("<div hidden data-init=\"location.href = '/next'; el.remove()\"></div>", sse);
    }

    [Fact]
    public async Task ANavigationKeepsItsTitleAndUrlInsideStrings()
    {
        var sse = await Load(new TestPage(() => Text("x")), null, datastar: true);

        Assert.DoesNotContain("<script", sse);
        Assert.Contains("document.title = &quot;Test&quot;", sse);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a\"b")]
    [InlineData("a b")]
    public void ANonceMustBeBase64(string nonce)
    {
        var http = new DefaultHttpContext();
        Assert.Throws<ArgumentException>(() => http.SetScriptNonce(nonce));
    }
}
