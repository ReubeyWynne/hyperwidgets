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
    return Patch.Script($"location.href = '/play/{player.Token}'");
});

// Every route below belongs to one player, by the token in the URL. A real game would use a sign-in instead.
var play = app.MapGroup("/play/{token}");

play.MapGet("", (string token, World w, Forecasts f) =>
    w.Find(token) is { } player ? new GamePage(w.Snapshot, player, f) : Results.Redirect("/"));

// One stream per tab. It starts from the revision that the page showed, or from the last one that the browser received
// before it reconnected, and turns each change of the world into this player's patches. It keeps no copy of the page.
play.MapGet("/live", (string token, long? since, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    return Patch.Stream(request => Live(request, w, player, f, since));
});

static async IAsyncEnumerable<Patch> Live(StreamRequest request, World w, Player player, Forecasts f, long? since)
{
    using var online = w.Connect(player);
    var from = long.TryParse(request.LastEventId, out var last) ? last : since ?? 0;
    await foreach (var change in w.Watch(from, TimeSpan.FromMilliseconds(100), request.Aborted))
    {
        var id = change.After.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture);
        yield return (GameView.For(change, player, f) ?? Patch.PageElements(new GamePage(change.After, player, f), "app")).WithId(id);
        // The pump has written the patch by the time that the sequence resumes, so the stats include it.
        yield return Patch.Signals(Meter.Of(request.Stats));
    }
}

play.MapPost("/select/{id}", (string token, string id, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    player.Selection = int.TryParse(id, out var townId) && w.Snapshot.Town(townId) is not null
        ? new Selection.Town(townId)
        : new Selection.None();
    return GameView.Selection(w.Snapshot, player, f);
});

play.MapPost("/report/{id:int}", (string token, int id, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    player.Selection = new Selection.Report(id);
    return GameView.Selection(w.Snapshot, player, f);
});

play.MapPost("/attack/{target:int}/{percent:int}", (string token, int target, int percent, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    w.Send(player, target, percent);
    // The live stream shows the march. This response shows the panel with the new number of free slots at once.
    return Patch.Widgets(GamePage.SidePanelBox(w.Snapshot, player, f));
});

// War plans. Each handler checks the rule again, whatever the page showed, and answers with the player's own panel.
// The live stream sends what the plan changed for everyone, this player included.

IResult PlanPatch(World w, Player player, Forecasts f) => GameView.Selection(w.Snapshot, player, f);

play.MapPost("/plan/{id:int}", (string token, int id, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    player.Selection = new Selection.Plan(id);
    return GameView.Selection(w.Snapshot, player, f);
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
