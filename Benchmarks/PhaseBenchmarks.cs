using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Http;

namespace Benchmarks;

/// <summary>
/// Splits the cost of serving the small page into its phases: building and rendering the tree to UTF-8, and the
/// whole request. Copying the finished bytes to the response is the floor that rendering can't go below.
/// </summary>
[MemoryDiagnoser]
public class PhaseBenchmarks
{
    private static readonly Endpoint WithShell = new(
        null, new EndpointMetadataCollection(new LayoutMetadata(Scenarios.Layout)), "phases");

    private readonly SmallPage page = new(10);
    private byte[] bytes = null!;

    private static HttpContext NewContext()
    {
        var http = new DefaultHttpContext();
        http.SetEndpoint(WithShell);
        http.Request.Path = "/small";
        http.Response.Body = Stream.Null;
        return http;
    }

    [GlobalSetup]
    public void Setup()
    {
        var output = PageRenderer.Render(PageRenderer.Compose(page, NewContext()), NewContext()).Out;
        bytes = output.Written.ToArray();
        output.Dispose();
    }

    [Benchmark(Description = "compose and render to UTF-8")]
    public void ComposeAndRender() => PageRenderer.Render(PageRenderer.Compose(page, NewContext()), NewContext()).Out.Dispose();

    [Benchmark(Baseline = true, Description = "whole page")]
    public Task WholePage() => page.ExecuteAsync(NewContext());

    [Benchmark(Description = "copy the same bytes to the response (floor)")]
    public async Task CopyBytes() => await NewContext().Response.BodyWriter.WriteAsync(bytes);
}
