using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.IO.Pipelines;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hyper;

internal sealed record AssetFile(string Text, byte[] Utf8, string Hash, string ETag, string ContentType)
{
    public static AssetFile Create(string text, string contentType)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        var hash = Convert.ToHexStringLower(SHA256.HashData(utf8).AsSpan(0, 4));
        return new(text, utf8, hash, $"\"{hash}\"", contentType);
    }

    public static AssetFile FromResource(Assembly assembly, string name, string contentType)
    {
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded asset '{name}' in '{assembly.GetName().Name}'.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Create(reader.ReadToEnd(), contentType);
    }

    public Task WriteAsync(HttpContext http)
    {
        http.Response.Headers.ETag = ETag;
        http.Response.Headers.CacheControl = http.Request.Query["v"] == Hash
            ? "public, max-age=31536000, immutable"
            : "no-cache";
        if (http.Request.Headers.IfNoneMatch.Contains(ETag))
        {
            http.Response.StatusCode = StatusCodes.Status304NotModified;
            return Task.CompletedTask;
        }
        http.Response.ContentType = ContentType;
        return http.Response.Body.WriteAsync(Utf8, http.RequestAborted).AsTask();
    }
}

/// <summary>Wraps a page body in a layout. The page is passed too, so a layout can show its title.</summary>
public delegate Widget LayoutBuilder(Widget body, Page page);

internal sealed record LayoutMetadata(LayoutBuilder Build);

public static class HyperEndpointExtensions
{
    /// <summary>
    /// Wraps every page in this route group (or endpoint) in a layout. Nested groups nest their layouts,
    /// so <c>/settings</c> pages get the site shell and then the settings sidebar.
    /// </summary>
    public static TBuilder WithLayout<TBuilder>(this TBuilder builder, LayoutBuilder layout)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new LayoutMetadata(layout));

    /// <summary>
    /// Maps cacheable, content-hashed endpoints for Hyper's stylesheet (<c>styles.css</c>) and browser scripts
    /// (<c>hyper.js</c> and <c>hyper-regions.js</c>). Once mapped, pages link to these URLs instead of inlining them
    /// in <c>&lt;head&gt;</c>. Hyper does not ship Datastar. Pass <paramref name="datastarFile"/>, the path of a Datastar
    /// bundle that the app provides, to serve it at <c>datastar.js</c> under the prefix and load it from there with its
    /// integrity hash. Otherwise pages load <see cref="HyperOptions.DatastarUrl"/>, which is a CDN link by default.
    /// </summary>
    public static IEndpointRouteBuilder MapHyperAssets(this IEndpointRouteBuilder endpoints, string prefix = "/_hyper", string? datastarFile = null)
    {
        var clean = "/" + prefix.Trim('/');
        if (clean == "/") clean = "";
        var options = endpoints.ServiceProvider.GetService<HyperOptions>()
            ?? throw new InvalidOperationException("Call builder.Services.AddHyper() before MapHyperAssets.");
        options.AssetPrefix = clean;
        endpoints.MapGet($"{clean}/styles.css", (HttpContext http) => options.StylesheetAsset.WriteAsync(http));
        endpoints.MapGet($"{clean}/hyper.js", (HttpContext http) => options.ClientScriptAsset.WriteAsync(http));
        endpoints.MapGet($"{clean}/hyper-regions.js", DocumentHead.RegionAsset.WriteAsync);
        if (options.ViewerEnabled)
            endpoints.MapGet($"{clean}/hyper-viewer.js", Viewer.Module.Asset.WriteAsync);
        if (options.TransportEnabled)
            endpoints.MapGet($"{clean}/time", WriteTime);
        if (datastarFile is not null)
        {
            if (!File.Exists(datastarFile))
                throw new FileNotFoundException("MapHyperAssets can't find the Datastar bundle that it was given.", datastarFile);
            var bytes = File.ReadAllBytes(datastarFile);
            var asset = AssetFile.Create(Encoding.UTF8.GetString(bytes), "text/javascript; charset=utf-8");
            options.DatastarUrl = $"{clean}/datastar.js?v={asset.Hash}";
            options.DatastarIntegrity ??= "sha384-" + Convert.ToBase64String(SHA384.HashData(bytes));
            endpoints.MapGet($"{clean}/datastar.js", asset.WriteAsync);
        }
        return endpoints;
    }

    private static Task WriteTime(HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        http.Response.ContentType = "text/plain; charset=utf-8";
        var time = http.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System;
        return http.Response.WriteAsync(time.GetUtcNow().ToUnixTimeMilliseconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
