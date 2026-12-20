# Grid verification on desktop and phone

This record covers [#168](https://github.com/ReubeyWynne/hyperwidgets/issues/168). It shows what `tests/browser/grid.mjs` checks on the demo's `/kit` page, what it found, and the last result.

## Run the checks

Start a fresh Demo app, then run the script from the repository root:

```sh
cd samples/Demo && ASPNETCORE_ENVIRONMENT=Development dotnet run
cd tests/browser && npm run test:grid
```

Set `OUT=results.md` to write the table below again. The script opens `/kit` at 1280 × 900 and at 390 × 844. It fails if a check fails or throws.

## The page has three grids

| Grid | Rows come from | What it exercises |
| --- | --- | --- |
| Local data grid (`kit-grid`) | `GridLocal.Apply` over in-memory releases | Sort links, typed filters, a sticky first column |
| Remote grid (`kit-remote-grid`) | A server query that sorts and returns one page with opaque cursors | Cursor paging, sort links, a pinned header with sideways scroll, a sticky first column |
| Bulk grid (`kit-bulk-grid`) | In-memory releases inside a post form | Select-all, the selection count, a server check of every submitted key |

## What the checks found

1. **Sort links were invisible on a phone.** Below `40rem` the header row is clipped to one pixel so that cards can replace it. Each sort link was 8 px wide and could not be seen or tapped. A grid now shows the header cells that hold a sort link in one wrapped row above the cards.
2. **The select-all box was invisible on a phone** for the same reason. It now shows in that row.
3. **Focus stays on the sort link after a patch.** Sorting from the keyboard, paging with a cursor and sorting the local grid each keep focus inside the grid, because the patches are keyed morphs. No change was needed.
4. **Sticky columns only act in a scroll container.** A grid scrolls sideways only when it has a `maxHeight`. Without one, `Sticky = true` has no effect. The remote grid sets `maxHeight`, and at 660 px its first column and header stay at the start edge while the other columns scroll.

## Last result

| Viewport | Check | Result |
| --- | --- | --- |
| Desktop 1280×900 | the page does not scroll sideways | Pass |
| Desktop 1280×900 | every grid fits the viewport | Pass |
| Desktop 1280×900 | rows stay in one line per record | Pass |
| Desktop 1280×900 | kit-grid: every sort link can be seen and tapped | Pass |
| Desktop 1280×900 | kit-remote-grid: every sort link can be seen and tapped | Pass |
| Desktop 1280×900 | remote grid: sorting by keyboard keeps focus on the sort link | Pass |
| Desktop 1280×900 | remote grid: a sort click pushes the query to the address bar | Pass |
| Desktop 1280×900 | remote grid: Next shows the following page and keeps the sort | Pass |
| Desktop 1280×900 | remote grid: focus stays in the grid after paging | Pass |
| Desktop 1280×900 | remote grid: Back restores the first page | Pass |
| Desktop 1280×900 | remote grid: reload keeps the page and the sort | Pass |
| Desktop 1280×900 | local grid: sorting by keyboard keeps focus on the sort link | Pass |
| Desktop 1280×900 | bulk grid: the select-all box can be seen and tapped | Pass |
| Desktop 1280×900 | bulk grid: select-all checks every row and updates the count | Pass |
| Desktop 1280×900 | bulk grid: unchecking one row leaves select-all partly checked | Pass |
| Desktop 1280×900 | bulk grid: the server archives allowed rows and removes the protected one | Pass |
| Desktop 1280×900 | no console errors | Pass |
| Phone 390×844 | the page does not scroll sideways | Pass |
| Phone 390×844 | every grid fits the viewport | Pass |
| Phone 390×844 | rows reflow into labelled cards | Pass |
| Phone 390×844 | kit-grid: every sort link can be seen and tapped | Pass |
| Phone 390×844 | kit-remote-grid: every sort link can be seen and tapped | Pass |
| Phone 390×844 | remote grid: sorting by keyboard keeps focus on the sort link | Pass |
| Phone 390×844 | remote grid: a sort click pushes the query to the address bar | Pass |
| Phone 390×844 | remote grid: Next shows the following page and keeps the sort | Pass |
| Phone 390×844 | remote grid: focus stays in the grid after paging | Pass |
| Phone 390×844 | remote grid: Back restores the first page | Pass |
| Phone 390×844 | remote grid: reload keeps the page and the sort | Pass |
| Phone 390×844 | local grid: sorting by keyboard keeps focus on the sort link | Pass |
| Phone 390×844 | bulk grid: the select-all box can be seen and tapped | Pass |
| Phone 390×844 | bulk grid: select-all checks every row and updates the count | Pass |
| Phone 390×844 | bulk grid: unchecking one row leaves select-all partly checked | Pass |
| Phone 390×844 | bulk grid: the server archives allowed rows and removes the protected one | Pass |
| Phone 390×844 | no console errors | Pass |
| Desktop 1280×900 | remote grid: a 660 px grid scrolls sideways | Pass |
| Desktop 1280×900 | remote grid: the sticky column and its header stay at the left edge while the rest scrolls | Pass |
