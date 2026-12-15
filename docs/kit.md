# The kit

`Hyper.UI` is an optional kit on top of the unstyled core. It adds a token schema, a default theme called Drafting, and styled widgets. Drafting uses 0 to 2 px corners, hairline rules, plain labels and a teal accent.

![The /kit page: a popover, a menu, a dialog with an email field, a sheet, and the theme toggle switching to dark mode](images/kit.gif)

An app registers the kit and its theme in `AddHyper`:

```csharp
builder.Services.AddHyper(options => options.UseHyperUI(Drafting.Theme));
```

`UseHyperUI` registers the theme's tokens, the kit's CSS in `@layer hw.components` and its small client script. The demo's [`samples/Demo/Pages/KitPage.cs`](../samples/Demo/Pages/KitPage.cs) uses most of the widgets.

## The kit has these widgets

`using static Hyper.UI.Kit` brings them into scope:

| Group | Widgets |
|---|---|
| Text | `Headline`, `Label`, `Mono`, `Tabular`, `Rule` |
| Controls | `Button`, `SubmitButton`, `TextField`, `InputField`, `FileField`, `TextArea`, `Select`, `RadioGroup`, `Checkbox`, `Field`, `Form`, `ThemeToggle` |
| Surfaces | `Card`, `Panel`, `StatusDot`, `WithDensity` |
| Navigation | `AppShell`, `NavItem` |
| Public sites | `SiteHeader`, `SiteSection`, `SiteHero`, `SiteGallery`, `SiteFooter` |
| Overlays | `Popover`, `Menu`, `Dialog`, `Sheet` |
| Data | `DataList` with `DataColumn<T>`, `LazyColumn<T>` with `LazyBatch<T>`, `VirtualColumn<T>` |

`TextArea`, `Select` and `RadioGroup` bind a `Signal<string>`. `Select` and `RadioGroup` take a list of `ChoiceOption(value, label)`, and the signal holds the value of the chosen option. A radio group needs a `name`, because the browser groups radios by name and moves focus between them with the arrow keys. `TextField`, `TextArea` and `Select` also take `disabled`, `required` and `invalid`. The unstyled `RawTextArea`, `RawSelect` and `RawRadioGroup` in the core render the same native elements without a look, and `RawInput` takes `disabled`, `readOnly`, `required`, `min`, `max`, `step` and `pattern`, and `TextField` passes all of them on.

## Typed inputs, files and forms

`InputField` (and `RawValueInput` in the core) binds a number, a date or a time. The signal's type picks the input: `int`, `long`, `float`, `double` and `decimal` give `type="number"`, `DateOnly` gives `date`, `TimeOnly` gives `time` and `DateTime` gives `datetime-local`. `InputType` also names `Month`, `Week`, `Color` and `Range`. Give the signal an initial value, for example with `.Signals("{quantity: 1}", ifMissing: true)`, because Datastar sends a number only when the signal starts as one, and an empty date arrives as an empty string that a typed signal can't read.

`FileField` (`RawFileInput` in the core) binds a `Signal<UploadedFile[]>`. The browser reads each file and Datastar sends its name, media type and base64 contents with the signals, so a command reads `signals.Get(Attachment)` and calls `ReadBytes()`. Because the bytes travel inside the JSON body, this suits small files such as avatars and documents. Large uploads need an endpoint of their own.

`Form` wraps fields in a native `<form>`, and `SubmitButton` submits it. The browser checks `required`, `min`, `max`, `step`, `pattern` and `maxlength` first and shows its own messages, so `onSubmit` (usually a `Post`) runs only for a valid form and the page never reloads. Enter inside a field submits the form as well. The server still checks every value, and it reports a problem the way it reports everything else: it patches a `Field` with its `error` text, or any other widget. The demo's `/forms` page shows a form with a number, a date, a text area and a file.

`Button` takes a `ButtonVariant`: `Primary`, `Accent`, `Outline`, `Ghost` or `Danger`. `onPressed: null` disables it. `Tabular` applies `font-variant-numeric: tabular-nums` so numbers align in columns without switching to a monospace font.

## Overlays open through invoker commands

`Popover`, `Menu`, `Dialog` and `Sheet` use `popover` and `<dialog>` elements, and buttons open and close them with `commandfor` and `command`. They need no script for opening and closing, and `Escape` and the back gesture work as the browser defines them. A small check in `KitScript` adds bounding-box backdrop dismiss in browsers that lack `<dialog closedby="any">`, and pure-CSS `overscroll-behavior: contain` on `dialog:modal` and `dialog::backdrop` prevents scroll chaining to the page behind a modal:

