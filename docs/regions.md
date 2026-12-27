# Regions

A `[Region]` is a self-contained widget that owns its own `[Load]` query and `[Command]` write endpoints. You can mount the same region on any page, layout or overlay, and Hyper coordinates streaming SSR, refreshes and mutations by its DOM element.

```csharp title="ReleasesRegion.cs"
[Region("/regions/releases/{Scope}")]
public sealed partial record ReleasesRegion(string Scope, string? Sort = null) : Region
{
    protected override Widget Placeholder() =>
        Text("Loading releases...", style: TextStyle.Muted);

    [Load]
    public Widget Load(ReleaseCatalog catalog) =>
        Column(spacing: 12, children: [
            Row(spacing: 8, children: [
                Button("Version", onPressed: Actions.Refresh(this with { Sort = null })),
                Button("Size", onPressed: Actions.Refresh(this with { Sort = "size" })),
            ]),
            ReleaseTable(catalog.For(Scope, Sort)),
        ]);
}
```

Drop `new ReleasesRegion("kit")` into `KitPage` and `new ReleasesRegion("all")` into `ReleasesPage`. Both pages render the region during SSR and share its endpoints without duplicating handlers.

## Declaration and route parameters

Mark a concrete, top-level, at least `internal` `partial record` subclass of `Region` with `[Region("/path/{Param}")]`. Positional parameters that appear in the template are required non-nullable path parameters. Positional parameters left out of the template become query parameters, so each must be nullable or have a default value:

```csharp
[Region("/regions/orders/{Scope}")]
public sealed partial record OrdersTable(string Scope, string? Sort = null, int Page = 1) : Region
```

Optional `Group` on `[Region]` maps the region's lowered `[Load]` and `[Command]` endpoints with `endpoints.MapRoutes("group")` instead of `endpoints.MapRoutes()`.

## `Key`, `DefaultKey` and `RefreshUrl`

Hyper derives `DefaultKey` from the template's path segments only, ignoring query parameters, so sorting or paging refreshes keep the same outer container in the DOM (`#regions-releases-kit` for `/regions/releases/kit`).

- Override `Key` from path parameters (for example `Key => Scope == "kit" ? "kit-releases" : $"releases-{Scope}"`) if you want a custom id or mount multiple regions safely.
- Never pass `Key` in an object initialiser (`new MyRegion(...) { Key = "x" }` throws `NotSupportedException`), because both SSR and commands derive the same key from path parameters.
- `RefreshUrl` builds the GET path plus escaped query string used for lazy loads and `Actions.Refresh()`.

> [!WARNING]
> Keep `Key` stable across query-parameter updates. Changing path parameters inside `Actions.Refresh(...)` throws `ArgumentException` because refreshes must target the already-mounted region element.

## `[Load]` and `RegionLoad`

Every region declares one non-generic instance method marked `[Load]`. It returns `Widget`, `Task<Widget>` or `ValueTask<Widget>` and runs both during SSR and when a GET refresh hits the generated endpoint.

Parameters on `[Load]` bind HTTP context and DI services (`HttpContext`, `HttpRequest`, `ClaimsPrincipal`, `IServiceProvider`, `CancellationToken`, `[FromServices]`, `[FromKeyedServices]`, or service classes). Route and query parameters belong on the `[Region]` record itself rather than on `[Load]`. `[Load]` also rejects `HttpResponse` and `Signals`.

Set `LoadMode` when mounting a region:

- **`RegionLoad.Stream` (default):** renders `Placeholder()` immediately in the SSR shell and streams `[Load]` output into `#<key>-content` as a `<template for>` that the browser, or `hyper.js` where the browser lacks support, moves into place. Set `StreamSections = false` on a `Page` to wait for all sections before sending HTML.
- **`RegionLoad.Lazy`:** renders `Placeholder()` with a `data-init` that reads `RefreshUrl` through the region coordinator, and skips `[Load]` during SSR. The browser requests `RefreshUrl` once the element mounts.

## `Height` and `Replace(Widget)`

`Replace(Widget)` wraps the widget inside `#<key>-content` and patches only the inner content container, leaving the outer `[data-hyper-region]` wrapper mounted in the DOM.

By default (`Height => null`), a region sizes to its content cleanly in columns and pages. Override `Height` to a finite `Length` (such as `Height => 200` or `Height => Length.Percent(50)`) when you want a bounded viewport for `Expanded` or `Scroll` children. `Length.Infinity` is invalid because SSR and `Replace(...)` must share matching height rules.

## `[Command]` endpoints and `Actions`

Add write handlers directly on the region with `[Command("VERB /subpath")]`, where the verb is `POST`, `PUT`, `PATCH` or `DELETE` and the subpath starts with `/`:

```csharp title="TodosRegion.cs"
[Region("/regions/todos")]
public sealed partial record TodosRegion : Region
{
    [Command("POST /")]
    public IResult Add(Signals signals, TodoStore store) => ...;

    [Command("POST /{id}/delete")]
    public Patch Delete(int id, TodoStore store) => ...;
}
```

The generator lowers each command to a route relative to the region's template (`POST /regions/todos`, `POST /regions/todos/{id}/delete`) carrying the region's path and query parameters. Commands do not invoke `[Load]` and resolve only the services declared on the command itself.

### Signal parameters

Refreshes and retries send no signals. A command sends only the static signals bound to its parameters. A command taking `Signals` receives all static `Signal<T>` fields and properties declared on its region, including private members. Names starting with `_` stay in the browser. A command with no signal inputs sends an empty object.

When upgrading, move any shared signal a command reads through `Signals` onto the region or expose it there as a static property. Rebuild the app so generated actions and the browser runtime use the same request format.

