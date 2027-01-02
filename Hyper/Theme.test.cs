using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Hyper.UI;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Theme tokens, the Theme widget and typed colours. Each test that registers a theme uses a host of its own.</summary>
public sealed class ThemeTests
{
    internal static string Html(Widget tree, string? cookie = null, IServiceProvider? services = null)
    {
        var http = Hosts.Context(services ?? Hosts.Templates);
        if (cookie is not null) http.Request.Headers.Cookie = cookie;
        var shared = PageRenderer.Render(tree, http);
        try
        {
            return Encoding.UTF8.GetString(shared.Out.Written);
        }
        finally
        {
            shared.Out.Dispose();
        }
    }

    [Fact]
    public void ColourTokensRenderAsCustomProperties()
    {
        var html = Html(Container(color: Colors.Surface, border: new BorderSide(Colors.Border, 2), child: Text("x", style: TextStyle.Muted)));

        Assert.Contains("--hw-bg:var(--ui-surface);--hw-fg:var(--hw-ink)", html);
        Assert.Contains("--hw-bd:2px solid var(--ui-border)", html);
        Assert.Contains("--hw-fg:var(--ui-ink-muted)", html);
        Assert.Contains("hw-bg hw-fg hw-bd", html);
        Assert.DoesNotContain("#", html);
    }

    [Fact]
    public void ATokenWithoutAnOnTokenLeavesTheTextColourAlone()
    {
        var html = Html(Container(color: Colors.Border));
        Assert.Contains("--hw-bg:var(--ui-border)", html);
        Assert.DoesNotContain("--hw-fg:", html);
        Assert.DoesNotContain("hw-fg", html);
    }

    [Fact]
    public void TextPresetsUseTheThemesTextRoles()
    {
        Assert.Contains("font-size:var(--ui-title-size);font-weight:var(--ui-title-weight)", Html(Text("x", style: TextStyle.Title)));
        Assert.Contains("font-size:var(--ui-title-size);font-weight:700", Html(Text("x", style: TextStyle.Title with { Weight = FontWeight.Bold })));
        Assert.Contains("font-size:20px;font-weight:var(--ui-title-weight)", Html(Text("x", style: TextStyle.Title with { Size = 20 })));
    }

    [Theory]
    [InlineData("#4f46e5")]
    [InlineData("#FFF")]
    [InlineData("#00000080")]
    public void HexAcceptsHexColours(string hex) => Assert.Equal(hex.ToLowerInvariant(), Color.Hex(hex).Css);

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#fff;position:fixed")]
    public void HexRejectsAnythingElse(string value) => Assert.Throws<ArgumentException>(() => Color.Hex(value));

    [Fact]
    public void MixWorksOnRoles() =>
        Assert.Equal("color-mix(in oklab, var(--ui-primary) 20%, transparent)", Color.Mix(Colors.Primary, Color.Transparent, 20).Css);

    [Fact]
    public void BrightnessAddsAClassToTheChildsElement()
    {
        var html = Html(Theme(Brightness.Dark, Container(key: "nav", color: Colors.Surface)));
        Assert.Contains("id=\"nav\" class=\"w hw-fw hw-fh hw-dark hw-bg hw-fg\"", html);
    }

    [Fact]
    public void NamedReturnsAScopedCopyAndRejectsAnInvalidName()
    {
        var scoped = ThemeData.Default.Named("promo");
        Assert.Equal("promo", scoped.Name);
        Assert.Null(ThemeData.Default.Name);
        Assert.Throws<ArgumentException>(() => ThemeData.Default.Named("Not Valid"));
    }

    [Fact]
    public void AnUnregisteredThemeThrows()
    {
        var theme = ThemeData.Default with { Name = "never-registered" };
        Assert.Throws<InvalidOperationException>(() => Html(Theme(theme, Text("x"))));
    }