```csharp
Button("Sheet", variant: ButtonVariant.Accent, command: Command.ShowModal("kit-sheet")),

Sheet("kit-sheet", "Filters",
    Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
        StatusDot(Status.Success, "Synced 2 minutes ago"),
        StatusDot(Status.Warning, "One source is slow"),
    ]),
    actions: [Button("Done", command: Command.Close("kit-sheet"))]),
```

A popover sits next to its trigger through CSS anchor positioning inside `@supports (position-area: block-end)`, flipping on either or both axes when there is no room and falling back to centred placement where anchor positioning is unsupported. A button can carry both an action and a command, so "Send invite" in the demo's dialog sets a signal and closes the dialog in one click.

`Menu` accepts both command actions and destination links (`MenuItem.Link`), syncs `aria-expanded` on its trigger, and puts `focusgroup="menu wrap nomemory"` on the item group so arrow keys move focus between items and wrap from the last item to the first, and `Home` and `End` jump to the ends. Where native `focusgroup` is unsupported, `KitScript` adds equivalent arrow-key navigation and `menu` / `menuitem` roles.

## The shell and the list adapt to their container

`AppShell` takes a title, the navigation, optional actions and the body. It shows the navigation as a column beside the body when it has 900 px, and as a drawer behind a menu button otherwise. While the narrow drawer is open, `KitScript` marks the bar and body `inert`, sets `aria-expanded="true"`, and moves focus into the drawer:

```csharp
AppShell(
    title: Text("hyperwidgets", style: TextStyle.Title).Class("ui-mono"),
    navigation: new SiteNav(),
    actions: ThemeToggle(),
    body: Padding(EdgeInsets.All(Space.Lg), Body));
```

`DataList` emits native `table`, `thead`, `tbody`, `tr`, `th scope="col"` and `td` elements. CSS lays the table out as a grid with subgrid rows, and the row groups use `display: contents`. Every element also keeps its ARIA role (`table`, `rowgroup`, `row`, `columnheader`, `cell`), because a browser can drop the table semantics of an element whose display is not a table value. Below 40 rem the rows become one card each. The column headers stay in the accessibility tree when they are hidden, while the narrow-screen `data-label` pseudo-elements use `content: attr(data-label) / ""` so screen readers do not announce labels twice. Both widgets render the same HTML for every width.

`DataList` takes `maxHeight` to become a scroll region with the header row pinned to its top edge. A column marked `Sticky = true` stays at the start edge while a wide list scrolls sideways. One scroller handles both axes, so no browser needs single-axis scrolling for this. Below 40 rem, the card form replaces both. The demo's `/releases` page shows it.

Two other CSS Wrapped 2026 features need no kit code. A popover that is anchored to an element with a `translate` or `transform` follows the element in Chromium 158 without any kit code. A browser without that behaviour places the popover from the untransformed box. A header that hides on scroll with `@container scroll-state()` would need the page's scroller to be a `scroll-state` container, and the kit does not know which element scrolls, so `SiteHeader` has no auto-hide option.

![The /kit page narrowing to phone width: the navigation becomes a drawer, the data list stacks its columns, and the sheet docks at the bottom](images/responsive.gif)

## A lazy column appends one batch at a time

`LazyColumn<T>` renders the first batch of a long list and a "Load more" button. The button asks for the next batch when it is pressed or when it scrolls into view, whichever comes first. The response replaces the button with the new rows and a fresh button, or with the rows alone after the last batch. The demo's `/lazy` page shows it, and `tests/browser/lazy.mjs` checks it.

The app keeps the state, and the kit holds none. A batch is a `LazyBatch<T>` of items and the cursor of the batch after them, and a null cursor ends the list. `LazyBatch.Offset(source, offset, size)` builds one for a source that you read by position. It reads `size + 1` items, so it learns whether another batch follows without reading the rest of the source.

```csharp title="Feed.cs"
static LazyColumn<Post> Feed(string query) =>
    new("feed", post => new PostRow(post), cursor => new FeedMore(cursor, query));

// The page: the first batch.
Feed(query).First(LazyBatch.Offset(posts.Search(query), 0, 20), version: query)

// The route that the button requests. It carries the cursor and the query.
[Route("GET /feed/more")]
public sealed partial record FeedMore(string? Cursor = null, string? Query = null)
{
    public static Patch Handle(FeedMore route, Posts posts) =>
        Feed(route.Query ?? "").Next(route.Cursor ?? "0",
            LazyBatch.Offset(posts.Search(route.Query ?? ""), int.Parse(route.Cursor ?? "0"), 20), route.Query ?? "");
}
```

These rules decide how a lazy column behaves:

