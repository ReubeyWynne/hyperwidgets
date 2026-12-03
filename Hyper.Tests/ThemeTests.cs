using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Theme tokens, the Theme widget and typed colours. Each test that registers a theme uses a host of its own.</summary>
public sealed class ThemeTests
{
    private static string Html(Widget tree, string? cookie = null, IServiceProvider? services = null)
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
    public void RolesRenderAsCustomProperties()
    {
        var html = Html(Container(color: Colors.Surface, border: new BorderSide(Colors.Outline, 2), child: Text("x", style: TextStyle.Muted)));

        Assert.Contains("--hw-bg:var(--hw-surface);--hw-fg:var(--hw-on-surface)", html);
        Assert.Contains("--hw-bd:2px solid var(--hw-outline)", html);
        Assert.Contains("--hw-fg:var(--hw-on-surface-variant)", html);
        Assert.Contains("hw-bg hw-fg hw-bd", html);
        Assert.DoesNotContain("#", html);
    }

    [Fact]
    public void ARoleWithoutATextRoleLeavesTheTextColourAlone()
    {
        var html = Html(Container(color: Colors.OutlineVariant));
        Assert.Contains("--hw-bg:var(--hw-outline-variant)", html);
        Assert.DoesNotContain("--hw-fg:", html);
        Assert.DoesNotContain("hw-fg", html);
    }

    [Fact]
    public void TextPresetsUseTheThemesTextRoles()
    {
        Assert.Contains("font-size:var(--hw-title-size);font-weight:var(--hw-title-weight)", Html(Text("x", style: TextStyle.Title)));
        Assert.Contains("font-size:var(--hw-title-size);font-weight:700", Html(Text("x", style: TextStyle.Title with { Weight = FontWeight.Bold })));
        Assert.Contains("font-size:20px;font-weight:var(--hw-title-weight)", Html(Text("x", style: TextStyle.Title with { Size = 20 })));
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
        Assert.Equal("color-mix(in oklab, var(--hw-primary) 20%, transparent)", Color.Mix(Colors.Primary, Color.Transparent, 20).Css);

    [Fact]
    public void BrightnessAddsAClassToTheChildsElement()
    {
        var html = Html(Theme(Brightness.Dark, Container(key: "nav", color: Colors.Surface)));
        Assert.Contains("id=\"nav\" class=\"w hw-f1 hw-as-s hw-dark hw-bg hw-fg\"", html);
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
        var theme = ThemeData.Default with { Name = "tests-teal", Light = ColorScheme.DefaultLight with { Primary = "#0f766e" } };
        var services = Hosts.Services(o => o.AddTheme(theme));

        Assert.Contains("class=\"w hw-f1 hw-as-s hw-t-tests-teal hw-t\"", Html(Theme(theme, Text("x")), services: services));
        Assert.Contains(".hw-t-tests-teal{--hw-primary:light-dark(#0f766e,#a5b4fc);", services.Options().Stylesheet);
        Assert.DoesNotContain(".hw-t-tests-teal{", HyperOptions.Default.Stylesheet);
    }

    [Fact]
    public void TheStylesheetHoldsBothModesOfEveryRole()
    {
        var success = new ColorRole("success");
        var css = ThemeCss.Build(ThemeData.Default.WithRole(success, "#15803d", "#4ade80"), []);

        Assert.Contains(":root{color-scheme:light dark;--hw-primary:light-dark(#4f46e5,#a5b4fc);", css);
        Assert.Contains("--hw-x-success:light-dark(#15803d,#4ade80);", css);
        Assert.Contains("--hw-title-size:18px;--hw-title-weight:600;", css);
        Assert.Contains("--hw-space-md:16px;", css);
        // Browsers without light-dark() get the light values.
        Assert.Contains("@supports not (color:light-dark(#000,#fff)){:root{--hw-primary:#4f46e5;", css);
        // Each scope sets the text colour again, because the inherited colour was resolved further up.
        Assert.Contains(".hw-dark{color-scheme:dark;color:var(--hw-on-surface)}", css);
        // The rules of the built-in widgets use tokens only.
        Assert.DoesNotContain("#", Css.Components);
    }

    [Theory]
    [InlineData("#fff}body{display:none")]
    [InlineData("#fff</style><script>")]
    public void TheStylesheetRejectsValuesThatEscapeTheirRule(string value)
    {
        var theme = ThemeData.Default with { Light = ColorScheme.DefaultLight with { Surface = value } };
        Assert.Throws<ArgumentException>(() => ThemeCss.Build(theme, []));
    }

    [Fact]
    public void ButtonsRenderTheirVariantAndAreDisabledWithoutAnAction()
    {
        var tonal = Html(Button("x", onPressed: Js("1"), variant: ButtonVariant.Tonal));
        Assert.Contains("class=\"w hw-f1 hw-as-s btn tonal\"", tonal);
        Assert.Contains("type=\"button\"", tonal);
        Assert.DoesNotContain("disabled", tonal);
        Assert.Contains("data-on:click=\"1\">", tonal);
        Assert.Contains(" disabled>", Html(Button("x")));
    }

    [Theory]
    [InlineData("class")]
    [InlineData("Style")]
    public void AttributeRejectsClassAndStyle(string name) =>
        Assert.Throws<InvalidOperationException>(() => Html(Attribute(name, "x", Text("x"))));

    [Fact]
    public void ClassAddsToTheElementsOwnClasses() =>
        Assert.Contains("class=\"w hw-f1 hw-as-s mine other hw-t\"", Html(Class("mine other", Text("x"))));

    [Fact]
    public void ThemeToggleRendersTheSameHtmlForEveryMode() =>
        Assert.Equal(Html(ThemeToggle()), Html(ThemeToggle(), cookie: "hw-theme=dark"));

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
        Assert.Equal(expected, new BuildContext(http).ThemeMode);
    }
}
