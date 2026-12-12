using Hyper.Generated;
using Site;
using Site.Layouts;

var builder = WebApplication.CreateBuilder(args);

builder.UseHttp2(httpsPort: 5085);

builder.Services.AddSingleton<PlaygroundStore>();
builder.Services.AddSingleton<TodosDemoStore>();
builder.Services.AddSingleton<StreamJobs>();
builder.Services.AddSingleton(new SiteOrigin(new Uri(
    builder.Configuration["Site:PublicOrigin"] ?? "https://localhost:5085", UriKind.Absolute)));

builder.Services.AddHyper(options =>
{
    options.UseHyperUI(AppTheme);
    options.AddTheme(WarmScoped);
    options.AddCss(SiteUi.Css);
    options.AddHeadElement("""<link rel="icon" href="/favicon.svg" type="image/svg+xml">""");
    options.AddHeadElement("""<link rel="icon" href="/icon.png" sizes="128x128" type="image/png">""");
    options.VerifyTemplates = builder.Environment.IsDevelopment() || Environment.GetEnvironmentVariable("HYPER_VERIFY") == "1";
});

var app = builder.Build();

app.UseScriptNonces();
app.UseHyperCsrf();
app.UseStaticFiles();

var localDatastar = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "datastar.js");
app.MapHyperAssets(datastarFile: File.Exists(localDatastar) ? localDatastar : null);
app.MapGet("/healthz", () => Results.NoContent());

var site = app.MapGroup("").WithLayout((body, _) => new SiteShell(body));
site.MapRoutes();

app.Run();
