# Pages, components and widgets

A widget renders HTML and defines its layout behaviour. A component takes explicit data and composes widgets in `Build()`. A page declares a scaffold in `Scaffold()` and owns the HTTP handlers for the data and actions in that scaffold. A component can render in a full page or on its own in a patch.

## Load a region after the scaffold

Declare a region in the scaffold and give its load handler an explicit dependency list. Hyper generates the page GET, a GET for each load, and a typed route for each command. Register them with the existing `MapRoutes()` call. Generated page routes bind the initial loaders. A directly constructed page renders the same scaffold and starts its region loads through the browser.

```csharp
[PageRoute("/lists/{ListId}")]
public sealed partial record ListPage(int ListId) : Page
{
    public override string Title => "Todos";

    protected override Widget Scaffold() =>
        Column(children: [
            Heading(HeadingLevel.H1, "Todos"),
            Regions.Todos.Mount(Text("Loading todos…")),
        ]);

    [Load("todos")]
    public async Task<Widget> LoadTodos(TodoReader reader, CancellationToken ct)
    {
        var rows = await reader.ReadAsync(ListId, ct);
        return TodoList.View(rows, refresh: Regions.RefreshTodos(), add: Regions.Add());
    }

    [Command("todos", "POST /items")]
    public async Task<IResult> Add(Signals signals, TodoCommands commands, CancellationToken ct)
    {
        var title = signals.Get(TodoList.Title)?.Trim();
        if (string.IsNullOrEmpty(title)) return Results.NoContent();

        var todo = await commands.AddAsync(ListId, title, ct);
        return Patch.Append(TodoList.RowsKey, new TodoRow(todo));
    }
}
```

The application supplies `TodoList.View`, the todo input signal, and the reader and command services. Keep the keyed rows container present when empty. Render the write controls with the loaded view so they are usable once the initial rows arrive. Hyper sends the scaffold first when section streaming is enabled. It invokes the same load method for refresh, then replaces the contents of the region. Other actions can update a single keyed row, append one, or remove one.

`[PageRoute]` applies to a top-level, non-generic partial page record. Its positional parameters bind to placeholders in the page path. `[Load]` names a region and returns `Task<Widget>`. A load can take DI services, ASP.NET Core request parameters such as `ClaimsPrincipal`, and `CancellationToken`. Independent initial loads can run concurrently in the same request, so use a separate data-access context per load when a service cannot handle concurrent calls. For example, use EF Core's `IDbContextFactory<TContext>`. The load token includes the deferred section timeout on initial load and follows the request on refresh.

`[Command]` names the region it updates and supplies a write verb and a path relative to the page. A path of `/` maps to the page URL itself. Additional command path placeholders bind to method parameters of the same names. Other handler parameters use ASP.NET Core binding, including `Signals`, DI and cancellation. Use the generated `Route` property when linking to a page. Apply access policies to the page so the initial load and the generated refresh share them. Each command still checks whether its requested operation is allowed. Test the targets it returns with `Patch.Ops` without starting a server.

Generated browser actions coordinate by mounted region. A command cancels an in-flight refresh of that region. Further commands queue in click order, with the form data captured at each click. Refreshes are skipped while commands are pending. An active command can finish if its response removes the region. Commands still queued for that removed region are discarded. A refresh supersedes another refresh of the same region. For live updates across tabs or clients, the app still owns ordering and resync.

For a region with a fixed-height scroll area, specify its height when constructing a `PageRegion` so refreshes use the same height when rendering the content on its own.

The older `[Route]` records and direct minimal API handlers can return a `Page` or a `Patch` as before. Use them for endpoints that do not belong to a page region, including long-lived feeds. See the [Todos sample](../samples/Demo/Pages/TodosPage.cs), [typed routes](routes.md), and [patches and streams](patches-and-streams.md).

With Demo running, run `node tests/browser/page-lifecycle.mjs` to check refresh cancellation and confirm a command sends a single row.
