# Patches and streams

An action changes the app's state and returns the new representation. Hyper sends that representation as Datastar patches over server-sent events. This page covers the ways to build a `Patch`: the three kinds of source, list edits, signals and scripts, `Deferred` sections, streams, and tests.

A `Patch` is an immutable value. Every factory is static, and `+`, `Patch.Combine`, `WithViewTransition` and `WithId` return a new patch and leave the old one unchanged. `Patch.None` is the empty patch, and `IsEmpty` tells whether a patch has no steps.

## A patch takes its elements from a widget, a page element or the whole page

The app knows what changed, because it changed it. It chooses one of three sources:

| Source | What renders | What goes on the wire | Cost |
|---|---|---|---|
| `Patch.Widgets(widgets)` | Each widget renders alone, without the page or its layouts | One element for each widget, morphed into the element with the same key | The cheapest: nothing else renders |
| `Patch.PageElements(page, keys)` | The whole page renders inside its layouts | Only the elements with those keys | A full page render, but a small response |
| `Patch.WholePage(page)` | The whole page renders inside its layouts | The whole `app` element, morphed in place | A full page render and a full response |

`Widgets` is the default choice. `PageElements` is a cheap way to say what changed when rendering the elements alone would be wrong or awkward, and it costs one page render. `WholePage` is for a full resync.

### A widget alone

A component with a `Key` renders an element with that `id`. A patch of widgets renders only those widgets:

```csharp title="TodoEndpoints.cs"
site.MapPost("/todos/{id:int}/toggle", (int id, TodoStore store) =>
{
    var todo = store.Toggle(id);
    return Patch.Widgets(new TodoItem(todo), new TodoSummary(store.Open, store.Done)).WithViewTransition();
});
```

Null items are skipped, and an empty call gives `Patch.None`. A widget without a key throws, and so does a key that appears twice in one call. Each message names the widget.

A patched widget renders without the page around it, so **its element must render the same alone as inside the page**. Three rules make that true for most widgets:

- **Fill classes name what the element fills, not how.** An element that fills its width gets `hw-fw`, and one that fills its height gets `hw-fh`, in a column, a row or a grid alike. The parent's CSS decides what filling means there.
- **A Stack places its children with its own CSS.** It doesn't put a class on each child, so a child renders the same alone.
- **Theme tokens and text styles reach an element through CSS inheritance**, so a widget alone uses the same tokens as in the page.

> [!TIP]
> Never patch an element wrapped directly by `Expanded` or `Flexible`, because its flex factor belongs to the parent layout. Patch an inner keyed element instead, or patch the whole list container when transitioning between empty and non-empty states. `Hyper/SkirmishPatch.test.cs` shows how to assert patch-to-full-render parity in unit tests.

### Elements of a page render

`Patch.PageElements` renders the whole page again inside its layouts and sends only the elements with the named keys:

```csharp
site.MapPost("/todos/{id:int}/rename", (int id, string title, TodoStore store) =>
{
    store.Rename(id, title);
    return Patch.PageElements(new TodosPage(store.All()), TodoItem.KeyFor(id), "todo-summary");
});
```

The page renders inside the same layouts that the browser already shows, because the action lives in the same route group as its page. Every sent element therefore gets the same layout context and CSS as in the full page.

A patch can name only one page. Adding two patches that name different pages throws.

### The whole page

`Patch.WholePage(page)` renders the page inside its layouts and morphs the whole `app` element. It changes neither the title nor the URL. It suits a stream that has fallen behind and must resync, as in the live example below.

## Returning a page navigates, WholePage refreshes in place

An endpoint can return a `Page` directly, and what the browser receives depends on the request:

| What the endpoint returns | A normal request | A Datastar request |
|---|---|---|
| A `Page` | A full HTML document | A navigation patch: the `app` element, the new title, and a script that pushes the new URL |
| `Patch.WholePage(page)` | The `app` element as a patch, never a document | The `app` element only. The title and the URL stay as they are |

A patch is always sent as events. Return a `Page` for a link click or a redirect to another page. Send `Patch.WholePage` to refresh the page that the viewer is already on. A stream that sent a title and URL change on every resync would put a new history entry in the browser for each one, which is why `WholePage` leaves both alone.

