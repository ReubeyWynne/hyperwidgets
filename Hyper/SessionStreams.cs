using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Hyper.Widgets;

namespace Hyper;

/// <summary>Marks an authorized GET whose Datastar challenges belong to a protected stream.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SessionStreamAttribute : Attribute;

/// <summary>What the current session authority knows about a viewer's access.</summary>
public enum SessionStreamAccess { Unavailable, Granted, SignedOut, Forbidden, RefreshRequired }

/// <summary>The authenticated viewer and resource of one stream. Identify the session from the verified claims.</summary>
public sealed record SessionStreamContext(ClaimsPrincipal Viewer, string Scheme, PathString Path, QueryString Query);

/// <summary>Checks current access from an authoritative store. Hyper creates a fresh DI scope for each assessment.</summary>
public interface ISessionStreamAuthority
{
    ValueTask<SessionStreamAccess> CheckAsync(SessionStreamContext stream, CancellationToken cancellationToken);
}

/// <summary>Host settings for all protected streams.</summary>
public sealed class SessionStreamOptions
{
    /// <summary>The maximum age of one authorization grant, including its assessment time.</summary>
    public TimeSpan MaximumGrantAge { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan RevalidationInterval { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>Builds a local sign-in URL from the validated return path for the public notice.</summary>
    public Func<string, string>? SignInUrl { get; set; }

    /// <summary>Optionally builds a public, standalone notice. The supplied sign-in URL is only present for sign-in loss.</summary>
    public Func<SessionStreamAccess, string?, Patch>? Notice { get; set; }
}

public static class SessionStreamExtensions
{
    /// <summary>Configures protected stream challenges after AddAuthorization, replacing the authorization result handler. Hosts with a custom result handler register it afterwards and inject <see cref="SessionStreamChallenge"/>.</summary>
    public static IServiceCollection AddSessionStreams(this IServiceCollection services, Action<SessionStreamOptions>? configure = null)
    {
        var options = services.AddOptions<SessionStreamOptions>().Validate(o =>
            o.MaximumGrantAge >= TimeSpan.FromMilliseconds(1) && o.MaximumGrantAge <= TimeSpan.FromDays(1)
            && o.RevalidationInterval >= TimeSpan.FromMilliseconds(1) && o.RevalidationInterval <= TimeSpan.FromDays(1),
            "Set stream lifetimes and revalidation intervals between one millisecond and one day.");
        if (configure is not null) options.Configure(configure);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<SessionStreamCoordinator>();
        services.AddSingleton(sp => new SessionStreamChallenge(sp.GetRequiredService<SessionStreamCoordinator>()));
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationMiddlewareResultHandler, SessionStreamResultHandler>());
        return services;
    }

    private sealed class SessionStreamResultHandler(SessionStreamChallenge challenge) : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler ordinary = new();

        public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult result)
        {
            if (!await challenge.TryHandleAsync(context, result))
                await ordinary.HandleAsync(next, context, policy, result);
        }
    }

}

/// <summary>Composes stream authorization with a host's existing authorization result handler.</summary>
public sealed class SessionStreamChallenge
{
    private readonly SessionStreamCoordinator coordinator;

    internal SessionStreamChallenge(SessionStreamCoordinator coordinator) => this.coordinator = coordinator;

    /// <summary>Handles marked Datastar GET challenges and terminal reconnects. Call for successful results too.</summary>
    public async Task<bool> TryHandleAsync(HttpContext http, PolicyAuthorizationResult result)
    {
        if (http.Response.HasStarted || !SessionStreams.IsEndpoint(http)) return false;
        if (SessionStreams.TryStop(http)) return true;
        if (result.Succeeded)
        {
            http.Features.Set(new SessionAuthorizationFeature(coordinator));
            return false;
        }
        await Patch.WriteSessionTerminalAsync(http, result.Forbidden ? SessionStreamAccess.Forbidden : SessionStreamAccess.SignedOut, coordinator);
        return true;
    }
}

internal sealed record SessionAuthorizationFeature(SessionStreamCoordinator Coordinator);

internal sealed class SessionStreamCoordinator(
    IOptions<SessionStreamOptions> configured, TimeProvider clock, IServiceScopeFactory scopes, ILoggerFactory? logs = null)
{
    internal SessionStreamOptions Options => configured.Value;
    internal TimeProvider Clock => clock;
    internal ILogger? Logger => logs?.CreateLogger("Hyper.Stream");

    internal async Task<SessionStreamAccess?> AssessAsync(SessionStreamContext context, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var authority = scope.ServiceProvider.GetService<ISessionStreamAuthority>();
            return authority is null ? null : await authority.CheckAsync(context, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "The session stream authority could not check current access.");
            return SessionStreamAccess.Unavailable;
        }
    }
}

internal static class SessionStreams
{
    internal const string TerminalCursor = "~hyper-session-ended";


    internal static bool IsEndpoint(HttpContext http) =>
        PageRenderer.IsDatastarRequest(http) && IsProtectedEndpoint(http);

    internal static bool IsProtectedEndpoint(HttpContext http) =>
        HttpMethods.IsGet(http.Request.Method) && http.GetEndpoint()?.Metadata is { } metadata
        && metadata.GetMetadata<SessionStreamAttribute>() is not null
        && metadata.GetMetadata<IAuthorizeData>() is not null
        && metadata.GetMetadata<IAllowAnonymous>() is null;

    internal static bool TryStop(HttpContext http)
    {
        if (http.Request.Headers["Last-Event-ID"] != TerminalCursor) return false;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.StatusCode = StatusCodes.Status204NoContent;
        return true;
    }

    internal static Patch Notice(HttpContext http, SessionStreamAccess access, SessionStreamCoordinator coordinator)
    {
        var options = coordinator.Options;
        var url = access == SessionStreamAccess.SignedOut ? options.SignInUrl?.Invoke(DatastarChallenge.ReturnPath(http.Request)) : null;
        if (url is not null) _ = Patch.Redirect(url); // Apply the same local URL rule as command sign-in.
        return options.Notice?.Invoke(access, url) ?? Patch.Append("app",
            Column(key: "hyper-session-stream-notice", children: [
                Text(access switch
                {
                    SessionStreamAccess.Forbidden => "You no longer have access to these updates.",
                    SessionStreamAccess.SignedOut => "Your session has ended.",
                    SessionStreamAccess.RefreshRequired => "Live updates paused. Reconnect to continue.",
                    _ => "Live updates stopped. Try again later.",
                }),
                url is null ? null : Link(url, Text("Sign in again"), navigation: LinkNavigation.Document),
                access == SessionStreamAccess.RefreshRequired
                    ? RawButton(Text("Reconnect"), Listen(ReconnectUrl(http.Request)))
                    : null,
            ]).Attr("role", "status"));
    }

    private static string ReconnectUrl(HttpRequest request)
    {
        var query = new QueryBuilder();
        foreach (var pair in request.Query)
            if (!string.Equals(pair.Key, "datastar", StringComparison.OrdinalIgnoreCase))
                foreach (var value in pair.Value) query.Add(pair.Key, value ?? "");
        return request.PathBase.ToUriComponent() + request.Path.ToUriComponent() + query.ToQueryString();
    }

    internal static AuthenticateResult? Ticket(HttpContext http) =>
        http.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult;
}
