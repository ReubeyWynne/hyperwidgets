# Routes

A route is a `partial record` that describes one request. The record's properties are the route and query parameters. Hyper generates the URL and endpoint, ASP.NET Core binds those parameters, and the static `Handle` method answers the request.

```csharp
[Route("POST /todos/{Id}/toggle")]
public sealed partial record Toggle(int Id)          // nested in TodosPage in samples/Demo
{
    public static Patch Handle(Toggle route, TodoStore store) => ...;
}

site.MapRoutes();                                        // maps the routes that have no group

Button("Done", onPressed: () => Call(new TodosPage.Toggle(5)));   // @post("/todos/5/toggle")
```

## `[Route("VERB /template")]` marks a record as a route

The pattern is a verb, one space and a template. The verb is `GET`, `POST`, `PUT`, `PATCH` or `DELETE`, and the template starts with `/`. Each record has one `[Route]`, and each verb and template pair is used by one record only.

A placeholder such as `{Id}` matches a property of the record, ignoring case. A placeholder is a plain property name. It can't carry a constraint such as `{id:int}`, a default or a catch-all `{*rest}`, because the property's type already decides how the value is parsed. A template can mix text and a placeholder, as in `/fonts/{Name}.woff2`. It can't contain a query string.

The properties are the record's positional parameters. A positional parameter that isn't in the template is a query parameter. It must be nullable or have a default value, so that a request without it still binds. A placeholder property can't be nullable.

```csharp
[Route("GET /search")]
public partial record Search(string? Q = null, int Page = 1, Sort Order = Sort.Oldest, DateTime? Since = null)
{
    public static IResult Handle(Search route) => ...;
}
```

`Url` writes a query parameter only when its value isn't null. A value that equals its default is still written. The key is the property name with its first letter in lower case, so `Since` is written as `?since=17` and `UserID` as `?userID=5`. Binding accepts the key in any case.

## A property has one of these types

A property is a string, `bool`, `char`, any integer type, `Guid`, `DateOnly`, `TimeOnly`, `DateTime`, `DateTimeOffset`, `float`, `double`, `decimal` or an enum, or the nullable form of any of them. Any other type is error HWR107.

`Url` formats values with the invariant culture and writes dates and times in round-trip format. It escapes path values, query keys and query values with `Uri.EscapeDataString`. Incoming values follow the same binding rules as handwritten minimal APIs.

ASP.NET Core may leave an encoded slash as `%2F` in a path parameter. Hyper passes that value through. Use a query parameter for text that can contain `/` or literal `%2F` if it must round-trip.

## `Handle` answers the request

The record declares one static method called `Handle`. Its first parameter is the record. The generated endpoint constructs that record from values bound by ASP.NET Core. Attributes on `Handle` carry over to the endpoint, and the remaining parameters bind as usual, including services, `Signals`, `CancellationToken`, `HttpContext` and headers.

`Handle` returns one of these types:

| Return type | Result |
|---|---|
| `Page` | A navigation, rendered inside the layouts of the group |
| `Patch` | An SSE response of patches |
| `PatchOrDocument` | A patch for a Datastar request, and a page or a redirect for any other; see [`WithDocument`](patches-and-streams.md#withdocument-names-the-answer-to-a-request-without-datastar) |
| `IResult` | Any other result, such as `Results.NoContent()` |
| `Task<T>` or `ValueTask<T>` of the types above | The same, awaited |
| `IAsyncEnumerable<Patch>` | A live stream |

A stream endpoint wraps the result of `Handle` in `Patch.Stream`:

```csharp
[Route("GET /castle/live")]
public partial record CastleLive
{
    public static IAsyncEnumerable<Patch> Handle(CastleLive route, BoardFeed feed, CancellationToken ct) => feed.Watch(ct);
}
```

A route whose handler lives on another server sets `External = true`. It has no `Handle`, gets no endpoint and still builds URLs:

```csharp
[Route("GET /fonts/{Name}.woff2", External = true)]
public partial record FontRoute(string Name);
```

## A route can sit inside a page class

A route record can be nested in a class, so that a page and its actions stay together. The class and every other containing type must be `partial`, and the generator names the file after the full type name (`CastlePage.Show` becomes `Routes.CastlePage.Show.Route.g.cs`).

```csharp
public partial class CastlePage
{
    [Route("GET /castle/{Id}")]
    public partial record Show(int Id)
    {
        public static Page Handle(Show route, World world) => new CastlePage(world.Castle(route.Id));
    }

    [Route("PUT /castle/{Id}/rename")]
    public partial record Rename(int Id)
    {
        public static Patch Handle(Rename route, Signals signals) => ...;
    }
}
```

The record and its `Handle` must be at least `internal`, because the generated endpoint refers to them. A `private` or `protected` record is error HWR110. The record must be declared `partial`, because the generator adds `Method` and `Url` to it.

## `MapRoutes()` maps the routes of one group

The generator writes `Hyper.Generated.GeneratedRoutes.MapRoutes(this IEndpointRouteBuilder endpoints, string? group = null)`. It maps each non-external route record of the assembly whose `Group` equals the argument. The method is `internal` and belongs to the assembly, so two assemblies that both use routes never clash. A library can publish a public wrapper; see below.

A route has no group unless it sets `Group`. `MapRoutes()` with no argument maps only the routes that have no group, so it never maps a grouped route. A group name that no route uses maps nothing.

```csharp
using Hyper.Generated;

var site = app.MapGroup("").WithLayout((body, _) => new SiteLayout(body));
site.MapRoutes();                                                  // the routes that have no group
```

Call it on a route group to give its routes the group's layout, filters and authorisation. A route that needs other metadata takes it from an attribute on its `Handle`, such as `[Authorize]`. `MapRoutes` also maps lowered `[Load]` and `[Command]` endpoints for `[Region]` records in the matching group; see [Regions](regions.md). The generator maps `External` routes nowhere.

MSBuild writes the endpoint registrations into `obj/` before compiling the app, so ASP.NET Core's Request Delegate Generator can compile them for Native AOT. The pre-build helper does not start the app or ship with it.

The `Hyper.Generators` NuGet package imports the build target automatically. For a source checkout, reference `Hyper.Generators.csproj` as an analyser and import `Hyper.Generators/buildTransitive/Hyper.Generators.targets` in the app project, as the [Skirmish project](../samples/Skirmish/Skirmish.csproj) does.

## A host maps the routes of a referenced library

`GeneratedRoutes` is `internal`, so a host can't call the one in a class library. Set `HyperExposeRoutes` in the library's project file to publish a public wrapper with a name that carries the assembly name:

```xml
<!-- Acme.Shared.Ui.csproj -->
<PropertyGroup>
  <HyperExposeRoutes>true</HyperExposeRoutes>
</PropertyGroup>
```

The generator then adds `Hyper.Generated.AcmeSharedUiRoutes.MapAcmeSharedUiRoutes(this IEndpointRouteBuilder endpoints, string? group = null)`. The name drops dots, dashes and other characters that an identifier can't hold, and it starts each word with a capital letter. It maps the library's route records and lowered `[Region]` endpoints with the same rules as `MapRoutes`.

```csharp
using Hyper.Generated;

site.MapRoutes();                      // the host's own ungrouped routes
site.MapAcmeSharedUiRoutes();          // the library's ungrouped routes
settings.MapAcmeSharedUiRoutes("settings");
```

Two libraries never clash, because each method has its own name. The library compiles its own endpoint registrations, so the Request Delegate Generator and Native AOT work as they do in the host. Apply the build target to the library as you do for an app, and give it the ASP.NET Core framework reference. A library that declares no routes gets no wrapper.

## A route group maps some routes inside another layout

Set `Group` on `[Route]` to map a route separately. A template is an absolute path, so the builder that maps a group must have no path prefix. This is the demo's settings section, which adds `SettingsLayout` inside `SiteLayout`:

```csharp
// samples/Demo/Pages/OtherPages.cs
[Route("GET /settings/profile", Group = "settings")]
public sealed partial record ProfilePage : Page { ... }

// samples/Demo/Program.cs
var site = app.MapGroup("").WithLayout((body, _) => new SiteLayout(body));
site.MapRoutes();                                                  // the ungrouped routes

var settings = site.MapGroup("").WithLayout((body, _) => new SettingsLayout(body));
settings.MapRoutes("settings");                                    // only the routes with Group = "settings"
```

A group name can't be empty or white space (HWR111). Two routes with the same verb and template are still an error (HWR108) even when they are in different groups.

## A route builds its URL and sends its request

Every route record has public `Method` and `Url` properties. `Url` is the escaped path and query string, and `Method` is the verb:

```csharp
new ToggleTodo(5).Url                       // "/todos/5/toggle"
new Search("a b", Page: 2).Url              // "/search?q=a%20b&page=2&order=Oldest"
```

The widget helpers take the record instead of a string:

| Call | Result |
|---|---|
| `Link(route, child)` | A link whose `href` is `route.Url` |
| `InlineLink(route, label)` | A link inside text |
| `Call(route)` | One request with the route's own verb, such as `@post("/todos/5/toggle")`. GET and write requests omit signals by default |
| `Call(route, filter)` | The same request with the signals that a `SignalFilter` names |
| `Submit(route)` | The same request with the named fields of the form around the element, and without the page's signals |
| `Listen(route)` | The stream of a GET route, which the browser closes when the element that opened it leaves the page |
| `Listen(route, reopen: true)` | The same stream, which the browser also opens again whenever it ends |

`Link` loads the destination document by default, including its `<head>`. Pass `navigation: LinkNavigation.Datastar` for a destination that returns a navigation patch. This works with either a route record or a URL string.

`Call`, `Submit` and `Listen` return an `Expr`, so they work wherever an action goes. They also work inside a translated lambda, for a route record that you declare. The source needs no `: IRoute`, because the generator adds it. There the route is a server value, so its URL goes in as a JSON literal, and the verb picks `@get`, `@post`, `@put`, `@patch` or `@delete`. A call that the translator can't bind reports `HW0002`, so a page never ships with a lambda that was skipped without warning:

```csharp
Button("Done", onPressed: () => Call(new TodosPage.Toggle(todo.Id)));
Container(child: feed).Init(() => Listen(new CastleLive()));
Text("Rename").On(Events.Click, () => Call(new CastlePage.Rename(castle.Id)));
```

`Get`, `Post`, `Put` and `Delete` make one request to a URL that has no route record, and `Listen` also accepts such a URL. A route whose `Method` isn't one of the five verbs makes `Call`, `Submit` and `Listen` throw. `Listen` also throws for a write, because the browser may repeat the request.

## These diagnostics report a bad route

All of them are errors; see [Diagnostics](diagnostics.md#typed-routes-hwr100-to-hwr111) for common mistakes and fixes.

| ID | Cause | Fix |
|---|---|---|
| HWR100 | The record, or a type that contains it, isn't `partial` | Add `partial` to the record and to every containing type |
| HWR101 | A route has no `Handle` and isn't external | Add a static `Handle`, or set `External = true` |
| HWR102 | An `External` route has a `Handle` | Delete `Handle`, or remove `External = true` |
| HWR103 | The record has more than one `Handle` | Keep one method called `Handle` and rename the others |
| HWR104 | `Handle` isn't static, or its first parameter isn't the record | Make it `static` and put the record first |
| HWR105 | `Handle` returns an unsupported type | Return `Page`, `Patch`, `IResult`, a `Task` or `ValueTask` of those, or `IAsyncEnumerable<Patch>` |
| HWR106 | A template placeholder has no property of that name | Add the property, or correct the placeholder |
| HWR107 | A property has an unsupported type, a nullable placeholder, or a query parameter with neither a default nor a nullable type | Use a supported type, remove `?` from the placeholder, or add `?` or a default to the query parameter |
| HWR108 | Two routes have the same verb and template | Change one route's verb or template |
| HWR109 | The pattern is invalid: unknown verb, no space, no leading `/`, a query string, a catch-all, a constraint or a repeated placeholder | Write `VERB /template` with plain `{Name}` placeholders |
| HWR110 | The record, a containing type or `Handle` is less accessible than `internal` | Make it `internal` or `public` |
| HWR111 | `Group` is empty or white space | Remove `Group`, or give it a name such as `"settings"` |

## To test a route, call `Handle` and check `Url`

A route is plain code, so a test needs no server for most checks. Call `Handle` with the record and fake services, and assert the result and the URL:

```csharp
[Fact]
public void Toggle_patches_the_row_and_the_summary()
{
    var store = new TodoStore();
    var patch = TodosPage.Toggle.Handle(new TodosPage.Toggle(1), store);

    Assert.Equal(
        [new PatchOp(PatchOpKind.Widget, "todo-1"), new PatchOp(PatchOpKind.Widget, "todo-summary")],
        patch.Ops);
}

[Fact]
public void Url_escapes_the_query()
{
    Assert.Equal("/search?q=a%20b&page=2&order=Oldest", new Search("a b", Page: 2).Url);
}
```

A test that needs binding and the endpoint mapping builds a host, calls `MapRoutes()` and sends a request. `Hyper.Tests/Snapshots/Routes.*` shows the generated code of each kind of route.

## To migrate a route, replace the string with a record

Take this endpoint with a string URL on the client:

```csharp
site.MapPost("/todos/{id:int}/toggle", (int id, TodoStore store) => ...);
Button("Done", onPressed: () => Post($"/todos/{todo.Id}/toggle"));
```

Make it a route record, and delete the `MapPost` line, because `MapRoutes()` maps it:

```csharp
[Route("POST /todos/{Id}/toggle")]
public sealed partial record Toggle(int Id)
{
    public static Patch Handle(Toggle route, TodoStore store) => ...;   // the old lambda's body; route.Id replaces id
}

Button("Done", onPressed: () => Call(new TodosPage.Toggle(todo.Id)));
```

Replace `{id:int}` with `{Id}`, because the property's type is the constraint. Move each query-string parameter to a nullable or defaulted positional parameter. Then search for the old string URLs. No `Get`, `Post` or `Link` call should keep the text of a route's template.

### Render against the page path

A component can return `PagePath(path => NavItem("Guide", route, path == route.Url))` when its output depends on the current page. Hyper evaluates the callback during rendering rather than baking one request into a shared template. For a non-GET action, the path comes from the referring page when available, as with `RenderRequest.PagePath`.