A command parameter that has the same name as a static `Signal<T>` member of the region (ignoring case) receives that signal's value. The generator reads it from the request's signals, so the command takes plain values and a unit test calls it with plain arguments:

```csharp
private static readonly Signal<string> Tag = new("releaseTag");

[Command("POST /")]
public Patch Submit(string tag) => ...;
```

The parameter's type must be the signal's `T`, or `Nullable<T>` when `T` is a value type. Anything else raises `HWP100`. A signal that the request left out gives `""` for a non-nullable `string`, an empty array for a non-nullable array, and `default` for other types, so declare the parameter nullable when the command needs to see that it was missing. Route placeholders take precedence over signal names, and a parameter with an attribute is never treated as a signal. A command can still take `Signals` itself, and the injected parameters share that instance.

### Fallible side effects with `Patch.Maybe`

`Patch.Maybe(attempt, succeeded, failed)` runs the `attempt`, for example decoding an upload with `ReadBytes()`, and passes its value to `succeeded`. An exception from `attempt` goes to `failed` instead of becoming a 500 response. Cancellation still propagates, and exceptions from `succeeded` and `failed` are not caught, so a bug in a view surfaces:

```csharp
if (manifest?.FirstOrDefault() is not { } file)
    return Replace(BuildForm(manifestError: "Choose a manifest file to upload."));

return Patch.Maybe(
    file.ReadBytes,
    bytes => Replace(BuildForm(confirmation: Notice(bytes.Length))),
    _ => Replace(BuildForm(manifestError: "The manifest could not be read.")));
```

Inside the region, use `Actions` to wire events:

- **`Actions.Refresh()`** fetches the current region URL and patches `#<key>-content`.
- **`Actions.Refresh(this with { Sort = "size" })`** fetches the updated state while checking that `target.Key` matches `this.Key`. Changing path parameters that alter `Key` throws `ArgumentException`.
- **`Actions.Refresh(this with { Sort = "size" }, history: true)`** also copies the refresh URL's query string to the page address with `history.replaceState`, after the refresh finishes. A reload or a shared link then restores the state that the viewer sees, if the page's route reads the same query parameters. The page's whole query string is replaced, and the Back button is not changed.
- **`Actions.<Command>(...)`** calls the command route with its subpath arguments while keeping the region's path and query parameters.

A command can return `Patch`, `Page`, `IResult`, their `Task` or `ValueTask` wrappers, or `IAsyncEnumerable<Patch>`. Return `Replace(widget)` for a whole-content swap or sparse `Patch.Append` / `Patch.Widgets` / `Patch.Remove` edits for minimal DOM patches. Chain `.WithViewTransition(this)` onto a `Patch` inside a `[Command]` handler to scope a view transition to that region's mounted DOM element rather than the whole document.

## Authorisation and errors

Authorisation attributes (`[Authorize]`, custom `IAuthorizeData` attributes, `[AllowAnonymous]`) and endpoint attributes (such as `[EnableRateLimiting]`) placed on the `[Region]` class forward to `[Load]` and every `[Command]`, with method attributes taking precedence.

During SSR and streamed loading, Hyper checks the `[Load]` policies via `AuthorizeAsync` unless `[AllowAnonymous]` overrides them:

- Unauthorised requests skip `[Load]` and render `OnUnauthorized()` (or a default access-denied message inside the region container, with no retry button).
- Exceptions and `HyperOptions.SectionTimeout` expirations during `[Load]` (both initial SSR and generated `GET` refresh endpoints via `ReplaceLoadAsync`) render `OnError(error)` or a default error alert carrying `Reference: <id>` and a `Retry` button (`data-hyper-retry`) that sends the same `GET` request.
- If a `GET` refresh or lazy load fails at the network or HTTP layer before returning HTML, `hyper-regions.js` leaves the page URL unchanged and shows an alert with a `Retry` button below the content, which stays as it was. The region sends that alert in a hidden element, `<div hidden data-hyper-error>`, and the script only removes `hidden`, so it builds no markup. Override `OnClientError()` to change its text or look. Failed `[Command]` writes never show an automatic retry and never replay.

## Client concurrency rules

When `MapHyperAssets()` is active, Hyper serves `/_hyper/hyper-regions.js` (and preloads Datastar) with the browser's region coordinator:

- **Reads abort earlier reads:** triggering `Actions.Refresh()` aborts any earlier in-flight read on the same DOM element.
- **Writes supersede reads and queue strictly:** triggering `Actions.<Command>(...)` aborts any pending read, snapshots the selected signals without creating reactive subscriptions, sets `aria-busy="true"` on the region element, and chains behind any earlier in-flight write with no retries.
- **No stale overwrite:** while any write is pending, subsequent reads for that region are dropped so an older snapshot cannot overwrite a mutation.
- **Cleanup on unmount:** removing the `[data-hyper-region]` element aborts pending reads.

## `Component` vs `Region` vs `Deferred`

| Type | Best for | State and endpoints |
|---|---|---|
| `Component` | Pure presentation and fast compiled templates | Takes explicit data only, builds HTML synchronously |
| `Region` | Reusable interactive blocks shared across pages | Owns `[Load]` query, `[Command]` endpoints and client coordination |
| `Deferred` | One-off slow section embedded inside a single page | Loads asynchronously during SSR without its own refresh or command endpoints |

## Diagnostics

| ID | Cause | Fix |
|---|---|---|
| `HWP100` | Invalid `[Region]`, `[Load]` or `[Command]` declaration, bad parameter, conflicting name, or unsupported return type | Follow the diagnostic message on the marked declaration, method or parameter; see [Diagnostics](diagnostics.md#hwp100) |
| `HWR108` | Duplicate HTTP verb and route template across two routes, a route and a region, or two regions | Change one verb, template or command subpath |

