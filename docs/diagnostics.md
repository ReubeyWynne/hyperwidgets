# Diagnostics

The `Hyper.Generators` package ships Roslyn source generators and analysers that verify templates, browser lambdas, typed routes, and regions at compile time.

## Summary of all diagnostics

| ID | Severity | Source | Summary |
|---|---|---|---|
| `HW0001` | Info | `TemplateGenerator`, `MethodTemplateGenerator` | Component or widget method renders without a compiled template |
| `HW0002` | Error | `ClientGenerator` | Lambda cannot be translated into a Datastar expression |
| `HW0003` | Error | `ClientGenerator` | `[DatastarAttribute]` or `[DatastarAction]` declaration is invalid |
| `HW0004` | Warning | `RawScriptAnalyzer` | Non-constant string passed to `Js(string)` or `Patch.Script(string)` |
| `HWR100` | Error | `RouteGenerator` | Route record or containing type is not `partial` |
| `HWR101` | Error | `RouteGenerator` | Non-external route has no `Handle` method |
| `HWR102` | Error | `RouteGenerator` | `External` route declares a `Handle` method |
| `HWR103` | Error | `RouteGenerator` | Route declares more than one `Handle` method |
| `HWR104` | Error | `RouteGenerator` | `Handle` is not static or its first parameter is not the route record |
| `HWR105` | Error | `RouteGenerator` | `Handle` returns an unsupported type |
| `HWR106` | Error | `RouteGenerator` | Template placeholder has no matching property on the record |
| `HWR107` | Error | `RouteGenerator` | Route property has an unsupported type, nullable placeholder, or required query parameter |
| `HWR108` | Error | `RouteGenerator` | Two routes (or lowered region endpoints) share the same HTTP verb and template |
| `HWR109` | Error | `RouteGenerator` | Route pattern syntax is invalid |
| `HWR110` | Error | `RouteGenerator` | Route record, containing type, or `Handle` is less accessible than `internal` |
| `HWR111` | Error | `RouteGenerator` | Route `Group` is empty or white space |
| `HWP100` | Error | `RegionLowering` | Invalid `[Region]`, `[Load]`, or `[Command]` declaration |
| `HWRBUILD` | Error | `RoutePrebuild` | Prebuild manifest or I/O failure while generating endpoint mappings |

## Templates and browser code (`HW0001` to `HW0004`)

<a id="hw0001"></a>

### `HW0001`: Component cannot compile to a template

`TemplateGenerator` reports `HW0001` (Info) when a `partial record` deriving from `Component` or `Page` uses patterns the static recorder cannot prove safe:

- Nested or generic component records.
- `using` or `await` local declarations inside `Build()` or `Scaffold()`.
- Local variables declared after the first `if` statement, or loops and `switch` statements in `Build()`.
- Over 255 dynamic holes in one component.
- A translated client lambda placed inside a dynamic hole, such as inside a collection spread.

To enable template compilation on a component, move loops or `switch` formatting into helper methods or child components, declare all locals before the first `if`, and keep `Build()` to expressions, local variables, `if`, and `return`. See [Compiled templates](templates.md).

<a id="hw0002"></a>

### `HW0002`: Lambda cannot translate to browser code

`ClientGenerator` reports `HW0002` (Error) when a lambda passed to `.On(...)`, `.Show(...)`, `.ClassWhen(...)`, `.AttrFrom(...)`, `.Style(...)`, `.Init(...)`, `.Every(...)`, `Button(..., onPressed: () => ...)`, `Text(() => ...)`, or `Js(() => ...)` uses unsupported C# syntax, assigns to something other than a signal, or calls `Send(...)` on a type without a valid `[Route]` record.

```csharp
// Error HW0002: LINQ and local mutation cannot run in Datastar expressions
Button("Filter", onPressed: () => Query.Value = Query.Value.Split(' ').First());

// Fix: stick to supported string/Math helpers, signal assignments, or call a server command
Button("Clear", onPressed: () => Query.Value = "");
```

