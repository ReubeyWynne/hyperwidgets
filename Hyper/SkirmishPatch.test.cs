using Hyper.Testing;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Hyper.UI;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Skirmish.Game;
using Skirmish.Ui;

namespace Hyper.Tests;

/// <summary>
/// Skirmish's page stays correct under explicit patches. A test page starts from a full render, then takes only the
/// patches that <see cref="GameView"/> chooses for each change, as a browser would. After every step, its HTML and
/// signals must equal a fresh render of the page at the same moment. Each step must also stay within a byte budget.
/// </summary>
public sealed class SkirmishPatchTests
{
    private readonly IServiceProvider services = new ServiceCollection().AddHyper(options =>
    {
        options.UseHyperUI(Look.Theme);
        options.AddJsonTypes(SkirmishJson.Default);
    }).BuildServiceProvider();

    private readonly World world = new();
    private readonly Forecasts forecasts = new();
    private readonly Player alice;
    private readonly Player bob;

    public SkirmishPatchTests()
    {
        MapView.Prepare(world.Terrain);
        alice = world.Join("Alice Keep", World.Alliances[0]);
        bob = world.Join("Bob Hold", World.Alliances[1]);
    }

    private HttpContext Context(Stream body)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Path = $"/play/{alice.Token}/live";
        http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = body;
        return http;
    }

    private async Task<string> WholeApp()
    {
        var page = new GamePage(world.Snapshot, alice, forecasts);
        var fragments = await PageRenderer.FragmentsAsync(page, Context(new MemoryStream()), ["app"]);
        return Encoding.UTF8.GetString(fragments[0].Html);
    }

    private async Task<string> Sse(Patch patch)
    {
        var body = new MemoryStream();
        await patch.ExecuteAsync(Context(body));
        return Encoding.UTF8.GetString(body.ToArray());
    }

    /// <summary>A browser tab: the page that it loaded, and the revision that it has caught up to.</summary>
    private sealed class Tab(TestDom dom, long revision)
    {
        public TestDom Dom { get; } = dom;
        public long Revision { get; set; } = revision;
    }

    private async Task<Tab> Open()
    {
        var dom = new TestDom(await WholeApp());
        foreach (var group in new[] { Troops.Group, OwnStats.Group }) dom.Signals[group] = SignalsOf(dom, group);
        return new Tab(dom, world.Snapshot.Revision);
    }

    private static JsonNode SignalsOf(TestDom dom, string group)
    {
        var name = $"data-signals:{group.Replace("_", "-")}";
        var element = Walk(dom.Root).First(e => e.Attrs.Any(a => a.Name == name || a.Name == "data-signals:" + group));
        var value = element.Attrs.First(a => a.Name == name || a.Name == "data-signals:" + group).Value!;
        return JsonNode.Parse(WebUtility.HtmlDecode(value))!;
    }

    private static IEnumerable<TestDom.Element> Walk(TestDom.Element e)
    {
        yield return e;
        foreach (var child in e.Children.OfType<TestDom.Element>())
            foreach (var d in Walk(child)) yield return d;
    }

    /// <summary>Sends the tab what changed since it last caught up. Returns the bytes of the SSE response.</summary>
    private async Task<int> CatchUp(Tab tab)
    {
        var change = world.Between(tab.Revision, world.Snapshot);
        var patch = GameView.For(change, alice, forecasts) ?? throw new InvalidOperationException("The world forgot the change.");
        tab.Revision = change.After.Revision;
        var sse = await Sse(patch);
        tab.Dom.Apply(sse);
        return Encoding.UTF8.GetByteCount(sse);
    }

    /// <summary>The tab must show what a fresh page shows now: the same HTML, and the same values in its signals.</summary>
    private async Task AssertSameAsFreshPage(Tab tab)
    {
        var fresh = new TestDom(await WholeApp());
        // The start-up code holds the revision and the clock of the moment the page loaded, and the signals attributes
        // only seed the store, which the signals patches then keep up to date.
        static bool Skip(string name) => name.StartsWith("data-init") || name.StartsWith("data-signals:-home") || name.StartsWith("data-signals:-own")
            || name.StartsWith("data-signals:_home") || name.StartsWith("data-signals:_own");
        Assert.Equal(fresh.Html(Skip), tab.Dom.Html(Skip));
        foreach (var group in new[] { Troops.Group, OwnStats.Group })
            Assert.Equal(SignalsOf(fresh, group).ToJsonString(), tab.Dom.Signals[group]!.ToJsonString());
    }

    private void Attack(Player from, Player to, int percent) =>
        Assert.Equal(World.SendResult.Sent, world.Send(from, to.TownId, percent));

    [Fact]
    public async Task ThePagePatchedAfterEveryChangeEqualsAFreshPage()
    {
        var tab = await Open();
        var target = world.Snapshot.Towns.First(t => t.IsBot && t.Alliance != World.Alliances[0]).Id;
        Action[] steps =
        [
            () => Attack(bob, alice, 30),
            () => Attack(alice, bob, 20),
            () => { for (var i = 0; i < 8; i++) world.Tick(bots: true, training: true); },
            () => world.Propose(alice, target, out _),
            () => world.Join("Carol Fort", World.Alliances[0]),
            () => { for (var i = 0; i < 8; i++) world.Tick(bots: true, training: false); },
        ];
        foreach (var step in steps)
        {
            step();
            await CatchUp(tab);
            await AssertSameAsFreshPage(tab);
        }
    }

    [Fact]
    public async Task SelectingSendsThePanelAndTheSelectionAndKeepsThePageCorrect()
    {
        var tab = await Open();
        alice.Selection = new Selection.Town(bob.TownId);
        tab.Dom.Apply(await Sse(GameView.Selection(world.Snapshot, alice, forecasts)));
        await AssertSameAsFreshPage(tab);

        // While the town is selected, a change to it or to Alice's town sends the panel again.
        Attack(bob, alice, 30);
        await CatchUp(tab);
        await AssertSameAsFreshPage(tab);
    }

    [Fact]
    public async Task AnAttackSendsTheMarchItsRingAndTheRowForTheDefender()
    {
        // Alice's own march fills her lists first, so that Bob's march adds to lists that aren't empty.
        Attack(alice, bob, 10);
        var tab = await Open();
        Attack(bob, alice, 30);
        var change = world.Between(tab.Revision, world.Snapshot);
        var sse = await Sse(GameView.For(change, alice, forecasts)!);
        var march = world.Snapshot.Marches.Single(m => m.OwnerId == bob.TownId);

        // The march on the map, the ring on Alice's town, the row in her list of marches, and Bob's marker, whose keep
        // shrinks with the troops that left. The troops at home go as signals.
        var ids = System.Text.RegularExpressions.Regex.Matches(sse, "data: elements <[a-z]+ id=\"([^\"]+)\"").Select(m => m.Groups[1].Value);
        Assert.Equal(new[] { $"march-{march.Id}", $"threat-{alice.TownId}", $"march-row-{march.Id}" }.Order(), ids.Where(i => !i.StartsWith("town-")).Order());
        Assert.Contains("datastar-patch-signals", sse);
        Assert.InRange(Encoding.UTF8.GetByteCount(sse), 1, 4 * 1024);
    }

    [Fact]
    public async Task TrainingSendsTheNewTroopCountsAsSignalsAndAFewMarkers()
    {
        var tab = await Open();
        for (var i = 0; i < 3; i++) world.Tick(bots: false, training: true);
        var change = world.Between(tab.Revision, world.Snapshot);
        var sse = await Sse(GameView.For(change, alice, forecasts)!);
        // A count can cross a step of the map's keep size, but no list row or panel changes with the counts.
        var ids = System.Text.RegularExpressions.Regex.Matches(sse, "data: elements <[a-z]+ id=\"([^\"]+)\"").Select(m => m.Groups[1].Value);
        Assert.All(ids, id => Assert.StartsWith("town-", id));
        Assert.InRange(Encoding.UTF8.GetByteCount(sse), 0, 2 * 1024);
    }

    [Fact]
    public async Task AChangeThatTouchesNothingSendsNothing()
    {
        var tab = await Open();
        var change = world.Between(tab.Revision, world.Snapshot);
        Assert.True(GameView.For(change, alice, forecasts)!.IsEmpty);
    }

    [Fact]
    public async Task AForgottenRevisionAsksForTheWholePage()
    {
        var change = world.Between(-5, world.Snapshot);
        Assert.Null(GameView.For(change, alice, forecasts));
        await Task.CompletedTask;
    }
}