1. **A response patches only the slot of its own cursor.** Each button sits in a slot element whose key comes from the list key, the `version` and the cursor. A response that arrives after the list has been replaced finds no slot and changes nothing. Pass a `version` that differs for every query, such as the filter text. A filter change sends `First` again with a new version.
2. **A press and an intersection are one request.** Both actions sit on the same button and send the same URL, and Datastar cancels an earlier request from the same element with the same URL. A repeated response morphs the slot to the same content.
3. **A failed load keeps the button.** Datastar doesn't retry an error response. The user presses the button again, or scrolls it out of view and back in.
4. **Keyboard focus moves to the new button.** When a keyboard press loaded the batch, focus goes to the next button without scrolling, or to the list after the last batch. A load that the user didn't press leaves focus alone.
5. **Row keys are the app's choice.** Rows need keys only when the app patches them later.
6. **Loaded rows stay mounted.** The page keeps one element tree for every row that has loaded, so a list that can reach thousands of rows makes the page slower to lay out and to scroll. Use pagination, or a `DataList` with links to pages, when the count has no practical limit, or use the virtual column below when the rows have one fixed height.

## A virtual column keeps only the rows near the view mounted

`VirtualColumn<T>` shows a list of fixed-height rows, such as 10,000 of them, and keeps about 40 to 100 mounted. A top and a bottom spacer give the list its full height, so the scroll bar and a jump to a distant row work. The demo's `/virtual` page shows it, and [the experiment record](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/experiments/virtual-column.md) has the measurements.

The browser keeps the scroll geometry. A script in the kit reads the scroll position, and when the mounted rows stop covering the view plus an overscan, it asks the server for a range. The request names the rows that it wants (`first`, `count`) and the rows that it holds (`from`, `have`). The server sends only the rows that the browser lacks, or the whole window when the two ranges don't touch. The script removes rows that are far from the view and sets the spacer heights from the first and last mounted row.

```csharp title="Feed.cs"
static VirtualColumn<Post> Feed(string query) =>
    new("feed", post => new PostRow(post), 56, new FeedRange(Query: query));

// The page: the first rows, inside a scrolling box of bounded height.
SizedBox(height: 520, child: Scroll(Feed(q).First(posts.Count(q), (o, c) => posts.Read(q, o, c), version: q)))

// The route. The list adds first, count, from and have to the URL, so the route declares them.
[Route("GET /feed/range")]
public sealed partial record FeedRange(int First = 0, int Count = 40, int From = 0, int Have = 0, string? Query = null)
{
    public static Patch Handle(FeedRange r, Posts posts) =>
        Feed(r.Query ?? "").Next(r.First, r.Count, r.From, r.Have, posts.Count(r.Query ?? ""),
            (o, c) => posts.Read(r.Query ?? "", o, c), r.Query ?? "");
}
```

These rules decide how a virtual column behaves:

1. **Rows have one fixed height.** The widget wraps each row in a keyed element of `RowHeight` pixels and clips a taller row. It computes the scroll geometry from that height.
2. **A response to an older request never applies.** Datastar cancels an earlier request only when the URL is the same, and every range has its own URL, so the script cancels the earlier request itself. The script also reads the mounted range from the document each time, so a response that found nothing to attach to leaves a gap that the next check fills.
3. **A new `version` replaces the list.** The keys inside the list include the version. A response that belongs to the old query finds no element to attach to and changes nothing. Send `First` again with the new version when a filter changes.
4. **Ranges are positions.** A row that another user inserts shifts every later row, so use a list whose order is stable while the user scrolls, or send `First` again.
5. **A focused row stays mounted while it is within 100 rows of the view.** A jump that takes the view further away unmounts it, and focus returns to the page.
6. **Only mounted rows exist for keyboard navigation, browser find and fragment links.** Each row has `aria-posinset` and `aria-setsize`, so a screen reader announces its place in the whole list. A list that needs search or links to any row is better paginated.

## The public-site kit uses normal document flow

`SiteHeader` displays document links in a horizontal navigation on wide screens and a native
disclosure on narrow screens. It marks the current page. `SiteSection` and `SiteFooter` centre their
contents on a shared measure. Use `SiteSection(child, fullBleed: true)` for an edge-to-edge section.
`SiteHero` places copy beside its media by default and overlays the copy with a bottom-weighted gradient scrim when using `SiteHeroLayout.Overlay`.
`SiteGallery` keeps its items in reading order and adds columns as space allows.

Site tokens control the measure, gutters, spacing and media aspect ratios. The app chooses the fonts,
colours, copy and imagery. See the [portfolio sample](../samples/Demo/Pages/Portfolio.cs) for both hero
layouts, `FetchPriority.High` on the hero image, an art-directed picture and project links.

