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

// This host's Hyper settings. Every request reads them from the host's services.
var localDatastar = File.Exists(Path.Combine(builder.Environment.WebRootPath ?? "wwwroot", "datastar.js"));
builder.Services.AddHyper(options =>
{
    // The kit with the app's theme, and a scoped theme that one section of the About page uses.
    options.UseHyperUI(Ui.AppTheme);
    options.AddTheme(Ui.Promo);

    // Renders every templated component the normal way too, and throws if the outputs differ.
    options.VerifyTemplates = builder.Environment.IsDevelopment() || Environment.GetEnvironmentVariable("HYPER_VERIFY") == "1";

    // Serve a local copy of Datastar if there is one in wwwroot, otherwise use the CDN.
    if (localDatastar) options.DatastarUrl = "/datastar.js";
});

var app = builder.Build();

// A strict script policy: only the script tags that carry this response's nonce run, and no inline script does.
app.UseScriptNonces();

if (localDatastar) app.UseStaticFiles();

// Serve versioned, cacheable styles.css and hyper.js instead of inlining them in every page head.
app.MapHyperAssets();

// Every endpoint in this group renders inside AppShell. Actions live in the same group as their page,
// so a patch re-renders the page inside the same layouts that the browser already shows.
var site = app.MapGroup("").WithLayout((body, _) => new SiteLayout(body));

site.MapGet("/", (CounterStore counter) => new HomePage(counter.Value));
site.MapPost("/counter/inc", (CounterStore counter) => Patch.PageElements(new HomePage(counter.Add(1)), "counter"));
site.MapPost("/counter/dec", (CounterStore counter) => Patch.PageElements(new HomePage(counter.Add(-1)), "counter"));

site.MapGet("/todos", (TodoStore store) => TodosPage.From(store));

site.MapPost("/todos", (Signals signals, TodoStore store) =>
{
    var title = signals.Get(TodosPage.NewTitle)?.Trim();
    if (string.IsNullOrEmpty(title)) return Results.NoContent();

    var todo = store.Add(title);
    var page = TodosPage.From(store);
    // The first todo replaces the "Nothing to do" text, so the whole list goes. After that, only the new row goes.
    var patch = page.Todos.Count == 1
        ? Patch.PageElements(page, "todo-list", "todo-summary")
        : Patch.PageElements(page, "todo-summary") + Patch.Append("todo-list", page.Element(TodoItem.KeyFor(todo.Id)));
    return patch + Patch.Signals(TodosPage.NewTitle, "");
});

site.MapPost("/todos/{id:int}/toggle", (int id, TodoStore store) =>
{
    store.Toggle(id);
    return Patch.PageElements(TodosPage.From(store), TodoItem.KeyFor(id), "todo-summary").WithViewTransition();
});

site.MapPost("/todos/{id:int}/delete", (int id, TodoStore store) =>
{
    store.Remove(id);
    // The whole list goes, so that the rows below the removed one slide up inside the view transition.
    // A separate removal event would apply before the transition captures the old state.
    return Patch.PageElements(TodosPage.From(store), "todo-list", "todo-summary").WithViewTransition();
});

site.MapGet("/kit", () => KitPage.Sample());

site.MapGet("/import", (ImportJobs jobs) => ImportPage.From(jobs));

site.MapPost("/imports", (ImportJobs jobs) =>
{
    jobs.Start();
    return Patch.PageElements(ImportPage.From(jobs), "import-panel");
});

site.MapPost("/imports/{id:int}/cancel", async (int id, ImportJobs jobs) =>
{
    await jobs.CancelAsync(id);
    return Patch.PageElements(ImportPage.From(jobs), "import-panel");
});

// The running panel links here. The response stays open and re-renders the panel on each change,
// then ends with the final state. Closing the tab ends the stream but not the import.
site.MapGet("/imports/{id:int}/progress", (int id, ImportJobs jobs) => Patch.Stream(async (stream, ct) =>
{
    if (jobs.Find(id) is not { } job) return;
    await foreach (var _ in job.Watch(ct))
        await stream.Send(Patch.PageElements(new ImportPage(job), "import-panel"));
}));

// A nested group adds a second layout inside the first.
var settings = site.MapGroup("/settings").WithLayout((body, _) => new SettingsLayout(body));
settings.MapGet("/profile", () => new ProfilePage());
settings.MapGet("/about", () => new AboutPage());

site.MapGet("/broken", () => new BrokenPage());

app.Run();
