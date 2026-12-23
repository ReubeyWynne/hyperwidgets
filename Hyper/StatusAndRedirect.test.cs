using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Pages choose their status code, and redirects work for Datastar and plain requests.</summary>
public sealed class StatusAndRedirectTests
{
    private sealed record MissingPage : Page
    {
        public override string Title => "Missing";
        public override int StatusCode => StatusCodes.Status404NotFound;
        protected override Widget Scaffold() => Text("Nothing here");
    }

    private sealed record PlainPage : Page
    {
        public override string Title => "Plain";
        protected override Widget Scaffold() => Text("Hello");
    }

    private sealed record FakeRoute(string Url) : IRoute
    {
        public string Method => "GET";
    }

    private static async Task<(DefaultHttpContext Http, string Body)> Run(IResult result, bool datastar)
    {
        var http = Hosts.Context(Hosts.Templates);
        http.Request.Method = datastar ? "POST" : "GET";
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = new MemoryStream();
        await result.ExecuteAsync(http);
        http.Response.Body.Position = 0;
        return (http, await new StreamReader(http.Response.Body).ReadToEndAsync());
    }

    [Fact]
    public async Task APageSendsItsStatusCodeOnAFullLoad()
    {
        var (http, body) = await Run(new MissingPage(), datastar: false);
        Assert.Equal(404, http.Response.StatusCode);
        Assert.Contains("Nothing here", body);
    }

    [Fact]
    public async Task APageSendsOkByDefault()
    {
        var (http, _) = await Run(new PlainPage(), datastar: false);
        Assert.Equal(200, http.Response.StatusCode);
    }

    [Fact]
    public async Task ADatastarNavigationToAFailedPageStillAnswersOkSoThatItShows()
    {
        var (http, body) = await Run(new MissingPage(), datastar: true);
        Assert.Equal(200, http.Response.StatusCode);
        Assert.Contains("Nothing here", body);
    }

    [Fact]
    public async Task ADatastarRedirectRunsLocationAssign()
    {
        var (http, body) = await Run(Patch.Redirect("/play/a@b"), datastar: true);
        Assert.Equal(200, http.Response.StatusCode);
        Assert.Contains("location.assign(", body);
        Assert.DoesNotContain("@b", body);
    }

    [Fact]
    public async Task APlainRedirectSendsSeeOtherWithALocation()
    {
        var (http, body) = await Run(Patch.Redirect(new FakeRoute("/play?x=1")), datastar: false);
        Assert.Equal(303, http.Response.StatusCode);
        Assert.Equal("/play?x=1", http.Response.Headers.Location.ToString());
        Assert.Equal("", body);
    }

    [Fact]
    public async Task APushedUrlPatchesNothingButAddsAHistoryEntry()
    {
        var (http, body) = await Run(Patch.Widgets(Text("Rows", key: "rows")) + Patch.PushUrl(new FakeRoute("/orders?page=2")), datastar: true);
        Assert.Equal(200, http.Response.StatusCode);
        Assert.Contains("id=\"rows\"", body);
        Assert.Contains("history.pushState(null, '', ", body);
        Assert.Contains("/orders?page=2", body);
        Assert.Contains("location.pathname + location.search !==", body);
        Assert.Contains("scope: 'patch'", body);
        Assert.DoesNotContain("location.assign", body);
    }

    [Fact]
    public async Task ADatastarPageNavigationMarksNavigateScopeAsPage()
    {
        var http = Hosts.Context(Hosts.Templates);
        http.Request.Method = "GET";
        http.Request.Path = "/plain";
        http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = new MemoryStream();
        await new PlainPage().ExecuteAsync(http);
        http.Response.Body.Position = 0;
        var body = await new StreamReader(http.Response.Body).ReadToEndAsync(TestContext.Current.CancellationToken);
        Assert.Equal(200, http.Response.StatusCode);
        Assert.Contains("scope: 'page'", body);
        Assert.DoesNotContain("scope: 'patch'", body);
    }

    [Theory]
    [InlineData("")]
    [InlineData("play")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("/a\nb")]
    public void ARedirectRefusesAnythingButALocalPath(string url) =>
        Assert.Throws<ArgumentException>(() => Patch.Redirect(url));

    [Fact]
    public async Task APushedUrlCannotBreakOutOfItsScriptString()
    {
        var (_, body) = await Run(Patch.PushUrl("/orders?q=\");alert(1);//"), datastar: true);
        Assert.DoesNotContain("\");alert(1)", body);
    }

    [Theory]
    [InlineData("")]
    [InlineData("orders")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("/a\nb")]
    public void APushedUrlRefusesAnythingButALocalPath(string url) =>
        Assert.Throws<ArgumentException>(() => Patch.PushUrl(url));
}
