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

```csharp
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

Two cases still depend on the parent. A flex factor from `Expanded` or `Flexible` belongs to the parent, so don't patch an element that `Expanded` wraps: patch an element inside it. A layout widget, such as a `Column` or a `Stack`, fills its parent when one of its children expands, so its own element can change when a list becomes empty or stops being empty. Send the whole list in those two moments. `Hyper.Tests/SkirmishPatchTests.cs` shows how to check a page: it applies every patch to a test DOM and compares the result with a fresh render.

### Elements of a page render

`Patch.PageElements` renders the whole page again inside its layouts and sends only the elements with the named keys:

```csharp
site.MapPost("/todos/{id:int}/rename", (int id, string title, TodoStore store) =>
{
    store.Rename(id, title);
    return Patch.PageElements(TodosPage.From(store), TodoItem.KeyFor(id), "todo-summary");
});
```

The page renders inside the same layouts that the browser already shows, because the action lives in the same route group as its page. Every sent element therefore gets the same layout context and CSS as in the full page.

`page.Element(key)` is a handle to one element of a page. `Patch.Widgets(page.Element("todo-summary"))` means the same as `Patch.PageElements(page, "todo-summary")`. The handle matters most as an item of an insert, as the next section shows. Rendering a handle directly throws.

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

## An insert takes several items and keeps their order

`Append`, `Prepend` and `After` take one or more items, and the items end up in the order that you give them:

```csharp
Patch.Append("todo-list", new TodoItem(a), new TodoItem(b))   // a, then b, at the end of the list
Patch.Prepend("todo-list", new TodoItem(a), new TodoItem(b))  // a, then b, at the start of the list
Patch.After(TodoItem.KeyFor(3), new TodoItem(a), new TodoItem(b))
Patch.Remove(TodoItem.KeyFor(oldId), TodoItem.KeyFor(otherId))
```

Hyper sends each later item after the previous one. A loop that inserted each item after the same sibling would reverse them.

An item can also be `page.Element(key)`. It then renders inside the page render, so it gets the page's layouts and CSS, and it shares that one render with any `PageElements` in the same patch:

```csharp
var page = TodosPage.From(store);
return Patch.Append("todo-list", page.Element(TodoItem.KeyFor(todo.Id)))
    + Patch.PageElements(page, "todo-summary");
```

Inserts and removals are separate events, which apply without animation. To animate a new or removed item, patch its whole list by key.

## Signals and scripts run in the browser

```csharp
Patch.Signals("_home", new Dictionary<string, string?> { ["t5"] = "38k" })
Patch.Signals(count, 3)                 // a typed signal and its value
Patch.Signals(clientSignals)            // a ClientSignals value
Patch.Script("document.title = 'Done'")
```

`Patch.Signals(group, values)` merges values into a signals group, and `null` removes an entry. Two patches that name the same group merge their values when you add them, and a later group object replaces an earlier one. A page declares the group's first values with `.Signals(group, values)`, and widgets show them through signal lambdas. A count that ticks every second then sends a few bytes of JSON and no HTML.

`Patch.Script(code)` runs code in the browser. Hyper appends an element whose `data-init` runs the code, so it works under the page's script nonce.

## A patch applies its steps in phases

Hyper applies a patch in four phases, whatever the order in which you added the steps:

1. The page elements, and the inserts of `page.Element` handles, from the page render.
2. The widget steps, in the order that you added them.
3. The signals.
4. The scripts.

A script therefore sees the elements and signals of its own patch.

## `WithViewTransition` and `WithId` return a copy with one more setting

- `.WithViewTransition()` asks Datastar to apply the elements inside one view transition. `.ViewTransition(name)` on a widget names its element, so that it slides from its old box to its new one.
- `.WithId(id)` makes `id` the SSE event id, which Hyper writes after the patch. A browser that reconnects sends the last id it received as `Last-Event-ID`. When you add patches, the last id that was set wins.

## A `Deferred` section loads after the rest of the page

A `Deferred` section renders a placeholder at once and loads its content afterwards:

```csharp
Deferred("report", ct => reports.LoadAsync(account, ct), ReportView, placeholder: ReportSkeleton())
```

These rules decide how a section reaches the browser:

1. A full page load writes the page with its placeholders and flushes it. The response stays open, and each section follows as soon as it has loaded, in whatever order the sections finish. A short inline script moves each section into its placeholder.
2. A link click and a patch that renders a page send their elements with placeholders first, then each section as a patch of its own.
3. The content renders with the layout context that the placeholder had, so its CSS is the same as in a page that waited. The placeholder and the content must therefore fill the same axes, or the section shows a layout error.
4. A section that fails, or that takes longer than `HyperOptions.SectionTimeout`, shows an error in its place. The rest of the page is unaffected.
5. A page that sets `StreamSections` to false waits for every section and sends the finished page. The tests check that the result is byte-for-byte the same as a streamed page after its scripts have run.
6. A patch loads only the sections inside the elements that it sends. A section elsewhere loads only when a requested key isn't found outside it.

## `Patch.Stream` keeps one response open and sends patches as work progresses

The simplest stream is an `IAsyncEnumerable<Patch>`. The import demo starts a job in a singleton, and the running panel opens a progress stream with `.Init(Get(url, closeWhenRemoved: true))`. The stream re-renders the panel on each change and ends with the final state:

```csharp
site.MapGet("/imports/{id:int}/progress", (int id, ImportJobs jobs) => Patch.Stream(Progress(id, jobs)));

