using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Hyper.Tests;

/// <summary>An app can give <c>MapHyperAssets</c> its own Datastar bundle, because Hyper doesn't ship one.</summary>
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
            Assert.StartsWith("/_hyper/datastar.js?v=", options.DatastarUrl);
            Assert.StartsWith("sha384-", options.DatastarIntegrity);
        }
        finally
        {
            File.Delete(file);
        }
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
