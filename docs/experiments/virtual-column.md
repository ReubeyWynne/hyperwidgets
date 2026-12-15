# The virtual column experiment

This page records the experiment for issue #95 and what came of it. It asks whether a list that unmounts distant rows scrolls well enough to justify its extra browser code, compared with the `LazyColumn` that keeps every loaded row. The first prototype lived in the demo. The measurements justified a kit widget, so `VirtualColumn<T>` and its script now ship in Hyper.UI (see [the kit guide](../kit.md)), and the demo's `/virtual` page uses it.

## The widget keeps the scroll geometry in the browser and sends only the rows that the browser lacks

The list has fixed-height rows. One keyed element holds a top spacer, the mounted rows and a bottom spacer. The spacers make the scroll height `total × row height` at all times, so a response never moves the scroll position.

1. The kit script reads the scroll position and works out which rows the view shows. It reads the mounted range from the document, not from a stored value.
2. When the view comes within half the overscan of an edge of the mounted rows, it dispatches an `hw-range` event with the rows that it wants (`first`, `count`) and the rows that it holds (`from`, `have`).
3. The widget turns that event into a Datastar `@get`. Datastar cancels an earlier request only when the URL is the same, and every range has its own URL, so the script cancels the earlier request with an `AbortController`.
4. The server answers with only the rows that the browser lacks: `Patch.After` the last held row for rows below, and `Patch.After` the top spacer for rows above. A request that doesn't touch the held rows gets the whole window.
5. The script removes rows that are more than half an overscan outside the wanted range, and sets both spacer heights from the first and last mounted row.

`tests/browser/virtual.mjs` checks jumps, single batches, stale responses, the rows sent, the spacers and focus. `tests/browser/virtual-bench.mjs` measures the widget against the lazy column.

The first prototype answered every request with the whole window, and it let two responses to different ranges both attach rows, because it relied on Datastar to cancel the older request. Under 80 ms of latency and fast scrolling, the rows repeated until the page had 45,000 of them. Cancelling with an `AbortController`, removing a repeated row and re-reading the mounted range from the document fixed that.

## The measurements favour the virtual list on nodes and long traversals, and the lazy column on requests

The benchmark scrolls each list down and back up, two rows a frame (5,760 px a second), in Chromium on a 2-core VM. The lazy list loads batches of 20 rows and only has to load on the way down. The virtual list holds 40 rows at first and asks for about 10 to 15 rows at a time. Absolute numbers change between runs, so compare only within one table.

| Traversal | List | Mounted nodes at the end | p95 frame | Slowest frame | Frames over 33 ms | Requests | Response bytes |
|---|---|---|---|---|---|---|---|
| 2,000 rows | Lazy | 12,163 | 18 ms | 37 to 46 ms | 1 to 2 | 99 | 740 KB |
| 2,000 rows | Virtual | 338 | 17.7 ms | 22 ms | 0 | 329 | 2.2 MB |
| 8,000 rows | Lazy | 48,463 | 28 to 38 ms | 127 to 135 ms | 150 to 553 of 7,984 | 399 | 3.0 MB |
| 8,000 rows | Virtual | 338 | 17.5 ms | 23 ms | 0 | 1,329 | 9.1 MB |

The virtual list also made no layout shifts and showed no blank frames at this speed, and a jump to row 7,000 took about 11 ms against a local server. The lazy column can't jump, because every row before the target must load first. The virtual table counts a traversal in both directions, because rows that leave the document must load again on the way back. The lazy column loads each row once and keeps it.

These results lead to four conclusions:

1. **Mounted nodes grow linearly in the lazy column and stay flat in the virtual list.** The lazy column mounts six nodes for each row of this demo. The virtual list mounts about 40 to 100 rows.
2. **Scrolling speed doesn't suffer until the page is large.** At 2,000 rows (12,000 nodes) both lists keep the 60 Hz frame rate. At 8,000 rows (48,000 nodes) the lazy column drops between 150 and 553 frames and has frames of up to 135 ms, because each insertion makes the browser style and lay out a tree that is four times larger.
3. **Sending only the missing rows cut the virtual list's bytes by 2.6 times.** The first prototype sent 5.7 MB for the 2,000-row traversal and 23 MB for 8,000 rows. The virtual list still makes about three times the requests, because it asks every 10 to 15 rows and again on the way back. A larger overscan asks less often and mounts more rows.
4. **The virtual list shows blank space when the user scrolls faster than the server answers.** At 80 ms of latency and ten rows a frame (28,800 px a second), 391 of 398 frames had no row behind the centre of the view. A larger overscan postpones this and mounts more rows. The lazy column never shows blank rows, and it stalls at the end of the loaded rows instead: 496 frames at 80 ms of latency.

## The widget has these limitations

1. **Keyboard navigation reaches only mounted rows.** Tab moves through the controls of the rows that exist. `End` and `Page Down` on the scroller move the view, and the rows arrive after a request. Each row has `aria-posinset` and `aria-setsize`, but the widget has no roving focus index.
2. **Browser find sees only mounted rows.** Ctrl+F can't find text in a row that isn't in the document, so the page needs its own search that asks the server.
3. **A fragment link to an unmounted row does nothing.** The browser looks for the element when the page loads. A link such as `#number-5000` would need a handler that scrolls to the row's offset first.
4. **A focused row stays mounted while it is within 100 rows of the view.** A jump that takes the view further away unmounts it, and focus returns to the page.
5. **Ranges are index based.** A row that another user inserts or deletes shifts every later index, so a cursor on a stable key would suit a changing list better.
6. **Rows have one fixed height.** A taller row is clipped.

## Variable heights would need measured rows, and the widget doesn't build them

This section is an evaluation and not a measurement.

1. **The server can't know a row's height.** The script already owns the spacer heights, so it could measure mounted rows with a `ResizeObserver`, keep the heights in a map and estimate the rest from their average.
2. **A change to a row above the view must not move the visible row.** Chromium and Firefox implement scroll anchoring (`overflow-anchor`), which keeps the visible content in place when content above it changes size. Safari support needs checking before this is relied on, and the script would correct the scroll position by hand where a browser doesn't.
3. **The scrollbar would no longer be exact.** The total height is a sum of measured and estimated heights, so the thumb moves when an estimate is replaced by a measurement.
4. **A jump needs an offset to row map.** Jumping to a distant row needs the sum of the heights before it, so a list of unknown heights can jump only to an estimate and then correct itself.

## The recommendation is to use the lazy column by default and the virtual column for long, jumpable lists

The lazy column keeps every loaded row mounted, and the measurements show that this matters only when a page holds tens of thousands of nodes, which is several thousand rows of this size. Below that, the lazy column is cheaper in requests, it has no blank frames, and it keeps find, fragment links and keyboard order intact.

The virtual column suits lists of 10,000 rows or more with one row height, where the user can jump and the page would otherwise grow without a limit. A list that needs search, links to any row or variable heights is better paginated.
