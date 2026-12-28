using System.Text;
using System.Text.Json.Serialization.Metadata;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Each host keeps its own settings, so two hosts in one process don't change each other.</summary>
public sealed class HyperOptionsTests
{
    [Fact]
    public void EmbeddedAssetsAreOptInAndRegisteredInOrder()
    {
        var options = new HyperOptions();
        Assert.DoesNotContain("window.HyperClipboard", options.ClientScriptAsset.Text);
        options.AddAssets(typeof(HyperOptions), "Scripts.hyper-clipboard.js").AddScript("initExample();");
        var script = options.ClientScriptAsset.Text;
        Assert.Contains("window.HyperClipboard", script);
        Assert.EndsWith("initExample();", script.TrimEnd());
        Assert.Throws<InvalidOperationException>(() => options.AddAssets(typeof(HyperOptions), "missing.css"));
    }

    [Fact]
    public async Task EmbeddedModulesKeepTheirOrderAndUseTheMappedPrefix()
    {
        var options = new HyperOptions();
        options.AddModule("/first.js").AddModule(typeof(HyperOptions), "Scripts.hyper-clipboard.js")
            .AddModule(typeof(HyperOptions), "Scripts.hyper-clipboard.js").AddModule("/last.js");
        Assert.Equal(3, options.Modules.Count);
        Assert.Throws<InvalidOperationException>(() => options.AddModule(typeof(HyperOptions), "missing.js"));
        Assert.Throws<ArgumentException>(() => options.AddModule(typeof(HyperOptions), "Styles.reset.css"));
        options.AssetPrefix = "/assets";
        var module = options.Modules[1];
        Assert.StartsWith("/assets/modules/", module);
        Assert.Contains(".js?v=", module);
        var asset = Assert.Single(options.EmbeddedModules);
        Assert.Equal("text/javascript; charset=utf-8", asset.ContentType);
        Assert.Contains(asset.Hash, module);
        var services = Hosts.Services(o => o.AddModule(typeof(HyperOptions), "Scripts.hyper-clipboard.js"));
        var http = Hosts.Context(services);
        http.SetScriptNonce("abc123");
        using var body = new MemoryStream();
        http.Response.Body = body;
        await new SimplePage(Text("x")).ExecuteAsync(http);
        var html = Encoding.UTF8.GetString(body.ToArray());
        Assert.Contains("<script nonce=\"abc123\" type=\"importmap\">", html);
        Assert.Contains("<script nonce=\"abc123\" type=\"module\" src=\"/_hyper/modules/", html);
        Assert.True(html.IndexOf("type=\"importmap\"", StringComparison.Ordinal) < html.IndexOf("src=\"/_hyper/modules/", StringComparison.Ordinal));
        var scriptFreeHttp = Hosts.Context(services);
        using var scriptFreeBody = new MemoryStream();
        scriptFreeHttp.Response.Body = scriptFreeBody;
        await new ScriptFreePage().ExecuteAsync(scriptFreeHttp);
        Assert.DoesNotContain("<script", Encoding.UTF8.GetString(scriptFreeBody.ToArray()));
    }

    private sealed record ScriptFreePage : Page
    {
        public override string Title => "Simple";
        public override PageScripts Scripts => PageScripts.None;
        protected override Widget Scaffold() => Text("x");
    }

    [SignalName("_panelPrefs")]
    private sealed class LocalPanelPrefs : ClientSignals
    {
        public bool Open { get; set; } = true;
    }

    private sealed class ServerPanelPrefs : ClientSignals
    {
        public bool Open { get; set; }
    }

    [Fact]
    public void PersistentPreferencesMustUseBrowserLocalSignals()
    {
        Assert.Throws<ArgumentException>(() => Text("Test").PersistedSignals(new Signal<bool>("expanded"), false, "test"));
        Assert.Throws<ArgumentException>(() => Text("Test").PersistedSignals(new Signal<bool>("_expanded"), false, ""));
        Assert.Throws<ArgumentException>(() => Text("Test").PersistedSignals(new ServerPanelPrefs(), "test"));
        Assert.Throws<ArgumentException>(() => Text("Test").PersistedSignals(new LocalPanelPrefs(), ""));
    }

    [Fact]
    public async Task PersistentSignalsComposeOnOneElementWithoutUsingDataEffect()
    {
        var http = Hosts.Context(Hosts.Services(_ => { }));
        var body = new MemoryStream();
        http.Response.Body = body;
        var widget = Container(child: Text("Test"))
            .PersistedSignals(new Signal<string>("_siteSection"), "Colors", "site-section")
            .PersistedSignals(new LocalPanelPrefs(), "panel-prefs");
        await new SimplePage(widget).ExecuteAsync(http);
        var html = Encoding.UTF8.GetString(body.ToArray());

        Assert.DoesNotContain("data-effect=", html);
        Assert.Contains("data-signals:_site-section__ifmissing=\"hyperStorage.load(&quot;site-section&quot;,&quot;Colors&quot;)\"", html);
        Assert.Contains("data-hyper-persist:_site-section=\"{&quot;name&quot;:&quot;_siteSection&quot;,&quot;key&quot;:&quot;site-section&quot;}\"", html);
        Assert.Contains("data-signals:_panel-prefs__ifmissing=\"hyperStorage.load(&quot;panel-prefs&quot;,{&quot;open&quot;:true})\"", html);
        Assert.Contains("data-hyper-persist:_panel-prefs=\"{&quot;name&quot;:&quot;_panelPrefs&quot;,&quot;key&quot;:&quot;panel-prefs&quot;}\"", html);
    }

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
        var teal = ThemeData.Default.Named("promo").With(CoreTokens.Focus, "#0f766e", "#2dd4bf");
        var plum = ThemeData.Default.Named("promo").With(CoreTokens.Focus, "#7e22ce", "#d8b4fe");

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
        Assert.Contains("href=\"/datastar.js\" integrity=\"sha384-abc&quot;def\" crossorigin=\"anonymous\"", page);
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

    public sealed record JsonProbe(string FirstName);

    /// <summary>A resolver that writes the probe's property as <c>first_name</c>, so that a host's output shows which resolvers it holds.</summary>
    private static IJsonTypeInfoResolver SnakeProbe() => new DefaultJsonTypeInfoResolver
    {
        Modifiers =
        {
            info =>
            {
                if (info.Type == typeof(JsonProbe))
                    foreach (var property in info.Properties) property.Name = "first_name";
            },
        },
    };

    [Fact]
    public async Task TwoHostsKeepTheirOwnJsonTypes()
    {
        var snake = Hosts.Services(o => o.AddJsonTypes(SnakeProbe()));
        var plain = Hosts.Services(o => { });

        async Task<string> Write(IServiceProvider services)
        {
            await Task.Yield();
            HyperJson.Enter(HyperOptions.For(Hosts.Context(services)));
            await Task.Delay(10);
            return ClientJson.Value(new JsonProbe("Ada"));
        }

        var results = await Task.WhenAll(Task.Run(() => Write(snake)), Task.Run(() => Write(plain)), Task.Run(() => Write(snake)), Task.Run(() => Write(plain)));

        Assert.Equal("{\"first_name\":\"Ada\"}", results[0]);
        Assert.Equal("{\"firstName\":\"Ada\"}", results[1]);
        Assert.Equal(results[0], results[2]);
        Assert.Equal(results[1], results[3]);
    }
}
