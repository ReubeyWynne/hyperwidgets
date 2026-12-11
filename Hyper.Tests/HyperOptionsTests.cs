using System.Text;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Each host keeps its own settings, so two hosts in one process don't change each other.</summary>
public sealed class HyperOptionsTests
{
    private sealed record SimplePage(Widget Body) : Page
    {
        public override string Title => "Simple";
        protected override Widget Scaffold() => Body;
    }

    private static async Task<string> Load(IServiceProvider services)
    {
        var http = Hosts.Context(services);
        var body = new MemoryStream();
        http.Response.Body = body;
        await new SimplePage(Text("x")).ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    [Fact]
    public async Task TwoHostsKeepTheirOwnSettings()
    {
        var teal = (ThemeData.Default with { Name = "promo" }).With(CoreTokens.Focus, "#0f766e", "#2dd4bf");
        var plum = (ThemeData.Default with { Name = "promo" }).With(CoreTokens.Focus, "#7e22ce", "#d8b4fe");

        // The same theme name in two hosts is fine, because each host has its own registry.
        var a = Hosts.Services(o => { o.AddTheme(teal); o.DatastarUrl = "/a/datastar.js"; });
        var b = Hosts.Services(o => { o.AddTheme(plum); o.DatastarUrl = "/b/datastar.js"; });

        var pages = await Task.WhenAll(Load(a), Load(b), Load(a), Load(b));

        Assert.Contains("light-dark(#0f766e,", pages[0]);
        Assert.Contains("/a/datastar.js", pages[0]);
        Assert.DoesNotContain("/b/datastar.js", pages[0]);
        Assert.Contains("light-dark(#7e22ce,", pages[1]);
        Assert.Contains("/b/datastar.js", pages[1]);
        Assert.Equal(pages[0], pages[2]);
        Assert.Equal(pages[1], pages[3]);
    }

    [Fact]
    public void TheDefaultSettingsCantBeChanged()
    {
        Assert.Throws<InvalidOperationException>(() => HyperOptions.Default.CompiledTemplates = false);
        Assert.Throws<InvalidOperationException>(() => HyperOptions.Default.AddCss(".x{}"));
    }

    [Fact]
    public async Task AHostWithoutAddHyperUsesTheDefaults()
    {
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        var body = new MemoryStream();
        http.Response.Body = body;
        await new SimplePage(Text("x")).ExecuteAsync(http);

        Assert.Contains(HyperOptions.Default.DatastarUrl, Encoding.UTF8.GetString(body.ToArray()));
    }

    [Fact]
    public async Task TheHeadShowsLanguageDirectionIntegrityAndExtraElements()
    {
        var services = Hosts.Services(o =>
        {
            o.Language = "ar";
            o.Direction = "rtl";
            o.DatastarUrl = "/datastar.js";
            o.DatastarIntegrity = "sha384-abc\"def";
            o.AddHeadElement("<link rel=\"icon\" href=\"/favicon.svg\">");
            o.AddHeadElement("<link rel=\"manifest\" href=\"/app.webmanifest\">");
        });

        var page = await Load(services);

        Assert.Contains("<html lang=\"ar\" dir=\"rtl\">", page);
        Assert.Contains("src=\"/datastar.js\" integrity=\"sha384-abc&quot;def\" crossorigin=\"anonymous\"", page);
        var icon = page.IndexOf("<link rel=\"icon\" href=\"/favicon.svg\">", StringComparison.Ordinal);
        Assert.True(icon > page.IndexOf("</title>", StringComparison.Ordinal));
        Assert.True(icon < page.IndexOf("<script", StringComparison.Ordinal));
        Assert.Contains("<link rel=\"manifest\" href=\"/app.webmanifest\">", page);
    }

    [Fact]
    public async Task TheDefaultHeadIsEnglishWithNoIntegrityOrDirection()
    {
        var page = await Load(Hosts.Services(_ => { }));

        Assert.Contains("<html lang=\"en\">", page);
        Assert.DoesNotContain("integrity=", page);
        Assert.DoesNotContain(" dir=", page);
    }

    [Fact]
    public async Task ALanguageOfNullLeavesTheAttributeOut()
    {
        var page = await Load(Hosts.Services(o => o.Language = null));

        Assert.Contains("<html>", page);
    }
}
