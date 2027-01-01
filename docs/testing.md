# Testing

Test pages, components, patches and routes with fast xUnit tests that need no server or browser, then add Playwright checks for contrast, overflow and client scripts.

## Find and run the checks for a subject.

Run from the repository root with .NET SDK 11.0.101 or a later patch. After checkout or an upgrade, restore both the tool and project packages so MSBuild loads the current Inlay targets.

```sh
dotnet tool restore
dotnet restore HyperWidgets.slnx
dotnet inlay doctor
dotnet inlay inspect Hyper.Patch.Combine
dotnet inlay test
dotnet inlay test Hyper.Patch.Combine --project Hyper --no-build
dotnet inlay test Kit.DataGrid --project Hyper.UI --no-build
```

Inspection resolves C# symbols and lists checks with their file and line. Use `[Verifies(typeof(Subject), nameof(Subject.Member))]` when a helper hides the reference.

A focused run builds the selected runner and its dependencies. Use `--no-build` to reuse the compiler index from the full run. After an edit, refresh it with `dotnet inlay test` or run just the owner, for example `dotnet inlay test --project Hyper.UI`.

Use `test` for the complete suite. Running `dotnet test --solution HyperWidgets.slnx` alone skips the generated runners. Use `generate` to open `obj/inlay/Verification.slnx` in an editor. Run it again after adding files. Use `verify` for the Inlay companion build with TRX diagnostics.

| Companion | Execution |
| --- | --- |
| `*.test.cs` | xUnit exercises built assemblies with access to internals and the Hyper generators. |
| `*.source.test.cs` | TUnit compiles the core source with its internal properties and examples. |
| `*.contract.cs` | The compiler checks ordinary C# against Hyper from a separate assembly without friend access. |
| `*.test.mjs` | Node runs the file as `node:test`. An `InlayTest` item in the owning project declares it with `Framework="node"` and the C# type that it verifies. |

The browser scripts in `tests/browser` are `*.test.mjs` companions. Each one calls `suite()` from `tests/browser/support/suite.mjs`, which starts the sample app that the script needs on a free local port, runs the script with `BASE_URL` set, and reports every `PASS` and `FAIL` line as its own case. Build the solution in Release first, then run one suite with `dotnet inlay test KitPage` or `node --test kit.test.mjs` from `tests/browser`. Set `BASE_URL` to use an app that is already running. The scripts stay plain Node programs, so a workflow can still start an app and run `node kit.mjs`. A check that needs HTTP/2 skips itself when no development certificate exists. A suite with a `todo` option reports a known failure without failing the run.

Keep new files beside their subject. Share fixtures under `Hyper.Tests` and keep stored generator output in `Hyper.Tests/Snapshots`. Hyper owns core and generator checks, including tests that use Benchmarks. Hyper.UI owns kit checks. Site owns its sample and documentation checks. Focusing on Site or Hyper.UI avoids building Benchmarks, Demo and Skirmish. Browser checks and benchmarks retain their own commands.

### Act on the feedback after a run

A passing `dotnet inlay test` prints only warnings, totals and feedback. The feedback lists the slow checks, and the findings for tests that your branch adds or changes. Findings never fail the run. Add `--verbose` to see build messages and test logs while a run is in progress.

- `INLAY305` reports setup that several tests repeat. Move it into one named helper or fixture, so that each test shows only what differs.
- `INLAY306` reports a test that acts again after asserting. Split it by behaviour, so that each failure is reported.
- `INLAY307` reports a slow check. Share the expensive setup, or replace a real delay with a controlled clock.
- `INLAY307` also reports every browser file that takes ten seconds or longer, even if your branch didn't change it. Replace fixed waits such as `waitForTimeout(500)` with a wait for the expected state.

When a test needs its sequence or its cost, add `SuppressMessage` with a `Justification`. For a browser file, set `Justification` on its `InlayTest` item. Run `dotnet inlay audit` to review every test.

## Inspecting patches without an HTTP server

`Patch.Ops` exposes every step queued on a `Patch` in insertion order without executing any HTML renderer. This keeps handler unit tests instant and deterministic:

```csharp title="TodoPatchTests.cs"
var patch = Patch.Remove("todo-empty")
    + Patch.Append("todo-list", new TodoItem(added))
    + Patch.Widgets(new TodoSummary(open: 1, done: 0))
    + Patch.Signals(TodoCount, 1);

Assert.False(patch.IsEmpty);
Assert.Equal([
    new PatchOp(PatchOpKind.Remove, "todo-empty"),
    new PatchOp(PatchOpKind.Append, "todo-list"),
    new PatchOp(PatchOpKind.Widget, "todo-summary"),
    new PatchOp(PatchOpKind.Signals, "todoCount"),
], patch.Ops);
```

