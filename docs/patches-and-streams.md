# Patches and streams

An action changes the app's state and returns the new representation. Hyper sends that representation as Datastar patches over server-sent events. This page covers the ways to send them: `Patch.Keys`, keyed list edits, `Deferred` sections, patches of widgets, and live pages.

## `Patch.Keys` sends the keyed elements of a freshly rendered page

A component with a `Key` renders an element with that `id`. An endpoint renders the whole page again inside its layouts and names the keys to send:

```csharp
site.MapPost("/todos/{id:int}/toggle", (int id, TodoStore store) =>
{
    store.Toggle(id);
    return Patch.Keys(TodosPage.From(store), TodoItem.KeyFor(id), "todo-summary").WithViewTransition();
});
```

The page renders inside the same layouts that the browser already shows, because the action lives in the same route group as its page. Every sent element therefore gets the same layout context and CSS as in the full page.

A patch can also do these things:

- `.Set(signal, value)` sets a signal in the browser, for example to clear a text field after a todo is added.
- `.Script(code)` runs code in the browser. Hyper appends an element whose `data-init` runs the code, so it works under the page's script nonce.
- `.WithViewTransition()` asks Datastar to apply the elements inside one view transition. `.ViewTransition(name)` on a widget names its element, so that it slides from its old box to its new one.

Inserts and removals in the same patch are separate events, which apply without animation. To animate a new or removed item, patch its whole list by key.

## A patch can add or remove one item of a keyed list

A new item renders inside the page like any other key, so it gets the same CSS as in the full page:

```csharp
Patch.Keys(page, "todo-summary").Append("todo-list", TodoItem.KeyFor(todo.Id))   // also Prepend and InsertAfter
Patch.Keys(page, "todo-summary").Remove(TodoItem.KeyFor(id))
```

## A `Deferred` section loads after the rest of the page

A `Deferred` section renders a placeholder at once and loads its content afterwards:

```csharp
Deferred("report", ct => reports.LoadAsync(account, ct), ReportView, placeholder: ReportSkeleton())
```

These rules decide how a section reaches the browser:

1. A full page load writes the page with its placeholders and flushes it. The response stays open, and each section follows as soon as it has loaded, in whatever order the sections finish. A short inline script moves each section into its placeholder.
2. A link click and a `Patch.Keys` response send their elements with placeholders first, then each section as a patch of its own.
3. The content renders with the layout context that the placeholder had, so its CSS is the same as in a page that waited. The placeholder and the content must therefore fill the same axes, or the section shows a layout error.
4. A section that fails, or that takes longer than `HyperOptions.SectionTimeout`, shows an error in its place. The rest of the page is unaffected.
5. A page that sets `StreamSections` to false waits for every section and sends the finished page. The tests check that the result is byte-for-byte the same as a streamed page after its scripts have run.
6. A patch loads only the sections inside the elements that it sends. A section elsewhere loads only when a requested key isn't found outside it.

## `Patch.Stream` keeps one response open and sends patches as work progresses

The import demo starts a job in a singleton, and the running panel opens a progress stream with `.Init(Get(url, closeWhenRemoved: true))`. The stream re-renders the panel on each change and ends with the final state:

```csharp
site.MapGet("/imports/{id:int}/progress", (int id, ImportJobs jobs) => Patch.Stream(async (stream, ct) =>
{
    if (jobs.Find(id) is not { } job) return;
    await foreach (var _ in job.Watch(ct))
        await stream.Keys(new ImportPage(job), "import-panel");
}));
```

Closing the tab ends the stream but not the import, because the job lives in a singleton that handlers look up by ID.

## `closeWhenRemoved` closes a stream when its page goes

Open a long-lived stream with `Get(url, closeWhenRemoved: true)`. The browser then closes the stream when the element that opened it leaves the page. A link click shows the next page as a patch, so without this rule the old page's stream would stay open until the server ended it. Each page therefore holds only the streams of the elements that it shows.

Leave the flag off for a one-off request. A button whose response replaces the panel around it would otherwise abort its own response after the first patch, and any `Deferred` sections that follow would be lost.