When separate requests update the same part of a page, a refresh can read the list before an add and arrive after the append patch. The refresh can then remove the new row from the browser until the next load, even though the row was saved. A patch's SSE event ID is a stream resume cursor. It does not order updates across requests. A `[Region]` handles this in the browser: commands abort pending reads and queue writes per mounted element; see [Regions](regions.md).

## `Page.StatusCode` sets the status of a page load

A page answers `200` unless it overrides `StatusCode`. A page that says that something is missing, or that the viewer may not see it, returns the matching code:

```csharp
public sealed record NotFoundPage : Page
{
    public override string Title => "Not found";
    public override int StatusCode => StatusCodes.Status404NotFound;
    protected override Widget Scaffold() => Text("Nothing lives here.");
}
```

A Datastar navigation, such as a link with `navigation: LinkNavigation.Datastar`, always answers `200`. The browser's fetch drops the body of a failed response, so the page would not appear. A layout error still answers `500` on a full page load.

## `Patch.Redirect` sends the browser to another page of the app

`Patch.Redirect(new PlayPage(token))` and `Patch.Redirect("/play")` take a route or a path on this server. A Datastar request gets a script that calls `location.assign` with the URL as a JSON string, so a full page loads. A request without Datastar gets `303 See Other` with a `Location` header.

The path must start with one slash. An absolute URL, a path that starts with `//` or `/\`, and a path with a control character throw `ArgumentException`, so a redirect cannot leave the site through user input.

## `WithDocument` names the answer to a request without Datastar

A patch changes a page that is already open. A page load, a shared link and a form post without script have no open page, so a browser would show the patch's events as text. `WithDocument` gives those requests a page, `WithDocumentAt` leads them to a route, and Datastar requests still get the patch:

```csharp
// A search shows the same state as a full page.
return Patch.Widgets(Results(route)).WithDocument(new SearchPage(route));

// A saved form leads to the page that shows the result.
return Patch.Widgets(Address(customer)).WithDocumentAt(new ShowCustomer(customer.Id));
```

| The call | What a request without Datastar receives |
|---|---|
| `WithDocument(page)` | The full page, with its own `StatusCode` |
| `WithDocumentAt(route)` | `303 See Other` to the route, so a reload can't send the form again |

These rules apply:

- **Only the answer that is sent renders.** The handler still runs once for both kinds of request, so data that it loads for the patch is also loaded for a request that gets the document.
- **The result is a `PatchOrDocument`, not a `Patch`.** You can't add it to a patch or send it in a stream. A test reads its `Patch` and `Document` properties.
- **The response carries `Vary: Datastar-Request`**, so a cache keeps the two answers apart.

`WithDocument` doesn't make a whole page work without script; see [what needs script](#hyper-needs-script-for-full-behaviour).

In development, Hyper logs a warning under `Hyper.Patch` when a request without Datastar gets a patch that names no document.

## `Patch.PushUrl` records the state of a partial update in the address bar

A patch that updates part of a page, such as a data grid after a sort click, leaves the address bar as it was, so reload, Back and a shared link lose the new state. Add `Patch.PushUrl(route)` to the patch to push a history entry for the URL that shows this state:

```csharp
public static PatchOrDocument Handle(GridView route)
{
    var changes = Patch.Widgets(Summary(route), Grid(route)) + Patch.PushUrl(route);
    return changes.WithDocument(new KitPage(Grid: route));   // a page load, reload or shared link renders the same state in full
}
```

The click sends only the grid, not the page. `PushUrl` adds no entry when the browser is already at the URL, as after Back or Forward, and it follows the rules of `Patch.Redirect` for the path: one leading slash, no `//`, `/\` or control characters. Returning a `Page` also pushes the URL, but it renders and sends the whole `app` element.

## URL, scroll, focus and history

Links load documents by default. To migrate a link whose destination deliberately returns a navigation patch, pass `navigation: LinkNavigation.Datastar`. Enhanced link requests send no signals by default. A dual-mode filter route using `WithDocument` or `WithDocumentAt` should be reached from another page by a document link; use Datastar requests for its in-page patches. `http.IsDatastarRequest()` exposes the same request check used by Hyper.

