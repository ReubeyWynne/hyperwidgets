using System.Text;
using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Http;

namespace Benchmarks;

/// <summary>
/// Splits the cost of serving the small page into its phases: building and rendering the tree, encoding the
/// output, and the whole request. Copying the finished bytes is the floor that rendering can't go below.
/// </summary>
[MemoryDiagnoser]
public class PhaseBenchmarks
{
    private static readonly Endpoint WithShell = new(
        null, new EndpointMetadataCollection(new LayoutMetadata(Scenarios.Layout)), "phases");

    private readonly SmallPage page = new(10);
    private StringBuilder html = null!;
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
        html = PageRenderer.Render(PageRenderer.Compose(page, NewContext()), NewContext()).Out;
        bytes = Encoding.UTF8.GetBytes(html.ToString());
    }

    [Benchmark(Description = "compose and render to a StringBuilder")]
    public object ComposeAndRender() => PageRenderer.Render(PageRenderer.Compose(page, NewContext()), NewContext());

    [Benchmark(Description = "encode the StringBuilder to the UTF-8 pipe")]
    public async Task Encode()
    {
        var w = new Utf8Writer(NewContext().Response.BodyWriter);
        foreach (var chunk in html.GetChunks()) w.Write(chunk.Span);
        await w.FlushAsync();
    }

    [Benchmark(Baseline = true, Description = "whole page")]
    public Task WholePage() => page.ExecuteAsync(NewContext());

    [Benchmark(Description = "copy the same bytes to the pipe (floor)")]
    public async Task CopyBytes() => await NewContext().Response.BodyWriter.WriteAsync(bytes);
}