    [Fact]
    public void ARegisteredThemeAddsItsClassAndItsRules()
    {
        var theme = ThemeData.Default.Named("tests-teal").With(CoreTokens.Focus, "#0f766e", "#2dd4bf");
        var services = Hosts.Services(o => o.AddTheme(theme));

        Assert.Contains("class=\"w hw-fw hw-fh hw-t-tests-teal hw-t\"", Html(Theme(theme, Text("x")), services: services));
        Assert.Contains("--hw-focus:light-dark(#0f766e,#2dd4bf);", services.Options().Stylesheet);
        Assert.Contains(".hw-t-tests-teal{", services.Options().Stylesheet);
        Assert.DoesNotContain(".hw-t-tests-teal{", HyperOptions.Default.Stylesheet);
    }

    [Fact]
    public void ConditionalNamedThemeRequiresRegistration()
    {
        var theme = ThemeData.Default.Named("switchable");
        var tree = Text("Example").ThemeWhen(theme, Js("true"));
        Assert.Throws<InvalidOperationException>(() => Html(tree));
        Assert.Contains("data-class:hw-t-switchable=\"true\"", Html(tree, services: Hosts.Services(o => o.AddTheme(theme))));
    }

    [Fact]
    public void TheStylesheetHoldsBothModesOfEveryToken()
    {
        var success = new ColorToken("app-success");
        var css = ThemeCss.Build(ThemeData.Default.With(success, "#15803d", "#4ade80"), []);

        Assert.Contains(":root{color-scheme:light dark;--app-success:light-dark(#15803d,#4ade80);", css);
        // A token with one value needs no light-dark().
        Assert.Contains("--hw-canvas:Canvas;", css);
        Assert.Contains("--hw-body-size:0.9375rem;--hw-body-weight:400;", css);
        Assert.Contains("--hw-space-md:16px;", css);
        // Browsers without light-dark() get the light values.
        Assert.Contains("@supports not (color:light-dark(#000,#fff)){:root{--app-success:#15803d;", css);
        // Each scope sets the text colour again, because the inherited colour was resolved further up.
        Assert.Contains(".hw-dark{color-scheme:dark;color:var(--hw-ink)}", css);
        // The rules of the core use tokens only. The layout error box keeps fixed colours, so that it shows under any theme.
        Assert.DoesNotContain("#", Css.Components[..Css.Components.IndexOf(".layout-error", StringComparison.Ordinal)]);
    }

    [Fact]
    public void ContrastAndDarkModeFallbacksCoverOlderBrowsers()
    {
        var promo = Drafting.Theme.Named("promo").With(Colors.Accent, "#c2410c", "#fb923c");
        var css = ThemeCss.Build(Drafting.Theme, [promo]);

        Assert.Contains("@supports not (color:contrast-color(red)){:root{--ui-on-accent:light-dark(#fff,#000);}.hw-t-promo{--ui-on-accent:light-dark(#fff,#000);}}", css);
        Assert.Contains("@supports (not (color:contrast-color(red))) and (color:color(from red xyz x y z)) and (opacity:sign(1)){:root{--ui-on-accent:color(from var(--ui-accent) xyz ", css);
        Assert.Contains(".hw-t-promo{--ui-on-accent:color(from var(--ui-accent) xyz ", css);
        Assert.Contains("@media (prefers-color-scheme:dark){:root:not([data-theme=light]){", css);
        Assert.Contains("html:not([data-theme=light]) .hw-t-promo{", css);
        Assert.Contains("html[data-theme=dark]{", css);
        Assert.Contains("html[data-theme=dark] .hw-t-promo{", css);
        Assert.Contains(".hw-dark{", css);
        Assert.Contains(".hw-light{", css);

        var legacyStart = css.IndexOf("@supports not (color:light-dark(#000,#fff))", StringComparison.Ordinal);
        var legacyCss = css[legacyStart..];
        Assert.Contains("--ui-on-accent:#fff;", legacyCss);
        Assert.Contains("--ui-on-accent:#000;", legacyCss);
        Assert.DoesNotContain("contrast-color(", legacyCss);
    }

    [Fact]
    public void TheCoreStylesheetNamesNoKitToken()
    {
        var css = HyperOptions.Default.Stylesheet;
        Assert.DoesNotContain("--ui-", css);
        Assert.DoesNotContain(".ui-", css);
    }

