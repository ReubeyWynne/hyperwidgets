using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Hyper.Tests;

/// <summary>The origin check lets same-origin writes through and refuses writes that another site sent.</summary>
public sealed class CsrfTests
{
    private static async Task<int> Send(string method, Action<HyperOptions>? configure = null, Action<HttpContext>? shape = null, Endpoint? endpoint = null)
    {
        var http = Hosts.Context(Hosts.Services(configure));
        http.Request.Method = method;
        http.Request.Scheme = "https";
        http.Request.Host = new HostString("app.example.com");
        shape?.Invoke(http);
        if (endpoint is not null) http.SetEndpoint(endpoint);

        var pipeline = new ApplicationBuilderStub().Build(http);
        await pipeline(http);
        return http.Response.StatusCode;
    }

    [Theory]
    [InlineData("same-origin", 200)]
    [InlineData("none", 200)]
    [InlineData("same-site", 403)]
    [InlineData("cross-site", 403)]
    public async Task SecFetchSiteDecidesWhenTheBrowserSendsIt(string site, int status) =>
        Assert.Equal(status, await Send("POST", shape: h => h.Request.Headers["Sec-Fetch-Site"] = site));

    [Theory]
    [InlineData("https://app.example.com", 200)]
    [InlineData("https://app.example.com:443", 200)]
    [InlineData("http://app.example.com", 403)]
    [InlineData("https://evil.example.net", 403)]
    [InlineData("null", 403)]
    public async Task OriginIsComparedWhenSecFetchSiteIsMissing(string origin, int status) =>
        Assert.Equal(status, await Send("DELETE", shape: h => h.Request.Headers.Origin = origin));

    [Fact]
    public async Task ARequestWithNoBrowserHeadersPasses() => Assert.Equal(200, await Send("POST"));

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public async Task SafeMethodsAreNotChecked(string method) =>
        Assert.Equal(200, await Send(method, shape: h => h.Request.Headers["Sec-Fetch-Site"] = "cross-site"));

    [Fact]
    public async Task ATrustedOriginMayWriteFromAnotherSite() =>
        Assert.Equal(200, await Send("POST", o => o.AddTrustedOrigin("https://admin.example.com/"), h =>
        {
            h.Request.Headers["Sec-Fetch-Site"] = "same-site";
            h.Request.Headers.Origin = "https://admin.example.com";
        }));

    [Fact]
    public async Task OffChecksNothing() =>
        Assert.Equal(200, await Send("POST", o => o.Csrf = CsrfMode.Off, h => h.Request.Headers["Sec-Fetch-Site"] = "cross-site"));

    [Fact]
    public async Task SkipCsrfExemptsAnEndpoint()
    {
        var endpoint = new Endpoint(null, new EndpointMetadataCollection(new SkipCsrfAttribute()), "webhook");
        Assert.Equal(200, await Send("POST", shape: h => h.Request.Headers["Sec-Fetch-Site"] = "cross-site", endpoint: endpoint));
    }

    private static async Task<(IServiceProvider Services, string Cookie, string Token)> TokenHost(Action<HyperOptions>? configure = null)
    {
        var services = new ServiceCollection().AddLogging().AddHyper(o => { o.Csrf = CsrfMode.Token; configure?.Invoke(o); }).BuildServiceProvider();
        var issue = Hosts.Context(services);
        var tokens = services.GetRequiredService<IAntiforgery>().GetAndStoreTokens(issue);
        var setCookie = issue.Response.Headers.SetCookie.ToString();
        var cookie = setCookie[..setCookie.IndexOf(';')];
        await Task.CompletedTask;
        return (services, cookie, tokens.RequestToken!);
    }

    private static async Task<int> SendWithToken(IServiceProvider services, string method, string? cookie, string? token, Endpoint? endpoint = null)
    {
        var http = Hosts.Context(services);
        http.Request.Method = method;
        http.Request.Scheme = "https";
        http.Request.Host = new HostString("app.example.com");
        if (cookie is not null) http.Request.Headers.Cookie = cookie;
        if (token is not null) http.Request.Headers["X-CSRF-TOKEN"] = token;
        if (endpoint is not null) http.SetEndpoint(endpoint);
        var app = new Microsoft.AspNetCore.Builder.ApplicationBuilder(services);
        app.UseHyperCsrf();
        app.Use(_ => c => { c.Response.StatusCode = 200; return Task.CompletedTask; });
        await app.Build()(http);
        return http.Response.StatusCode;
    }

    [Fact]
    public async Task TokenModeAcceptsTheIssuedToken()
    {
        var (services, cookie, token) = await TokenHost();
        Assert.Equal(200, await SendWithToken(services, "POST", cookie, token));
    }

