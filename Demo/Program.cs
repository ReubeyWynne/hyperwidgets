using Demo;
using Demo.Layouts;
using Demo.Pages;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<TodoStore>();
builder.Services.AddSingleton<CounterStore>();

var app = builder.Build();

// Serve a local copy of Datastar if there is one in wwwroot, otherwise use the CDN.
if (File.Exists(Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "datastar.js")))
{
    app.UseStaticFiles();
    HyperConfig.DatastarUrl = "/datastar.js";
}

// Every endpoint in this group renders inside AppShell. Actions live in the same group as their page,
// so a patch re-renders the page inside the same layouts that the browser already shows.
var site = app.MapGroup("").WithLayout((body, _) => new AppShell(body));

site.MapGet("/", (CounterStore counter) => new HomePage(counter.Value));
site.MapPost("/counter/inc", (CounterStore counter) => Patch.Keys(new HomePage(counter.Add(1)), "counter"));
site.MapPost("/counter/dec", (CounterStore counter) => Patch.Keys(new HomePage(counter.Add(-1)), "counter"));

site.MapGet("/todos", (TodoStore store) => TodosPage.From(store));

site.MapPost("/todos", (Signals signals, TodoStore store) =>
{
    var title = signals.Get(TodosPage.NewTitle)?.Trim();
    if (string.IsNullOrEmpty(title)) return Results.NoContent();

    store.Add(title);
    return Patch.Keys(TodosPage.From(store), "todo-list", "todo-summary").Set(TodosPage.NewTitle, "");
});

site.MapPost("/todos/{id:int}/toggle", (int id, TodoStore store) =>
{
    store.Toggle(id);
    return Patch.Keys(TodosPage.From(store), $"todo-{id}", "todo-summary");
});

site.MapPost("/todos/{id:int}/delete", (int id, TodoStore store) =>
{
    store.Remove(id);
    return Patch.Keys(TodosPage.From(store), "todo-list", "todo-summary");
});

// A nested group adds a second layout inside the first.
var settings = site.MapGroup("/settings").WithLayout((body, _) => new SettingsLayout(body));
settings.MapGet("/profile", () => new ProfilePage());
settings.MapGet("/about", () => new AboutPage());

site.MapGet("/broken", () => new BrokenPage());

app.Run();