    [Fact]
    public void TheKitRegistersItsTokensAndRules()
    {
        var services = Hosts.Services(o => o.UseHyperUI());
        var css = services.Options().Stylesheet;
        Assert.Contains("--ui-accent:light-dark(#0f766e,#2dd4bf);", css);
        Assert.Contains("@layer hw.components{", css);
        Assert.Contains(".ui-btn {", css);
    }

    [Theory]
    [InlineData("app-x")]
    [InlineData("a1-b")]
    public void TokenNamesAcceptLowercaseIdentifiers(string name) => Assert.Equal("--" + name, new ColorToken(name).Property);

    [Theory]
    [InlineData("App")]
    [InlineData("-x")]
    [InlineData("x;y")]
    [InlineData("")]
    public void TokenNamesRejectAnythingElse(string name) => Assert.ThrowsAny<ArgumentException>(() => new ColorToken(name));

    [Theory]
    [InlineData("#fff}body{display:none")]
    [InlineData("#fff</style><script>")]
    public void TheStylesheetRejectsValuesThatEscapeTheirRule(string value)
    {
        var theme = ThemeData.Default.With(CoreTokens.Canvas, value, "#000");
        Assert.Throws<ArgumentException>(() => ThemeCss.Build(theme, []));
    }

    [Fact]
    public void ButtonsRenderTheirVariantAndAreDisabledWithoutAnAction()
    {
        var tonal = Html(Kit.Button("x", onPressed: Js("1"), variant: ButtonVariant.Accent));
        Assert.Contains("class=\"w hw-fw hw-fh ui-btn ui-accent\"", tonal);
        Assert.Contains("type=\"button\"", tonal);
        Assert.DoesNotContain("disabled", tonal);
        Assert.Contains("data-on:click=\"1\">", tonal);
        Assert.Contains(" disabled>", Html(Kit.Button("x")));
    }

    [Theory]
    [InlineData("class")]
    [InlineData("Style")]
    public void AttributeRejectsClassAndStyle(string name) =>
        Assert.Throws<InvalidOperationException>(() => Html(Text("x").Attr(name, "x")));

    [Fact]
    public void ClassAddsToTheElementsOwnClasses() =>
        Assert.Contains("class=\"w hw-fw hw-fh mine other hw-t\"", Html(Text("x").Class("mine other")));

    [Fact]
    public void ThemeToggleRendersTheSameHtmlForEveryMode() =>
        Assert.Equal(Html(Kit.ThemeToggle()), Html(Kit.ThemeToggle(), cookie: "hw-theme=dark"));

    [Fact]
    public void AnIconThemeToggleKeepsItsLabelForAssistiveTechnology()
    {
        var html = Html(Kit.ThemeToggle(iconOnly: true));
        Assert.Contains("ui-icon-btn", html);
        Assert.Equal(3, html.Split("<svg").Length - 1);
        Assert.Equal(3, html.Split("ui-visually-hidden").Length - 1);
        Assert.Contains("Theme: Dark", html);
    }

    [Theory]
    [InlineData(null, "<html lang=\"en\">", "light dark")]
    [InlineData("hw-theme=dark", "<html lang=\"en\" data-theme=\"dark\">", "dark")]
    [InlineData("hw-theme=light", "<html lang=\"en\" data-theme=\"light\">", "light")]
    public async Task TheFirstResponseCarriesTheChosenMode(string? cookie, string html, string scheme)
    {
        var http = new DefaultHttpContext();
        if (cookie is not null) http.Request.Headers.Cookie = cookie;
        var body = new MemoryStream();
        http.Response.Body = body;
        await new Benchmarks.SmallPage(1).ExecuteAsync(http);
        var page = Encoding.UTF8.GetString(body.ToArray());

        Assert.Contains(html, page);
        Assert.Contains("<meta name=\"text-scale\" content=\"scale\">", page);
        Assert.Contains($"<meta name=\"color-scheme\" content=\"{scheme}\">", page);
        Assert.Contains("window.hyperTheme", page);
    }

    [Theory]
    [InlineData(null, ThemeMode.System)]
    [InlineData("hw-theme=light", ThemeMode.Light)]
    [InlineData("hw-theme=dark", ThemeMode.Dark)]
    [InlineData("hw-theme=purple", ThemeMode.System)]
    public void ThemeModeComesFromTheCookie(string? cookie, ThemeMode expected)
    {
        var http = new DefaultHttpContext();
        if (cookie is not null) http.Request.Headers.Cookie = cookie;
        Assert.Equal(expected, new RenderRequest(http).ThemeMode);
    }

