using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class ScriptFreeTests
{
    private sealed record LoginPage(PageScripts Mode, bool Signal = false, bool Stream = true) : Page
    {
        public override string Title => "Sign in";
        public override PageScripts Scripts => Mode;
        public override bool? StreamSections => Stream;
        protected override Widget Scaffold() => Column(children: [
            Hyper.UI.Kit.PostForm(new TestRoute("POST", "/login"), [
                Signal
                    ? Hyper.UI.Kit.TextField(new Signal<string>("user"), name: "user")
                    : Hyper.UI.Kit.TextField("user", value: "ada", autocomplete: "username"),
                Hyper.UI.Kit.TextField("password", type: InputType.Password, autocomplete: "current-password"),
                HiddenInput("token", "abc"),
                Hyper.UI.Kit.SubmitButton("Sign in"),
            ]),
            Deferred("later", _ => Task.FromResult<Widget>(Text("Loaded section")), Text("Waiting for section")),
        ]);
    }

    private static async Task<(int Status, string Html)> Load(Page page)
    {
        var http = Hosts.Context(Hosts.Templates);
        http.Request.Host = new HostString("request.example");
        using var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return (http.Response.StatusCode, Encoding.UTF8.GetString(body.ToArray()));
    }

    [Fact]
    public async Task APageWithoutScriptSendsNoScriptImportMapOrDatastarExpression()
    {
        var (status, html) = await Load(new LoginPage(PageScripts.None));

        Assert.Equal(200, status);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("importmap", html);
        Assert.DoesNotContain("modulepreload", html);
        Assert.DoesNotContain("data-on", html);
        Assert.DoesNotContain("data-bind", html);
        Assert.Contains("<body>", html);
        Assert.Contains("method=\"post\"", html);
        Assert.Contains("name=\"token\" value=\"abc\"", html);
        Assert.Contains("Loaded section", html);
        Assert.DoesNotContain("<template for=", html);
    }

    [Fact]
    public async Task APageWithScriptStillGetsTheScriptAndTheStreamedSections()
    {
        var (_, html) = await Load(new LoginPage(PageScripts.Hyper));

        Assert.Contains("type=\"importmap\"", html);
        Assert.Contains("<template for=", html);
        Assert.Contains("<body data-on:popstate__window=", html);
    }

    [Fact]
    public async Task AWidgetThatNeedsScriptOnAPageWithoutScriptIsALayoutError()
    {
        var (status, html) = await Load(new LoginPage(PageScripts.None, Signal: true));

        Assert.Equal(500, status);
        Assert.DoesNotContain("data-bind", html);
    }

    [Theory]
    [InlineData("data-bind:user", true)]
    [InlineData("data-on:click", true)]
    [InlineData("data-on-intersect", true)]
    [InlineData("data-init", true)]
    [InlineData("data-signals:count", true)]
    [InlineData("data-hyper-viewer", true)]
    [InlineData("data-hw", false)]
    [InlineData("data-state", false)]
    [InlineData("data-ui-form", false)]
    [InlineData("data-one", false)]
    [InlineData("data-preserve-attr", false)]
    [InlineData("class", false)]
    public void OnlyDatastarAndHyperPluginsNeedScript(string name, bool needs) =>
        Assert.Equal(needs, ScriptGuard.NeedsScript(name));
}
