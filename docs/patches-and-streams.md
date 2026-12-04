# Patches and streams

An action changes the app's state and returns the new representation. Hyper sends that representation as Datastar patches over server-sent events. This page covers the four ways to send them: `Patch.Keys`, keyed list edits, `Deferred` sections and live pages.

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

Datastar also closes a GET stream while its tab is hidden, and opens it again when the tab shows. A `Patch.Live` stream then sends the page's live parts again, because its first render covers everything.

Each open stream holds one HTTP request. Over HTTP/1.1, a browser opens at most six connections to a site, so a seventh tab with a stream can't load. Over HTTP/2, every tab shares one connection. [Hosting](hosting.md#usehttp2-serves-the-app-over-https-so-that-browsers-use-http2) shows how to serve the app over HTTP/2.

## `Patch.Live` keeps a whole page live over one stream

The app publishes to a `ChangeFeed` after it changes its state, with the keys of the rows that the change touched. The page names its live parts by overriding `Page.Live`. A live part is either a keyed element, which the stream sends when its HTML changes, or a keyed list:

```csharp
// In the page
public override LiveParts Live => new(["board-summary"], new LiveList("board-rows", Rows.Select(r => r.Key)));

// In Program.cs
site.MapGet("/board/live", (Board board, Presence presence, string user) =>
    Patch.Live(board.Changes, () => new BoardPage(board.Snapshot))
        .AtMostEvery(TimeSpan.FromMilliseconds(100))
        .While(() => presence.Connect(user)));

// In the handler that changes a row
board.Changes.Publish(["row-42"]);
```

After each change, the stream renders the page once with the latest state. Of the rows that stayed in a list, it sends only the rows that the change names, so a change to one row sends that row. A burst of changes costs one render, because a busy stream merges the changes that it missed. A plain `Publish()` names no rows, so every row renders and the stream compares its HTML.

The builder methods control the stream:

- `AtMostEvery` caps the number of renders for each browser.
- `While` holds a resource, such as a user's online status, for as long as the stream is open.
- `OnSent` runs after each render that sent something.

`PatchStream.List` keeps a keyed list in step inside a handler that needs more control. The app passes the list's key and its items' keys in the order that the page renders them. The first call sends the whole list. Each later call removes the items that left, inserts each new item after the item before it, and sends the existing items whose HTML changed. When at most half of the items that stayed change their order, it moves those items with a removal and an insert. When more of them move, it sends the whole list again. `PatchStream.Update` does the same work for keyed elements.

## A live page with builders renders only the parts that changed

A live part that names only a key makes the stream render the whole page after each change. A page with many live parts and many streams then spends most of its time rendering HTML that it throws away. A part can instead carry a builder, which returns the widget that the page renders with that key:

```csharp
public override LiveParts Live => new(
    [ LiveParts.Region("topbar", () => new TopBar(Own.Alliance, Own.Name)),
      LiveParts.Region("side-panel", SidePanelBox) ],
    [ MarchesPanel.Live(S, Own) ])
{ Signals = [Troops.For(S), OwnStats.For(Own)] };

// In MarchesPanel: the rows are records, so each row is its own source value
var rows = RowsFor(s, own);
return LiveList.Of("march-rows", () => List(rows), rows, r => r.Key!, r => r);
```

The stream renders the whole page once, on the first update. During that render it records the layout context of each live key, such as the inherited theme, text style and constraints. Each later update renders each part alone inside its recorded context, so the HTML equals the HTML of the same element in a full page. A test in `Hyper.Tests/SkirmishLiveTests.cs` checks that equality after every step of a game.

The stream skips work in these ways:

- A region whose builder returns a component equal to the last one sends nothing and renders nothing. Components are records, so equality compares their parameters.
- `LiveList.Of` takes the source value of each item. The stream builds and renders only the items whose source value no longer equals the last one, plus new and moved items. The source should therefore be a record or a tuple of plain values.
- `LiveSignals` holds values that change often, such as troop counts. The stream sends a signals patch with only the entries that changed, and `null` for entries that left. The page writes the starting values with `.Signals(group)`, and widgets show them through signal lambdas, so a count that ticks every second sends a few bytes and no HTML.

A builder must return the widget that the page renders with the same key, or the stream throws. A part without a builder still works, but then every update renders the whole page again.
