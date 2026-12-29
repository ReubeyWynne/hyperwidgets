![HyperWidgets icon](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/assets/icon.png)

# hyperwidgets

Flutter-style declarative widget trees in C#, rendered on the server to semantic HTML5, with [Datastar](https://data-star.dev) for interaction. Neither Blazor nor the official Datastar SDK.

[![HyperWidgets on NuGet](https://img.shields.io/nuget/vpre/HyperWidgets?label=HyperWidgets&logo=nuget)](https://www.nuget.org/packages/HyperWidgets)
[![HyperWidgets.UI on NuGet](https://img.shields.io/nuget/vpre/HyperWidgets.UI?label=HyperWidgets.UI&logo=nuget)](https://www.nuget.org/packages/HyperWidgets.UI)
[![Build](https://github.com/ReubeyWynne/hyperwidgets/actions/workflows/build.yml/badge.svg)](https://github.com/ReubeyWynne/hyperwidgets/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/ReubeyWynne/hyperwidgets/blob/main/LICENSE)
[![.NET 11 Native AOT](https://img.shields.io/badge/.NET-11%20Native%20AOT-512BD4)](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hosting.md)

[Roadmap](ROADMAP.md) | [Live demo and docs](https://hyperwidgets.fly.dev) | [Quick start](#quick-start) | [Packages](#packages) | [Documentation](#documentation)

![hyperwidgets showcase: docs site, Skirmish game, and adaptive mobile layout](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/docs/images/showcase.png)

> **Preview release (`0.1.0-preview.5`)**
>
> All packages target `net11.0` only because the source generators and route prebuild tool run on the .NET 11 compiler and Roslyn 5.12. Expect breaking API changes across preview releases while the surface settles.

[Preview 5 changes and migration guide](https://github.com/ReubeyWynne/hyperwidgets/blob/main/releases/0.1.0-preview.5.md)

## Why hyperwidgets

- **Server state only.** Route handlers read your store or database, mutate state, and return a page or targeted `Patch` over Server-Sent Events (SSE). There are no stateful server components, circuits, or ViewState trees.
- **Semantic HTML5 by default.** Primitives such as `Main`, `Nav`, `Article`, `Heading`, `Form`, `RawTable`, and `DataList` emit native HTML landmarks, tables, controls, and `<dialog>` / popover elements instead of nested `<div>` wrappers.
- **Flutter layout rules on the server.** Parents pass `LayoutContext` axis bounds down the widget tree. Unconstrained flex widgets fail immediately with `LayoutException` rather than breaking silently in CSS.
- **Compile-time generators and Native AOT.** `partial` components compile to baked UTF-8 templates, typed C# lambdas translate into Datastar expressions, and `[Route]` / `[Region]` records generate endpoints and URL builders without runtime reflection.

## Quick start

Install the core package and the optional UI kit:

```sh
dotnet add package HyperWidgets --version 0.1.0-preview.5
dotnet add package HyperWidgets.UI --version 0.1.0-preview.5
```

`HyperWidgets` depends on `HyperWidgets.Generators`, so one reference wires up templates, browser lambdas, typed routes, and regions.

A page is a `partial record` returning a widget tree from `Scaffold()`. Components compose explicit inputs in `Build()` and identify patch targets with `Key`:

```csharp
using Hyper;
using Hyper.UI;
using static Hyper.Widgets;
using static Hyper.UI.Kit;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<CounterStore>();
builder.Services.AddHyper(options => options.UseHyperUI(Drafting.Theme));

var app = builder.Build();
app.UseScriptNonces();
app.UseHyperCsrf();
app.MapHyperAssets();

app.MapGet("/", (CounterStore counter) => new HomePage(counter.Value));
app.MapPost("/counter/dec", (CounterStore counter) =>
    Patch.PageElements(new HomePage(counter.Add(-1)), "counter"));
app.MapPost("/counter/inc", (CounterStore counter) =>
    Patch.PageElements(new HomePage(counter.Add(1)), "counter"));

app.Run();

public sealed class CounterStore
{
    private int count;
    public int Value => Volatile.Read(ref count);
    public int Add(int delta) => Interlocked.Add(ref count, delta);
}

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
    public override Key? Key => "counter";

    protected override Widget Build() =>
        Card(Row(mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
            Button("−", onPressed: Post("/counter/dec"), variant: ButtonVariant.Outline),
            Mono($"{Count}", style: TextStyle.Title),
            Button("+", onPressed: Post("/counter/inc")),
        ]));
}
```

When the browser clicks a button, the server re-renders `HomePage` with the updated count, selects only the keyed `"counter"` element via `Patch.PageElements`, and sends an SSE fragment that Datastar morphs into the page. Every patched element inherits the same layout context and CSS it had on the initial document load.

## Layout and semantic primitives

Each parent passes a `LayoutContext` down to its children, stating whether horizontal and vertical axes are bounded and whether the child must fill them:

```csharp
Row(spacing: 8, children: [
    Expanded(TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Post("/todos"))),
    Button("Add", onPressed: Post("/todos")),
])
```

Without `Expanded`, the unconstrained text field has no bounded width, so the renderer throws `LayoutException` and displays the failure inline during development (or a generic error in production). Core widgets map directly to HTML5 landmarks and tables (`Main`, `Header`, `Nav`, `Article`, `Section`, `RawTable`) styled into ordered `@layer hw.*` stylesheets.

Read [docs/layout.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/layout.md) (also on [hyperwidgets.fly.dev/docs/layout](https://hyperwidgets.fly.dev/docs/layout)) for constraint rules, responsive splits, and semantic primitives.

## Patches, deferred sections, and live streams

Your handlers control exact patch granularity:

- **`Patch.PageElements`** re-renders a full page inside its layout chain and sends only named element keys.
- **`Patch.Widgets`** re-renders standalone keyed widgets directly without rendering the enclosing page.
- **`Patch.Append`, `Patch.Prepend`, `Patch.After`, `Patch.Remove`** mutate keyed lists cleanly.
- **`Deferred`** renders a placeholder immediately and streams slow data as each async task finishes.
- **`Patch.Stream`** pushes server events over long-lived HTTP/2 connections.

A component stays stateless and returns the UI that belongs to the server's current state:

```csharp
protected override Widget Build() => Job.Status switch
{
    ImportStatus.Running(var percent) => Panel("Import", Column(spacing: 12, children: [
        ProgressBar(percent),
        Text($"Importing... {percent}%"),
        Button("Cancel", onPressed: Post($"/imports/{Job.Id}/cancel"), variant: ButtonVariant.Outline),
    ])).Init(Get($"/imports/{Job.Id}/progress")),

    ImportStatus.Completed(var rows) => Panel("Import", Column(spacing: 12, children: [
        Text($"Imported {rows:N0} rows."),
        Button("Import again", onPressed: Post("/imports")),
    ])),
    // ...
};
```

See [docs/patches-and-streams.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/patches-and-streams.md).

## Typed routes and reusable regions

Mark a `partial record` with `[Route("VERB /template")]` and a static `Handle` method. The generator and prebuild tool emit both the ASP.NET Core endpoint binding and type-safe URL builders, mapped with `using Hyper.Generated;`:

```csharp
[Route("POST /todos/{Id}/toggle")]
public sealed partial record Toggle(int Id)
{
    public static Patch Handle(Toggle route, TodoStore store) => ...;
}

site.MapRoutes();

Button("Done", onPressed: () => Call(new TodosPage.Toggle(5)));
Link(new TodosPage.Show(), Text("Todos"));
```

For reusable self-contained fragments such as counters, filterable tables, or validated forms, annotate a `partial record` component with `[Region("/regions/...")]`, `[Load]`, and `[Command]` methods:

```csharp
[Region("/regions/counter")]
public sealed partial record CounterRegion : Region
{
    [Load]
    public Widget Load(CounterStore store) => ...;

    [Command("POST /inc")]
    public Patch Increment(CounterStore store) =>
        Patch.Widgets(BuildCounter(store.Add(1)));
}
```

See [docs/routes.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/routes.md) and [docs/regions.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/regions.md).

## Browser code in typed C# lambdas

Client interactivity stays in strongly typed C# lambdas that compile into Datastar expressions at build time. Server values serialise as JSON literals so interpolated data cannot escape expressions:

```csharp
[SignalName("_camera")]
public sealed class Camera : ClientSignals { public double Zoom { get; set; } = 0.9; }

static readonly Camera Cam = new();

Container(key: "map", child: world)
    .Signals(Cam, ifMissing: true)
    .On(Events.Wheel, e => Cam.Zoom *= e.DeltaY < 0 ? 1.15 : 0.87)
    .Show(() => Cam.Zoom > 0.5);

Text(() => $"Hello, {DisplayName.Value}");
```

Anything outside the supported C# expression subset triggers a compile error (`HW0002` / `HW0003`), keeping unsafe inline strings behind explicit `[Js]` plugins (`HW0004`). See [docs/client-code.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/client-code.md).

## Hyper.UI kit and adaptive CSS

`HyperWidgets.UI` layers a styled design system onto the core widgets without requiring server-side viewport detection. The default `Drafting.Theme` uses hairline borders, square corners, plain sentence-case labels, and a teal accent, with automatic `light-dark()` colour selection in CSS.

It provides buttons, typed form controls (`Form`, `InputField`, `FileField`, `Select`, `RadioGroup`, `TextArea`), native HTML invoker overlays (`Menu`, `Dialog`, `Sheet`, `Popover`), `AppShell`, public-site helpers (`SiteHero`, `SiteGallery`), and `DataList` (backed by native `<table>` and CSS subgrid).

![Hyper.UI kit gallery in desktop light mode](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/docs/images/site-kit-desktop.png)

Overlays open via HTML invoker commands with zero round trips or custom JS handlers:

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

Tables use `DataList` with native `<table>` semantics, subgrid alignment, and optional sticky columns:

```csharp
DataList(Releases, [
    new DataColumn<Release>("Version", r => Mono(r.Version)) { Width = ColumnWidth.Auto, Sticky = true },
    new DataColumn<Release>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() },
    new DataColumn<Release>("Status", r => StatusDot(r.Status, r.StatusText)),
], rowKey: r => "release-" + r.Version.Replace('.', '-'))
```

The server emits identical HTML for desktop and mobile. CSS container queries fold `AppShell` navigation into a drawer, stack `DataList` columns with per-cell field labels, dock `Sheet` panels to the bottom with swipe-to-dismiss, and expand coarse-pointer touch targets to 44 px.

![Hyper.UI adapting to mobile container width](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/docs/images/site-mobile.png)

Customise tokens per host or per subtree using `With`:

```csharp
builder.Services.AddHyper(options =>
    options.UseHyperUI(Drafting.Theme.With(Colors.Accent, "#c2410c", "#fb923c")));
```

See [docs/kit.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/kit.md) and [docs/theming.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/theming.md).

## Performance and Native AOT

### Compiled UTF-8 templates

Marking components as `partial` lets the template generator bake static HTML fragments into UTF-8 bytes at compile time while filling only dynamic data holes on each request. Setting `options.VerifyTemplates = true` renders every templated component both ways during development and throws on any mismatch.

BenchmarkDotNet and `wrk` measurements on `SmallPage` (10-item todo page, 1 core server / 1 core `wrk`):

| Mode | Throughput (1 core `wrk`) | Allocated per render | Relative speedup |
|---|---|---|---|
| Normal rendering | ~11,000 req/s | 58 KB | 1.0x |
| Compiled UTF-8 templates | 37,500 to 41,200 req/s | 21 KB | ~2.7x |
| Unrendered static bytes (ceiling) | 54,000 to 66,000 req/s | Baseline | Reference |

### Live HTTP/2 multiplayer fan-out

`samples/Skirmish` stress-tests live multi-player SSE broadcasting over HTTP/2 (`1` stream per tab patching only changed tiles, marches, and battle logs). Under 900 concurrent HTTP/2 streams on the load generator, the server holds ~0.4 GB RAM, ~90% of 1 core, and p95 fan-out latency under 230 ms (compared with ~1.1 GB and ~1.8 s using whole-page caching and diffing).

![Skirmish isometric war table demo](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/docs/images/skirmish.png)

### Hosting and Native AOT

Built-in ASP.NET Core integration provides strict CSP script nonces (`UseScriptNonces`), Origin/token CSRF protection (`UseHyperCsrf`), HTTP/2 server configuration (`UseHttp2`), and Native AOT publishing:

```sh
dotnet publish samples/Site/Site.csproj -c Release -r linux-x64 -p:PublishAot=true
```

See [docs/templates.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/templates.md) and [docs/hosting.md](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hosting.md).

## Packages

| Package | Version | Purpose |
|---|---|---|
| [`HyperWidgets`](https://www.nuget.org/packages/HyperWidgets) | `0.1.0-preview.5` | Core widgets, Flutter constraint layout, rendering, SSE `Patch` API, streams, CSRF, CSP nonces, HTTP/2 helpers |
| [`HyperWidgets.UI`](https://www.nuget.org/packages/HyperWidgets.UI) | `0.1.0-preview.5` | `Drafting.Theme`, design tokens, forms, native invoker overlays, `AppShell`, `DataList`, and public-site kit |
| [`HyperWidgets.Generators`](https://www.nuget.org/packages/HyperWidgets.Generators) | `0.1.0-preview.5` | Source generators and prebuild tool for UTF-8 templates, browser lambdas, `[Route]` records, and `[Region]` components (pulled automatically by `HyperWidgets`) |

All packages use the MIT licence in [LICENSE](https://github.com/ReubeyWynne/hyperwidgets/blob/main/LICENSE).

## Repository layout and running locally

Requires the .NET 11 SDK pinned in [`global.json`](https://github.com/ReubeyWynne/hyperwidgets/blob/main/global.json).

| Project | Contents |
|---|---|
| `Hyper` | Unstyled core library (`HyperWidgets`) |
| `Hyper.UI` | Styled component kit and `Drafting` theme (`HyperWidgets.UI`) |
| `Hyper.Generators` | Roslyn source generators and route prebuild tool (`HyperWidgets.Generators`) |
| `samples/Site` | Public documentation portal, interactive workbench, forms, streams, and benchmark explorer |
| `samples/Demo` | Feature showcase, Fieldwork Studio portfolio (`/portfolio`), and browser-test fixture |
| `samples/Skirmish` | Real-time isometric strategy game streaming HTTP/2 patches per connected tab |
| `Benchmarks` | BenchmarkDotNet render suites and HTTP load server |
| `*.test.cs` | Colocated xUnit suites for template output equivalence, snapshots, routes, regions, semantics, and public API baselines |
| `tests/browser` | Playwright contrast, overflow, decoded-image, semantics, and functional verification scripts |
| `tests/package-smoke` | Offline NuGet feed packing and consumer build verification |
| `tests/load` | HTTP/2 SSE load generator and fan-out latency probe for Skirmish |

Run the public docs site, demo fixtures, or test suites locally:

```sh
dotnet dev-certs https --trust                 # once, for local HTTP/2 HTTPS certificates
dotnet build HyperWidgets.slnx
dotnet tool restore
dotnet inlay test

dotnet run --project samples/Site/Site.csproj         # https://localhost:5085
dotnet run --project samples/Demo/Demo.csproj         # https://localhost:5080
dotnet run --project samples/Skirmish/Skirmish.csproj # https://localhost:5090

cd tests/browser && npm install && npm run test:site  # Playwright checks against samples/Site
```

The samples serve `wwwroot/datastar.js` if present locally (git-ignored) and otherwise use the bundled Datastar 1.0.2 through `MapHyperAssets()`.

## Documentation

Browse the interactive docs at [hyperwidgets.fly.dev/docs](https://hyperwidgets.fly.dev/docs) or read the Markdown guides in `docs/`:

- [Getting started](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/getting-started.md) walks through prerequisites, packages, a complete counter app, and core concepts.
- [Architecture](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/architecture.md) explains the request lifecycle, CSS layers, source generators, and comparison with alternatives.
- [Layout](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/layout.md) covers constraint propagation, design rules, CSS layers, and responsive widgets.
- [Patches and streams](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/patches-and-streams.md) covers `Patch.PageElements`, `Patch.Widgets`, keyed lists, `Deferred` sections, and `Patch.Stream`.
- [Routes](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/routes.md) covers `[Route]` records, parameter binding, `MapRoutes()`, `Call`, `Submit`, `Listen`, and testing.
- [Regions](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/regions.md) covers reusable `[Region]` blocks with `[Load]` and `[Command]` endpoints.
- [Browser code](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/client-code.md) covers C# lambda compilation, `ClientSignals`, `InstanceKey`, and Datastar plugins.
- [The kit](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/kit.md) covers `Hyper.UI` widgets, forms, tables, and HTML invoker overlays.
- [Theming](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/theming.md) covers tokens, `ThemeData`, scoped themes, and CSS `light-dark()`.
- [Compiled templates](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/templates.md) covers UTF-8 static template baking and development parity checks.
- [Testing](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/testing.md) covers unit testing patches, pages, template parity, and Playwright contrast/overflow checks.
- [Cookbook](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/cookbook.md) collects production recipes for authorisation, deferred loading, uploads, streams, and deployment.
- [Hosting](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hosting.md) covers `AddHyper`, HTTP/2, script nonces, CSRF modes, cached assets, and Native AOT. [Deploying the site](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/contributing/deploying-the-site.md) is for maintainers of this repository.
- [Diagnostics](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/diagnostics.md) documents every `HW*`, `HWR*`, and `HWP*` compiler diagnostic and fix.
- [Source map](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/source-map.md) indexes every source file in `Hyper`, `Hyper.UI`, and `Hyper.Generators`.
- [Hyper API](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hyper-api.md) and [Hyper.UI API](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hyper-ui-api.md) hold the public API baselines.

