# hyperwidgets

hyperwidgets lets you write Flutter-style widget trees in C#, renders them to HTML on the server, and uses [Datastar](https://data-star.dev) for interaction. It uses neither Blazor nor the official Datastar SDK. It is a toy project, so expect the API to change.

A page is a record with a `Scaffold` method. A component composes widgets in `Build()` from explicit inputs:

```csharp
public sealed partial record HomePage(int Count) : Page
{
    public override string Title => "Home";

    protected override Widget Scaffold() =>
        Column(spacing: 24, children: [
            Headline("Home"),
            new CounterCard(Count),
        ]);
}

public sealed partial record CounterCard(int Count) : Component
{
    public override string? Key => "counter";

    protected override Widget Build() =>
        Card(Row(mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
            Button("−", onPressed: Post("/counter/dec"), variant: ButtonVariant.Outline),
            Mono($"{Count}", style: TextStyle.Title),
            Button("+", onPressed: Post("/counter/inc")),
        ]));
}
```

An action changes the server's state and returns the new representation. `Patch.PageElements` renders the whole page again inside its layouts, then sends only the elements with the named keys:

```csharp
builder.Services.AddHyper(options => options.UseHyperUI(Drafting.Theme));

var app = builder.Build();
app.UseScriptNonces();
app.MapHyperAssets();

var site = app.MapGroup("").WithLayout((body, _) => new SiteLayout(body));
site.MapGet("/", (CounterStore counter) => new HomePage(counter.Value));
site.MapPost("/counter/inc", (CounterStore counter) => Patch.PageElements(new HomePage(counter.Add(1)), "counter"));
```

The browser receives the new `counter` element over server-sent events, and Datastar morphs it into the page. Every element in the patch gets the same layout context and CSS that it had in the full page.

## Install the packages

The packages target `net11.0` only. The route tool and the generators run on the .NET 11 compiler, and the generators use a Roslyn version that needs it. Version `0.1.0-preview.1` is a preview, so the API can still change.

```sh
dotnet add package HyperWidgets --prerelease      # the core, and the generators through a dependency
dotnet add package HyperWidgets.UI --prerelease   # the styled kit
```

