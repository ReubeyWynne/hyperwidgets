using System.Text.Json;
using Hyper.Generated;
using Microsoft.Extensions.FileProviders;
using Site;
using Site.Docs;
using Site.Layouts;
using Site.Pages;

var builder = WebApplication.CreateBuilder(args);

builder.UseHttp2(httpsPort: 5085);

var publicOrigin = new SiteOrigin(new Uri(
    builder.Configuration["Site:PublicOrigin"] ?? "https://localhost:5085", UriKind.Absolute));

builder.Services.AddSingleton(new Site.Pages.RailNetwork(TimeProvider.System));
builder.Services.AddSingleton<TeamStore>();
builder.Services.AddSingleton<ReleaseArchive>();
builder.Services.AddSingleton<TicketDesk>();
builder.Services.AddSingleton<TodosDemoStore>();
builder.Services.AddSingleton<StreamJobs>();
builder.Services.AddSingleton(publicOrigin);

builder.Services.AddHyper(options =>
{
    options.UseHyperUI(AppTheme).UseInteractiveViewer();
    options.AddTheme(AppTheme.Named("drafting"));
    options.AddTheme(WarmScoped);
    options.AddTheme(MonoRuledScoped);
    options.AddTheme(SoftScoped);
    options.AddTheme(TerminalScoped);
    options.AddTheme(EditorialScoped);
    options.AddCss(SiteUi.Css);
    options.AddScript(SiteUi.Script);
    options.AddJsonTypes(SiteJson.Default);
    options.AddHeadElement("""<link rel="icon" href="/favicon.svg" type="image/svg+xml">""");
    options.AddHeadElement("""<link rel="icon" href="/icon.png" sizes="128x128" type="image/png">""");
    options.AddHeadElement("""<link rel="alternate" type="text/markdown" href="/llms.txt" title="hyperwidgets documentation for LLMs">""");

    var homeUrl = JsonSerializer.Serialize(publicOrigin.Url("/"), SiteJson.Default.String);
    var versionJson = JsonSerializer.Serialize(SiteUi.AppVersion, SiteJson.Default.String);
    options.AddHeadElement($$"""
        <script type="application/ld+json">
        {"@context":"https://schema.org","@type":"SoftwareSourceCode","name":"hyperwidgets","codeRepository":"https://github.com/ReubeyWynne/hyperwidgets","programmingLanguage":"C#","runtimePlatform":".NET 11","license":"https://opensource.org/license/mit","version":{{versionJson}},"url":{{homeUrl}}}
        </script>
        """);
    options.VerifyTemplates = builder.Environment.IsDevelopment() || Environment.GetEnvironmentVariable("HYPER_VERIFY") == "1";
});

var app = builder.Build();

app.UseScriptNonces();
app.UseHyperCsrf();

var staticProviders = new List<IFileProvider>();
if (!string.IsNullOrEmpty(app.Environment.WebRootPath) && Directory.Exists(app.Environment.WebRootPath))
    staticProviders.Add(app.Environment.WebRootFileProvider);
var outputWwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
if (Directory.Exists(outputWwwroot)
    && (string.IsNullOrEmpty(app.Environment.WebRootPath)
        || !string.Equals(Path.GetFullPath(outputWwwroot), Path.GetFullPath(app.Environment.WebRootPath), StringComparison.Ordinal)))
{
    staticProviders.Add(new PhysicalFileProvider(outputWwwroot));
}
if (staticProviders.Count == 1)
    app.UseStaticFiles(new StaticFileOptions { FileProvider = staticProviders[0] });
else if (staticProviders.Count > 1)
    app.UseStaticFiles(new StaticFileOptions { FileProvider = new CompositeFileProvider(staticProviders) });
else
    app.UseStaticFiles();

var localDatastar = new[]
{
    !string.IsNullOrEmpty(app.Environment.WebRootPath) ? Path.Combine(app.Environment.WebRootPath, "datastar.js") : null,
    Path.Combine(app.Environment.ContentRootPath, "wwwroot", "datastar.js"),
    Path.Combine(AppContext.BaseDirectory, "wwwroot", "datastar.js"),
}.FirstOrDefault(p => p is not null && File.Exists(p));

app.MapHyperAssets(datastarFile: localDatastar);
app.MapGet("/healthz", () => Results.NoContent());
app.MapSiteDiscoveryEndpoints();

app.UseWirePanes();
var site = app.MapGroup("").WithLayout((body, _) => new SiteShell(body));
site.MapRoutes();

app.Run();