## These rules shape every widget in the kit

1. Every widget is a core primitive with a class, such as `RawButton(...).Class("ui-btn")`. The look lives in `@layer hw.components`, so an app can override any of it in `@layer hw.app` without `!important`.
2. Controls follow the pointer, not the screen width. Under `pointer: coarse`, every control grows to a 44 px target, and text fields use at least 16 px text so that a phone doesn't zoom into them. `WithDensity` makes a subtree compact or comfortable, and `.ui-field` styles `:user-invalid` after interaction.
3. Text sizes are fluid and honour OS text scaling. The Drafting text roles use `clamp()` with `rem` and container units, `<meta name="text-scale" content="scale">` opts into OS text scaling, `.ui-heading` uses `text-wrap: balance`, `.hw-prose` uses `text-wrap: pretty`, and button and status labels trim leading with `text-box: trim-both cap alphabetic`.
4. Keyword tokens switch styles through container style queries. `Tokens.LabelStyle`, `IndicatorStyle` and `PanelStyle` hold words such as `mono` or `ruled`, and rules such as `@container style(--ui-panel: ruled)` read them.
5. Gestures are native scrolls. On a narrow screen a `Sheet` docks at the bottom inside a scroll-snap container, so a swipe down scrolls it away and closes it with the browser's own momentum. On a wide screen the same HTML is a centred dialog.
6. The kit respects user preferences. `prefers-contrast`, `forced-colors` and `prefers-reduced-motion` each have rules.
7. The kit targets Baseline Newly Available features (invoker commands, popover, container style queries, view transitions) and layers progressive-enhancement fallbacks where older engines need them (`@supports (position-area: block-end)`, `KitScript` dialog `closedby` dismiss, and `focusgroup` menu navigation).

`Field` wraps a label, control, and optional `hint` or `error`. If the control has no `Key` or explicit `id`, `Field` derives a stable id (or uses `controlId`), connects the hint/error element via `aria-describedby`, and sets `aria-invalid="true"` when `error` is supplied.

## Kit options, overlays and table configuration

| Type | Members and behaviour |
|---|---|
| `Command` | `ShowModal(key)`, `Close(key)`, `RequestClose(key)`, `TogglePopover(key)`, `ShowPopover(key)`, `HidePopover(key)` |
| `DialogClosedBy` | `Any` (Escape, backdrop click, or close command), `CloseRequest` (Escape or close), `None` (command only) |
| `PopoverMode` | `Auto` (light-dismiss and mutually exclusive), `Manual`, `Hint` |
| `MenuItem` | `new MenuItem(label, onPressed)` with `Danger` and `Key`, or `MenuItem.Link(label, routeOrHref, navigation)` |
| `ButtonVariant` | `Primary`, `Accent`, `Outline`, `Ghost`, `Danger` |
| `Status` | `Neutral`, `Success`, `Warning`, `Danger` |
| `Density` | `Compact`, `Default`, `Comfortable` |
| `SiteHeroLayout` | `Split` (content beside media), `Overlay` (copy over bottom-weighted scrim) |
| `DataColumn<T>` | `Header`, `Cell`, `Width` (`ColumnWidth.Auto`, `Fixed(length)`, `Flex(share)`), `AlignEnd`, `Sticky` |
| `DataList` parameters | `rows`, `columns`, `rowKey`, `empty`, `maxHeight`, `key` |
| `LazyColumn<T>` | `Key`, `Row`, `LoadMore`, `MoreLabel`, `Spacing`, `Empty`, `First(batch, version)`, `Next(cursor, batch, version)` |
| `VirtualColumn<T>` | `Key`, `Row`, `RowHeight`, `Load`, `Overscan`, `InitialCount`, `First(total, read, version)`, `Next(first, count, from, have, total, read, version)` |

<a id="the-browser-tests-check-the-kit-on-a-desktop-and-a-phone"></a>

## Verifying responsive behaviour and contrast

> [!TIP]
> Run `cd tests/browser && npm run test:contrast` whenever changing `Hyper.UI` tokens or app CSS to verify WCAG AA pixel contrast, decoded images, and zero horizontal overflow across `1440×900`, `1366×768`, and `390×844` viewports in light, dark, and reduced-motion modes.

`tests/browser/kit.mjs` exercises each overlay (`Popover`, `Menu`, `Dialog`, `Drawer`, `Sheet`), verifies menu keyboard navigation and accessible names, and checks mobile drawer modality, stacked `DataList` rows, and bottom-sheet swipe dismissal on an emulated mobile viewport. See [Testing](testing.md) for the full browser verification suite.