Every navigation update emits a `hyper:navigate` event on `window` with `{ type, scope, previousUrl, url }`. `type` is `push` when Hyper pushes a URL and `pop` on `popstate`. `scope` is `'page'` for a returned `Page` and `'patch'` for `Patch.PushUrl`.

| Action | URL | Scroll position | Focus |
|---|---|---|---|
| Plain patch (`Patch.Widgets`, `Append`, etc.) | Unchanged. | Unchanged. | Preserved by DOM morphing if the focused element keeps its key. |
| `Patch.PushUrl` | Pushes a history entry when path or query differs (`scope: 'patch'`). | Unchanged. `AppShell` ignores `scope: 'patch'`, so sorting or paging a grid keeps `.ui-shell-body.scrollTop` where it was. | Preserved by DOM morphing if the focused element keeps its key. |
| `Patch.WholePage` | Unchanged (title unchanged too). | Unchanged. | Preserved by DOM morphing if the focused element keeps its key. |
| Returned `Page` (link click) | Updates title and pushes a history entry when path or query differs (`scope: 'page'`). | `AppShell` resets `.ui-shell-body.scrollTop` to `0` when the URL changes without a fragment (`#hash`). | Preserved if the focused element keeps its key across the morph; otherwise released by the browser. |
| Back / Forward (`popstate`) | Updated by the browser before `hyper:navigate` fires with `type: 'pop'`. Hyper fetches the URL as a Datastar patch without adding a history entry. | Left to the browser's `history.scrollRestoration`. Inside `AppShell`'s own scrolling container (`.ui-shell-body`), Hyper leaves the current scroll position alone because the document itself does not reload. | Preserved when the active element keeps its key across the morph. |
| Reload | Unchanged. | Restored by the browser via `history.scrollRestoration` for the document scroll container. | Moves to `document.body` because the browser starts a new document. |

Back, Forward and reload always re-request the URL from the server, so URL-encoded state (path, query parameters such as sort, filter and cursor) is restored by the server. Ephemeral client-only signals and unsaved form input that are not encoded in the URL or stored separately are not restored across a reload.

```csharp
[Route("GET /orders")]
public static PatchOrDocument Handle(OrdersQuery query)
{
    var changes = Patch.Widgets(OrdersSummary(query), OrdersGrid(query)) + Patch.PushUrl(query);
    return changes.WithDocument(new OrdersPage(query)); // Reload and shared links render the same state.
}
```

## Write actions never retry after a network error

`Post`, `Put` and `Delete`, and `Call` for a route that isn't `GET`, emit `{retry: 'never', retryMaxCount: 0}` (matching `hyper-regions.js`). Datastar checks `retry: 'never'` on HTTP error statuses and `retryMaxCount: 0` on network errors. A dropped response, CORS challenge or network error therefore sends a write once instead of replaying it later under Datastar's default `retry: 'auto'`.

## A `Key` names an element and is checked when you write it

A key becomes the element's DOM id, which patches and overlay commands use to find it. `Key` is a value object that accepts 1 to 128 ASCII letters, digits, hyphens and underscores, so a mistake such as `key: "todo 1"` throws where you wrote it. A string converts to a `Key` implicitly, which keeps `key: "todo-1"` and `override Key? Key => "todo-1"` as short as before.

Data needs cleaning first. `Key.From("0.1.0-alpha.4")` replaces each run of invalid characters with one hyphen and returns `0-1-0-alpha-4`. `Key.Then("row")` adds a checked suffix. A region's default key comes from its route path through `Key.From`, so `/regions/todos` becomes `regions-todos`.

## An insert takes several items and keeps their order

`Append`, `Prepend` and `After` take one or more items, and the items end up in the order that you give them:

```csharp
Patch.Append("todo-list", new TodoItem(a), new TodoItem(b))   // a, then b, at the end of the list
Patch.Prepend("todo-list", new TodoItem(a), new TodoItem(b))  // a, then b, at the start of the list
Patch.After(TodoItem.KeyFor(3), new TodoItem(a), new TodoItem(b))
Patch.Remove(TodoItem.KeyFor(oldId), TodoItem.KeyFor(otherId))
```

Hyper sends each later item after the previous one. A loop that inserted each item after the same sibling would reverse them.

