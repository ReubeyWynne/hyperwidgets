using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Hyper;

/// <summary>How <see cref="CsrfExtensions.UseHyperCsrf"/> protects requests that change state.</summary>
public enum CsrfMode
{
    /// <summary>Checks nothing. Use it when a proxy or another middleware already protects the app.</summary>
    Off,

    /// <summary>
    /// Rejects an unsafe request when the browser says that another site sent it. The check reads <c>Sec-Fetch-Site</c>
    /// and, when a browser doesn't send that header, compares <c>Origin</c> with the request's own origin.
    /// </summary>
    Origin,
}

/// <summary>Marks an endpoint handler method that <see cref="CsrfExtensions.UseHyperCsrf"/> must not check.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class SkipCsrfAttribute : Attribute;

public static class CsrfExtensions
{
    /// <summary>
    /// Rejects <c>POST</c>, <c>PUT</c>, <c>PATCH</c>, <c>DELETE</c> and every other unsafe request that another site
    /// sent, with status 403. Call it after routing and before the endpoints run, which is where
    /// <c>WebApplication</c> places it by default. The mode comes from <see cref="HyperOptions.Csrf"/>.
    /// </summary>
    public static IApplicationBuilder UseHyperCsrf(this IApplicationBuilder app) =>
        app.Use(async (http, next) =>
        {
            if (CsrfCheck.Allows(http, HyperOptions.For(http)))
            {
                await next(http);
                return;
            }

            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            http.Response.ContentType = "text/plain; charset=utf-8";
            await http.Response.WriteAsync("The browser says that another site sent this request, so Hyper refused it.");
        });

    /// <summary>Exempts this endpoint from the CSRF check, for example a webhook that another service calls.</summary>
    public static TBuilder SkipCsrf<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new SkipCsrfAttribute());
}

internal static class CsrfCheck
{
    public static bool Allows(HttpContext http, HyperOptions options)
    {
        if (options.Csrf == CsrfMode.Off || IsSafe(http.Request.Method)) return true;
        if (http.GetEndpoint()?.Metadata.GetMetadata<SkipCsrfAttribute>() is not null) return true;

        var origin = http.Request.Headers.Origin.ToString();
        var trusted = origin.Length > 0 && options.IsTrustedOrigin(origin);

        var site = http.Request.Headers["Sec-Fetch-Site"].ToString();
        if (site.Length > 0)
            return site is "same-origin" or "none" || trusted;

        // Older browsers send no Sec-Fetch-Site. A browser always sends Origin on a cross-site write,
        // and a client that sends neither header, such as curl, can't carry a victim's cookies.
        if (origin.Length == 0) return true;
        return trusted || IsSameOrigin(http.Request, origin);
    }

    private static bool IsSafe(string method) =>
        HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);

    private static bool IsSameOrigin(HttpRequest request, string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
        var host = request.Host;
        return string.Equals(uri.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(uri.Host, host.Host, StringComparison.OrdinalIgnoreCase)
            && uri.Port == (host.Port ?? (request.IsHttps ? 443 : 80));
    }
}