    [Fact]
    public void WithAlphaUsesTheAlphaFunctionAndKeepsTheOriginColourSpace()
    {
        Assert.Equal("alpha(from #4f46e5 / 0.4)", Color.WithAlpha(Color.Hex("#4f46e5"), 0.4).Css);
        Assert.Equal("alpha(from var(--ui-accent) / 0.25)", Color.WithAlpha(Colors.Accent, 0.25).Css);
    }

    [Fact]
    public void AnImageTokenJoinsALightAndADarkImageWithLightDark()
    {
        var texture = new ImageToken("tests-texture");
        var css = ThemeCss.Build(
            ThemeData.Default.With(texture, "url(/light.svg)", "linear-gradient(#000,#111)"), []);

        Assert.Contains("--tests-texture:light-dark(url(/light.svg),linear-gradient(#000,#111));", css);
        Assert.Equal("var(--tests-texture)", texture.Var);
    }

    [Fact]
    public void AnImageTokenWithOneImageWritesItAsIs()
    {
        var css = ThemeCss.Build(ThemeData.Default.With(new ImageToken("tests-one"), "url(/a.svg)"), []);
        Assert.Contains("--tests-one:url(/a.svg);", css);
    }

    [Fact]
    public void AnImageTokenRejectsValuesThatCouldEndTheRule()
    {
        Assert.Throws<ArgumentException>(() => ThemeData.Default.With(new ImageToken("tests-bad"), "url(/a.svg);}", "none"));
    }
}

public sealed class StyleContractTests
{
    [Fact]
    public void HostStylesheetsUseTheirOwnCardPresetsAndKeepPublishedRoles()
    {
        var baseTheme = HyperStyles.Contract.Defaults.Include(HyperStyles.Contract);
        Assert.True(new HyperOptions().UseHyperUI(baseTheme).Theme.Includes(KitStyles.Contract));
        var grid = new ColorToken(StyleContract.TokenName("com.acme.charts", "grid"));
        var charts = new StyleContract("com.acme.charts", new ThemeData().With(grid, "#8899aa"), [HyperStyles.Contract]);
        var core = Hosts.Services(o => o.Theme = baseTheme.Include(charts));
        var ruled = Hosts.Services(o => o.UseHyperUI(baseTheme.Include(KitStyles.Contract).Include(charts).UseRuledCards()));
        var boxed = Hosts.Services(o => o.UseHyperUI(baseTheme.Include(KitStyles.Contract).UseBoxedCards()));
        var coreCss = core.GetRequiredService<HyperOptions>().Stylesheet;
        var ruledCss = ruled.GetRequiredService<HyperOptions>().Stylesheet;
        var boxedCss = boxed.GetRequiredService<HyperOptions>().Stylesheet;
        var defaultKitCss = new HyperOptions().UseHyperUI().Stylesheet;
        Assert.Contains("--hw-bg: var(--ui-card-fill, var(--ui-surface))", defaultKitCss);
        Assert.DoesNotContain("filter: brightness(0.9)", defaultKitCss);

        Assert.Contains("--com_acme_charts__grid:#8899aa", coreCss);
        Assert.DoesNotContain(".ui-card", coreCss);
        Assert.Contains("--ui-card-pad-inline:0px", ruledCss);
        Assert.Contains("--ui-card-inline-border:0px", ruledCss);
        Assert.Contains("--ui-card-pad-inline:initial", boxedCss);
        Assert.DoesNotContain("--com_acme_charts__grid", boxedCss);
        Assert.Contains("--hw-ink:", boxedCss);
        Assert.Contains("--ui-surface:", boxedCss);
    }

