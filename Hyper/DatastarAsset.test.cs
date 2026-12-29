using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Hyper.Tests;

/// <summary>Datastar assets are served locally with their matching integrity metadata.</summary>
public sealed class DatastarAssetTests
{
    [Fact]
    public async Task AGivenBundleIsServedAndLoadedWithItsHash()
    {
        var file = Path.Combine(Path.GetTempPath(), $"datastar-{Guid.NewGuid():N}.js");
        await File.WriteAllTextAsync(file, "export const bundle = 1;", TestContext.Current.CancellationToken);
        try
        {
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddHyper();
            await using var app = builder.Build();
            app.MapHyperAssets(datastarFile: file);

            var options = app.Services.GetRequiredService<HyperOptions>();
            Assert.StartsWith("/_hyper/", options.DatastarUrl);
            Assert.StartsWith("sha384-", options.DatastarIntegrity);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task DefaultBundleIsServedWithMatchingIntegrityAndImmutableCaching()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHyper();
        await using var app = builder.Build();
        app.MapHyperAssets(prefix: "/assets");
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var options = app.Services.GetRequiredService<HyperOptions>();
        Assert.StartsWith("/assets/", options.DatastarUrl);
        using var response = await client.GetAsync(options.DatastarUrl, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        using var missing = await client.GetAsync("/assets/" + new string('0', 64) + "/datastar.js", TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, missing.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        Assert.Equal("sha384-" + Convert.ToBase64String(System.Security.Cryptography.SHA384.HashData(bytes)), options.DatastarIntegrity);
        Assert.Contains("immutable", response.Headers.CacheControl!.ToString());
        Assert.Contains(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), options.DatastarUrl);
    }

    [Fact]
    public void RemoteBundleRequiresIntegrity()
    {
        var options = new HyperOptions { DatastarUrl = "https://example.com/datastar.js" };
        Assert.Throws<InvalidOperationException>(() => DocumentHead.For(options, ThemeMode.Light));
        DocumentHead.For(options, ThemeMode.Light, withoutScript: true);
        options.DatastarIntegrity = "sha384-" + Convert.ToBase64String(new byte[48]);
        DocumentHead.For(options, ThemeMode.Light);
    }

    [Fact]
    public async Task EmbeddedModuleIsServedWithImmutableCaching()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHyper(o => o.AddModule(typeof(HyperOptions), "Scripts.hyper-clipboard.js"));
        await using var app = builder.Build();
        app.MapHyperAssets(prefix: "/assets");
        await app.StartAsync(TestContext.Current.CancellationToken);
        var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(url) };
        var module = app.Services.GetRequiredService<HyperOptions>().Modules.Single();
        using var response = await client.GetAsync(module, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        Assert.Equal("text/javascript; charset=utf-8", response.Content.Headers.ContentType!.ToString());
        Assert.Contains("immutable", response.Headers.CacheControl!.ToString());
        Assert.NotNull(response.Headers.ETag);
        Assert.Contains("window.HyperClipboard", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void AMissingBundleFailsAtStartUp()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddHyper();
        var app = builder.Build();
        Assert.Throws<FileNotFoundException>(() => app.MapHyperAssets(datastarFile: "/no/such/datastar.js"));
    }
}
