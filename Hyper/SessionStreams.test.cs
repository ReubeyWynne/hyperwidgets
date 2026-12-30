using System.Net;
using System.Security.Claims;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class SessionStreamsTests
{
    private sealed class Authority : ISessionStreamAuthority
    {
        public int Calls;
        public int Disposed;
        public ValueTask<SessionStreamAccess> CheckAsync(SessionStreamContext stream, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            return ValueTask.FromResult(stream.Path == "/feed/private" ? SessionStreamAccess.Forbidden : SessionStreamAccess.Granted);
        }
    }

    private sealed class ScopedAuthority(Authority state) : ISessionStreamAuthority, IDisposable
    {
        public ValueTask<SessionStreamAccess> CheckAsync(SessionStreamContext stream, CancellationToken cancellationToken) =>
            state.CheckAsync(stream, cancellationToken);

        public void Dispose() => Interlocked.Increment(ref state.Disposed);
    }

    private sealed class CustomResultHandler(SessionStreamChallenge streams) : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler ordinary = new();

        public async Task HandleAsync(RequestDelegate next, HttpContext http, AuthorizationPolicy policy, PolicyAuthorizationResult result)
        {
            if (!await streams.TryHandleAsync(http, result))
                await ordinary.HandleAsync(next, http, policy, result);
        }
    }

    private sealed class TicketFeature(AuthenticateResult result) : IAuthenticateResultFeature
    {
        public AuthenticateResult? AuthenticateResult { get; set; } = result;
    }

    private sealed class WatchAuthority : ISessionStreamAuthority
    {
        public SessionStreamAccess Access = SessionStreamAccess.Granted;
        public int Calls;

        public ValueTask<SessionStreamAccess> CheckAsync(SessionStreamContext stream, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            return ValueTask.FromResult(Access);
        }
    }

    /// <summary>Ada's signed-in request to a guarded stream whose feed stays idle, on a clock that the test moves.</summary>
    private sealed class IdleStream : IDisposable
    {
        private readonly ServiceProvider services;
        private readonly MemoryStream response = new();
        private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly DefaultHttpContext http;
        private Task pumping = Task.CompletedTask;

        public GuardedStreamsTests.ManualClock Clock { get; }
        public bool FeedStarted => started.Task.IsCompleted;
        public bool Ended => pumping.IsCompleted;

        private IdleStream(TimeSpan? ticketExpires, Action<SessionStreamOptions> configure, ISessionStreamAuthority? authority,
            GuardedStreamsTests.ManualClock clock, string url)
        {
            Clock = clock;
            var collection = new ServiceCollection().AddSessionStreams(configure).AddSingleton<TimeProvider>(clock);
            if (authority is not null) collection.AddScoped(_ => authority);
            services = collection.BuildServiceProvider();

            http = new DefaultHttpContext { RequestServices = services, RequestAborted = TestContext.Current.CancellationToken };
            http.Response.Body = response;
            http.Request.Method = HttpMethods.Get;
            var address = url.Split('?');
            http.Request.Path = address[0];
            if (address.Length > 1) http.Request.QueryString = new QueryString("?" + address[1]);
            http.Request.Headers["Datastar-Request"] = "true";
            http.SetEndpoint(new Endpoint(null!, new EndpointMetadataCollection(new AuthorizeAttribute(), new SessionStreamAttribute()), "test"));
            var viewer = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ada")], "Cookies"));
            var ticket = new AuthenticationProperties { ExpiresUtc = clock.GetUtcNow() + ticketExpires };
            http.Features.Set<IAuthenticateResultFeature>(new TicketFeature(
                AuthenticateResult.Success(new AuthenticationTicket(viewer, ticket, "Cookies"))));
        }

        /// <summary>Authorises the request and opens the stream. Returns once the feed starts or the stream ends without it.</summary>
        public static async Task<IdleStream> Open(TimeSpan? ticketExpires, Action<SessionStreamOptions> configure,
            ISessionStreamAuthority? authority = null, GuardedStreamsTests.ManualClock? clock = null, string url = "/feed")
        {
            var stream = new IdleStream(ticketExpires, configure, authority, clock ?? new(), url);
            var challenge = stream.services.GetRequiredService<SessionStreamChallenge>();
            Assert.False(await challenge.TryHandleAsync(stream.http, PolicyAuthorizationResult.Success()));
            stream.pumping = Patch.Stream(r => stream.Idle(r)).ExecuteAsync(stream.http);
            await Task.WhenAny(stream.started.Task, stream.pumping).WaitAsync(stream.http.RequestAborted);
            return stream;
        }

        /// <summary>Everything that the viewer received, once the stream has ended.</summary>
        public async Task<string> Received()
        {
            await pumping.WaitAsync(http.RequestAborted);
            return WebUtility.HtmlDecode(Encoding.UTF8.GetString(response.ToArray()));
        }

        private async IAsyncEnumerable<Patch> Idle(StreamRequest request, [EnumeratorCancellation] CancellationToken ct = default)
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            yield break;
        }

        public void Dispose()
        {
            services.Dispose();
            response.Dispose();
        }
    }

    /// <summary>Shows the access that ended the stream, so that a test can read it.</summary>
    private static void ShowAccess(SessionStreamOptions options) =>
        options.Notice = (access, _) => Patch.Widgets(Text(access.ToString(), key: "notice"));

    private static void CheckEveryFiveSeconds(SessionStreamOptions options)
    {
        ShowAccess(options);
        options.RevalidationInterval = TimeSpan.FromSeconds(5);
        options.MaximumGrantAge = TimeSpan.FromSeconds(10);
    }

    [Fact]
    public async Task AWithdrawnGrantEndsAnIdleStreamAtTheNextCheck()
    {
        var authority = new WatchAuthority();
        using var stream = await IdleStream.Open(ticketExpires: TimeSpan.FromSeconds(30), CheckEveryFiveSeconds, authority);

        authority.Access = SessionStreamAccess.Forbidden;
        stream.Clock.Advance(TimeSpan.FromSeconds(5));

        Assert.Contains("Forbidden", await stream.Received());
        Assert.True(Volatile.Read(ref authority.Calls) >= 2);
    }

    [Fact]
    public async Task AnUnavailableAuthorityLeavesTheGrantOpenUntilItsDeadline()
    {
        var authority = new WatchAuthority();
        using var stream = await IdleStream.Open(ticketExpires: TimeSpan.FromSeconds(30), CheckEveryFiveSeconds, authority);

        authority.Access = SessionStreamAccess.Unavailable;
        stream.Clock.Advance(TimeSpan.FromSeconds(5));
        while (Volatile.Read(ref authority.Calls) < 2)
            await Task.Delay(1, TestContext.Current.CancellationToken);
        var endedAtTheFirstCheck = stream.Ended;
        stream.Clock.Advance(TimeSpan.FromSeconds(5));

        Assert.Contains("Unavailable", await stream.Received());
        Assert.False(endedAtTheFirstCheck);
    }

    private sealed class SlowAuthority(GuardedStreamsTests.ManualClock clock) : ISessionStreamAuthority
    {
        public ValueTask<SessionStreamAccess> CheckAsync(SessionStreamContext stream, CancellationToken cancellationToken)
        {
            clock.Advance(TimeSpan.FromSeconds(4));
            return ValueTask.FromResult(SessionStreamAccess.Granted);
        }
    }

    [Fact]
    public async Task InitialAuthorityGrantDoesNotExtendTheTicketDeadline()
    {
        var clock = new GuardedStreamsTests.ManualClock();
        using var stream = await IdleStream.Open(ticketExpires: TimeSpan.FromSeconds(5), o =>
        {
            ShowAccess(o);
            o.RevalidationInterval = TimeSpan.FromSeconds(9);
            o.MaximumGrantAge = TimeSpan.FromSeconds(10);
        }, new SlowAuthority(clock), clock);

        // The authority took four of the five seconds to answer.
        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Contains("SignedOut", await stream.Received());
    }

    [Fact]
    public async Task CookieWithoutExpiryDoesNotOpenAFeed()
    {
        using var stream = await IdleStream.Open(ticketExpires: null, ShowAccess);

        Assert.Contains("SignedOut", await stream.Received());
        Assert.False(stream.FeedStarted);
    }

    [Fact]
    public async Task CookieCapProvidesExplicitReconnectWithoutReloadingDocument()
    {
        using var stream = await IdleStream.Open(ticketExpires: TimeSpan.FromMinutes(1),
            o => o.MaximumGrantAge = TimeSpan.FromSeconds(5), url: "/feed?room=one&datastar=%7B%7D");

        stream.Clock.Advance(TimeSpan.FromSeconds(5));

        var body = await stream.Received();
        Assert.Contains("Reconnect", body);
        Assert.Contains("/feed?room=one", body);
        Assert.DoesNotContain("datastar=%7B", body);
        Assert.DoesNotContain("location.assign", body);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingAuthorizationFeatureOrAnonymousMarkerFailsClosed(bool anonymous)
    {
        var http = new DefaultHttpContext { RequestAborted = TestContext.Current.CancellationToken };
        http.Request.Method = HttpMethods.Get;
        http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = new MemoryStream();
        var metadata = anonymous
            ? new EndpointMetadataCollection(new AuthorizeAttribute(), new AllowAnonymousAttribute(), new SessionStreamAttribute())
            : new EndpointMetadataCollection(new AuthorizeAttribute(), new SessionStreamAttribute());
        http.SetEndpoint(new Endpoint(null!, metadata, "stream"));
        var invoked = false;
        async IAsyncEnumerable<Patch> Feed(StreamRequest request)
        {
            invoked = true;
            await Task.CompletedTask;
            yield break;
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => Patch.Stream(Feed).ExecuteAsync(http));
        Assert.False(invoked);
        Assert.Empty(((MemoryStream)http.Response.Body).ToArray());
    }

    [Fact]
    public async Task NativeAuthorizedStreamGets406WithoutStartingAFeed()
    {
        var http = new DefaultHttpContext();
        http.Request.Method = HttpMethods.Get;
        http.SetEndpoint(new Endpoint(null!, new EndpointMetadataCollection(new AuthorizeAttribute(), new SessionStreamAttribute()), "stream"));
        var invoked = false;
        async IAsyncEnumerable<Patch> Feed(StreamRequest request)
        {
            invoked = true;
            await Task.CompletedTask;
            yield break;
        }
        await Patch.Stream(Feed).ExecuteAsync(http);
        Assert.Equal(StatusCodes.Status406NotAcceptable, http.Response.StatusCode);
        Assert.False(invoked);
    }

    [Fact]
    public void ALeaseCannotExtendBeyondTheAssessmentStartOrReviveAfterDeadline()
    {
        var clock = new GuardedStreamsTests.ManualClock();
        using var lease = new StreamAuthorizationLease(TimeSpan.FromSeconds(10), clock);
        clock.Advance(TimeSpan.FromSeconds(3));
        var started = clock.GetTimestamp();
        clock.Advance(TimeSpan.FromSeconds(4));
        Assert.True(lease.TryRenew(started));
        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.True(lease.IsActive);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(lease.IsActive);
        Assert.False(lease.TryRenew(started));
    }

    [Fact]
    public void AnAssessmentOlderThanItsGrantWindowCannotRenew()
    {
        var clock = new GuardedStreamsTests.ManualClock();
        using var lease = new StreamAuthorizationLease(TimeSpan.FromSeconds(10), clock);
        var started = clock.GetTimestamp();
        clock.Advance(TimeSpan.FromSeconds(10), runTimer: false);
        Assert.False(lease.TryRenew(started));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AuthorizationMiddlewareOwnsOpeningAndReconnect(bool useAuthority, bool customHandler)
    {
        var ct = TestContext.Current.CancellationToken;
        var authority = new Authority();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.LoginPath = "/native-login";
            options.Events.OnRedirectToLogin = ctx => { ctx.Response.Redirect(ctx.RedirectUri); return Task.CompletedTask; };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddSessionStreams(options =>
        {
            options.SignInUrl = path => "/sign-in";
            options.Notice = (access, url) => Patch.Widgets(Text(access + ":" + url, key: "notice"));
        });
        if (useAuthority) builder.Services.AddScoped<ISessionStreamAuthority>(_ => new ScopedAuthority(authority));
        if (customHandler) builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, CustomResultHandler>();

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/cookie", (bool expired) => Results.SignIn(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ada")], "Cookies")),
            new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(expired ? -1 : 5) }, "Cookies"));
        var replays = 0;
        async IAsyncEnumerable<Patch> Follow(StreamRequest stream)
        {
            Interlocked.Increment(ref replays);
            yield return Patch.Widgets(Text("cursor:" + stream.LastEventId, key: "notice"));
            var update = Patch.Widgets(Text("Protected update", key: "notice"));
            for (var i = 0; i < 128; i++) yield return update;
            await Task.CompletedTask;
        }

        app.MapGet("/feed/{resource}", [Authorize, SessionStream] () => Patch.Stream(Follow));
        app.MapGet("/policy", [Authorize(Roles = "Admin"), SessionStream] () => Patch.Stream(Follow));
        app.MapGet("/unrelated", [Authorize] () => Results.Ok());
        await app.StartAsync(ct);

        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = new Uri(app.Urls.Single()),
        };
        async Task<string> Cookie(bool expired)
        {
            using var reply = await client.GetAsync("/cookie?expired=" + expired, ct);
            return Assert.Single(reply.Headers.GetValues("Set-Cookie")).Split(';')[0];
        }
        async Task<HttpResponseMessage> Get(string path, string cookie, string? cursor = null, bool datastar = true)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("Cookie", cookie);
            if (datastar) request.Headers.Add("Datastar-Request", "true");
            if (cursor is not null) request.Headers.Add("Last-Event-ID", cursor);
            return await client.SendAsync(request, ct);
        }

        var expired = await Cookie(expired: true);
        using var denied = await Get("/feed/notes", expired, "previous");
        var deniedBody = await denied.Content.ReadAsStringAsync(ct);
        Assert.Contains("SignedOut:/sign-in", deniedBody);
        Assert.Contains("id: " + SessionStreams.TerminalCursor, deniedBody);
        Assert.Equal(0, Volatile.Read(ref replays));
        using var stopped = await Get("/feed/notes", expired, SessionStreams.TerminalCursor);
        Assert.Equal(HttpStatusCode.NoContent, stopped.StatusCode);
        using var native = await Get("/feed/notes", expired, datastar: false);
        Assert.Equal(HttpStatusCode.Redirect, native.StatusCode);
        using var unrelated = await Get("/unrelated", expired);
        Assert.Equal(HttpStatusCode.Redirect, unrelated.StatusCode);

        var valid = await Cookie(expired: false);
        using var forbidden = await Get("/policy", valid);
        var forbiddenBody = await forbidden.Content.ReadAsStringAsync(ct);
        Assert.Contains("Forbidden:", forbiddenBody);
        Assert.DoesNotContain("/sign-in", forbiddenBody);
        Assert.Equal(0, Volatile.Read(ref replays));
        using var allowed = await Get("/feed/notes", valid, "previous");
        Assert.Contains("cursor:previous", await allowed.Content.ReadAsStringAsync(ct));
        Assert.Equal(1, Volatile.Read(ref replays));
        if (useAuthority)
        {
            using var otherResource = await Get("/feed/private", valid, "previous");
            Assert.Contains("Forbidden:", await otherResource.Content.ReadAsStringAsync(ct));
            Assert.Equal(1, Volatile.Read(ref replays));
            Assert.Equal(2, Volatile.Read(ref authority.Calls));
            Assert.Equal(2, Volatile.Read(ref authority.Disposed));
        }
    }
}