    [Fact]
    public void CompositionIsIdempotentAndRespectsExplicitTokens()
    {
        var theme = ThemeData.Default.With(Colors.Surface, "#c0ffee").Include(KitStyles.Contract);
        Assert.Same(theme, theme.Include(KitStyles.Contract));
        Assert.Equal("#c0ffee", theme.Colors[Colors.Surface].Light);
        var css = ThemeCss.Build(theme.UseRuledCards(), []);
        Assert.Contains("--ui-card-fill:transparent", css);
        Assert.DoesNotContain(".hw-fill-", css);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VaultDecoratesTheExistingRootAndRejectsCompetingPalettes(bool templates)
    {
        var vault = new ThemeData().Named("vault").With(Colors.Surface, "#eeeeee", "#222222");
        var other = new ThemeData().Named("other").With(Colors.Surface, "#ffffff", "#111111");
        var host = Hosts.Services(o =>
        {
            o.CompiledTemplates = templates;
            o.UseHyperUI(ThemeData.Default.Include(KitStyles.Contract));
            o.AddTheme(vault).AddTheme(other);
        });
        var rendered = PageRenderer.Render(Theme(vault, Theme(vault, Kit.Card(Text("Vault"), key: "vault-card"))),
            Hosts.Context(host));
        try
        {
            var html = Encoding.UTF8.GetString(rendered.Out.Written);
            Assert.Contains("id=\"vault-card\"", html);
            Assert.Contains("data-hw=\"card\"", html);
            Assert.Equal(2, html.Split("data-palette=\"vault\"").Length);
        }
        finally
        {
            rendered.Out.Dispose();
        }
        Assert.Throws<LayoutException>(() => PageRenderer.Render(
            Theme(vault, Theme(other, Kit.Card(Text("Conflict")))), Hosts.Context(host)));
    }

    [Fact]
    public void ScopedRootsUseGeneratedTemplatesAndValidateRegistrationOnReplay()
    {
        var host = Hosts.Services(o => o.AddTheme(ScopedTemplate.Palette));
        var html = ThemeTests.Html(new ScopedTemplate("café"), services: host);
        Assert.Contains("data-palette=\"template-vault\"", html);
        Assert.Contains("café", html);
        Assert.Equal(1, TemplateEngine.For(typeof(ScopedTemplate)).Usable);
        Assert.Contains("second", ThemeTests.Html(new ScopedTemplate("second"), services: host));
        Assert.Throws<InvalidOperationException>(() => ThemeTests.Html(new ScopedTemplate("second")));
    }

    private sealed record Fragment(bool Empty) : Widget
    {
        protected internal override void RenderCore(RenderContext ctx)
        {
            if (Empty) return;
            Text("first").Render(ctx);
            Text("second").Render(ctx);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScopeRejectsMissingOrMultipleRoots(bool empty)
    {
        var host = Hosts.Services(o => o.AddTheme(ScopedTemplate.Palette));
        Assert.Throws<LayoutException>(() => ThemeTests.Html(Theme(ScopedTemplate.Palette, new Fragment(empty)), services: host));
    }

    [Fact]
    public void CoreOwnsTheExistingMotionRoles()
    {
        var core = ThemeData.Default.Include(HyperStyles.Contract);
        var roles = new[] { MotionRole.Press, MotionRole.Release, MotionRole.Hover,
            MotionRole.Enter, MotionRole.Exit, MotionRole.Reposition };
        foreach (var role in roles)
            Assert.True(HyperStyles.Contract.Defaults.Values.ContainsKey(role.Timing));

        var hover = MotionRole.Hover.Timing;
        Assert.Contains("--hw-motion-hover:110ms ease", ThemeCss.Build(core, []));
        Assert.Contains("--hw-motion-hover:12ms", ThemeCss.Build(
            core.With(hover, "12ms").Include(KitStyles.Contract), []));
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(
            core with { Values = core.Values.Remove(hover) }, []));
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(
            core.With(new DurationToken(hover.Name), TimeSpan.FromMilliseconds(12)), []));
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(core.Include(
            new StyleContract("acme.motion", new ThemeData().With(hover, "12ms"))), []));
        Assert.Null(typeof(StyleContract).GetMethod(nameof(StyleContract.DeclareKit)));
    }