Insert items render as standalone widgets. Give the list a stable key and keep its container mounted when it is empty. Give the empty-state message its own key so the first insert can remove that message and append just the new row. The Todos demo also patches the summary and clears the input signal. Its response size stays roughly constant as the list grows.

Inserts and removals are separate events, which apply without animation. To animate a new or removed item, patch its whole list by key.

## Signals and scripts run in the browser

```csharp
Patch.Signals("_home", new Dictionary<string, string?> { ["t5"] = "38k" })
Patch.Signals(count, 3)                 // a typed signal and its value
Patch.Signals(clientSignals)            // a ClientSignals value
Patch.Script("document.title = 'Done'")
```

`Patch.Signals(group, values)` merges values into a signals group, and `null` removes an entry. Two patches that name the same group merge their values when you add them, and a later group object replaces an earlier one. A page declares the group's first values with `.Signals(group, values)`, and widgets show them through signal lambdas. A count that ticks every second then sends a few bytes of JSON and no HTML.

`Patch.Run(command)` runs a dialog or popover command, the same value that a button takes as `command`. A handler closes the dialog of a saved form with it:

```csharp
return Patch.Append("orders", new OrderRow(order)) + Patch.Run(Command.Close("add-order"));
```

A command that has nothing to do, such as closing a dialog that is already closed or missing, does nothing. `Patch.Ops` lists it as a `Command` with the key of its target.

`Patch.Script(code)` runs code in the browser. Hyper appends an element whose `data-init` runs the code, so it works under the page's script nonce.

## A patch applies its steps in phases

Hyper applies a patch in four phases, whatever the order in which you added the steps:

1. The keyed elements or the whole app from the page render.
2. The widget steps, in the order that you added them.
3. The signals.
4. The scripts and commands, in the order that you added them.

A script therefore sees the elements and signals of its own patch.

## `WithViewTransition` and `WithId` return a copy with one more setting

- `.WithViewTransition()` asks Datastar to apply the elements inside one view transition on the document. `.WithViewTransition(key)` runs it on the element with that key instead, with `element.startViewTransition()`, so only that subtree is captured, the element's own `overflow` clips the animation, open popovers and dialogs stay above it, and the rest of the page stays interactive. `.WithViewTransition(this)` in a `Region` handler scopes the transition to that region. A browser without element-scoped transitions applies the patch without animation. `.ViewTransition(name)` on a widget names its element, so that it slides from its old box to its new one.
- `.WithId(id)` makes `id` the SSE event id, which Hyper writes after the patch. A browser that reconnects sends the last id it received as `Last-Event-ID`. When you add patches, the last id that was set wins.

## A `Deferred` section loads after the rest of the page

A `Deferred` section renders a placeholder at once and loads its content afterwards:

```csharp
Deferred("report", ct => reports.LoadAsync(account, ct), ReportView, placeholder: ReportSkeleton())
```

These rules decide how a section reaches the browser:

1. A full page load writes the page with its placeholders and flushes it. The response stays open, and each section follows as soon as it has loaded, in whatever order the sections finish. The shell wraps each placeholder in `<?start name="key">` and `<?end>`, and each section is a `<template for="key">`, so a browser with out-of-order streaming swaps it in while it parses, without script. Other browsers parse the markers as comments, and `hyper.js` moves the content into the placeholder.
2. A link click and a patch that renders a page send their elements with placeholders first, then each section as a patch of its own.
3. The content renders with the layout context that the placeholder had, so its CSS is the same as in a page that waited. The placeholder and the content must therefore fill the same axes, or the section shows a layout error.
4. A section that fails, or that takes longer than `HyperOptions.SectionTimeout`, shows an error in its place. The rest of the page is unaffected.
5. A page that sets `StreamSections` to false waits for every section and sends the finished page. The tests check that the result is byte-for-byte the same as a streamed page after the templates have been applied.
6. A patch loads only the sections inside the elements that it sends. A section elsewhere loads only when a requested key isn't found outside it.

### Hyper needs script for full behaviour

Support for browsers with script turned off is welcome where it is cheap, but it isn't a goal. Don't slow down or complicate pages for it.

