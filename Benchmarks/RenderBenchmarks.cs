using System.Text;
using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Benchmarks;

/// <summary>
/// Renders whole pages inside the benchmark layout, the way an HTTP GET does. The output goes to a reused
/// in-memory stream, so the numbers cover rendering and UTF-8 encoding but not the network.
/// </summary>
[MemoryDiagnoser]
public class PageBenchmarks
{
    [Params("small 10", "table 100", "table 1000", "deep 50", "deep 200")]
    public string Scenario { get; set; } = "";

    [Params(true, false)]
    public bool Templates { get; set; }

    private Page page = null!;

    [GlobalSetup]
    public void Setup()
    {
        Contexts.Use(Templates);
        page = Pages.Parse(Scenario);
    }

    [Benchmark]
    public Task RenderPage() => page.ExecuteAsync(Contexts.New(datastar: false));
}

/// <summary>Renders a Datastar patch of one keyed element, which re-renders the page and sends only that element.</summary>
[MemoryDiagnoser]
public class PatchBenchmarks
{
    [Params("small 10", "table 1000")]
    public string Scenario { get; set; } = "";

    [Params(true, false)]
    public bool Templates { get; set; }

    private Patch patch = null!;

    [GlobalSetup]
    public void Setup()
    {
        Contexts.Use(Templates);
        patch = Pages.Parse(Scenario) switch
        {
            SmallPage p => Patch.PageElements(p, "todo-5"),
            TablePage p => Patch.PageElements(p, $"row-{p.Rows / 2}"),
            var p => throw new ArgumentException($"No patch key for {p}"),
        };
    }

    [Benchmark]
    public Task RenderPatch() => patch.ExecuteAsync(Contexts.New(datastar: true));
}

internal static class Pages
{
    public static Page Parse(string scenario) => scenario.Split(' ') switch
    {
        ["small", var n] => new SmallPage(int.Parse(n)),
        ["table", var n] => new TablePage(int.Parse(n)),
        ["deep", var n] => new DeepPage(int.Parse(n)),
        _ => throw new ArgumentException($"Unknown scenario {scenario}"),
    };
}

internal static class Contexts
{
    private static readonly Endpoint WithShell = new(
        null, new EndpointMetadataCollection(new LayoutMetadata(Scenarios.Layout)), "bench");

    private static readonly MemoryStream Sink = new();

    private static IServiceProvider services = new ServiceCollection().AddHyper().BuildServiceProvider();

    /// <summary>Renders the next contexts with compiled templates on or off.</summary>
    public static void Use(bool templates) =>
        services = new ServiceCollection().AddHyper(o => o.CompiledTemplates = templates).BuildServiceProvider();

    public static HttpContext New(bool datastar)
    {
        Sink.SetLength(0);
        var http = new DefaultHttpContext { RequestServices = services };
        http.SetEndpoint(WithShell);
        http.Request.Method = datastar ? "POST" : "GET";
        http.Request.Path = "/bench";
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = Sink;
        return http;
    }

    public static string LastOutput => Encoding.UTF8.GetString(Sink.ToArray());
}
