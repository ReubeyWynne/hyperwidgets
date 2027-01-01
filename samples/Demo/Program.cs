using SampleMarketing;
using Hyper.Generated;
using Microsoft.AspNetCore.Authentication.Cookies;
using Demo;
using Demo.Layouts;
using Demo.Pages;

var builder = WebApplication.CreateBuilder(args);
var stylingProof = Environment.GetEnvironmentVariable("HYPER_STYLE_PROOF");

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
    var theme = SiteLayoutTokens.WithDefaults(Ui.AppTheme);
    if (stylingProof is "boxed" or "ruled")
    {
        theme = theme.Include(StylingProofPage.Charts);
        theme = stylingProof == "ruled" ? theme.UseRuledCards() : theme.UseBoxedCards();
        options.AddThemeValues(StylingProofPage.Vault).AddThemeValues(StylingProofPage.Compact);
    }
    options.UseHyperUI(theme).UseVirtualColumns().UseCommandPalette().UseToasts().UseTree().UseCombobox();
    options.AddTheme(Ui.Promo);
    options.AddAssets(typeof(AboutPage), "About.css");
    options.AddAssets(typeof(Marketing), "Marketing.css");
    options.AddAssets(typeof(Portfolio), "Portfolio.css");
    options.AddAssets(typeof(LayoutLabPage), "LayoutLab.css");
    options.AddAssets(typeof(WorkspaceShellPage), "WorkspaceShell.css");

    // Renders every templated component the normal way too, and throws if the outputs differ.
    options.VerifyTemplates = builder.Environment.IsDevelopment() || Environment.GetEnvironmentVariable("HYPER_VERIFY") == "1";

    // HYPER_CSRF=token turns on antiforgery tokens, which the browser script sends on every write.
    if (Environment.GetEnvironmentVariable("HYPER_CSRF") == "token") options.Csrf = CsrfMode.Token;

    // Serve a local copy of Datastar if there is one in wwwroot, otherwise use the CDN.
    if (localDatastar) options.DatastarUrl = "/datastar.js";
});

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(options => options.Cookie.Path = "/write-race");
    builder.Services.AddAuthorization();
    builder.Services.AddSingleton<WriteRaceStore>();
}

var app = builder.Build();

// A strict script policy: only the script tags that carry this response's nonce run, and no inline script does.
app.UseScriptNonces();
// The sign-in page sends no script, so it needs no script policy beyond refusing all of it.
app.Use((http, next) =>
{
    if (http.Request.Path == "/login")
        http.Response.OnStarting(() =>
        {
            http.Response.Headers.ContentSecurityPolicy = "script-src 'none'; object-src 'none'; base-uri 'none'";
            return Task.CompletedTask;
        });
    return next(http);
});
app.UseHyperCsrf();

app.UseStaticFiles();

// Serve versioned, cacheable styles.css and hyper.js instead of inlining them in every page head.
app.MapHyperAssets();
app.MapHyperCsrf();
app.MapGet("/healthz", () => Results.NoContent());
// Every endpoint in this group renders inside AppShell. Actions live in the same group as their page,
// so a patch re-renders the page inside the same layouts that the browser already shows.
var site = app.MapGroup("").WithLayout((body, _) => new SiteLayout(body));

// Every route record that has no group.
site.MapRoutes();
if (stylingProof is "boxed" or "ruled") site.MapRoutes("styling-proof");

// A nested group adds a second layout inside the first. It has no prefix, because the settings routes
// carry their full /settings/... templates.
var settings = site.MapGroup("").WithLayout((body, _) => new SettingsLayout(body));
settings.MapRoutes("settings");

// The sign-in routes have no layout, because every layout writes script.
app.MapRoutes("login");
app.MapRoutes("document-scroll");
app.MapRoutes("workspace-shell");

if (app.Environment.IsDevelopment())
{
    app.MapRoutes("navigation-fixture");
    app.MapRoutes("write-race-sign-in");
    app.MapGroup("").RequireAuthorization().MapRoutes("write-race");
}

var portfolio = app.MapGroup("").WithLayout((body, _) => Portfolio.Layout(body));
portfolio.MapRoutes("portfolio");

app.Run();
