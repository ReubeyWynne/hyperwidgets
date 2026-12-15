# The virtual column experiment

This page records the experiment for issue #95. It asks whether a list that unmounts distant rows scrolls well enough to justify its extra browser code, compared with the `LazyColumn` that keeps every loaded row. The experiment adds no public API. The code lives in the demo: `samples/Demo/Pages/VirtualPage.cs` and `samples/Demo/wwwroot/virtual.js`.

## The prototype keeps the scroll geometry in the browser and the rows on the server

The list has 10,000 rows of a fixed 48 px height. One keyed element, `vwin`, holds a top spacer, the mounted rows and a bottom spacer. The spacers make the scroll height `10,000 × 48 px` at all times, so a response never moves the scroll position.

1. The `data-virtual-window` plugin listens to the scroll container and works out which rows the view shows from `scrollTop` alone.
2. When the view comes within half the overscan (10 rows) of an edge of the mounted rows, the plugin dispatches an `hw-range` event with the range that it wants: the visible rows plus 20 rows of overscan on each side.
3. The page turns that event into a Datastar `@get`. Datastar cancels an older request from the same element, so a slow response to an old range never replaces a newer one.
4. The server answers with `Patch.Widgets(window)`. Datastar morphs the element, which keeps every row that stays in range and the focus inside it.

`tests/browser/virtual.mjs` checks these behaviours, and `tests/browser/virtual-bench.mjs` measures them against the lazy column.

## The measurements favour the virtual list on nodes and long traversals, and the lazy column on requests

The benchmark scrolls each list down and back up, two rows a frame (5,760 px a second), in Chromium on a 2-core VM. The lazy list loads batches of 20 rows. The virtual list requests about 52 rows at a time. Absolute numbers change between runs, so compare only within one table.

| Traversal | List | Mounted nodes at the end | p95 frame | Slowest frame | Frames over 33 ms | Requests | Response bytes |
|---|---|---|---|---|---|---|---|
| 2,000 rows | Lazy | 12,164 | 18.0 ms | 41 ms | 1 | 99 | 740 KB |
| 2,000 rows | Virtual | 364 | 17.6 ms | 21 ms | 0 | 328 | 5.7 MB |
| 8,000 rows | Lazy | 48,464 | 30.1 ms | 134 ms | 175 of 7,984 | 399 | 3.0 MB |
| 8,000 rows | Virtual | 364 | 17.5 ms | 23 ms | 0 | 1,328 | 23.3 MB |

The virtual list also made no layout shifts and showed no blank frames at this speed, and a jump to row 7,000 took about 11 ms against a local server. The lazy column can't jump, because every row before the target must load first.

These results lead to four conclusions:

1. **Mounted nodes grow linearly in the lazy column and stay flat in the virtual list.** The lazy column mounts six nodes for each row of this demo. The virtual list always mounts about 52 rows.
2. **Scrolling speed doesn't suffer until the page is large.** At 2,000 rows (12,000 nodes) both lists keep the 60 Hz frame rate. At 8,000 rows (48,000 nodes) the lazy column drops 175 frames and has frames of up to 134 ms, because each insertion makes the browser style and lay out a tree that is four times larger.
3. **The virtual list asks for a range far more often.** It requests about every 10 rows, in both directions, and each response repeats the whole window. It sent 7.7 times the bytes of the lazy column over 8,000 rows. A response that carried only the rows that enter the window would cut this, at the cost of tracking the mounted range on the server or sending it in the request.
4. **The virtual list shows blank space when the user scrolls faster than the server answers.** At 80 ms of latency and ten rows a frame (28,800 px a second), 391 of 398 frames had no row behind the centre of the view. A larger overscan postpones this and sends more bytes. The lazy column never shows blank rows, and it stalls at the end of the loaded rows instead: 492 frames at 80 ms of latency.

## The prototype has these limitations

1. **Keyboard navigation reaches only mounted rows.** Tab moves through the controls of the rows that exist. `End` and `Page Down` on the scroller move the view, and the rows arrive after a request. A list that needs full keyboard access needs a roving focus index and `aria-setsize` and `aria-posinset` on every row, which the prototype doesn't set.
2. **Browser find sees only mounted rows.** Ctrl+F can't find text in a row that isn't in the document, so the page needs its own search that asks the server.
3. **A fragment link to an unmounted row does nothing.** The browser looks for the element when the page loads. A link such as `#number-5000` would need a handler that scrolls to the row's offset first.
4. **A focused row that leaves the range is unmounted, and focus returns to the page.** A row that stays in range keeps focus, because the morph keeps the element. A focused row can be pinned by rendering it outside the range, which the prototype doesn't do.
5. **Ranges are index based.** A row that another user inserts or deletes shifts every later index, so a cursor on a stable key would suit a changing list better than the first and count that the prototype sends.
6. **The scroll container is the list's own element.** The list sits in a fixed-height box inside the page. Using the page's scroller, as the lazy column does, needs the plugin to find that scroller, and the prototype finds the nearest scrolling ancestor but is only tested in its own box.

## Variable heights would need client-owned spacers, and the prototype doesn't build them

The prototype was not extended to variable heights, so this section is an evaluation and not a measurement.

1. **The spacers can't come from the server.** The server doesn't know how tall a row renders. The plugin would measure mounted rows with a `ResizeObserver`, keep the heights in a map, estimate the rest from their average, and write the spacer heights itself. The server must then send no spacer styles, or each morph would overwrite them.
2. **A change to a row above the view must not move the visible row.** Chromium and Firefox implement scroll anchoring (`overflow-anchor`), which keeps the visible content in place when content above it changes size. The plugin would still correct the scroll position by hand where a browser doesn't, for example by measuring the first visible row before and after each patch. Safari support needs checking before this is relied on.
3. **The scrollbar would no longer be exact.** The total height is a sum of measured and estimated heights, so the thumb moves when an estimate is replaced by a measurement.
4. **A jump needs an offset to row map.** Jumping to a row that is far away needs the sum of heights before it. A list of unknown heights can jump only to an estimate and then correct itself.

## The recommendation is to keep the lazy column and not to propose a virtual column yet

The lazy column keeps every loaded row mounted, and the measurements show that this matters only when a page holds tens of thousands of nodes, which is several thousand rows of this size. Below that, the lazy column is cheaper in requests and bytes, it has no blank frames, and it keeps find, fragment links and keyboard order intact.

A public `VirtualColumn` would be worth building for lists of 10,000 rows or more, where the page would otherwise grow without a limit and the user can jump. It would need these changes first:

1. Responses that carry only the entering rows, or a larger step between requests, to cut the 7.7 times byte cost.
2. A decision on keyboard access and search, because both change for the worse. A list that needs them is better served by pagination.
3. A cursor that survives inserts and deletes, in place of an index.
4. Variable heights, if the kit's rows can have them, with the spacer ownership described above.
