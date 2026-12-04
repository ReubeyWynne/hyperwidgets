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
// The ground drawing never changes while the server runs, and its address carries a version, so browsers keep it.
// It is compressed once at start-up, because the drawing is large and every browser asks for it.
var terrainBrotli = Compress(MapView.TerrainSvg);
app.MapGet("/terrain.svg", (HttpContext http) =>
{
    http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    http.Response.Headers.Vary = "Accept-Encoding";
    if (!http.Request.Headers.AcceptEncoding.ToString().Contains("br"))
        return Results.Text(MapView.TerrainSvg, "image/svg+xml");
    http.Response.Headers.ContentEncoding = "br";
    return Results.Bytes(terrainBrotli, "image/svg+xml");
});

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

// War plans. Each handler checks the rule again, whatever the page showed, and answers with the panels that changed.

IResult PlanPatch(World w, Player player, Forecasts f) =>
    Patch.Keys(new GamePage(w.Snapshot, player, f), "side-panel", "plans", "plan-board-list", "marches", "map-marches", "topbar", $"town-{player.TownId}");

play.MapPost("/plan/{id:int}", (string token, int id, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    player.Selection = new Selection.Plan(id);
    return Patch.Keys(new GamePage(w.Snapshot, player, f), "side-panel", "map-selection");
});

play.MapPost("/plans/propose/{target:int}", (string token, int target, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    if (w.Propose(player, target, out var id) == World.PlanResult.Done) player.Selection = new Selection.Plan(id);
    return PlanPatch(w, player, f);
});

play.MapPost("/plans/{id:int}/pledge/{percent:int}", (string token, int id, int percent, World w, Forecasts f) =>
    w.Find(token) is { } player ? Act(player, w.Pledge(player, id, percent), w, f) : Results.NoContent());
play.MapPost("/plans/{id:int}/withdraw", (string token, int id, World w, Forecasts f) =>
    w.Find(token) is { } player ? Act(player, w.Withdraw(player, id), w, f) : Results.NoContent());
play.MapPost("/plans/{id:int}/schedule/{seconds:int}", (string token, int id, int seconds, World w, Forecasts f) =>
    w.Find(token) is { } player ? Act(player, w.Schedule(player, id, seconds), w, f) : Results.NoContent());
play.MapPost("/plans/{id:int}/launch", (string token, int id, World w, Forecasts f) =>
    w.Find(token) is { } player ? Act(player, w.LaunchPlan(player, id), w, f) : Results.NoContent());
play.MapPost("/plans/{id:int}/cancel", (string token, int id, World w, Forecasts f) =>
    w.Find(token) is { } player ? Act(player, w.Cancel(player, id), w, f) : Results.NoContent());

// A refused action still answers with the current panels, so the page shows why the control is disabled now.
IResult Act(Player player, World.PlanResult _, World w, Forecasts f) => PlanPatch(w, player, f);

app.Run();

static byte[] Compress(string text)
{
    using var output = new MemoryStream();
    using (var brotli = new System.IO.Compression.BrotliStream(output, System.IO.Compression.CompressionLevel.SmallestSize))
        brotli.Write(System.Text.Encoding.UTF8.GetBytes(text));
    return output.ToArray();
}
