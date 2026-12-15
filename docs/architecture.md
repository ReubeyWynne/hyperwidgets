# Architecture

hyperwidgets combines a server-rendered, Flutter-inspired widget tree in C# with Datastar for declarative browser reactivity and server-sent DOM patches. Every screen is built from immutable record types, checked for valid layout constraints at render time, and lowered into semantic HTML5 with native CSS layers and custom properties.

> [!NOTE]
> The server owns application state and HTML generation. The browser receives compact HTML fragments, lightweight JSON signals, and CSS custom properties, with zero client-side virtual DOM and zero WebAssembly payload.

## End-to-end request lifecycle

Each user interaction follows one of three paths through ASP.NET Core and Hyper:

1. **Initial document load (`GET`)**: A `[Route]` endpoint returns a `Page`. Hyper wraps `Page.Scaffold()` in any enclosing route-group layouts registered with `WithLayout`, resolves layout constraints in a single pass, and streams the HTML shell immediately. Any `Deferred` slots or `[Region]` components stream concurrently as `<template for="...">` chunks that drop into place cleanly.
2. **Client-side interactions (`ClientSignals`)**: UI controls decorated with `.On(...)`, `.Show(...)`, `.ClassWhen(...)`, or `.Style(...)` use lambdas compiled at build time into Datastar expressions (`data-on:*`, `data-show`, `data-signals:*`). Counting clicks, toggling drawers, panning maps, or validating inputs happen in memory on the browser without a network round trip.
3. **Server mutations (`Patch` and `[Command]`)**: Interactive actions post to minimal API endpoints or region commands (`Send(...)`, `Actions.<Command>(...)`). The handler updates state and returns `Patch.Widgets(...)`, `Patch.PageElements(...)`, `Patch.WholePage(...)`, or `Patch.Stream(...)` over server-sent events (SSE). Datastar morphs matching keyed DOM elements in place.

## Four-pillar design

### Constraint-driven layout

Every container widget propagates a `LayoutContext` (axis boundedness and expansion requirements) down the tree during rendering, mirroring Flutter's box constraint model:

- Layout wrappers such as `Expanded`, `Flexible`, `Positioned`, `Show`, and `On` emit zero wrapper `<div>` elements; they merge classes and attributes onto their child element.
- Structural flex, grid, spacing, and alignment rules live in reusable CSS classes inside `@layer hw.layout`, keeping HTML terse.
- Invalid widget combinations (such as an `Expanded` inside an unbounded `Scroll`, or an unbounded `TextField` inside a `Row`) throw a `LayoutException` naming the exact widget path before broken HTML reaches production. See [Layout](layout.md).

### Five-layer CSS cascade

Hyper orders every generated stylesheet cleanly using native CSS cascade layers:

```css title="Generated cascade order"
@layer hw.reset, hw.tokens, hw.layout, hw.components, hw.app;
```

Later layers override earlier ones predictably without `!important`. Design tokens from `CoreTokens` and `Hyper.UI.Colors` render once using `light-dark()`, `contrast-color()`, and container style queries. Because mode switching happens purely in CSS, compiled templates and streamed patches produce identical markup in both light and dark modes. See [Theming](theming.md) and [The kit](kit.md).

### Source-generated speed and Native AOT

Four Roslyn source generators and analysers in `Hyper.Generators` eliminate reflection and runtime overhead:

- **Static UTF-8 template baking (`HW0001`)**: `partial record` components split static HTML prefixes/suffixes from dynamic holes on first render, roughly tripling throughput and halving request allocations. See [Compiled templates](templates.md).
- **Lambda-to-Datastar translation (`HW0002`, `HW0003`)**: Browser lambdas are translated at compile time via C# interceptors with closure capture safety. Raw string script calls are audited with `HW0004`. See [Browser code](client-code.md).
- **Typed routes (`HWR100` to `HWR111`)**: `[Route]` records compile URL formatters and minimal API bindings ahead of time via `MapRoutes()` for zero-warning Native AOT binaries. See [Routes](routes.md).
- **Encapsulated regions (`HWP100`)**: `[Region]` components automatically lower `[Load]` and `[Command]` methods into route handlers paired with client-side write queuing. See [Regions](regions.md).

### Security by default

ASP.NET Core integration ships hardened primitives ready for public internet workloads:

- **Script nonces (`UseScriptNonces`)**: Emits strict `Content-Security-Policy` headers with fresh 128-bit per-request nonces and safe `data-init` patch evaluation.
- **CSRF defence (`UseHyperCsrf`)**: Checks `Sec-Fetch-Site` and `Origin` by default (`CsrfMode.Origin`) or validates cache-safe antiforgery headers (`CsrfMode.Token`).
- **Safe encoding and redirects**: HTML text, attributes, SVG primitives, and embedded JSON literals inside Datastar strings are escaped unconditionally. `Patch.Redirect` rejects scheme-relative (`//`), backslash, or external targets. See [Hosting](hosting.md).

## How hyperwidgets compares

| Dimension | hyperwidgets | Blazor (Server / Wasm) | HTMX + Razor / Minimal APIs | SPA (React / Next.js) |
|---|---|---|---|---|
| Authoring model | Strongly typed C# widget records and lambdas | `.razor` templates + component trees | HTML markup strings + scattered endpoints | TypeScript JSX + client state store |
| Client runtime | Datastar (~15 KB) + tiny native overlay/region scripts | SignalR circuit or heavy .NET Wasm download | HTMX library + manual JS event wiring | Framework runtime + hydration bundle |
| Layout safety | Compile/render-time `LayoutException` checks | CSS runtime only | CSS runtime only | CSS runtime only |
| Granular updates | Keyed `Patch.Widgets`, `PageElements`, SSE streams | DOM diffing over SignalR or Wasm | HTML swaps by `hx-target` selector | Client JSON fetch + VDOM reconciliation |
| Streaming SSR | Native `<template for>` + `Deferred` + HTTP/2 fan-out | Streaming SSR in .NET 8+ | Extensions required | RSC / Suspense streaming |
| Native AOT | First-class (`PublishAot=true`, 0 trim warnings) | Partial / Wasm size constraints | Yes for Razor/AOT setups | Node / Edge runtime |

> [!TIP]
> Keep UI blocks pure with `Component` when data arrives from the page route. Introduce `[Region]` only when a control needs its own reloadable `[Load]` endpoint or mutation `[Command]` endpoints across multiple pages, and reach for `Deferred` for slow one-off sections during SSR.
