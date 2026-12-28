using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;

namespace Hyper;

/// <summary>Lets a host turn an ASP.NET Core command challenge into a full sign-in navigation.</summary>
public static class DatastarChallenge
{
    /// <summary>
    /// Call from the host's authorization middleware result handler. Returns true after answering a challenged
    /// Datastar write with a redirect patch. For other outcomes the host must run its normal authorization result handler.
    /// </summary>
    /// <param name="http">The request being authorised.</param>
    /// <param name="result">The result of the host's authorization policy evaluation.</param>
    /// <param name="signInUrl">
    /// Builds a root-relative URL to the host's sign-in page from the same-origin referring path and query.
    /// If that address is unavailable, the callback receives the application root instead.
    /// </param>
    public static Task<bool> TryRedirectAsync(HttpContext http, PolicyAuthorizationResult result, Func<string, string> signInUrl) =>
        TryRedirectCoreAsync(http, result, signInUrl, null, null);

    /// <summary>
    /// Asks before leaving a Datastar page when the host's client-only dirty flag is set. Cancelling leaves
    /// the document and its unsaved values in place. The warning should explain that signing in discards those values.
    /// </summary>
    public static Task<bool> TryRedirectAsync(HttpContext http, PolicyAuthorizationResult result, Func<string, string> signInUrl,
        Signal<bool> dirty, string lossWarning)
    {
        ArgumentNullException.ThrowIfNull(dirty);
        ArgumentException.ThrowIfNullOrWhiteSpace(lossWarning);
        if (dirty.Name is not ['_', _, ..] || dirty.Name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new ArgumentException("Use a client-only signal with a name starting with an underscore.", nameof(dirty));

        return TryRedirectCoreAsync(http, result, signInUrl, dirty, lossWarning);
    }

    private static async Task<bool> TryRedirectCoreAsync(HttpContext http, PolicyAuthorizationResult result,
        Func<string, string> signInUrl, Signal<bool>? dirty, string? lossWarning)
    {
        if (!result.Challenged || http.Response.HasStarted || !PageRenderer.IsDatastarRequest(http) || CsrfCheck.IsSafe(http.Request.Method))
            return false;

        var redirect = Patch.Redirect(signInUrl(ReturnPath(http.Request)), dirty, lossWarning);
        // The script carries a request-specific return address.
        http.Response.OnStarting(() =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        await redirect.ExecuteAsync(http);
        return true;
    }

    /// <summary>
    /// Handles terminal and failed authorization for marked Datastar stream GETs. Call for all outcomes
    /// before the ordinary handler, including successful authorization.
    /// </summary>
    public static async Task<bool> TryHandleStreamAsync(HttpContext http, PolicyAuthorizationResult result)
    {
        if (http.Response.HasStarted || !SessionStreams.IsEndpoint(http)) return false;
        if (SessionStreams.TryStop(http)) return true;
        if (result.Succeeded)
        {
            http.Items[SessionStreams.Authorized] = true;
            return false;
        }
        await Patch.WriteSessionTerminalAsync(http, result.Forbidden ? SessionStreamAccess.Forbidden : SessionStreamAccess.SignedOut);
        return true;
    }

    internal static string ReturnPath(HttpRequest request)
    {
        var fallback = request.PathBase.ToUriComponent() + "/";
        if (!Uri.TryCreate(request.Headers.Referer.ToString(), UriKind.Absolute, out var referer)
            || referer.Scheme is not ("http" or "https") || !referer.IsWellFormedOriginalString() || referer.UserInfo.Length != 0
            || !Uri.TryCreate(UriHelper.BuildAbsolute(request.Scheme, request.Host), UriKind.Absolute, out var origin)
            || !string.Equals(referer.Scheme, origin.Scheme, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(referer.IdnHost, origin.IdnHost, StringComparison.OrdinalIgnoreCase)
            || referer.Port != origin.Port)
            return fallback;

        // An absolute URL on this origin can still have a path starting with two slashes.
        if (referer.AbsolutePath is ['/', '/' or '\\', ..]) return fallback;

        // Uri normalises escapes such as %7e in PathAndQuery. Keep the browser's spelling after validating the URL.
        var afterScheme = referer.OriginalString.AsSpan(referer.Scheme.Length + "://".Length);
        var start = afterScheme.IndexOfAny('/', '?', '#');
        if (start < 0) return "/";
        var pathAndQuery = afterScheme[start..];
        if (pathAndQuery is ['/', '/' or '\\', ..]) return fallback;
        var fragment = pathAndQuery.IndexOf('#');
        if (fragment >= 0) pathAndQuery = pathAndQuery[..fragment];
        return pathAndQuery.StartsWith("/", StringComparison.Ordinal) ? pathAndQuery.ToString() : string.Concat("/", pathAndQuery);
    }
}
