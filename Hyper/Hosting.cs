using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Hyper;

public static class HyperHostingExtensions
{
    /// <summary>
    /// Serves the app over HTTPS, where Kestrel offers HTTP/1.1 and HTTP/2 by default. Browsers use HTTP/2 only over TLS, and HTTP/2 carries every
    /// tab's streams over one connection, so the browser's limit of six HTTP/1.1 connections to a site no longer caps
    /// the number of tabs with a live stream.
    /// </summary>
    /// <remarks>
    /// The app listens on <c>https://localhost:{httpsPort}</c> unless <c>--urls</c>, <c>ASPNETCORE_URLS</c> or the
    /// <c>urls</c> setting names other addresses. Kestrel uses the .NET development certificate, which
    /// <c>dotnet dev-certs https --trust</c> creates and trusts. HTTP/2 pings every 30 seconds close a stream whose
    /// browser has gone without closing its connection, so that the stream's resources, such as a presence count, end too.
    /// </remarks>
    public static WebApplicationBuilder UseHttp2(this WebApplicationBuilder builder, int httpsPort)
    {
        if (string.IsNullOrEmpty(builder.Configuration[WebHostDefaults.ServerUrlsKey]))
            builder.WebHost.UseUrls($"https://localhost:{httpsPort}");

        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.Limits.Http2.KeepAlivePingDelay = TimeSpan.FromSeconds(30);
            kestrel.Limits.Http2.KeepAlivePingTimeout = TimeSpan.FromSeconds(30);
        });
        return builder;
    }
}
