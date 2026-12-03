using Skirmish.Game;
using Skirmish.Ui;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<World>();
builder.Services.AddSingleton<Forecasts>();
builder.Services.AddHostedService<Ticker>();

var app = builder.Build();

HyperConfig.Theme = Look.Theme;
HyperConfig.AddJsonTypes(SkirmishJson.Default);
HyperConfig.AddCss(Look.Css);
foreach (var a in World.Alliances)
    HyperConfig.AddCss($".pick-{a.Tag.ToLowerInvariant()}.selected{{background:color-mix(in srgb,{a.Colour} 25%,transparent);border-color:{a.Colour}}}");
HyperConfig.VerifyTemplates = app.Environment.IsDevelopment();

var datastar = Path.Combine(app.Environment.ContentRootPath, "..", "Demo", "wwwroot", "datastar.js");
if (File.Exists(datastar))
{
    app.MapGet("/datastar.js", () => Results.File(Path.GetFullPath(datastar), "text/javascript"));
    HyperConfig.DatastarUrl = "/datastar.js";
}

// The app's Datastar plugins. The page shell maps 'datastar' to the page's copy of Datastar, so map.js can import from it.
app.UseStaticFiles();
app.MapHyperAssets();
HyperConfig.AddModule("/map.js");

var world = app.Services.GetRequiredService<World>();
MapView.Prepare(world.Terrain);

app.MapGet("/", (World w) => new JoinPage(w.Players.Count(), w.Snapshot.Towns.Length));

app.MapPost("/join", (Signals signals, World w) =>
{
    var name = signals.Get(JoinPage.TownName)?.Trim();
    if (string.IsNullOrEmpty(name)) name = "Nameless";
    if (name.Length > 24) name = name[..24];
    var alliance = World.Alliances.FirstOrDefault(a => a.Tag == signals.Get(JoinPage.AllianceTag)) ?? World.Alliances[0];
    var player = w.Join(name, alliance);
    return Patch.Keys(new JoinPage(0, 0), []).Script($"location.href = '/play/{player.Token}'");
});

// Every route below belongs to one player, by the token in the URL. A real game would use a sign-in instead.
var play = app.MapGroup("/play/{token}");

play.MapGet("", (string token, World w, Forecasts f) =>
    w.Find(token) is { } player ? new GamePage(w.Snapshot, player, f) : Results.Redirect("/"));

// One stream per tab. It renders the page again after each change and sends only the parts that changed.
play.MapGet("/live", (string token, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    return Patch.Stream(async (stream, ct) =>
    {
        w.Connected(player, +1);
        try
        {
            await foreach (var changes in w.Changes.Watch(ct))
            {
                var snapshot = w.Snapshot;
                var page = new GamePage(snapshot, player, f);
                // One render for each tick. The towns are a keyed list, and the changes name the towns whose views
                // changed, so a battle sends the two towns that fought and a new player's town is inserted.
                var sent = await stream.Update(page, changes, GamePage.LiveKeys, new LiveList("map-towns", GamePage.TownKeys(snapshot)));
                if (sent > 0)
                    await stream.Signals(new Meter
                    {
                        Patches = stream.Stats.Patches,
                        Kb = stream.Stats.Bytes / 1024.0,
                        Ms = stream.Stats.LastRender.TotalMilliseconds,
                    });
                // At most ten renders a second for each tab. Changes in between collapse into the next render.
                await Task.Delay(100, ct);
            }
        }
        finally
        {
            w.Connected(player, -1);
        }
    });
});

play.MapPost("/select/{id}", (string token, string id, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    player.Selection = int.TryParse(id, out var townId) && w.Snapshot.Town(townId) is not null
        ? new Selection.Town(townId)
        : new Selection.None();
    return Patch.Keys(new GamePage(w.Snapshot, player, f), "side-panel", "map-selection");
});

play.MapPost("/report/{id:int}", (string token, int id, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    player.Selection = new Selection.Report(id);
    return Patch.Keys(new GamePage(w.Snapshot, player, f), "side-panel", "map-selection");
});

play.MapPost("/attack/{target:int}/{percent:int}", (string token, int target, int percent, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    w.Send(player, target, percent);
    // The live stream shows the march. This response shows the panel with the new number of free slots at once.
    return Patch.Keys(new GamePage(w.Snapshot, player, f), "side-panel", "marches", "map-marches", "topbar", $"town-{player.TownId}");
});

// The town's profile in the Observatory's Castle profile format.
app.MapGet("/players/{id:int}/profile", (int id, World w) =>
    w.Snapshot.Town(id) is { } town
        ? Results.Text(ProfileJson.Write(town, World.Kingdom, DateTimeOffset.UtcNow), "application/json")
        : Results.NotFound());

app.Run();
