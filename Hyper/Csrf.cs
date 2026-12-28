using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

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

    /// <summary>
    /// Requires ASP.NET Core's antiforgery token on every unsafe request. The browser script that every page runs fetches
    /// the token from <see cref="HyperOptions.CsrfTokenUrl"/> once and sends it in <see cref="HyperOptions.CsrfHeaderName"/>.
    /// A form that posts without script carries the token in a hidden field, which <see cref="Widgets.CsrfToken"/> writes. Other pages never embed it, so cached pages and patches stay the same for every viewer.
    /// </summary>
    Token,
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
            var options = HyperOptions.For(http);
            if (options.Csrf == CsrfMode.Token)
            {
                if (await CsrfCheck.TokenIsValid(http, options))
                {
                    await next(http);
                    return;
                }

                http.Response.StatusCode = StatusCodes.Status400BadRequest;
                http.Response.ContentType = "text/plain; charset=utf-8";
                await http.Response.WriteAsync("The request had no valid antiforgery token, so Hyper refused it.");
                return;
            }

            if (CsrfCheck.Allows(http, options))
            {
                await next(http);
                return;
            }

            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            http.Response.ContentType = "text/plain; charset=utf-8";
            await http.Response.WriteAsync("The browser says that another site sent this request, so Hyper refused it.");
        });

    /// <summary>
    /// Maps the endpoint where the browser script fetches the antiforgery token, at <see cref="HyperOptions.CsrfTokenUrl"/>.
    /// Call it when <see cref="HyperOptions.Csrf"/> is <see cref="CsrfMode.Token"/>.
    /// </summary>
    public static IEndpointRouteBuilder MapHyperCsrf(this IEndpointRouteBuilder endpoints)
    {
        var options = endpoints.ServiceProvider.GetService<HyperOptions>()
            ?? throw new InvalidOperationException("Call builder.Services.AddHyper() before MapHyperCsrf.");
        // A RequestDelegate needs no reflection to bind parameters, so the endpoint is safe for trimming and Native AOT.
        endpoints.MapGet(options.CsrfTokenUrl, (RequestDelegate)(http =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var antiforgery = http.RequestServices.GetRequiredService<IAntiforgery>();
            return Results.Text(antiforgery.GetAndStoreTokens(http).RequestToken ?? "", "text/plain").ExecuteAsync(http);
        })).DisableAntiforgery();
        return endpoints;
    }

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

    public static async Task<bool> TokenIsValid(HttpContext http, HyperOptions options)
    {
        if (IsSafe(http.Request.Method)) return true;
        var metadata = http.GetEndpoint()?.Metadata;
        if (metadata?.GetMetadata<SkipCsrfAttribute>() is not null) return true;
        if (metadata?.GetMetadata<IAntiforgeryMetadata>() is { RequiresValidation: false }) return true;

        var antiforgery = http.RequestServices.GetService<IAntiforgery>()
            ?? throw new InvalidOperationException("CsrfMode.Token needs the antiforgery services, which AddHyper registers when Csrf is Token.");
        try
        {
            await antiforgery.ValidateRequestAsync(http);
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }

    internal static bool IsSafe(string method) =>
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
