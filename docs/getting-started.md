# Getting started

Build and run a counter app whose buttons update the page through server-sent events (SSE) patches.

## Prerequisites

Install the [.NET 11 SDK](https://dotnet.microsoft.com/) pinned in `global.json`. The source generators and route prebuild tool run on the .NET 11 compiler and Roslyn 5.12.

If you run samples or live streams locally, trust the ASP.NET Core development certificate once so browsers connect over HTTPS and HTTP/2:

```sh
dotnet dev-certs https --trust
```

## Create a project and install packages

Create an ASP.NET Core web application targeting `net11.0`, then install `HyperWidgets` and `HyperWidgets.UI`:

```sh
dotnet new web -n CounterApp
cd CounterApp
dotnet add package HyperWidgets --version 0.1.0-preview.6
dotnet add package HyperWidgets.UI --version 0.1.0-preview.6
```

`HyperWidgets` pulls `HyperWidgets.Generators` in automatically. That single dependency enables compiled UTF-8 templates, browser lambda translation, `[Route]` endpoints, and `[Region]` lowering.

## Build a complete counter app

Replace `Program.cs` with a host that configures HTTP/2, the `Drafting` theme, script nonces, CSRF protection, a layout group, a page, a keyed component, and two typed route actions:

```csharp
using Hyper;
using Hyper.Generated;
using Hyper.UI;
using static Hyper.Widgets;
using static Hyper.UI.Kit;

var builder = WebApplication.CreateBuilder(args);
builder.UseHttp2(httpsPort: 5001);
builder.Services.AddSingleton<CounterStore>();
builder.Services.AddHyper(options => options.UseHyperUI(Drafting.Theme));

var app = builder.Build();
app.UseScriptNonces();
app.UseHyperCsrf();
app.MapHyperAssets();

var site = app.MapGroup("").WithLayout((body, _) => new AppLayout(body));
site.MapRoutes();

app.Run();

public sealed class CounterStore
{
    private int count;
    public int Value => Volatile.Read(ref count);
    public int Add(int delta) => Interlocked.Add(ref count, delta);
}

public sealed partial record AppLayout(Widget Body) : Component
{
    protected override Widget Build() =>
        AppShell(
            drawer: true, header: Link(new HomePage.Show(), Text("CounterApp", style: TextStyle.Title)),
            navigation: [NavItem("Home", new HomePage.Show(), active: true)],
            actions: ThemeToggle(),
            body: Padding(EdgeInsets.All(Space.Lg), Body));
}

public sealed partial record HomePage(int Count) : Page
{
    public override bool DocumentScroll => false;
    public override string Title => "CounterApp";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 20, children: [
            Headline("Counter"),
            new CounterCard(Count),
        ]);

    [Route("GET /")]
    public sealed partial record Show
    {
        public static HomePage Handle(Show route, CounterStore store) => new(store.Value);
    }

    [Route("POST /counter/add/{Delta}")]
    public sealed partial record Add(int Delta)
    {
        public static Patch Handle(Add route, CounterStore store) =>
            Patch.Widgets(new CounterCard(store.Add(route.Delta)));
    }
}

public sealed partial record CounterCard(int Count) : Component
{
    public override Key? Key => "counter-card";

    protected override Widget Build() =>
        Card(Row(mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
            Button("−", onPressed: Call(new HomePage.Add(-1)), variant: ButtonVariant.Outline),
            Tabular($"{Count}", style: TextStyle.Title),
            Button("+", onPressed: Call(new HomePage.Add(1))),
        ]));
}
```

Run the app and open `https://localhost:5001`:

```sh
dotnet run
```

## How the pieces fit together

1. **Server state and HATEOAS.** `CounterStore` holds the state in memory (or in a database). Clicking `+` calls `Call(new HomePage.Add(1))`, which sends `POST /counter/add/1` and receives a `Patch.Widgets(...)` SSE event that morphs only `#counter-card` in place.
2. **Layouts and `LayoutContext`.** Every parent passes horizontal and vertical axis bounds down the tree. Invalid trees, such as an unconstrained `TextField` inside a `Row` without `Expanded`, throw `LayoutException` immediately instead of failing silently in CSS.
3. **Typed `[Route]` records and `[Region]` blocks.** Route records generate URL builders and Native AOT-ready ASP.NET Core endpoint bindings via `site.MapRoutes()`. Reusable interactive blocks such as sortable tables or validated forms live in `[Region]` records with their own `[Load]` and `[Command]` endpoints.
4. **Compiled UTF-8 templates.** Marking a `Component` or `Page` as `partial` bakes static HTML fragments into UTF-8 byte spans at compile time while filling dynamic holes per request.
5. **Client lambdas and `Hyper.UI`.** Client-only state uses `Signal<T>` and `ClientSignals` inside translated lambdas, while `Drafting.Theme` resolves light and dark colours in the browser with CSS `light-dark()`.

## Where to go next

| Guide | Covers |
|---|---|
| [Layout](layout.md) | `LayoutContext`, CSS layers, responsive `Split`, `AutoGrid`, `Wrap`, and semantic primitives |
| [Patches and streams](patches-and-streams.md) | `Patch.Widgets`, `Patch.PageElements`, keyed lists, `Deferred` SSR sections, and `Patch.Stream` |
| [Routes](routes.md) | `[Route]` binding, query parameters, `WithLayout` groups, `External` routes, and `Call`, `Submit` and `Listen` |
| [Regions](regions.md) | Reusable `[Region]` blocks, `[Load]`, `[Command]`, authorisation, and client concurrency |
| [Browser code](client-code.md) | Translated C# lambdas, `ClientSignals`, `InstanceKey`, typed DOM events, and plugins |
| [The kit](kit.md) | `Hyper.UI` buttons, forms, native invoker overlays, `AppShell`, `DataList`, and site helpers |
| [Theming](theming.md) | Design tokens, `ThemeData`, scoped `Theme` subtrees, and CSS colour resolution |
| [Compiled templates](templates.md) | Static UTF-8 baking, structure values, holes, and `VerifyTemplates` checks |
| [Hosting](hosting.md) | `AddHyper`, HTTP/2, `UseScriptNonces`, `UseHyperCsrf`, asset caching, and Native AOT |
| [Diagnostics](diagnostics.md) | Every `HW*`, `HWR*`, and `HWP*` compiler diagnostic and how to fix it |
| [Hyper API](hyper-api.md) and [Hyper.UI API](hyper-ui-api.md) | Complete public and protected signature references |
