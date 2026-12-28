using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class DatastarChallengeTests
{
    private const string Cookie = CookieAuthenticationDefaults.AuthenticationScheme;

    private sealed class SignInOnCommandChallenge : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler fallback = new();

        public async Task HandleAsync(RequestDelegate next, HttpContext http, AuthorizationPolicy policy, PolicyAuthorizationResult result)
        {
            if (!await DatastarChallenge.TryRedirectAsync(http, result,
                path => QueryHelpers.AddQueryString("/app/sign-in", "returnTo", path)))
                await fallback.HandleAsync(next, http, policy, result);
        }
    }

    [Fact]
    public async Task AnExpiredCommandNavigatesWithoutRunningTheHandlerAndLeavesNativeAuthIntact()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication(Cookie).AddCookie(options =>
        {
            options.LoginPath = "/native-login";
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = 403;
                return Task.CompletedTask;
            };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, SignInOnCommandChallenge>();

        await using var app = builder.Build();
        app.UsePathBase("/app");
        app.UseHyperCsrf();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/issue-cookie", (bool expired) => Results.SignIn(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ada")], Cookie)),
            new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(expired ? -1 : 5) }, Cookie));
        var writes = 0;
        app.MapPost("/save", [Authorize] () =>
        {
            Interlocked.Increment(ref writes);
            return Patch.Widgets(Text("Saved", key: "result"));
        });
        app.MapPost("/admin", [Authorize(Roles = "Admin")] () => Results.Ok());
        app.MapGet("/live", [Authorize] () => Results.Ok());
        await app.StartAsync(ct);

        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = new Uri(app.Urls.Single()),
        };
        const string page = "/app/lab?filter=a%2Bb&filter=&tab=open";

        async Task<string> IssueCookie(bool expired)
        {
            using var response = await client.GetAsync($"/app/issue-cookie?expired={expired}", ct);
            response.EnsureSuccessStatusCode();
            return Assert.Single(response.Headers.GetValues("Set-Cookie")).Split(';')[0];
        }

        async Task<HttpResponseMessage> Send(HttpMethod method, string path, string cookie, bool datastar = true)
        {
            using var request = new HttpRequestMessage(method, "/app" + path);
            request.Headers.Add("Cookie", cookie);
            request.Headers.Referrer = new Uri(client.BaseAddress, page);
            if (datastar) request.Headers.Add("Datastar-Request", "true");
            return await client.SendAsync(request, ct);
        }

        var expired = await IssueCookie(expired: true);
        using var challenge = await Send(HttpMethod.Post, "/save", expired);
        Assert.Equal(HttpStatusCode.OK, challenge.StatusCode);
        Assert.Equal("text/event-stream", challenge.Content.Headers.ContentType?.MediaType);
        Assert.True(challenge.Headers.CacheControl?.NoStore);
        Assert.Null(challenge.Headers.Location);
        var body = await challenge.Content.ReadAsStringAsync(ct);
        var lines = body.Split('\n');
        var script = Assert.Single(lines, line => line.StartsWith("data: elements ", StringComparison.Ordinal));
        Assert.Contains("location.assign(" + ClientJson.String(QueryHelpers.AddQueryString("/app/sign-in", "returnTo", page)) + ")",
            WebUtility.HtmlDecode(script));
        Assert.Single(lines, line => line.StartsWith("event:", StringComparison.Ordinal));
        Assert.DoesNotContain("Saved", body);
        Assert.Equal(0, Volatile.Read(ref writes));

        using var native = await Send(HttpMethod.Post, "/save", expired, datastar: false);
        Assert.Equal(HttpStatusCode.Redirect, native.StatusCode);
        Assert.StartsWith("/app/native-login?", native.Headers.Location!.AbsolutePath + native.Headers.Location.Query);
        using var live = await Send(HttpMethod.Get, "/live", expired);
        Assert.Equal(HttpStatusCode.Redirect, live.StatusCode);

        var valid = await IssueCookie(expired: false);
        using var forbidden = await Send(HttpMethod.Post, "/admin", valid);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var saved = await Send(HttpMethod.Post, "/save", valid);
        Assert.Contains("Saved", await saved.Content.ReadAsStringAsync(ct));
        Assert.Equal(1, Volatile.Read(ref writes));
    }

    [Fact]
    public async Task AnOptedInChallengeChecksOnlyTheClientDirtyFlagBeforeNavigating()
    {
        var http = Hosts.Context(Hosts.Templates);
        using var stream = new MemoryStream();
        http.Response.Body = stream;
        http.Request.Method = HttpMethods.Post;
        http.Request.Headers["Datastar-Request"] = "true";
        var dirty = new Signal<bool>("_noteDirty");
        const string warning = "Sign in? Unsaved changes will be lost.";

        Assert.True(await DatastarChallenge.TryRedirectAsync(http, PolicyAuthorizationResult.Challenge(), _ => "/sign-in", dirty, warning));

        var body = WebUtility.HtmlDecode(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
        Assert.Contains("(!$_noteDirty || window.confirm(" + ClientJson.String(warning) + ")) && location.assign(", body);
        Assert.DoesNotContain("datastar-patch-signals", body);
    }

    [Theory]
    [InlineData("https://example.test:8443/app/a?value=%23#fragment", "/app/a?value=%23")]
    [InlineData("https://example.test:8443/app/%61?value=%7e", "/app/%61?value=%7e")]
    [InlineData("https://evil.test:8443/app/a", "/app/")]
    [InlineData("http://example.test:8443/app/a", "/app/")]
    [InlineData("https://example.test/app/a", "/app/")]
    [InlineData("https://example.test:8443//evil.test", "/app/")]
    [InlineData("https://example.test:8443//../evil.test", "/app/")]
    [InlineData("https://example.test:8443/dir/..//evil.test", "/app/")]
    [InlineData("https://example.test:8443/\\evil.test", "/app/")]
    [InlineData("https://someone@example.test:8443/app/a", "/app/")]
    [InlineData("/app/not-an-absolute-referrer", "/app/")]
    [InlineData(null, "/app/")]
    public async Task OnlyASameOriginReferrerSuppliesTheReturnPath(string? referer, string expected)
    {
        var http = Hosts.Context(Hosts.Templates);
        http.Response.Body = new MemoryStream();
        http.Request.Scheme = "https";
        http.Request.Host = new HostString("example.test", 8443);
        http.Request.PathBase = "/app";
        http.Request.Method = HttpMethods.Post;
        http.Request.Headers["Datastar-Request"] = "true";
        if (referer is not null) http.Request.Headers.Referer = referer;

        Assert.True(await DatastarChallenge.TryRedirectAsync(http, PolicyAuthorizationResult.Challenge(), path =>
        {
            Assert.Equal(expected, path);
            return "/app/sign-in";
        }));
    }
}