| Part | Without script |
|---|---|
| `Link`, and forms that post natively, such as `Kit.PostForm` | Work. `WithDocument` gives these requests a page or a redirect |
| `Deferred` sections and streamed regions | Load only in browsers with native `<template for>`. Other browsers keep the placeholder, because the fallback is in `hyper.js` |
| `RegionLoad.Lazy` regions | Keep the placeholder, because the browser never requests the content |
| `Call`, `Submit`, region commands and live streams | Do nothing |

The server can't detect these browsers, because a first page load looks the same with and without script. A page that must show its sections without script can set `StreamSections` to false, which makes every visitor wait for them.

### A skeleton can reuse the layout of a deferred section

Pass a cheap example to `Skeleton` when the section has a predictable layout. Keep the title outside the skeleton so that readers can identify the section while it loads.

```csharp
static Widget Summary(string title, string detail) =>
    Column(spacing: 8, children: [Text(title), Text(detail)]);

Deferred("summary", ct => reports.LoadAsync(account, ct),
    report => Summary(report.Title, report.Detail),
    placeholder: Skeleton(Summary("Monthly report", "Sales by region for the last month")));
```

The browser lays out the same rows, columns, padding and constraints. Text becomes blank runs with approximate lengths. Images reserve their aspect ratio without fetching a resource. Controls become inert blocks. The projection discards keys, custom classes, event handlers and links. CSS overrides and real content can change the final height.

`Skeleton` builds each component it encounters, so keep data access in the loader. It visits only the placeholder of a nested `Deferred`. An unknown widget becomes a single line. Supply an example layout for a custom leaf with `Skeleton(view, fallback: node => node is Chart ? SizedBox(height: 180, child: Text("Chart")) : null)`. The fallback also goes through the projection.

For read-only inspection, `widget.LayoutChildren()` returns direct children in declaration order and skips null slots. It never calls a component builder or a deferred loader. Components and unknown widgets have no visible children until the application supplies their composition.

The [ordered streaming benchmark](ordered-streaming.md) compares nested `Deferred` sections with a flat writer and measures how document length affects layout.

## `Patch.Stream` keeps one response open and sends patches as work progresses

The simplest stream is an `IAsyncEnumerable<Patch>`. The import demo starts a job in a singleton, and the running panel opens a progress stream with `.Init(Listen(url))`. The stream re-renders the panel on each change and ends with the final state:

```csharp
site.MapGet("/imports/{id:int}/progress", (int id, ImportJobs jobs) => Patch.Stream(_ => Progress(id, jobs)));

static async IAsyncEnumerable<Patch> Progress(int id, ImportJobs jobs, [EnumeratorCancellation] CancellationToken ct = default)
{
    if (jobs.Find(id) is not { } job)
    {
        yield return Patch.PageElements(new ImportPage(null, Expired: true), "import-panel");
        yield break;
    }
    await foreach (var _ in job.Watch(ct))
        yield return Patch.PageElements(new ImportPage(job), "import-panel");
}
```

Closing the tab ends the stream but not the import, because the job lives in a singleton that handlers look up by ID.

The pump has these rules:

- **It sends patches one at a time.** A patch, including every deferred section that it contains, finishes before the pump asks the sequence for the next one, so a later patch never overtakes an earlier section.
- **It passes the request's cancellation token** to the sequence, so an `[EnumeratorCancellation]` parameter receives it. The stream ends when the sequence ends or the browser disconnects.
- **It skips empty patches.** A patch that has only an id writes just the id.
- **A layout error inside a page patch shows in the page**, as the in-page error screen. It doesn't end the stream.

### A feed can resume from `Last-Event-ID`

`Patch.Stream(Func<StreamRequest, IAsyncEnumerable<Patch>>)` builds the sequence for each request. A browser that reconnects sends the id of the last patch it received, so the sequence can start from there:

| Member | Type | Meaning |
|---|---|---|
| `StreamRequest.LastEventId` | `string?` | Value of the `Last-Event-ID` header on reconnect, or `null` on a first connection |
| `StreamRequest.Services` | `IServiceProvider` | The request's scoped service provider |
| `StreamRequest.Aborted` | `CancellationToken` | Triggered when the browser disconnects or a protected stream loses authorization |
| `StreamRequest.Stats` | `PatchStreamStats` | Cumulative `Renders`, `Patches`, `Bytes`, `RenderTime`, and `LastRender` updated after each patch |

