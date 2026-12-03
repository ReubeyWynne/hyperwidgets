using System.Text;
using Benchmarks;
using Hyper;
using Microsoft.AspNetCore.Http;

namespace Hyper.Tests;

/// <summary>
/// Compiled templates must write exactly the bytes that normal rendering writes. Each case renders once without
/// templates, once while the templates record, and once from the cached templates.
/// </summary>
[Collection(nameof(HyperConfig))]
public sealed class TemplateEqualityTests : IDisposable
{
    private static readonly Endpoint WithShell = new(
        null, new EndpointMetadataCollection(new LayoutMetadata(Scenarios.Layout)), "test");

    private readonly bool templatesBefore = HyperConfig.CompiledTemplates;

    public void Dispose() => HyperConfig.CompiledTemplates = templatesBefore;

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>(Ops.Keys);
        return data;
    }

    private static readonly Dictionary<string, (Func<HttpContext, Task> Op, bool Datastar)> Ops = BuildOps();

    private static Dictionary<string, (Func<HttpContext, Task>, bool)> BuildOps()
    {
        var ops = new Dictionary<string, (Func<HttpContext, Task>, bool)>
        {
            ["small page"] = (h => new SmallPage(10).ExecuteAsync(h), false),
            ["small page, 0 items"] = (h => new SmallPage(0).ExecuteAsync(h), false),
            ["table 100"] = (h => new TablePage(100).ExecuteAsync(h), false),
            ["deep 20 (not compiled)"] = (h => new DeepPage(20).ExecuteAsync(h), false),
            ["small page via navigation"] = (h => new SmallPage(3).ExecuteAsync(h), true),
            ["patch todo-5"] = (h => Patch.Keys(new SmallPage(10), "todo-5").ExecuteAsync(h), true),
            ["patch list + nav"] = (h => Patch.Keys(new SmallPage(10), "list", "nav").ExecuteAsync(h), true),
            ["patch row-50"] = (h => Patch.Keys(new TablePage(100), "row-50").ExecuteAsync(h), true),
            ["morph table 10"] = (h => Patch.Morph(new TablePage(10)).ExecuteAsync(h), true),
            ["status page (block bodies)"] = (h => new StatusPage(16).ExecuteAsync(h), false),
            ["patch status-5"] = (h => Patch.Keys(new StatusPage(16), "status-5").ExecuteAsync(h), true),
            ["chained attributes"] = (h => new ChainPage(9).ExecuteAsync(h), false),
            ["translated lambdas"] = (h => new LambdaPage(9).ExecuteAsync(h), false),
            ["patch lambda-3"] = (h => Patch.Keys(new LambdaPage(9), "lambda-3").ExecuteAsync(h), true),
            ["patch chain-4"] = (h => Patch.Keys(new ChainPage(9), "chain-4").ExecuteAsync(h), true),
            ["lambdas inside a list"] = (h => new LambdaListPage(7).ExecuteAsync(h), false),
            ["patch lambda-row-3"] = (h => Patch.Keys(new LambdaListPage(7), "lambda-row-3").ExecuteAsync(h), true),
            ["record and number in widgets"] = (h => new OwnerPage(new Owner(3, "<Zoë & Bo>"), 120, true).ExecuteAsync(h), false),
            ["append chain-8"] = (h => Patch.Keys(new ChainPage(9)).Append("chain-list", "chain-8").ExecuteAsync(h), true),
        };
        // The tick page has a structure value (the bar width) and data in the same subtree.
        for (var t = 0; t < 205; t += 17)
        {
            var tick = t;
            ops[$"tick {tick}"] = (h => new TickPage(tick).ExecuteAsync(h), false);
        }
        return ops;
    }

    [Fact]
    public async Task KeepsOneTemplateForRecordAndNumberValues()
    {
        HyperConfig.CompiledTemplates = true;
        var templates = () => TemplateEngine.For(typeof(OwnerPage)).Count;
        await Render(h => new OwnerPage(new Owner(0, "First"), 10, false).ExecuteAsync(h), false);
        var after = templates();
        for (var i = 1; i < 40; i++)
        {
            var (owner, width) = (new Owner(i, $"Owner {i}"), 10 + i);
            await Render(h => new OwnerPage(owner, width, false).ExecuteAsync(h), false);
        }
        Assert.Equal(after, templates());
    }

    [Fact]
    public async Task RendersNormallyPastTheTemplateLimit()
    {
        var limit = HyperConfig.MaxTemplatesPerComponent;
        Func<HttpContext, Task> op = h => new LambdaListPage(4).ExecuteAsync(h);
        try
        {
            HyperConfig.CompiledTemplates = false;
            var expected = await Render(op, false);
            HyperConfig.CompiledTemplates = true;
            HyperConfig.MaxTemplatesPerComponent = 0;
            var count = TemplateEngine.For(typeof(LambdaListPage)).Count;
            Assert.Equal(expected, await Render(op, false));
            Assert.Equal(count, TemplateEngine.For(typeof(LambdaListPage)).Count);
        }
        finally
        {
            HyperConfig.MaxTemplatesPerComponent = limit;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task TemplatedOutputEqualsNormalOutput(string name)
    {
        var (op, datastar) = Ops[name];

        HyperConfig.CompiledTemplates = false;
        var expected = await Render(op, datastar);
        HyperConfig.CompiledTemplates = true;
        var recording = await Render(op, datastar);
        var cached = await Render(op, datastar);

        Assert.Equal(expected, recording);
        Assert.Equal(expected, cached);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EscapesAndEncodesTextInHoles(bool templates)
    {
        HyperConfig.CompiledTemplates = templates;
        var html = await Render(h => new StatusPage(8).ExecuteAsync(h), datastar: false);
        Assert.Contains("Owner: &lt;Zoë &amp; \"Bo\" 7&gt; 😀", html);
    }

    [Fact]
    public async Task CompiledComponentsUseTemplates()
    {
        HyperConfig.CompiledTemplates = true;
        await Render(h => new SmallPage(10).ExecuteAsync(h), datastar: false);
        Assert.True(TemplateEngine.CachedTemplates > 0);
    }

    private static async Task<string> Render(Func<HttpContext, Task> op, bool datastar)
    {
        var http = new DefaultHttpContext();
        http.SetEndpoint(WithShell);
        http.Request.Method = datastar ? "POST" : "GET";
        http.Request.Path = "/test";
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        var body = new MemoryStream();
        http.Response.Body = body;
        await op(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }
}