    [Fact]
    public async Task TokenModeRefusesAMissingOrWrongToken()
    {
        var (services, cookie, token) = await TokenHost();
        Assert.Equal(400, await SendWithToken(services, "POST", cookie, null));
        Assert.Equal(400, await SendWithToken(services, "DELETE", cookie, token + "x"));
        Assert.Equal(400, await SendWithToken(services, "POST", null, token));
    }

    [Fact]
    public async Task TokenModeLeavesSafeMethodsAndSkippedEndpointsAlone()
    {
        var (services, _, _) = await TokenHost();
        Assert.Equal(200, await SendWithToken(services, "GET", null, null));
        var skip = new Endpoint(null, new EndpointMetadataCollection(new SkipCsrfAttribute()), "webhook");
        Assert.Equal(200, await SendWithToken(services, "POST", null, null, skip));
        var disabled = new Endpoint(null, new EndpointMetadataCollection(new DisabledAntiforgery()), "form");
        Assert.Equal(200, await SendWithToken(services, "POST", null, null, disabled));
    }

    [Fact]
    public async Task TheBrowserScriptSendsTheTokenOnlyInTokenMode()
    {
        var token = Hosts.Services(o => { o.Csrf = CsrfMode.Token; o.CsrfHeaderName = "X-Hyper"; });
        Assert.Contains("\"X-Hyper\"", token.Options().ClientScriptAsset.Text);
        Assert.Contains("\"/_hyper/csrf\"", token.Options().ClientScriptAsset.Text);
        Assert.DoesNotContain("/_hyper/csrf", Hosts.Services().Options().ClientScriptAsset.Text);
    }

    private sealed class ApplicationBuilderStub
    {
        public RequestDelegate Build(HttpContext http)
        {
            var app = new Microsoft.AspNetCore.Builder.ApplicationBuilder(http.RequestServices);
            app.UseHyperCsrf();
            app.Use(_ => c => { c.Response.StatusCode = 200; return Task.CompletedTask; });
            return app.Build();
        }
    }

    private sealed class DisabledAntiforgery : Microsoft.AspNetCore.Antiforgery.IAntiforgeryMetadata
    {
        public bool RequiresValidation => false;
    }

    private static async Task<(string Html, string? CacheControl)> RenderToken(CsrfMode mode)
    {
        var http = Hosts.Context(new ServiceCollection().AddLogging().AddHyper(o => o.Csrf = mode).BuildServiceProvider());
        var shared = PageRenderer.Render(Widgets.Column(children: [Widgets.CsrfToken()]), http);
        try { return (System.Text.Encoding.UTF8.GetString(shared.Out.Written), http.Response.Headers.CacheControl.ToString()); }
        finally { shared.Out.Dispose(); }
    }

    [Fact]
    public async Task CsrfTokenWritesAFormFieldInTokenModeAndMarksTheResponseNoStore()
    {
        var (html, cache) = await RenderToken(CsrfMode.Token);

        Assert.Contains("type=\"hidden\"", html);
        Assert.Contains("name=\"__RequestVerificationToken\" value=\"", html);
        Assert.Contains("no-store", cache);
    }

    [Theory]
    [InlineData(CsrfMode.Origin)]
    [InlineData(CsrfMode.Off)]
    public async Task CsrfTokenWritesNothingInTheOtherModes(CsrfMode mode)
    {
        var (html, cache) = await RenderToken(mode);

        Assert.DoesNotContain("<input", html);
        Assert.DoesNotContain("no-store", cache);
    }

    [Fact]
    public async Task ANativeFormPostPassesTokenModeWithTheTokenInAFormField()
    {
        var services = new ServiceCollection().AddLogging().AddHyper(o => o.Csrf = CsrfMode.Token).BuildServiceProvider();
        var issue = Hosts.Context(services);
        var tokens = services.GetRequiredService<IAntiforgery>().GetAndStoreTokens(issue);
        var cookie = issue.Response.Headers.SetCookie.ToString().Split(';')[0];

        async Task<int> Post(string? token)
        {
            var http = Hosts.Context(services);
            http.Request.Method = "POST";
            http.Request.Headers.Cookie = cookie;
            http.Request.ContentType = "application/x-www-form-urlencoded";
            var body = token is null ? "user=ada" : $"user=ada&{tokens.FormFieldName}={Uri.EscapeDataString(token)}";
            http.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(body));
            var app = new Microsoft.AspNetCore.Builder.ApplicationBuilder(services);
            app.UseHyperCsrf();
            app.Use(_ => c => { c.Response.StatusCode = 200; return Task.CompletedTask; });
            await app.Build()(http);
            return http.Response.StatusCode;
        }

        Assert.Equal(200, await Post(tokens.RequestToken));
        Assert.Equal(400, await Post(null));
        Assert.Equal(400, await Post(tokens.RequestToken + "x"));
    }
}