    [Fact]
    public void HostValidatesOwnershipKindAndDependenciesBeforeEmittingCss()
    {
        var source = new LengthToken("acme_source__gap");
        var target = new LengthToken("acme_target__gap");
        var sourceContract = new StyleContract("acme.source", new ThemeData().With(source, Length.Px(4)));
        var targetDefaults = new ThemeData().With(target, (Length)source);
        var missing = ThemeData.Default.Include(new StyleContract("acme.target", targetDefaults));
        Assert.Contains("missing or incompatible", Assert.Throws<InvalidOperationException>(
            () => ThemeCss.Build(missing, [])).Message);
        var valid = ThemeData.Default.Include(new StyleContract("acme.target", targetDefaults, [sourceContract]));
        Assert.Contains("--acme_target__gap:var(--acme_source__gap)", ThemeCss.Build(valid, []));
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(valid with { Values = valid.Values.Remove(source) }, []));
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(valid.With(new FontToken(source.Name), "serif"), []));
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(ThemeData.Default.Include(
            new StyleContract("acme.foreign", new ThemeData().With(source, Length.Px(1)))), []));
        Assert.Throws<ArgumentException>(() => new StyleContract("hyper.kit", new ThemeData()));
    }

    [Fact]
    public void ValueOnlyPaletteWritesOnlyItsExplicitPropertiesInEveryMode()
    {
        var palette = new ThemeData().Named("vault").With(Colors.Surface, "#eeeeee", "#222222");
        var legacy = Drafting.Theme.Named("legacy");
        var fontOnly = new ThemeData().Named("font-only").With(CoreTokens.FontFamily, "Georgia, serif");
        var inkOnly = new ThemeData().Named("ink-only").With(CoreTokens.Ink, "#332211");
        var css = ThemeCss.Build(Drafting.Theme.Include(KitStyles.Contract), [palette, legacy, fontOnly, inkOnly]);
        Assert.Contains(".hw-t-font-only{--hw-font-family:Georgia, serif;font-family:var(--hw-font-family);}", css);
        Assert.Contains(".hw-t-ink-only{--hw-ink:#332211;color:var(--hw-ink);}", css);
        var rules = Regex.Matches(css, @"\.hw-t-vault\{([^}]*)\}")
            .Select(match => match.Groups[1].Value).ToArray();

        Assert.Equal(4, rules.Length);
        Assert.Equal("--ui-surface:light-dark(#eeeeee,#222222);", rules[0]);
        Assert.Equal("--ui-surface:#eeeeee;", rules[1]);
        Assert.All(rules.Skip(2), rule => Assert.Equal("--ui-surface:#222222;", rule));
        Assert.Matches(@"\.hw-t-legacy\{[^}]*color:var\(--hw-ink\);font-family:var\(--hw-font-family\);", css);
    }

    [Fact]
    public void ModePairsAndScopedAliasesParticipateInCycleValidation()
    {
        var ink = new ColorToken("acme_theme__ink");
        var surface = new ColorToken("acme_theme__surface");
        var contract = new StyleContract("acme.theme", new ThemeData().With(ink, "#111").With(surface, "#fff"));
        var theme = ThemeData.Default.Include(contract);
        var cycle = new ThemeData().Named("loop").With(ink, "#111", surface.Var).With(surface, ink.Var, "#fff");
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(theme, [cycle]));
        var wrongKind = theme.With(ink, CoreTokens.FontFamily.Var);
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(wrongKind, []));
    }

    [Fact]
    public void RejectsCompetingNamespacesAndInvalidAliases()
    {
        var length = new LengthToken("acme_proof__length");
        var contract = new StyleContract("acme.proof", new ThemeData().With(length, Length.Px(3)));
        var theme = ThemeData.Default.Include(contract);
        Assert.Throws<InvalidOperationException>(() => theme.Include(new StyleContract("acme.proof", new())));
        Assert.Throws<InvalidOperationException>(() => ThemeCss.Build(theme.With(length, (Length)length), []));
        Assert.Throws<ArgumentException>(() => new StyleContract("Bad.Namespace", new()));
    }
}

internal sealed partial record ScopedTemplate(string Caption) : Component
{
    internal static ThemeData Palette { get; } = new ThemeData().Named("template-vault")
        .With(CoreTokens.Ink, "#222222", "#eeeeee");

    protected override Widget Build() => Theme(Palette, Container(child: Text(Caption)));
}