static async IAsyncEnumerable<Patch> Progress(int id, ImportJobs jobs, [EnumeratorCancellation] CancellationToken ct = default)
{
    if (jobs.Find(id) is not { } job) yield break;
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

### A request overload resumes from `Last-Event-ID`

`Patch.Stream(Func<StreamRequest, IAsyncEnumerable<Patch>>)` builds the sequence for each request. `StreamRequest` has four members: `LastEventId`, the `Services` of the request, `Aborted`, the cancellation token, and `Stats`, the renders, patches and bytes that the pump has counted so far. The pump updates `Stats` after each patch it writes, so a feed can read it, for example for a developer overlay. A browser that reconnects sends the id of the last patch it received, so the sequence can start from there:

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

### A callback overload gives a `PatchStream`

`Patch.Stream(Func<PatchStream, CancellationToken, Task>)` lets a handler send patches from its own loop. `PatchStream` has `Send(patch, id)`, `LastEventId` and `Stats`:

```csharp
site.MapGet("/ticks", () => Patch.Stream(async (stream, ct) =>
{
    for (var n = 1; !ct.IsCancellationRequested; n++)
    {
        await stream.Send(Patch.Signals("_clock", new Dictionary<string, string?> { ["n"] = n.ToString() }), id: n.ToString());
        await Task.Delay(1000, ct);
    }
}));
```

`Send` writes any patch, page patches and deferred sections included. Send a page patch with `stream.Send(Patch.PageElements(page, "key"))` or `stream.Send(Patch.WholePage(page))`.

## `closeWhenRemoved` closes a stream when its page goes

Open a long-lived stream with `Get(url, closeWhenRemoved: true)`. The browser then closes the stream when the element that opened it leaves the page. A link click shows the next page as a patch, so without this rule the old page's stream would stay open until the server ended it. Each page therefore holds only the streams of the elements that it shows.

Leave the flag off for a one-off request. A button whose response replaces the panel around it would otherwise abort its own response after the first patch, and any `Deferred` sections that follow would be lost.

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

## Tests read a patch with `Ops` and `RenderAsync`

A patch can be checked without a socket:

```csharp
var patch = Patch.Widgets(new TodoSummary(1, 2)) + Patch.Remove("todo-7");

Assert.Equal(new PatchOp(PatchOpKind.Widget, "todo-summary"), patch.Ops[0]);
Assert.Equal(new PatchOp(PatchOpKind.Remove, "todo-7"), patch.Ops[1]);

var fragments = await patch.RenderAsync(app.Services);
Assert.Contains("todo-summary", fragments[0].Html);
```

`Ops` lists the steps in the order that you added them, without rendering anything. Each `PatchOp` has a `PatchOpKind` and a target: the key of a widget or element, `app` for a whole page, the group of a signals step, or the key of a list or sibling for an insert. The order of `Ops` is not the order of sending, because a patch applies its phases in the order above.

`RenderAsync(services)` renders the patch against a `DefaultHttpContext` that has those services, and returns a `PatchFragment` with the kind, target and HTML for each step that sends HTML. Removals, signals and scripts send no HTML, so they appear in `Ops` only.

**The layout caveat:** that context has no endpoint. A widget renders exactly as in a response, but a step that renders a page gets none of the layouts that its route declares, so it is only an approximation. To include the layouts, render against a context that has the endpoint. Rendering costs what the same patch costs in a response, and it loads every deferred section inside the sent elements first.