See [Patches and streams](patches-and-streams.md#testing-page-patches) for details on step phases, `Patch.Combine`, `WithId`, and `WithViewTransition`.

## A patch mirror compares a patched page with a fresh render

The repository’s test support `PatchMirror` renders a page, applies each patch to it and compares the result with a new render. It finds a widget that the app forgot to patch. It also finds an element that renders differently alone than in the page.

```csharp
var mirror = await PatchMirror.Open(services, () => new CountPage(store.Count));
var cost = await mirror.Apply(store.Increment());
await mirror.AssertMatchesFreshRender();
```

`Apply` returns the number of events and bytes that the patch sends. The mirror does not run browser bindings, so a style that `data-style` sets from a signal is not updated. It is in the `Hyper.Testing` namespace of the `Hyper` package.

## Rendering pages and regions in unit tests

Build a `ServiceCollection` with `AddHyper`, execute a `Page` against `DefaultHttpContext`, and inspect both the HTTP status code and rendered UTF-8 HTML:

```csharp title="PageRenderTests.cs"
var services = new ServiceCollection()
    .AddSingleton(new SiteOrigin(new Uri("https://example.test")))
    .AddHyper(options =>
    {
        options.UseHyperUI(Drafting.Theme);
        options.VerifyTemplates = true;
    })
    .BuildServiceProvider();

var http = new DefaultHttpContext { RequestServices = services };
http.Request.Method = "GET";
http.Request.Path = "/";
using var body = new MemoryStream();
http.Response.Body = body;

await new HomePage(services.GetRequiredService<SiteOrigin>()).ExecuteAsync(http);

Assert.Equal(200, http.Response.StatusCode);
var html = Encoding.UTF8.GetString(body.ToArray());
Assert.Contains("Team and invites", html);
```

To test streaming `Deferred` or `[Region]` placeholders incrementally, set `http.Response.Body` to a `System.IO.Pipelines.Pipe` writer (`pipe.Writer.AsStream()`). Read until the placeholder appears, release a `TaskCompletionSource` gate inside your fake data loader, await `ExecuteAsync`, and verify the streamed `<template for="...">` element lands cleanly after the shell.

## Verifying template parity and catching layout bugs

Compiled UTF-8 templates must produce byte-for-byte identical HTML to normal uncompiled widget rendering:

- Enable `options.VerifyTemplates = true` in your test `ServiceProvider` and in `builder.Environment.IsDevelopment()` (or via `HYPER_VERIFY=1`). Every `Component`The repository's test support  renders twice during verification and throws immediately if static baking diverges. See [Compiled templates](templates.md).
- Test invalid layouts explicitly by asserting `Assert.Throws<LayoutException>(...)` and inspecting `ex.Reason` and `ex.WidgetPath`. Note that rendered layout errors redact diagnostic paths unless `Environment.IsDevelopment()` or `options.ShowLayoutErrorDetails = true` is set.

```csharp title="LayoutRuleTests.cs"
var badTree = Scroll(child: Column(children: [
    Expanded(Text("Cannot fill an unbounded scroll axis")),
]));

var ex = await Assert.ThrowsAsync<LayoutException>(() => RenderWidgetAsync(badTree));
Assert.Contains("Expanded", ex.WidgetPath);
```

## Testing routes, authorisation and Native AOT

- **Routes**: Instantiate typed route records directly (`new TodosPage.Toggle(5)`), assert `route.Url` formatting, and call `TodosPage.Toggle.Handle(route, store)` or `TestServer` to verify `MapRoutes()` integration inside its `WithLayout` group. See [Routes](routes.md).
- **Authorisation**: Set `http.User` to a `ClaimsPrincipal` on `DefaultHttpContext`, invoke a `[Region]` `[Load]` host page or minimal API endpoint, and assert `OnUnauthorized()`The repository's test support  renders without leaking protected content.
- **Native AOT smoke checks**: Publish with `-p:PublishAot=true` and `-warnaserror:IL2026,IL3050` in CI to verify every `JsonSerializerContext` type registered in `options.AddJsonTypes(...)` trims without runtime reflection failures.

## Browser checks for contrast, overflow and interactions

Static unit tests cannot evaluate final CSS cascade resolution or rendered viewport pixels. Run the Playwright browser suite to test real Chromium behaviour at desktop (`1440×900` and `1366×768`) and mobile (`390×844`) viewports in light, dark, and `prefers-reduced-motion: reduce` modes:

```sh title="Browser test commands"
cd tests/browser
npm install
npm run test:contrast   # WCAG AA pixel contrast, horizontal overflow and decoded images
npm run test:site       # End-to-end navigation, search modal, API explorer and streams
npm run test:layout     # Live layout constraints and responsive breakpoints
npm run test:semantics  # Accessible roles, names, native tables and top-layer dialogs
```

> [!TIP]
> Always serve the app in Development mode or with self-signed dev certificates (`dotnet dev-certs https --trust`) when running Playwright locally over HTTPS/HTTP/2. See [The kit](kit.md#the-browser-tests-check-the-kit-on-a-desktop-and-a-phone) and [Hosting](hosting.md).