`HyperWidgets` depends on `HyperWidgets.Generators`, so one reference wires up templates, browser lambdas, typed routes and regions. The generator package needs no `<Import>` entry. The packages use the MIT licence in [LICENSE](https://github.com/ReubeyWynne/hyperwidgets/blob/main/LICENSE).

## The demo runs on .NET 11

The demo needs the .NET 11 SDK, which `global.json` pins:

```sh
dotnet dev-certs https --trust   # once, for the development certificate
cd samples/Demo
dotnet run                       # https://localhost:5080
```

The demo listens on HTTPS, so that browsers use HTTP/2 and every tab's live stream shares one connection.

The demo has a counter, a todo list, a streaming import with a cancel button, nested settings layouts, a theme toggle, scoped themes on the About page, the kit's overlays and data list on `/kit`, and a page with a deliberate layout error on `/broken`. It loads Datastar 1.0.2 from jsDelivr, or a local copy if you put `datastar.js` in `samples/Demo/wwwroot`.

The [Fieldwork Studio portfolio](https://localhost:5080/portfolio) shows the public-site kit outside `AppShell`.
It uses a different hero crop on phones, a gallery, and project pages with their own share previews.
Set `Portfolio:PublicOrigin` to the deployed site's origin to change the sample's canonical and share URLs.

## Widgets follow Flutter's layout rules

Each parent passes a `LayoutContext` to its children, which says whether each axis is bounded and whether the child must fill it. The renderer turns that context into CSS classes, so a `Row`, `Expanded` or `Stack` behaves the way that it does in Flutter:

```csharp
Row(spacing: 8, children: [
    Expanded(TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Post("/todos"))),
    Button("Add", onPressed: Post("/todos")),
])
```

A tree that Flutter rejects also fails here. Without the `Expanded`, the text field above has no bounded width, so the renderer throws a `LayoutException` and the page shows the error in place during development. In production the page shows a generic message instead. [docs/layout.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/layout.md) has the rules, the CSS layers and the responsive widgets.

## State lives where the app already keeps it

hyperwidgets has no stateful server components, no event store and no persistence layer. A handler reads the app's own state, changes it, and returns a page. A control appears only when its action is allowed, and `onPressed: null` disables a button. The import page shows one representation per state:

```csharp
protected override Widget Build() => Job.Status switch
{
    ImportStatus.Running(var percent) => Panel(
        ProgressBar(percent),
        Text($"Importing… {percent}%"),
        Button("Cancel", onPressed: Post($"/imports/{Job.Id}/cancel"), variant: ButtonVariant.Outline))
        .Init(Get($"/imports/{Job.Id}/progress")),

    ImportStatus.Completed(var rows) => Panel(
        Text($"Imported {rows:N0} rows."),
        Button("Import again", onPressed: Post("/imports"))),
    // ...
};
```

A patch can also append or remove one item of a keyed list, stream sections that load slowly, or keep a page live over one stream. [docs/patches-and-streams.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/patches-and-streams.md) covers `Patch.PageElements`, `Patch.Widgets`, keyed lists, `Deferred` sections, patches of widgets that render alone, and live pages as streams of patches that the app chooses.

## Browser code is written as C# lambdas

A source generator translates each lambda into a Datastar expression at compile time. Server values go into the expression as JSON literals, so they can't break out of a string or add code:

```csharp
[SignalName("_camera")]
public sealed class Camera : ClientSignals { public double Zoom { get; set; } = 0.9; }

static readonly Camera Cam = new();

Container(key: "map", child: world)
    .Signals(Cam, ifMissing: true)                                   // data-signals:_camera__ifmissing='{"zoom":0.9}'
    .On(Events.Wheel, e => Cam.Zoom *= e.DeltaY < 0 ? 1.15 : 0.87)   // $_camera.zoom *= (evt.deltaY < 0) ? 1.15 : 0.87
    .Show(() => Cam.Zoom > 0.5);

Text(() => $"Hello, {DisplayName.Value}");                          // "Hello, " + $displayName
```

The translator supports a small subset of C# on purpose, and anything outside it is a compile error. Behaviour that needs more belongs in a Datastar plugin, which a partial method declares in C#. [docs/client-code.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/client-code.md) lists what translates, how `InstanceKey` gives each repeated signal group its own name, and how to write a plugin.

## Routes are records that build their own URL and endpoint

A `partial record` with `[Route("VERB /template")]` and a static `Handle` method is a route. A generator writes the endpoint, the request binding and the URL builder, so the template appears once:

```csharp
[Route("POST /todos/{Id}/toggle")]
public sealed partial record Toggle(int Id)
{
    public static Patch Handle(Toggle route, TodoStore store) => ...;
}

site.MapRoutes();                                                  // the routes that have no group; MapRoutes("name") maps a named group

Button("Done", onPressed: () => Send(new TodosPage.Toggle(5)));    // @post("/todos/5/toggle")
Link(new TodosPage.Show(), Text("Todos"));                         // href="/todos"
```

A property that isn't in the template is a query parameter. A route can return a `Page`, a `Patch` or an `IAsyncEnumerable<Patch>` stream, and `External = true` builds URLs for a route that another server handles. [docs/routes.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/routes.md) covers the binding rules, nested routes, testing and the diagnostics.

## Kit

`Hyper.UI` is an optional kit on top of the unstyled core. It adds buttons, fields, cards, panels, navigation, popovers, menus, dialogs, sheets, an app shell and a data list, styled by a default theme called Drafting. Drafting uses square corners, hairline rules, plain labels and a teal accent.

![The /kit page: a popover, a menu, a dialog with an email field, a sheet, and the theme toggle switching to dark mode](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/docs/images/kit.gif)

The recording above is the demo's `/kit` page. Every overlay in it opens through HTML invoker commands, so none of them needs a script or a round trip to the server:

```csharp
Panel("Overlays", Wrap(spacing: Space.Sm, children: [
    Menu("kit-menu", "Menu", [
        new MenuItem("Duplicate", Js(() => LastAction.Value = "Duplicated")),
        new MenuItem("Delete", Js(() => LastAction.Value = "Deleted")) { Danger = true },
    ]),
    Button("Dialog", variant: ButtonVariant.Outline, command: Command.ShowModal("kit-dialog")),
])),

Dialog("kit-dialog", "Invite a teammate",
    Field("Email", TextField(Email, type: InputType.Email), hint: "They get a link that works for 7 days."),
    actions: [
        Button("Cancel", variant: ButtonVariant.Ghost, command: Command.Close("kit-dialog")),
        Button("Send invite", onPressed: Js(() => LastAction.Value = "Invited"), command: Command.Close("kit-dialog")),
    ]),
```

The data list is a native `table` that CSS lays out as a grid with subgrid rows, and each column is a lambda over the row:

```csharp
DataList(Releases, [
    new DataColumn<Release>("Version", r => Mono(r.Version)) { Width = ColumnWidth.Auto },
    new DataColumn<Release>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() },
    new DataColumn<Release>("Status", r => StatusDot(r.Status, r.StatusText)),
], rowKey: r => "release-" + r.Version.Replace('.', '-'))
```

The kit adapts to the space and the pointer, not to a server-side guess about the device. The server renders the same HTML for every width, and CSS container queries do the rest. In the recording below, the same page narrows from 1100 px to 390 px:

![The /kit page narrowing to phone width: the navigation becomes a drawer behind a menu button, the data list stacks and labels each row’s fields, and the sheet docks at the bottom](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/docs/images/responsive.gif)

At phone width, the shell's navigation becomes a drawer, the data list stacks and labels each row’s fields, and the sheet docks at the bottom, where a swipe down closes it. Every control also grows to a 44 px target under a coarse pointer. [docs/kit.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/kit.md) has the kit's rules and its full widget list.

An app registers the kit and its theme in `AddHyper`. A theme can change any token, and the browser derives the colours that sit on the accent:

```csharp
builder.Services.AddHyper(options =>
    options.UseHyperUI(Drafting.Theme.With(Colors.Accent, "#c2410c", "#fb923c")));
```

The browser picks the light or dark value of each token through `light-dark()`, so the server never branches on the mode. [docs/theming.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/theming.md) explains tokens, scoped themes and the theme toggle.

## Compiled templates make rendering about three times as fast

A component whose record is `partial` compiles into a template. The generator renders the static parts once and stores them as UTF-8 text, and each request fills in only the holes that depend on data. Nothing changes in the code that you write. On the benchmark's todo page, templates render about 2.7 times as fast as normal rendering and cut allocations from 58 KB to 21 KB.

`options.VerifyTemplates = true` renders every templated component both ways and throws if the outputs differ. [docs/templates.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/templates.md) explains which `Build` methods compile and how the generator keeps the output identical.

## Each host configures Hyper with `AddHyper`

Every request reads its settings from the host's services, so two hosts in one process keep separate themes, CSS and switches. `UseHyperCsrf` refuses unsafe requests that another site sent. `UseScriptNonces` sends a strict `Content-Security-Policy` with a fresh nonce on every response. `UseHttp2` serves the app over HTTPS, where browsers use HTTP/2. The demo publishes with Native AOT without warnings. [docs/hosting.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hosting.md) covers the options, HTTP/2, the content security policy, cached assets and Native AOT.

## Projects

The solution has these projects:

| Project | Contents |
|---|---|
| `Hyper` | The unstyled core: widgets, layout constraints, tokens, rendering, templates, HTTP integration and the SSE writer |
| `Hyper.UI` | The styled kit: the token schema, the Drafting theme, buttons, fields, overlays, the app shell and the data list |
| `Hyper.Generators` | The source generators for compiled templates, for translating lambdas into Datastar expressions and for typed routes |
| `samples/Demo` | The demo app described above |
| `Benchmarks` | BenchmarkDotNet render benchmarks and a server for load tests |
| `Hyper.Tests` | xUnit tests for template output, generated code snapshots and theming |
| `tests/browser` | Playwright scripts that drive the demo and the game in Chrome |

These commands build and test everything:

```sh
dotnet build HyperWidgets.slnx
dotnet test
cd tests/browser && npm install && npm test   # needs the demo running on port 5080
```

## Documentation

The `docs` folder explains each part in depth:

- [Layout](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/layout.md) covers the constraint model, the design rules, the CSS layers and the responsive widgets.
- [Patches and streams](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/patches-and-streams.md) covers `Patch.PageElements`, `Patch.Widgets`, keyed lists, `Deferred` sections and live pages.
- [Hyper API baseline](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hyper-api.md) lists the public and protected signatures for Hyper.
- [Hyper.UI API baseline](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hyper-ui-api.md) lists the same for the kit.
- [Browser code in C#](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/client-code.md) covers the lambda translator, signal groups and Datastar plugins.
- [Routes](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/routes.md) covers route records, `Handle`, `MapRoutes()`, `Send` and testing.
- [Regions](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/regions.md) covers reusable `[Region]` components with their own `[Load]` and `[Command]` endpoints.
- [Theming](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/theming.md) covers tokens, `ThemeData`, scoped themes and light and dark mode.
- [The kit](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/kit.md) covers `Hyper.UI`, its rules and its widgets.
- [Compiled templates](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/templates.md) covers how components compile and what keeps the output identical.
- [Hosting](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hosting.md) covers `AddHyper`, HTTP/2, the content security policy, cached assets and Native AOT.
- [Source files](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/source-map.md) lists which file in `Hyper` and `Hyper.UI` holds which type.