```csharp
play.MapGet("/live", (string token, long? since, World w, Forecasts f) =>
    Patch.Stream(req => Live(req, token, since, w, f)));

static async IAsyncEnumerable<Patch> Live(StreamRequest req, string token, long? since, World w, Forecasts f)
{
    var player = w.Find(token)!;
    using var online = w.Connect(player);
    var from = long.TryParse(req.LastEventId, out var last) ? last : since ?? 0;
    await foreach (var change in w.Watch(from, TimeSpan.FromMilliseconds(100), req.Aborted))
    {
        var id = change.After.Revision.ToString(CultureInfo.InvariantCulture);
        var patch = GameView.For(change, player, f)
            ?? Patch.WholePage(new GamePage(change.After, player, f));   // too far behind: the whole page
        yield return patch.WithId(id);
    }
}
```

## `Listen` closes a stream when its page goes

Open a stream with `Listen(route)`, or with `Listen(url)` when it has no route record. The browser then closes the stream when the element that opened it leaves the page. A link click shows the next page as a patch, so without this rule the old page's stream would stay open until the server ended it. Each page therefore holds only the streams of the elements that it shows.

Use `Call` for a one-off request. A button whose response replaces the panel around it would otherwise abort its own response after the first patch, and any `Deferred` sections that follow would be lost.

## `reopen: true` opens a stream again after every end

Datastar opens a stream again after a network error, but it treats a normal end as the end of the work. That suits a progress stream. A live page would stay stale after each deploy, because a server that shuts down ends its streams normally.

Open a stream that should last as long as its page with `Listen(route, reopen: true)`. The browser then opens it again after every end, also after an error status such as 503. The first wait is a random time between 0.5 and 1.5 seconds, and failed attempts wait longer, up to 30 seconds. `Listen` accepts only a GET route, because it may repeat the request.

When the work is finished for good, yield `Patch.End(final)` from a `Patch.Stream` feed. Hyper sends the final patch and then the reserved SSE cursor, disposes the feed, and answers a reconnect carrying that cursor with HTTP 204 before opening the feed again. This also works if the final patch removes the element that opened the stream and Datastar tries to reconnect anyway.

```csharp
yield return Patch.End(Patch.Widgets(Text("Import complete", key: "status")));
```

Call `Patch.End()` to finish without changing the page. Apply `End` to the composed final patch so its cursor takes the place of any application event id. Use the feed's normal return when Datastar should reopen and resume. The cursor only stops that request and grants no access. A fresh listener can open the stream again.

End the stream when the host stops, or shutdown waits up to 30 seconds for it. `IHostApplicationLifetime.ApplicationStopping` gives the signal.

## Authorize a live stream with the viewer's session

Configure the host once, then mark the authorized GET and opt into session handling when returning the stream.

```csharp
builder.Services.AddAuthorization();
builder.Services.AddSessionStreams(options =>
    options.SignInUrl = returnTo => QueryHelpers.AddQueryString("/sign-in", "returnTo", returnTo));

// On the typed GET handler.
[Authorize, SessionStream]
public static IResult Handle(WatchNotes route) =>
    Patch.Stream(request => Follow(route, request));
```

Call `AddSessionStreams` after `AddAuthorization`. It replaces the registered authorization result handler with the stream handler. The marker requires authorization and rejects anonymous endpoints or a missing result handler before the feed runs. A native authorized GET receives 406, and native authorization challenges keep their usual behavior. A host with a custom `IAuthorizationMiddlewareResultHandler` registers it after `AddSessionStreams`, injects `SessionStreamChallenge`, and calls `TryHandleAsync` first for every result. When it returns false, continue with any existing Datastar command challenge logic and then the usual ASP.NET Core handler. The stream marker lets Hyper recognise a challenged GET before its endpoint runs. It leaves unrelated GETs, ordinary navigation, and command sign-in behaviour alone. A denied viewer sees a public access notice. An expired viewer sees a sign-in link if the host configured one. The notice stays in the current document so unsaved input is still present. Override `SessionStreamOptions.Notice` to supply a public standalone patch.

