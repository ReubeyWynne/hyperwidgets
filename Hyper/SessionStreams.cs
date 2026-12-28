using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Hyper.Widgets;

namespace Hyper;

/// <summary>Marks an authorized GET whose Datastar challenges belong to a protected stream.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SessionStreamAttribute : Attribute;

/// <summary>Opt-in authorization for a patch stream.</summary>
public enum StreamAuthorization { Session }

/// <summary>What the current session authority knows about a viewer's access.</summary>
public enum SessionStreamAccess { Unavailable, Granted, SignedOut, Forbidden }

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
    public TimeSpan MaximumLifetime { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan RevalidationInterval { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>Builds a local sign-in URL from the validated return path for the public notice.</summary>
    public Func<string, string>? SignInUrl { get; set; }

    /// <summary>Optionally builds a public, standalone notice. The supplied sign-in URL is only present for sign-in loss.</summary>
    public Func<SessionStreamAccess, string?, Patch>? Notice { get; set; }
}

public static class SessionStreamExtensions
{
    /// <summary>Configures protected stream challenges. Hosts with a custom result handler call <see cref="DatastarChallenge.TryHandleStreamAsync"/> there.</summary>
    public static IServiceCollection AddSessionStreams(this IServiceCollection services, Action<SessionStreamOptions>? configure = null)
    {
        var options = services.AddOptions<SessionStreamOptions>().Validate(o =>
            o.MaximumLifetime >= TimeSpan.FromMilliseconds(1) && o.MaximumLifetime <= TimeSpan.FromDays(1)
            && o.RevalidationInterval >= TimeSpan.FromMilliseconds(1) && o.RevalidationInterval <= TimeSpan.FromDays(1),
            "Set stream lifetimes and revalidation intervals between one millisecond and one day.");
        if (configure is not null) options.Configure(configure);
        var registered = services.LastOrDefault(descriptor => descriptor.ServiceType == typeof(IAuthorizationMiddlewareResultHandler));
        if (registered?.ImplementationType == typeof(AuthorizationMiddlewareResultHandler))
            services.Replace(ServiceDescriptor.Singleton<IAuthorizationMiddlewareResultHandler, SessionStreamResultHandler>());
        else
            services.TryAddSingleton<IAuthorizationMiddlewareResultHandler, SessionStreamResultHandler>();
        return services;
    }

    private sealed class SessionStreamResultHandler : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler ordinary = new();

        public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult result)
        {
            if (!await DatastarChallenge.TryHandleStreamAsync(context, result))
                await ordinary.HandleAsync(next, context, policy, result);
        }
    }
}

internal static class SessionStreams
{
    internal const string TerminalCursor = "~hyper-session-ended";
    internal static readonly object Authorized = new();

    internal static bool IsEndpoint(HttpContext http) =>
        HttpMethods.IsGet(http.Request.Method) && PageRenderer.IsDatastarRequest(http)
        && http.GetEndpoint()?.Metadata is { } metadata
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

    internal static SessionStreamOptions Options(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<SessionStreamOptions>>().Value;

    internal static Patch Notice(HttpContext http, SessionStreamAccess access)
    {
        var options = Options(http);
        var url = access == SessionStreamAccess.SignedOut ? options.SignInUrl?.Invoke(DatastarChallenge.ReturnPath(http.Request)) : null;
        if (url is not null) _ = Patch.Redirect(url); // Apply the same local URL rule as command sign-in.
        return options.Notice?.Invoke(access, url) ?? Patch.Append("app",
            Column(key: "hyper-session-stream-notice", children: [
                Text(access switch
                {
                    SessionStreamAccess.Forbidden => "You no longer have access to these updates.",
                    SessionStreamAccess.SignedOut => "Your session has ended.",
                    _ => "Live updates stopped. Try again later.",
                }),
                url is null ? null : Link(url, Text("Sign in again"), navigation: LinkNavigation.Document),
            ]).Attr("role", "status"));
    }

    internal static async Task<SessionStreamAccess> AssessAsync(IServiceScopeFactory scopes, SessionStreamContext context,
        ILogger? logger, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISessionStreamAuthority>().CheckAsync(context, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "The session stream authority could not check current access.");
            return SessionStreamAccess.Unavailable;
        }
    }

    internal static AuthenticateResult? Ticket(HttpContext http) =>
        http.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult;
}
