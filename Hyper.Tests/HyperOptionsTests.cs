using System.Text;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Each host keeps its own settings, so two hosts in one process don't change each other.</summary>
public sealed class HyperOptionsTests
{
    private sealed record SimplePage(Widget Body) : Page
    {
        public override string Title => "Simple";
        protected override Widget Build(BuildContext context) => Body;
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
        var teal = ThemeData.Default with { Name = "promo", Light = ColorScheme.DefaultLight with { Primary = "#0f766e" } };
        var plum = ThemeData.Default with { Name = "promo", Light = ColorScheme.DefaultLight with { Primary = "#7e22ce" } };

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
}
