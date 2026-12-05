using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Skirmish.Game;
using Skirmish.Ui;

namespace Benchmarks;

/// <summary>
/// Renders Skirmish's game page for one player: the whole page, as a first load does, and the panels that a live
/// update sends after a battle. The kingdom has 35 towns, so the page holds about 200 compiled components.
/// </summary>
[MemoryDiagnoser]
public class SkirmishBenchmarks
{
    [Params(true, false)]
    public bool Templates { get; set; }

    private IServiceProvider services = null!;
    private GamePage page = null!;
    private readonly MemoryStream sink = new();

    [GlobalSetup]
    public void Setup()
    {
        var world = new World();
        MapView.Prepare(world.Terrain);
        var player = world.Join("Bench Hold", World.Alliances[0]);
        services = new ServiceCollection().AddHyper(options =>
        {
            options.UseHyperUI(Look.Theme);
            options.AddJsonTypes(SkirmishJson.Default);
            options.CompiledTemplates = Templates;
        }).BuildServiceProvider();
        page = new GamePage(world.Snapshot, player, new Forecasts());
    }

    [Benchmark]
    public Task FullPage() => page.ExecuteAsync(Context(datastar: false));

    [Benchmark]
    public Task LivePanels() => Patch.PageElements(page, "topbar", "side-panel", "marches", "reports", "leaderboard", "plans").ExecuteAsync(Context(datastar: true));

    private HttpContext Context(bool datastar)
    {
        sink.SetLength(0);
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Method = datastar ? "POST" : "GET";
        http.Request.Path = "/play/bench";
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = sink;
        return http;
    }
}
