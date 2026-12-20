using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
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
    public void AMissingBundleFailsAtStartUp()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddHyper();
        var app = builder.Build();
        Assert.Throws<FileNotFoundException>(() => app.MapHyperAssets(datastarFile: "/no/such/datastar.js"));
    }
}
