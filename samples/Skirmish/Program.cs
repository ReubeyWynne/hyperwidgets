using Hyper.Generated;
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
    options.AddAssets(typeof(Look), "Look.css");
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
app.UseHyperCsrf();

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

app.MapRoutes();

app.Run();

static byte[] Compress(string text)
{
    using var output = new MemoryStream();
    using (var brotli = new System.IO.Compression.BrotliStream(output, System.IO.Compression.CompressionLevel.SmallestSize))
        brotli.Write(System.Text.Encoding.UTF8.GetBytes(text));
    return output.ToArray();
}
