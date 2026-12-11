using Microsoft.AspNetCore.Http;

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
}
