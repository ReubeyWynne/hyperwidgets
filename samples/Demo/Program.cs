using Hyper.Generated;
using Demo;
using Demo.Layouts;
using Demo.Pages;

var builder = WebApplication.CreateBuilder(args);

// HTTPS lets browsers use HTTP/2, which carries every tab's live stream over one connection.
// Without --urls, the app listens on https://localhost:5080 with the .NET development certificate.
builder.UseHttp2(httpsPort: 5080);

builder.Services.AddSingleton<TodoStore>();
builder.Services.AddSingleton<CounterStore>();
builder.Services.AddSingleton<ImportJobs>();
builder.Services.AddSingleton(new PortfolioOrigin(new Uri(
    builder.Configuration["Portfolio:PublicOrigin"] ?? "https://localhost:5080", UriKind.Absolute)));

// This host's Hyper settings. Every request reads them from the host's services.
var localDatastar = File.Exists(Path.Combine(builder.Environment.WebRootPath ?? "wwwroot", "datastar.js"));
builder.Services.AddHyper(options =>
{
    // The kit with the app's theme, and a scoped theme that one section of the About page uses.
    options.UseHyperUI(Ui.AppTheme);
    options.AddTheme(Ui.Promo);
    options.AddCss(Portfolio.Css);

    // Renders every templated component the normal way too, and throws if the outputs differ.
    options.VerifyTemplates = builder.Environment.IsDevelopment() || Environment.GetEnvironmentVariable("HYPER_VERIFY") == "1";

    // HYPER_CSRF=token turns on antiforgery tokens, which the browser script sends on every write.
    if (Environment.GetEnvironmentVariable("HYPER_CSRF") == "token") options.Csrf = CsrfMode.Token;

    // Serve a local copy of Datastar if there is one in wwwroot, otherwise use the CDN.
    if (localDatastar) options.DatastarUrl = "/datastar.js";
});

var app = builder.Build();

// A strict script policy: only the script tags that carry this response's nonce run, and no inline script does.
app.UseScriptNonces();
app.UseHyperCsrf();

app.UseStaticFiles();

// Serve versioned, cacheable styles.css and hyper.js instead of inlining them in every page head.
app.MapHyperAssets();
app.MapHyperCsrf();
app.MapGet("/healthz", () => Results.NoContent());
// Test switches for the lazy column page: how many items the source produced, and the next loads that fail.
app.MapGet("/lazy/stats", () => Results.Json(new { produced = LazyLab.Produced, requests = LazyLab.Requests.Order().ToArray() }));
app.MapPost("/lazy/reset", (int? fail) => { LazyLab.Reset(fail ?? 0); return Results.NoContent(); });
app.MapGet("/virtual/stats", () => Results.Json(new { rowsSent = VirtualLab.RowsSent, requests = VirtualLab.Requests.Count }));
app.MapPost("/virtual/reset", () => { VirtualLab.Reset(); return Results.NoContent(); });

// Every endpoint in this group renders inside AppShell. Actions live in the same group as their page,
// so a patch re-renders the page inside the same layouts that the browser already shows.
var site = app.MapGroup("").WithLayout((body, _) => new SiteLayout(body));

// Every route record that has no group.
site.MapRoutes();

// A nested group adds a second layout inside the first. It has no prefix, because the settings routes
// carry their full /settings/... templates.
var settings = site.MapGroup("").WithLayout((body, _) => new SettingsLayout(body));
settings.MapRoutes("settings");

var portfolio = app.MapGroup("").WithLayout((body, _) => Portfolio.Layout(body));
portfolio.MapRoutes("portfolio");

app.Run();
