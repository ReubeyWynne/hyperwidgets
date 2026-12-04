using Skirmish.Game;
using Skirmish.Ui;

var builder = WebApplication.CreateBuilder(args);

// HTTPS lets browsers use HTTP/2, which carries every tab's live stream over one connection.
// Without --urls, the app listens on https://localhost:5090 with the .NET development certificate.
builder.UseHttp2(httpsPort: 5090);

builder.Services.AddSingleton<World>();
builder.Services.AddSingleton<Forecasts>();
builder.Services.AddHostedService<Ticker>();

var datastar = Path.Combine(builder.Environment.ContentRootPath, "..", "Demo", "wwwroot", "datastar.js");
builder.Services.AddHyper(options =>
{
    options.UseHyperUI(Look.Theme);
    options.AddJsonTypes(SkirmishJson.Default);
    options.AddCss(Look.Css);
    options.AddCss(Look.MapSize);
    foreach (var a in World.Alliances)
        options.AddCss($".pick-{a.Tag.ToLowerInvariant()}.selected{{background:color-mix(in srgb,{a.Colour} 25%,transparent);border-color:{a.Colour}}}");
    options.VerifyTemplates = builder.Environment.IsDevelopment();
    if (File.Exists(datastar)) options.DatastarUrl = "/datastar.js";
    // The app's Datastar plugins. The page shell maps 'datastar' to the page's copy of Datastar, so map.js can import from it.
    options.AddModule("/map.js");
});

var app = builder.Build();

if (File.Exists(datastar))
    app.MapGet("/datastar.js", () => Results.File(Path.GetFullPath(datastar), "text/javascript"));

// A strict script policy: only script tags with this response's nonce run.
app.UseScriptNonces();

app.UseStaticFiles();
app.MapHyperAssets();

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

// One stream per tab. Each change renders the page once and sends only the parts that changed.
play.MapGet("/live", (string token, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    return Patch.Live(w.Changes, () => new GamePage(w.Snapshot, player, f))
        .AtMostEvery(TimeSpan.FromMilliseconds(100))
        .While(() => w.Connect(player))
        .OnSent(stream => stream.Signals(Meter.Of(stream.Stats)));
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