See [Browser code in C#](client-code.md#these-rules-decide-what-a-lambda-can-contain) for the full supported subset.

<a id="hw0003"></a>

### `HW0003`: Invalid Datastar plugin declaration

`ClientGenerator` reports `HW0003` (Error) when a method annotated with `[DatastarAttribute]` or `[DatastarAction]` violates the generator contract:

- Both must be `static partial` methods with no body.
- `[DatastarAttribute("name")]` requires a lowercase kebab-case name (`^[a-z][a-z0-9-]*$`) and must be an extension method whose first parameter is `Widget` and whose return type is `Widget`.
- `[DatastarAction("name")]` requires a valid JavaScript identifier (`^[A-Za-z_$][A-Za-z0-9_$]*$`).

```csharp
// Error HW0003: non-partial or non-Widget return
[DatastarAttribute("pan-zoom")]
public static void PanZoom(this Widget child, Camera camera) { }

// Fix: static partial extension method on Widget returning Widget
[DatastarAttribute("pan-zoom")]
public static partial Widget PanZoom(this Widget child, Camera camera);
```

<a id="hw0004"></a>

## `HW0004`: Raw script string is not a constant

`RawScriptAnalyzer` warns (`HW0004`) whenever `Js(string)` or `Patch.Script(string)` receives a variable, parameter, or interpolated string instead of a compile-time constant literal. Non-constant strings risk cross-site script injection if user input reaches the expression.

```csharp
// Warning HW0004: interpolated variable could break out of quotes or trigger @actions
Button("Greet", onPressed: Js($"alert('{userName}')"));

// Fix: pass a translated lambda so server values serialise as escaped JSON literals
Button("Greet", onPressed: () => Name.Value = userName);
```

If a dynamic raw string already contains only server-validated JSON literals or safe numbers and cannot use a lambda, suppress `HW0004` at that call site with a justification comment.

## Typed routes (`HWR100` to `HWR111`)

Every route diagnostic is a compile error. Fix the declaration on the `[Route]` record before running `MapRoutes()`.

| ID | Cause | Common mistake and fix |
|---|---|---|
| `HWR100` | Record or containing type is not `partial` | Add `partial` to both the outer class and the nested `[Route]` record (`public sealed partial record Show`). |
| `HWR101` | Route has no `Handle` and `External` is false | Add a `public static` `Handle` method, or set `External = true` if another server handles the URL. |
| `HWR102` | `External = true` route has a `Handle` | Delete `Handle`, or remove `External = true`. |
| `HWR103` | Multiple `Handle` methods on one route | Keep exactly one method named `Handle`. |
| `HWR104` | `Handle` is instance or wrong parameter order | Make `Handle` `static` and put the route record type as its first parameter. |
| `HWR105` | Unsupported `Handle` return type | Return `Page`, `Patch`, `IResult`, `Task<T>`, `ValueTask<T>`, or `IAsyncEnumerable<Patch>`. |
| `HWR106` | `{Placeholder}` has no record property | Add a matching positional property to the record (case-insensitive) or fix the template spelling. |
| `HWR107` | Invalid route property | Use supported primitive/date/enum types; make path placeholders non-nullable (`int Id`) and query parameters nullable or defaulted (`int Page = 1`). |
| `HWR108` | Duplicate verb and template | Ensure each verb + path pair is unique across all `[Route]` records and lowered `[Region]` commands in the assembly. |
| `HWR109` | Invalid pattern string | Write `"VERB /path"` where VERB is `GET`, `POST`, `PUT`, `PATCH`, or `DELETE`, with no `?query`, no `{*catchAll}`, and no `{id:int}` inline constraints. |
| `HWR110` | Type or `Handle` is `private` or `protected` | Mark the record, all containing types, and `Handle` as `internal` or `public`. |
| `HWR111` | `Group` is empty or white space | Omit `Group` for the ungrouped set, or supply a non-empty name such as `Group = "settings"`. |

See [Routes](routes.md) for examples of valid route records and nested page handlers.

## Regions (`HWP100`)

<a id="hwp100"></a>

`RegionLowering` reports `HWP100` (Error) when a `[Region]` component breaks lowering or parameter rules:

- **Declaration shape:** Must be a concrete, non-generic, top-level, at least `internal` `partial record` deriving from `Region`. Nested or `file`-local records are rejected.
- **Template and parameters:** Route placeholders must match required non-nullable positional parameters of supported route types. Remaining positional parameters become query parameters and must be nullable or have default values. `Handle` cannot be used as a parameter name, and `Group` cannot be empty or white space.
- **`[Load]` method:** Must exist once, be a non-generic instance method returning `Widget`, `Task<Widget>`, or `ValueTask<Widget>`. It cannot take `HttpResponse` (streaming headers flush first) or `Signals` (pass query state on the `[Region]` record or read signals in a `[Command]`), and primitive parameters without `[FromServices]` / `[FromKeyedServices]` are rejected because route/query parameters belong on the region record.
- **`[Command]` methods:** Must be non-generic instance methods returning `Page`, `Patch`, `IResult`, their `Task`/`ValueTask` wrappers, or `IAsyncEnumerable<Patch>`. Verb must be `POST`, `PUT`, `PATCH`, or `DELETE` with a subpath starting with `/`. Method names cannot collide with `Refresh` or generated `__*Route` members, and command path parameters cannot duplicate region record parameters.

See [Regions](regions.md) for valid `[Region]`, `[Load]`, and `[Command]` examples.

## Build and prebuild (`HWRBUILD` and `CS8785`)

- **`HWRBUILD`:** Emitted by the prebuild route tool (`Hyper.Generators.dll`) if the manifest file written during MSBuild is unreadable or malformed. Running `dotnet clean && dotnet build` rebuilds the manifest cleanly.
- **`CS8785`:** Roslyn reports `CS8785` only as a warning if a source generator throws an unhandled exception, which can leave an app compiling without generated routes or templates. Adding `<WarningsAsErrors>$(WarningsAsErrors);CS8785</WarningsAsErrors>` to your project turns generator failures into immediate build errors.

## Runtime error correlation

Hyper assigns one correlation ID to every failing request so viewers can quote a reference that matches the server log entry.

- **ID source:** Hyper uses `Activity.Current.TraceId` when an active trace exists, otherwise `HttpContext.TraceIdentifier`, and otherwise a new 16-character lowercase hex ID cached for the request.
- **Viewer message:** Error screens and default failed `Deferred` or `Region` sections append `Reference: <id>` in both production and development.
- **Retry control:** Failed `GET` `Deferred` sections and `Region` reads include a `Retry` button (`data-hyper-retry`) beside `Reference: <id>` so the viewer can repeat the same read. Failed writes never replay automatically.
- **Response header:** Hyper writes `X-Correlation-Id: <id>` whenever the response has not yet started.
- **Structured logs:** Errors log the exception with `{CorrelationId}` under `Hyper.Layout`, `Hyper.Deferred`, `Hyper.Page`, `Hyper.Patch`, or `Hyper.Stream`.
- **Stream failures:** An unhandled exception in a `Patch.Stream` feed logs under `Hyper.Stream` and sends the generic error screen instead of ending silently or leaking exception details.
- **Opt out of display:** Set `options.ShowErrorCorrelationId = false` inside `AddHyper(...)` to omit `Reference: <id>` from rendered messages while keeping `{CorrelationId}` in server logs and `X-Correlation-Id` on pre-start responses.
