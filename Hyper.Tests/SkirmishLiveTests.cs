using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Hyper.UI;
using Microsoft.Extensions.DependencyInjection;
using Skirmish.Game;
using Skirmish.Ui;

namespace Hyper.Tests;

/// <summary>
/// Skirmish's live stream sends the smallest patch for each change: after the first update it never renders the whole
/// page, every part that it renders alone matches the same element in a whole page, and a change sends only the rows
/// and signals that it touched, within a byte budget.
/// </summary>
public sealed class SkirmishLiveTests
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

    public SkirmishLiveTests()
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

    private GamePage Page() => new(world.Snapshot, alice, forecasts);

    /// <summary>One update of the stream: what it sent, and the page that it rendered.</summary>
    private sealed record Step(List<Patch> Patches, int Bytes, Dictionary<string, string> WholePage);

    /// <summary>One SSE event: an element patch with its id and HTML, a removal, or a signals patch.</summary>
    private sealed record Patch(string Kind, string? Id, string? Html, string Raw);

    /// <summary>Runs the actions in order, with one stream update after each, and returns what each update sent.</summary>
    private async Task<(List<Step> Steps, PatchStreamStats Stats)> Run(params Action[] actions)
    {
        var body = new MemoryStream();
        var steps = new List<Step>();
        PatchStreamStats? stats = null;
        await Hyper.Patch.Stream(async (stream, ct) =>
        {
            stats = stream.Stats;
            foreach (var action in actions)
            {
                action();
                var page = Page();
                var start = body.Length;
                await stream.Update(page, Changes.All, page.Live!);
                var sse = Encoding.UTF8.GetString(body.ToArray()[(int)start..]);
                var patches = Parse(sse);
                // The same elements from a render of the whole page, before the next action changes the player's selection.
                var whole = new Dictionary<string, string>();
                foreach (var id in patches.Where(p => p.Kind == "element").Select(p => p.Id!).Distinct())
                    whole[id] = await WholePageHtml(page, id);
                steps.Add(new Step(patches, Encoding.UTF8.GetByteCount(sse), whole));
            }
        }).ExecuteAsync(Context(body));
        return (steps, stats!);
    }

    private static List<Patch> Parse(string sse) =>
    [
        .. sse.Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Select(e =>
        {
            var lines = e.Split('\n');
            var data = lines.Where(l => l.StartsWith("data: ")).Select(l => l["data: ".Length..]).ToList();
            if (lines[0] == "event: datastar-patch-signals") return new Patch("signals", null, null, e);
            var html = data.FirstOrDefault(d => d.StartsWith("elements "))?["elements ".Length..];
            if (html is null) return new Patch("remove", data.First(d => d.StartsWith("selector "))["selector #".Length..], null, e);
            return new Patch("element", Regex.Match(html, "id=\"([^\"]+)\"").Groups[1].Value, html, e);
        }),
    ];

    private async Task<string> WholePageHtml(GamePage page, string key)
    {
        var body = new MemoryStream();
        var fragments = await PageRenderer.FragmentsAsync(page, Context(body), [key]);
        return Encoding.UTF8.GetString(fragments[0].Html);
    }

    private void Attack(Player from, Player to, int percent) =>
        Assert.Equal(World.SendResult.Sent, world.Send(from, world.Snapshot.Towns.First(t => t.Id == to.TownId).Id, percent));

    [Fact]
    public async Task EveryPartThatRendersAloneMatchesTheWholePage()
    {
        var target = world.Snapshot.Towns.First(t => t.IsBot).Id;
        var (steps, stats) = await Run(
            () => { },
            () => Attack(bob, alice, 30),
            () => alice.Selection = new Selection.Town(bob.TownId),
            () => { for (var i = 0; i < 8; i++) world.Tick(bots: true, training: true); },
            () => world.Propose(alice, target, out _),
            () => alice.Selection = new Selection.None());

        Assert.Equal(1, stats.PageRenders);
        var compared = 0;
        foreach (var step in steps.Skip(1))
            foreach (var patch in step.Patches.Where(p => p.Kind == "element"))
            {
                Assert.Equal(step.WholePage[patch.Id!], patch.Html);
                compared++;
            }
        Assert.True(compared >= 10, $"Only {compared} patches were compared.");
    }

    [Fact]
    public async Task AnAttackSendsTheMarchItsRingAndTheRowForTheDefender()
    {
        var (steps, stats) = await Run(() => { }, () => Attack(bob, alice, 30));
        var march = world.Snapshot.Marches.Single();
        var sent = steps[1].Patches;

        Assert.Equal(1, stats.PageRenders);
        // The march on the map, the ring on Alice's town, the row in her list of marches, and Bob's marker, whose keep
        // shrinks with the troops that left. Alice's numbers and the troops at home go as signals.
        Assert.Equal(
            new[] { $"march-{march.Id}", $"threat-{alice.TownId}", $"march-row-{march.Id}", $"town-{bob.TownId}" }.Order(),
            sent.Where(p => p.Kind == "element").Select(p => p.Id!).Order());
        Assert.Single(sent, p => p.Kind == "signals");
        Assert.Contains($"\"t{bob.TownId}\":", sent.Single(p => p.Kind == "signals").Raw);
        Assert.InRange(steps[1].Bytes, 1, 4 * 1024);
    }

    [Fact]
    public async Task TrainingSendsTheNewTroopCountsAsSignalsAlone()
    {
        Attack(bob, alice, 30);
        var (steps, _) = await Run(() => { }, () =>
        {
            // Bring Bob's army home, then let training refill the towns that lost troops in battle.
            for (var i = 0; i < 3; i++) world.Tick(bots: false, training: true);
        });

        // A count can cross a step of the map's keep size, but no list row or panel changes with the counts.
        Assert.All(steps[1].Patches.Where(p => p.Kind != "signals"), p => Assert.StartsWith("town-", p.Id));
        Assert.InRange(steps[1].Bytes, 0, 2 * 1024);
    }

    [Fact]
    public async Task AQuietUpdateSendsNothing()
    {
        var (steps, stats) = await Run(() => { }, () => { }, () => { });
        Assert.Empty(steps[1].Patches);
        Assert.Empty(steps[2].Patches);
        Assert.Equal(1, stats.PageRenders);
    }
}