Datastar also closes a GET stream while its tab is hidden, and opens it again when the tab shows. A stream that sends an id with each patch can then resume from `PatchStream.LastEventId`.

Each open stream holds one HTTP request. Over HTTP/1.1, a browser opens at most six connections to a site, so a seventh tab with a stream can't load. Over HTTP/2, every tab shares one connection. [Hosting](hosting.md#usehttp2-serves-the-app-over-https-so-that-browsers-use-http2) shows how to serve the app over HTTP/2.

## A patch of widgets renders each widget on its own

The app knows what changed, because it changed it. A patch of widgets says which elements show the change, and Hyper renders only those widgets. Nothing else on the page renders, and Hyper compares nothing:

```csharp
Patch.Replace(new TodoSummary(open, done))           // morphs the element with the same key
    + Patch.Append("todo-list", new TodoItem(todo))   // also Prepend(listKey, widget) and After(siblingKey, widget)
    + Patch.Remove(TodoItem.KeyFor(oldId))
    + Patch.Signals("_home", new Dictionary<string, string?> { ["t5"] = "38k" })
```

Patches combine with `+` and apply in order. `Patch.Combine` joins a list of them. An action can return a patch, and a stream can send one with `PatchStream.Send`.

`Patch.Signals(group, values)` merges values into a signals group, and `null` removes an entry. A page declares the group's first values with `.Signals(group, values)`, and widgets show them through signal lambdas. A count that ticks every second then sends a few bytes of JSON and no HTML.

A patched widget renders without the page around it, so **its element must render the same alone as inside the page**. Three rules make that true for most widgets:

- **Fill classes name what the element fills, not how.** An element that fills its width gets `hw-fw`, and one that fills its height gets `hw-fh`, in a column, a row or a grid alike. The parent's CSS decides what filling means there.
- **A Stack places its children with its own CSS.** It doesn't put a class on each child, so a child renders the same alone.
- **Theme tokens and text styles reach an element through CSS inheritance**, so a widget alone uses the same tokens as in the page.

Two cases still depend on the parent. A flex factor from `Expanded` or `Flexible` belongs to the parent, so don't patch an element that `Expanded` wraps: patch an element inside it. A layout widget, such as a `Column` or a `Stack`, fills its parent when one of its children expands, so its own element can change when a list becomes empty or stops being empty. Send the whole list in those two moments. `Hyper.Tests/SkirmishPatchTests.cs` shows how to check a page: it applies every patch to a test DOM and compares the result with a fresh render.

## A live page is a stream of patches that the app chooses

A live page opens a stream with `Patch.Stream`. The app watches its own state, turns each change into patches for this viewer, and sends them. Hyper keeps no copy of the page and no state for the stream, so any server can serve any stream:

```csharp
play.MapGet("/live", (string token, long? since, World w, Forecasts f) =>
    Patch.Stream(async (stream, ct) =>
    {
        var player = w.Find(token)!;
        using var online = w.Connect(player);
        var from = long.TryParse(stream.LastEventId, out var last) ? last : since ?? 0;
        await foreach (var change in w.Watch(from, TimeSpan.FromMilliseconds(100), ct))
        {
            var id = change.After.Revision.ToString(CultureInfo.InvariantCulture);
            if (GameView.For(change, player, f) is { } patch) await stream.Send(patch, id);
            else await stream.Keys(new GamePage(change.After, player, f), "app");   // too far behind: the whole page
        }
    }));
```

Hyper has no change feed or event bus, because the app owns its state. Skirmish shows one way to build the app's side:

- **The world records what each commit changed** as game events, such as `MarchStarted` and `PlanChanged`, and keeps the last 256 revisions with their events.
- **The page loads at a revision** and opens its stream with `?since=` that revision, so nothing that happens in between is lost.
- **Each patch carries the revision as its SSE id.** When the browser reconnects, it sends the id as `Last-Event-ID`, which `PatchStream.LastEventId` reads, and the stream resumes from there.
- **`GameView.For(change, player)` is one function from a change and a viewer to patches.** Each event names the parts that it can touch, and each part compares its rows before and after.
- **A stream that falls behind gets fewer, larger changes.** A change that the world no longer remembers sends the whole page once.