The default uses the successful ASP.NET authentication ticket's expiry, bounded by the host's maximum grant interval (five minutes by default). When that host cap ends while the ticket is still valid, the notice offers an explicit reconnect that keeps the document and its input in place. A missing expiry cannot open a cookie-only stream. Reconnects go through normal ASP.NET authorization. Cookie-only streams cannot learn about sliding renewal in another request or immediate revocation. A cookie may still be valid when the conservative stream deadline is reached.

Register a scoped `ISessionStreamAuthority` when the host can check current session and resource access. Hyper assesses access before replay and rechecks on a timer in a fresh DI scope. The authority gets the verified viewer claims, authentication scheme, mounted request path and query for that stream. Use a stable session claim to consult current state and check the requested resource. A grant renews a bounded lease from the start of that assessment, so a slow check cannot extend stale access. The first grant is capped by the original ticket deadline and host limit. Denied or signed-out results end it, and unavailability never extends it. Assessments are independent per stream. Hyper does no authority I/O per patch and never shares an assessment across resources.

Each supported patch and its cursor are staged before handoff. The limit is 64 KiB of SSE output per patch. It bounds the staging buffer, not temporary widget-rendering or signal-serialization memory. Use small standalone patches. Page patches, deferred widgets, oversized SSE and protected patches using the reserved terminal cursor are rejected. Loss of authorization cancels cooperative producers, including idle ones, and prevents new handoffs. A flush already handed to the transport may still arrive. Hyper aborts a blocked transport if the lease ends while it is flushing. A reconnect always goes through authorization again.

A public terminal notice records Hyper's reserved stream cursor. A Datastar reconnect carrying that cursor receives HTTP 204, including with `reopen: true`. Other cursors require fresh authorization before replay. Sign-in requires an explicit action and does not replay a command.

## A hidden tab closes its streams

Datastar also closes a GET stream while its tab is hidden, and opens it again when the tab shows. A stream that sends an id with each patch can then resume from `LastEventId`.

Each open stream holds one HTTP request. Over HTTP/1.1, a browser opens at most six connections to a site, so a seventh tab with a stream can't load. Over HTTP/2, every tab shares one connection. [Hosting](hosting.md#usehttp2-serves-the-app-over-https-so-that-browsers-use-http2) shows how to serve the app over HTTP/2.

## A live page is a stream of patches that the app chooses

A live page opens a stream with `Patch.Stream`. The app watches its own state, turns each change into patches for this viewer, and sends them. Hyper keeps no copy of the page and no state for the stream, so any server can serve any stream. The `/live` example above shows the shape.

Hyper has no change feed or event bus, because the app owns its state. Skirmish shows one way to build the app's side:

- **The world records what each commit changed** as game events, such as `MarchStarted` and `PlanChanged`, and keeps the last 256 revisions with their events.
- **The page loads at a revision** and opens its stream with `?since=` that revision, so nothing that happens in between is lost.
- **Each patch carries the revision as its SSE id.** When the browser reconnects, it sends the id as `Last-Event-ID`, which `StreamRequest.LastEventId` reads, and the stream resumes from there.
- **`GameView.For(change, player)` is one function from a change and a viewer to patches.** Each event names the parts that it can touch, and each part compares its rows before and after.
- **A stream that falls behind gets fewer, larger changes.** A change that the world no longer remembers sends the whole page once, with `Patch.WholePage`.

## Testing page patches

Inspect `Patch.Ops` and `Patch.IsEmpty` directly in unit tests without starting an HTTP server. `Patch.Combine(...)` merges sequences of patches while preserving step order and phases:

```csharp
var patch = Patch.Remove("todo-empty")
    + Patch.Append("todo-list", new TodoItem(added))
    + Patch.Widgets(new TodoSummary(open: 1, done: 0));

Assert.False(patch.IsEmpty);
Assert.Equal([
    new PatchOp(PatchOpKind.Remove, "todo-empty"),
    new PatchOp(PatchOpKind.Append, "todo-list"),
    new PatchOp(PatchOpKind.Widget, "todo-summary"),
], patch.Ops);
```

For a patch that renders elements from a page, exercise the endpoint inside its route group and inspect the SSE response so that layout metadata and element keys are verified together.

