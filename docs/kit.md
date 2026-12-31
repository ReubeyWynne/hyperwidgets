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
| Icons | `Icon`, `IconButton`, `SvgIcon` |
| Controls | `Button`, `SubmitButton`, `TextField`, `InputField`, `FileField`, `TextArea`, `Select`, `RadioGroup`, `Checkbox`, `Field`, `Form`, `ThemeToggle` |
| Surfaces | `Card`, `Panel`, `StatusDot`, `WithDensity` |
| Navigation | `AppShell`, `NavItem`, `Breadcrumbs`, `Tabs`, `RouteTabs` |
| Public sites | `SiteHeader`, `SiteSection`, `SiteHero`, `SiteGallery`, `SiteFooter` |
| Overlays | `Popover`, `Menu`, `Tooltip`, `Dialog`, `ConfirmDialog`, `Sheet` |
| Data | `DataList` with `DataColumn<T>`, `LazyColumn<T>` with `LazyBatch<T>`, `VirtualColumn<T>` |

`TextArea`, `Select` and `RadioGroup` bind a `Signal<string>`. `Select` and `RadioGroup` take a list of `ChoiceOption(value, label)`, and the signal holds the value of the chosen option. A radio group needs a `name`, because the browser groups radios by name and moves focus between them with the arrow keys. `TextField`, `TextArea` and `Select` also take `disabled`, `required` and `invalid`. The unstyled `RawTextArea`, `RawSelect` and `RawRadioGroup` in the core render the same native elements without a look, and `RawInput` takes `disabled`, `readOnly`, `required`, `min`, `max`, `step` and `pattern`, and `TextField` passes all of them on.

**Keep confidential text out of signals.** A password, a one-time code or a token belongs in an input without a signal: `TextField("password", type: InputType.Password, autocomplete: "current-password")`, or `RawInput` in the core. `TextArea(name)` works the same way, and so do `Select(name, options, selected)`, `RadioGroup(name, options, selected)`, `Checkbox(name, label, isChecked)` and `Switch(name, label, isChecked)`. A checkbox or switch without a signal sends its `value`, which is `"true"` unless you pass another, under its name when it is checked, and sends nothing when it isn't. A page with `PageScripts.None` accepts only these forms, because a radio group or checkbox with a signal is a layout error there. Its form sends it by name, through `Submit(route)` or a native post. An input without a signal needs a `name`, takes its starting text from `value`, and throws if a password input has a `value`. A patch that re-renders the form replaces what the person typed with the value that the server gives, so an uncommitted password is lost, which is intended. `HiddenInput(name, value)` renders a server-owned value, such as an idempotency ID or a revision, with no signal.

## Typed inputs, files and forms

`InputField` (and `RawValueInput` in the core) binds a number, a date or a time. The signal's type picks the input: `int`, `long`, `float`, `double` and `decimal` give `type="number"`, `DateOnly` gives `date`, `TimeOnly` gives `time` and `DateTime` gives `datetime-local`. `InputType` also names `Month`, `Week`, `Color` and `Range`. Give the signal an initial value, for example with `.Signals("{quantity: 1}", ifMissing: true)`, because Datastar sends a number only when the signal starts as one, and an empty date arrives as an empty string that a typed signal can't read.

`FileField(name, accept, multiple)` (`RawFileInput` in the core) has no signal, because a file never goes into a signal. Put it in a `PostForm` with `multipart: true`, so that the form posts as `multipart/form-data`, and read the files from `form.Files` in the handler. A `Form` that runs `Submit(route)` sends signals as JSON and can't carry a file, so keep a file field out of it. The browser streams the upload, which suits large files as well as small ones.

`Form` wraps fields in a native `<form>`, and `SubmitButton` submits it. The browser checks `required`, `min`, `max`, `step`, `pattern` and `maxlength` first and shows its own messages, so `onSubmit` (usually a `Post`) runs only for a valid form and the page never reloads. Enter inside a field submits the form as well. The server still checks every value, and it reports a problem the way it reports everything else: it patches a `Field` with its `error` text, or any other widget. Pass `Submit(route)` as `onSubmit` to send only the form's own named fields, as a native submit does, instead of the page's signals. `SubmitButton` accepts optional `name` and `value` arguments for a named action; the browser includes the clicked button's value in a native form post. The demo's `/forms` page shows named submit actions alongside a native disclosure.

`Icon(IconName.Search)` draws one of about 50 built-in icons as inline SVG in the current text colour, so it follows the theme, light and dark mode, and a button's variant. The icons use a 24-unit grid and a 1.75 stroke that the `--ui-icon-stroke` custom property can change. `size` is in CSS pixels and defaults to 16. An icon without a `label` is hidden from assistive technology, so put its meaning in the text beside it. An icon with a `label` gets `role="img"`. `IconButton(icon, label, onPressed)` makes a square button that shows only the icon and takes its `aria-label` and `title` from `label`. `NavItem` takes an optional `icon` and `navigation`; navigation defaults to a full document, and `LinkNavigation.Datastar` opts into patches.

To bring your own icons, pass `SvgIcon.Parse(svg)` anywhere that takes an icon. `Parse` reads an SVG string, such as the contents of an icon file, and keeps only plain shapes (`path`, `circle`, `ellipse`, `rect`, `line`, `polyline`, `polygon` and `g`) with their geometry and paint attributes, and it encodes them again. Scripts, styles, links, event handlers and references to other resources make `Parse` throw a `FormatException`, so a string from any source is safe to draw. An icon that sets `fill` or `stroke` on its root element keeps them, which suits stroke sets such as Lucide, and an icon that sets neither is drawn as a filled glyph in the current colour, which suits sets such as Material. Parse once and keep the result, for example in a static field. A separate package can expose a whole set as `SvgIcon` values, and apps then use them exactly as they use `IconName`. For a button with text and an icon, pass a `Row` of both to `Button`.

`Button` takes a `ButtonVariant`: `Primary`, `Accent`, `Outline`, `Ghost` or `Danger`. `onPressed: null` disables it. `Tabular` applies `font-variant-numeric: tabular-nums` so numbers align in columns without switching to a monospace font.

## Breadcrumbs show the path to the current page

`Breadcrumbs` takes the steps from the root to the current page and renders a `<nav>` with an `aria-label` that holds an ordered list. The last step is the current page, so it is plain text with `aria-current="page"` even when it has an href. An earlier step without an href is plain text as well. `Crumb.To(label, route)` links a step to a typed route.

```csharp
Breadcrumbs([
    Crumb.To("Home", new HomePage.Show()),
    new Crumb("Projects", "/projects"),
    new Crumb("Release notes"),
]),
```

A long label ends in an ellipsis and keeps its full text in the `title`. The separator and the truncation use logical CSS properties, so a right-to-left page mirrors them. In a container narrower than 30 rem, only the parent and the current page remain, and an ellipsis marks the steps that the browser hides. Hidden steps are hidden from assistive technology as well, so the parent must make sense on its own. Pass `label` to translate the landmark's name.

## Confirm destructive actions in a native dialog

`ConfirmDialog` asks before an action that can't be undone. The button that starts the action opens it with `Command.ShowModal(key)`, and the confirm button runs `onConfirm` once and closes the dialog:

```csharp
Button("Delete project", variant: ButtonVariant.Danger, command: Command.ShowModal("confirm-delete")),

ConfirmDialog("confirm-delete", "Delete this project?", "The project and its releases are removed.",
    Call(new Projects.Delete(id)), confirmLabel: "Delete project"),
```

Cancel, `Escape` and a click on the backdrop close the dialog without a request, and the browser returns focus to the button that opened it. Focus starts on Cancel, so pressing Enter straight away never confirms. The dialog has `role="alertdialog"`, and its message is the accessible description. Pass `danger: false` for a confirmation that is not destructive. The server still checks the request that `onConfirm` sends.

## Tabs switch panels or pages

`Tabs` switches between panels in the browser. A signal holds the value of the selected tab and starts as the first tab's value. A name that starts with an underscore keeps the signal off the wire:

```csharp
public static readonly Signal<string> Section = new("_section");

Tabs("release-tabs", Section, [
    new TabPanel("overview", "Overview", Text("A summary of the release.")),
    new TabPanel("changes", "Changes", ChangesList()),
], "Release sections"),
```

The tab list is a `tablist` with `aria-selected` and one tab stop. Arrow keys, `Home` and `End` move focus between tabs, and `Enter` or `Space` selects the focused tab. Each panel is a `tabpanel` that the browser hides with a class, so all panels are in the page and a selected tab keeps its place when the page patches. The tab list scrolls sideways on a narrow container.

`RouteTabs` is for tabs that are pages of their own. It renders links in a labelled `<nav>` with the same look and marks the current page with `aria-current="page"`. Each page has its own URL, so deep links, reloads and the back button work. Tab moves between the links and `Enter` follows one, as for any links. Render the current page's content below the tabs.

```csharp
RouteTabs([
    RouteTab.To("Profile", new Account.Profile(), active: true),
    RouteTab.To("Billing", new Account.Billing(), active: false),
], "Account"),
```

## Overlays open through invoker commands

`Popover`, `Menu`, `Dialog` and `Sheet` use `popover` and `<dialog>` elements, and buttons open and close them with `commandfor` and `command`. They need no script for opening and closing, and `Escape` and the back gesture work as the browser defines them. A small check in `kit.js` adds bounding-box backdrop dismiss in browsers that lack `<dialog closedby="any">`, and pure-CSS `overscroll-behavior: contain` on `dialog:modal` and `dialog::backdrop` prevents scroll chaining to the page behind a modal:

```csharp
Button("Sheet", variant: ButtonVariant.Accent, command: Command.ShowModal("kit-sheet")),

Sheet("kit-sheet", "Filters",
    Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
        StatusDot(Status.Success, "Synced 2 minutes ago"),
        StatusDot(Status.Warning, "One source is slow"),
    ]),
    actions: [Button("Done", command: Command.Close("kit-sheet"))]),
```

Pass `placement: SheetPlacement.End` to `Sheet` for a form that belongs to the page behind it. From 640 px the sheet then takes the full height of the window at its inline end, and its body scrolls between the title and the actions. On a phone it still comes up from the bottom.

An open dialog stays open when a patch morphs it, because every dialog carries `data-preserve-attr="open"`. Close it with `Command.Close` or `Patch.Run(Command.Close(key))`, or remove it. Don't write your own `data-preserve-attr` on a dialog, because the element would then have the attribute twice.

A popover sits next to its trigger through CSS anchor positioning inside `@supports (position-area: block-end)`, flipping on either or both axes when there is no room and falling back to centred placement where anchor positioning is unsupported. A button can carry both an action and a command, so "Send invite" in the demo's dialog sets a signal and closes the dialog in one click.

`Menu` accepts both command actions and destination links (`MenuItem.Link`), syncs `aria-expanded` on its trigger, and puts `focusgroup="menu wrap nomemory"` on the item group so arrow keys move focus between items and wrap from the last item to the first, and `Home` and `End` jump to the ends. Where native `focusgroup` is unsupported, `kit.js` adds equivalent arrow-key navigation and `menu` / `menuitem` roles.

Pass `openOnHover: true` to `Popover` or `Menu` to open it while a mouse points at the trigger. It closes 250 ms after the mouse leaves both the trigger and the popover. A click on the trigger keeps it open. Pointing never moves the focus and never closes another popover that the user opened with a click. A tap and the keyboard work as they do without the option.

`Tooltip(key, trigger, text)` shows a short description beside the trigger on hover and keyboard focus. It is a `popover="hint"`, so showing it leaves an open menu or popover open, and Escape closes it. The trigger gets `aria-describedby`. A few lines of kit script open it, because `interestfor` is not widely available yet. A touch screen does not show it, so give the trigger a clear label of its own. A disabled button gets no pointer events, so wrap it in an element if it needs a tooltip.

## The shell and the list adapt to their container

`AppShell` takes a title, the navigation, optional actions and the body. It shows the navigation as a column beside the body when it has 900 px, and as a drawer behind a menu button otherwise. While the narrow drawer is open, `kit.js` marks the bar and body `inert`, sets `aria-expanded="true"`, and moves focus into the drawer:

```csharp
AppShell(
    title: Text("hyperwidgets", style: TextStyle.Title).Class("ui-mono"),
    navigation: new SiteNav(),
    actions: ThemeToggle(),
    body: Padding(EdgeInsets.All(Space.Lg), Body));
```

### Compose a rail and bottom bar

`AppShellFrame` takes a header widget, the items for a single labelled navigation landmark, and the main content. At 900 px of shell width the navigation is a rail. Below that width CSS puts it at the bottom and stacks the icons and labels of direct `NavItem` children. Use a few short labels for a bar where every destination should be visible. Extra or wider items scroll horizontally within the bar and remain reachable by Tab.

Platform's organisation frame currently assembles its own header, rail and main landmark. Its adjacent styles switch `Areas` to a fixed bar, move `BesideAreas` back to the left edge, and reserve space for the bar in the page padding. The existing composition is:

```csharp
Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
    JumpTo.Finder(context),
    TopBar.Of(context),
    Column(tag: SemanticTag.Nav, crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
        .. AreaLink.Of(context).Select(link => NavLink(link, link.Area == area)),
    ]).Styled(Areas).Attr("aria-label", context.Name),
    Canvas(body, 1088).Styled(BesideAreas),
    ToastRegion(ToastsKey).Styled(Toasts),
]);
```

The equivalent frame can use the existing finder, header contents, content constraint and toast region. Extract the contents of Platform’s fixed `TopBar` to reuse them inside the frame’s header:

```csharp
AppShellFrame(
    header: Column(children: [JumpTo.Finder(context), TopBarContents(context)]),
    navigation: AreaLink.Of(context).Select(link =>
        NavItem(link.Label, link.Route, link.Area == area, icon: link.Icon)).ToArray(),
    body: Column(crossAxisAlignment: CrossAxisAlignment.Center, children: [
        ConstrainedBox(maxWidth: 1088, child: body),
        ToastRegion(ToastsKey).Class("workspace-toasts"),
    ]),
    navigationLabel: context.Name);
```

Keep page actions in the supplied body. Apps can style their page heading, actions and toast placement in their own CSS. The rail provides the `app-shell-bar`, `app-shell-navigation` and `app-shell-content` parts under `data-hw="app-shell"`. Call `.Part("app-shell-brand")` on the brand in a custom header if you want the same selector as the drawer shell. Set `--hw-shell-nav-width` on a frame to change the wide rail width. Fixed controls inside the content can use `var(--hw-shell-bottom-clearance, 0px)` as an offset from the bottom edge. The frame supplies it in the bottom-bar layout, including the safe-area inset.

Open the Demo at `/workspace-shell` for five document links, a page action and a long page ending in a field. Add `?bounded=true` to try the same page inside a bounded frame.

### Choose the scroll container

Both shell factories follow the height available in the layout. With the default `Page.DocumentScroll`, the document scrolls. The bottom bar sits in its own row and sticks to the bottom on narrow shells, with space for the safe-area inset. The header scrolls with the document. To keep the header and navigation in view and scroll only the main content, override `public override bool DocumentScroll => false;` and put the shell in a bounded layout. Tab can focus the bounded main landmark for keyboard scrolling. The content inside either mode can grow vertically.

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
2. **A press and an intersection are one request.** Both actions sit on the same button and send the same URL, and Datastar cancels an earlier request from the same element with the same URL. After each load the patch moves the rows and the next button into the parent list. The old slot disappears, so batches stay at a constant depth.
3. **A failed load keeps the button.** Datastar doesn't retry an error response. The user presses the button again, or scrolls it out of view and back in.
4. **Keyboard focus moves to the new button.** When a keyboard press loaded the batch, focus goes to the next button without scrolling, or to the list after the last batch. A load that the user didn't press leaves focus alone.
5. **Row keys are the app's choice.** Rows need keys only when the app patches them later.
6. **Loaded rows stay mounted.** The page keeps one element tree for every row that has loaded, so a list that can reach thousands of rows makes the page slower to lay out and to scroll. Use pagination, or a `DataList` with links to pages, when the count has no practical limit, or use the virtual column below.

## A virtual column keeps rows near the viewport

Register `options.UseHyperUI().UseVirtualColumns()` on hosts that use this widget. The `/virtual` page in the Demo project lets you jump through 100,000 rows.

Use a scrolling parent with a bounded height. By default, each row occupies exactly `RowHeight` CSS pixels. Taller content clips, so check your row template with large fonts and translated labels.

```csharp title="Feed.cs"
static VirtualColumn<Post> Feed(string query) =>
    new("feed", post => new PostRow(post), 56, new FeedRange(Query: query));

static Widget List(Posts posts, string query) =>
    SizedBox(height: 520, child: Scroll(Feed(query).First(
        posts.Count(query), (o, c) => posts.Read(query, o, c), version: query)));

[Route("GET /feed/range")]
public sealed partial record FeedRange(int First = 0, int Count = 40, int Request = 0, string Query = "")
{
    public static Patch Handle(FeedRange r, Posts posts) =>
        Feed(r.Query).Next(r.First, r.Count, r.Request, posts.Count(r.Query),
            (o, c) => posts.Read(r.Query, o, c), version: r.Query);
}
```

Set `VariableHeight = true` on the same definition for both `First` and `Next` when content wraps or expands. For example, use `Feed(query) with { VariableHeight = true }` for posts that average 56 pixels. Open `/virtual?Mode=messages` in the Demo to try it.

The browser uses `RowHeight` as an estimate until it measures each row. Choose a positive estimate close to the average rendered height. Keep vertical spacing inside each row. The browser adjusts the spacers and preserves the first visible row when earlier rows change height. A width change discards old measurements. The scroll thumb and distant jump positions can change as the browser measures more rows. The browser retains numeric measurements separately from the bounded cache of elements.

The route must authorise every read and apply the same ordering and filters as the initial page. Return exactly the requested number of rows. Use a stable snapshot and include its revision in the route and version. Replace the list with `First` when its contents or order change. A changed version prevents pending requests from updating the replacement.

The initial document contains 40 rows by default. Set `InitialCount` between 1 and 128 and `Overscan` between 0 and 64. The browser mounts up to 20 extra rows per side by default. It keeps nearby rows in a bounded cache and requests up to 128 missing rows at once. The browser adjusts how far ahead to fetch using recent scroll speed and response time.

A distant jump may show an empty area until the server responds. A failed request presents a retry button. A focused row stays mounted near the viewport. If a jump takes it too far away, focus moves to the list. Browser find, fragment navigation and Tab can only reach mounted rows. Provide server-side search or pagination when readers need direct access to every entry.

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
4. Keyword tokens switch styles through container style queries. `Tokens.LabelStyle` and `IndicatorStyle` hold words such as `mono` or `fill`. Use `Drafting.Theme.UseRuledCards()` for the host’s Card recipe.
5. Gestures are native scrolls. On a narrow screen a `Sheet` docks at the bottom inside a scroll-snap container, so a swipe down scrolls it away and closes it with the browser's own momentum. On a wide screen the same HTML is a centred dialog.
6. The kit respects user preferences. `prefers-contrast`, `forced-colors` and `prefers-reduced-motion` each have rules.
7. The kit targets Baseline Newly Available features (invoker commands, popover, container style queries, view transitions) and layers progressive-enhancement fallbacks where older engines need them (`@supports (position-area: block-end)`, `kit.js` dialog `closedby` dismiss, and `focusgroup` menu navigation).
8. Every page declares `interactive-widget=resizes-content` in its viewport meta tag. On Chrome for Android, the on-screen keyboard then shrinks the layout viewport, so a focused field stays visible and a sheet or dialog sized in `dvh` fits above the keyboard. Browsers that ignore the setting keep the kit script, which pads an open sheet by the height that the keyboard covers.
9. `Tokens.CornerShape` sets `corner-shape` on buttons, cards, popovers, tooltips, dialogs, sheets and menu items inside `@supports (corner-shape: bevel)`. Without that support, the corners stay round.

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
| `VirtualColumn<T>` | `Key`, `Row`, `RowHeight`, `Load`, `Overscan`, `InitialCount`, `VariableHeight`, `First(total, read, version)`, `Next(first, count, request, total, read, version)` |

<a id="the-browser-tests-check-the-kit-on-a-desktop-and-a-phone"></a>

## Verifying responsive behaviour and contrast

> [!TIP]
> Run `cd tests/browser && npm run test:contrast` whenever changing `Hyper.UI` tokens or app CSS to verify WCAG AA pixel contrast, decoded images, and zero horizontal overflow across `1440×900`, `1366×768`, and `390×844` viewports in light, dark, and reduced-motion modes.

`tests/browser/kit.mjs` exercises each overlay (`Popover`, `Menu`, `Dialog`, `Drawer`, `Sheet`), verifies menu keyboard navigation and accessible names, and checks mobile drawer modality, stacked `DataList` rows, and bottom-sheet swipe dismissal on an emulated mobile viewport. See [Testing](testing.md) for the full browser verification suite.

## Compact dialogs keep actions visible on narrow screens.

`CompactDialog` shares the title and close behaviour of `Dialog`. Its body scrolls independently. Use `AdaptiveButton` for actions that have a recognisable icon. Below 541 CSS pixels the icon replaces the visible label, which remains the accessible name. Set `data-alternate` to `true` to show the alternate icon.

```csharp
CompactDialog("preferences", "Preferences",
    body: Switch(new Signal<bool>("_alerts"), "Notifications"),
    actions: [
        AdaptiveButton(IconName.Check, "Done", variant: ButtonVariant.Primary,
            command: Command.Close("preferences")),
    ])
```

A `Switch` binds a native checkbox to a Boolean signal. Its thumb uses the current reposition timing and honours reduced motion.

## Search dialogs and command palettes support keyboard selection.

Register `options.UseCommandPalette()` (which registers `Scripts.search.js`, or call `options.AddAssets(typeof(Kit), "Scripts.search.js")` directly). `Kit.CommandPalette` builds on `Dialog` with a combobox input, a keyed `CommandPaletteList` results region, keyboard hints and local filtering when `onQuery` is omitted.

```csharp
CommandPalette("palette", query, [
    PaletteCommand.Action("Archive release", Js(() => status.Value = "Archived"),
        group: "Actions", shortcut: "A"),
    PaletteCommand.Link("Lazy list", new LazyPage.Show(),
        description: "Open the lazy loading demo", group: "Navigate"),
    PaletteCommand.Action("Publish", onPressed: null,
        description: "Unavailable until checks pass", group: "Actions", disabled: true),
])
```

Pass `onQuery` to send debounced input and submit requests to the server, and return `Patch.Widgets(CommandPaletteList(key, matches))` to replace only the results list without resetting focus in the input. For custom search dialogs, mark the dialog with `data-search-dialog` and its combobox input with `data-search-input` and `autofocus`, and give each option a unique ID inside a listbox. The site search in `samples/Site/Pages/SearchPage.cs` shows the complete custom markup.

Ctrl+K, Command+K or / opens the palette or search dialog. Arrow keys move across visible, enabled options while focus stays in the input. Disabled options are skipped and cannot be activated by Enter or click. Enter runs or opens the selected command, and Escape closes the dialog and restores focus to the trigger.

## Trees support keyed expansion and keyboard navigation.

Register `options.UseTree()` (which loads `Scripts.tree.js`). Render hierarchical data with `Kit.Tree` and `TreeNode`. Each node keeps a stable key for patches, and the tree uses roving `tabindex` with a single tab stop.

```csharp
Tree("files", [
    new TreeNode("src", "src") {
        Expanded = true,
        Children = [new TreeNode("app", "Program.cs")],
    },
], "Project files")
```

ArrowDown and ArrowUp move between visible nodes. Home and End jump to the first and last visible nodes. ArrowRight expands a collapsed branch or moves into its first child (reversed in right-to-left text). ArrowLeft collapses an expanded branch and returns focus to it, or moves to the parent branch. Enter or Space selects the focused node.

For large hierarchies, set `TreeNode.LoadChildren` to a typed route and return `Patch.Widgets(Kit.TreeChildren(parentKey, children, parentLevel))`. Each branch manages its own request and retry button independently. Collapsing a branch aborts its in-flight request and ignores late responses so a stale reply cannot reopen it.

## Toast notifications announce updates and pause on focus.

Register `options.UseToasts()` (which loads `Scripts.toasts.js`). Render one `Kit.ToastRegion` per notification scope, and append items from a route with `Patch.Append`.

```csharp
ToastRegion("toasts", maxVisible: 3)

Patch.Append("toasts", Toast("toast-1", "Changes saved.", status: Status.Success, title: "Saved"))
```

Each region keeps separate polite and assertive live announcers and clears the text briefly before each update so repeated identical messages are announced again. `Status.Danger` announces assertively. Only `maxVisible` toasts are shown at once; queued items appear as earlier toasts are dismissed.

Auto-dismiss timers pause while focus is inside the region or while a non-touch pointer hovers over a toast. Clicking Dismiss or pressing Escape inside a toast removes it and moves focus to a remaining visible toast. Pass `durationMs: 0` to keep a notification open until dismissed. Transitions and animations are disabled under `prefers-reduced-motion: reduce`.

## Constrained date entry keeps ISO values across locales.

`Kit.DateField` wraps `InputField<DateOnly>` for a native `<input type="date">`. Pass typed `DateOnly?` bounds (`min`, `max`) and optional `stepDays`. The kit formats limits as invariant `yyyy-MM-dd` strings so every culture submits the same date-only value without time-zone shifts, while the browser displays the control in the user's locale.

```csharp
DateField(releaseDate,
    min: new DateOnly(2024, 1, 1),
    max: new DateOnly(2026, 12, 31),
    required: true)
```

Use `DateConstraints.FormatIso`, `DateConstraints.TryParseIso`, and `DateConstraints.Validate` on the server to validate boundaries and format locale-appropriate error messages.

For paired bounds that allow empty values, use `Kit.DateRange` with two string signals and validate with `DateConstraints.TryParseOptionalIso` and `DateConstraints.ValidateRange`. Range errors are rendered as an alert and associated with both inputs via `aria-describedby` and `aria-invalid="true"`.

```csharp
DateRange("window", "Release window", start, end,
    min: new DateOnly(2024, 1, 1),
    max: new DateOnly(2026, 12, 31),
    allowOpenStart: true,
    allowOpenEnd: true)
```

## Data grids render keyed rows through DataList.

`Kit.DataGrid` accepts a page of rows, `GridColumn<T, TColumn>` definitions wrapping `DataColumn<T>`, the current `GridQuery<TColumn>`, a typed route builder `link`, a required `rowKey` delegate, and `GridPaging` metadata. It delegates table semantics, native column headers, custom cells, sticky columns and narrow card reflow to `DataList<T>`.

```csharp
var query = new GridQuery<ReleaseColumn>().WithSort(ReleaseColumn.Version);
var result = GridLocal.Apply(releases, query, columns);

DataGrid(result.Rows, columns, query,
    link: q => new ShowReleases(q.Sort?.Direction.ToString()),
    rowKey: r => "release-" + r.Version.Replace('.', '-'),
    paging: result.Paging,
    empty: Text("No matching releases.", style: TextStyle.Muted))
```

For a route that requests descending order, set the direction directly instead of cycling twice:

```csharp
// Before: query.WithSort(column).WithSort(column)
query = query.WithSort(column, SortDirection.Descending);
```

The one-argument `WithSort(column)` remains the UI cycle (ascending, descending, none). The two-argument form sets a direction explicitly; `None` clears sorting. Both reset the page and cursor.

Applications own query execution and URL mapping. `GridQuery<TColumn>` resets the page number and cursor whenever sort, filter or page size changes. `GridPaging` supports known totals (`GridPaging.Total`), unknown totals (`GridPaging.Unknown`) and opaque cursors (`GridPaging.Cursor`). Every row must supply a non-blank, unique `rowKey` so row patches keep focus and identity across reordering.

Setting `Sortable = true` on a `GridColumn<T, TColumn>` renders a typed link inside its native `<th scope="col">` header and sets `aria-sort` to `ascending`, `descending` or `none`. Activating the header cycles ascending, descending and unsorted while preserving active filters and resetting the page number and cursor.

Supply `filters` (`IReadOnlyDictionary<TColumn, GridFilter>`) alongside `GridColumn.Filter` builders to render a GET filter form above the grid. Use `Kit.GridTextFilter`, `Kit.GridEnumFilter`, `Kit.GridDateRangeFilter` and `Kit.GridNumericRangeFilter` with `GridFilterRange` parsing helpers. Submitting resets pagination to page 1 while preserving active sort and unrelated query values, invalid values stay visible beside their errors, and each active filter renders a clear link that keeps all other filters intact.

Supply `selection` (`GridSelection`) to add page-scoped row checkboxes keyed by `rowKey` and a bulk action bar inside your `Kit.PostForm`. The grid intersects selected keys with visible rows and keeps the select-all checkbox's indeterminate state and count updated. Always reauthorise submitted keys on the server. When combining filters with a POST bulk form, render `Kit.GridFilterForm` outside the POST form and pass its ID as `filterFormId`.

In the narrow card form, below `40rem`, a grid keeps the sort links and the select-all box on screen. It shows them in one wrapped row above the cards and still hides the other header cells. Give a grid a `maxHeight` to scroll its rows under a pinned header. A grid that is wider than its container then scrolls sideways, and a column with `Sticky = true` stays at the start edge. The demo's remote grid on `/kit` does both, and `npm run test:grid` checks it at desktop and phone widths.

Grid links opt into Datastar navigation, so a click fetches a patch and a modified click opens the typed route in a new tab. Make the route's handler answer a page load with the page and a Datastar request with `Patch.Widgets(...)` for the grid, added to `Patch.PushUrl(route)`. The click then sends only the grid, and the URL it pushes lets reload, the back and forward buttons and a shared link restore the same sort, filters and page. A patch without `Patch.PushUrl` updates the grid but leaves the address bar unchanged, which breaks all three. The demo's `/kit/grid/view` route shows the pattern.

Use `Kit.Pager` independently or through `Kit.DataGrid` to render typed Previous, Next, page number and page size links without requiring a total count or client script. Numbered mode shows a compact ellipsis window for large totals, unknown-total mode omits any total count, and cursor mode forwards opaque tokens verbatim.
## Choices share stable IDs across native selects and local comboboxes.

`Choice<TId>` pairs a route scalar ID (`string`, integer, `Guid` or enum) with a display label and optional description. Duplicate labels are allowed because options are keyed and submitted by ID.

Use `Kit.ChoiceSelect` for a native `<select>` that works with no JavaScript and progressively enhances with `appearance: base-select` where supported. The signal-bound search overloads use a separate ARIA combobox. Named search fields put a filter beside the native select.

Register `options.UseCombobox()` (which loads `Scripts.combobox.js`) and render `Kit.SearchChoice` with a local list of choices:

```csharp
SearchChoice(selectedReviewer, selected: null, name: "reviewer",
    choices: [
        new Choice<string>("usr-17", "Alex Smith") { Description = "Platform" },
        new Choice<string>("usr-42", "Alex Smith") { Description = "Design" },
    ],
    placeholder: "Search reviewers...")
```

The visible text input carries no `name` attribute; a hidden input submits only the selected ID under `name`. Typing filters options by label and description and updates a polite live region. ArrowDown and ArrowUp move the active option, skipping disabled and hidden items and wrapping at the ends. Enter selects the active option and keeps focus in the input. Escape closes an open listbox and restores the selected label; pressing Escape again while closed clears the selection and keeps focus in the input.

For remote lookup, pass a typed `GET` route factory to the remote `Kit.SearchChoice` overload and return `Kit.SearchChoiceOptions` from the handler:

```csharp
SearchChoice(remoteReviewer, selected: null, name: "remoteReviewer",
    lookup: q => new LookupReviewers(q.Text, q.Limit, q.Cursor),
    placeholder: "Search remote reviewers...")
```

Each mounted instance aborts previous requests, checks a monotonic request sequence, and compares the echoed `data-choice-query` attribute before applying results, loading state or errors. Pending callbacks are invalidated on input changes before debounce, clear, close and DOM removal. Failed requests show a retry button without clearing the selected value, and pages with a `NextCursor` render a Load more button.

For multiple selections, use `Kit.ChoiceSelectMany` for a native `<select multiple>` or `Kit.SearchChoiceMany` (local or remote) for removable chips. Both emit a form presence marker (`name.__present`) so clearing all selections submits an empty list, and `SearchChoiceMany` emits one hidden input per selected ID under `name` while keeping the search text unnamed. Backspace on an empty input removes the last chip, each chip exposes a named remove button (including description text for duplicate labels), and optional `max` limits are enforced on both client and server.
## Use named Kit controls in native and enhanced forms

Pass the HTML name first to build a field without a signal. Use the same form with a native submission or enhance it with `Submit(route)`. Read the value by name in the endpoint and use a server response or patch to show validation.

| Control | Named arguments | Submitted values |
| --- | --- | --- |
| `InputField<T>` | Name and optional typed `value`. Use `InputField<int>("quantity")` when there is no initial value. | Invariant number, date or time text. An empty enabled field submits an empty string. |
| `DateField` | Name, optional `DateOnly` value and optional typed bounds. | ISO date or an empty string. |
| `DateRange` | Group key, legend and two field names. Optional `start` and `end` set their defaults. | Two independently named ISO dates or empty strings. |
| `ChoiceSelect`, `SearchChoice` | Name, choices and an optional selected `Choice<TId>`. Supply an empty-ID choice for custom empty-option text. | One ID or an empty string. `required` prevents submitting the empty option. |
| `ChoiceSelectMany`, `SearchChoiceMany` | Name, choices and an optional list of selected IDs. | One entry per selected enabled option in option order. `name.__present` alone means the user cleared the selection. |

Disabled controls and their presence markers are omitted. Read-only date and typed input fields still submit their values. For named search controls, `UseCombobox()` enables a separate unnamed filter over the supplied choices. The select works with JavaScript disabled, and the filter text is excluded from the POST. The signal overloads still provide the local and remote comboboxes. Tabs and CommandPalette represent navigation or client state.

### Reset a form after a successful mutation

Give `PostForm` a key and pass that same key to `Patch.ResetForm`. The patch restores native defaults after widget patches and fires the browser's cancelable reset event. Leave the form alone when returning validation errors so the browser retains edits. When re-rendering a failed native submission, use the submitted form values to populate the fields.

In the Platform Grant Access drawer, key the inner form separately from the drawer. Replace the optional `Forms.Input` date fields with `Field(label, DateField("from"))` and `Field(label, DateField("until"), hint: ...)`, or use `DateRange` with the same two names. Keep the existing `member` select bound to `_member` for the member-row shortcut. It submits its named value. Keep `grant`, `page` and `q` as hidden fields. Replace the raw selector and script in `Forms.Accepted` with a reset for the inner form and keep the existing close command:

```csharp
Patch.Widgets(page.Form())
    + Patch.Signals(GrantAccessForm.Member, "")
    + Patch.Run(Command.Close(MembersPage.GrantDrawer))
    + Patch.ResetForm("grant-access-post")
```

Use `key: "grant-access-post"` on the inner `PostForm`. Keep rendering the next grant ID in `page.Form()` and clearing the browser-only member signal explicitly. Reset restores the rendered defaults, including the fresh hidden ID.

## Bind named form controls with ASP.NET Core

Use ordinary HTML names. For simple endpoints that can return a standard HTTP 400 on invalid input, use ASP.NET Core's `[FromForm]` on a route handler parameter.

```csharp
[Route("POST /orders/quantity")]
public sealed partial record SetQuantity
{
    public static IResult Handle(SetQuantity route, [FromForm] int quantity) =>
        TypedResults.Text($"Quantity: {quantity}");
}
```

Configure ASP.NET Core antiforgery services and middleware for native form-bound endpoints. The .NET 11 request delegate generator binds the scalar above through Hyper's generated route, but reports `RDG003` for a complex form parameter or a collection of complex items. The packed consumer verifies the scalar response, both the empty and absent optional values, and the 400 responses for missing and malformed integers.

When a form must redisplay invalid text or bind keyed rows under Native AOT, read the ASP.NET form collection and parse the editable fields in the handler. `FormAttempt.Read(form)` captures the submitted text, and the application controls parsing and validation. Use `new FieldPath(nameof(Order.Customer))` to reuse the property name. A text input with `inputmode="numeric"` retains malformed values such as `12x` for redisplay.

`Kit.FormOrderMarker` emits the conventional `Lines.index` field with an encoded key for each row in DOM order. The row fields use names such as `Lines[k3].Quantity`. `TryGetOrder` returns decoded keys, so the handler can keep row identity while reordering and reject invalid or duplicate keys. `Kit.FormPresenceMarker` and the multiple-choice controls emit a field such as `Lines[k3].Tags.__present`. `TryGetMany` returns an empty list when only the marker is submitted and returns false when both the field and marker are absent. Forms already open with the previous hidden names can still be submitted.

Use `Kit.FormField` to display a field's attempted text beside its errors linked through `aria-describedby` and `aria-invalid="true"`. Place `Kit.FormSummary` at the top of the form with plain `#field-id` anchors to every invalid control, including multiple anchors for cross-field errors. Return HTTP `422 Unprocessable Entity` from the page's `StatusCode` override when `Errors` is non-empty.

### A form protects edits while it saves and when another save wins

`Kit.PostForm` reports its `FormState` in `data-state`, and the script that the kit registers keeps it current. The form starts as `clean`, becomes `dirty` on the first edit, and is `pending` from the moment that a submission starts until the response replaces the document. While it is pending, the form sets `aria-busy="true"`, marks its submit buttons `aria-disabled="true"`, and ignores a second submission, so a double click sends one request. A patch that renders the form again keeps typed text, and the script returns the state to `dirty`. Style the states with `[data-ui-form][data-state='dirty']` and its siblings.

A concurrent edit needs a version that the application owns. Render `Kit.FormVersion(version)` inside the form, and read `form["__version"].FirstOrDefault()` in the save handler. When the posted version is not the current one, do not save. Render the page again with the attempt, `FormState.Conflict` on the form, the server's current version in `Kit.FormVersion`, and a `Kit.FormConflictNotice` that shows the server's values from a `FormConflict<TModel>`. The viewer compares the two, edits the attempt and saves again. That save carries the new version, so it replaces the other values on purpose. Return `422` for the conflict page, as for any failed save.

```csharp
if (!store.TrySave(form["__version"].FirstOrDefault(), model, out var current))
    return new OrderPage
    {
        Attempt = attempt,
        Conflict = new FormConflict<Order>(current.Order, current.Version),
        Version = current.Version,
    };
return Patch.Redirect("/orders");   // 303 for a post without Datastar, so a reload cannot save twice
```

The demo's `/forms` page shows the whole flow. Its "Save as another user" button makes the next save conflict.

## Style a component through its public CSS hooks

Select a component with `[data-hw="app-shell"]` and an individual part with `[data-hw-part="app-shell-bar"]`. Use the part name even when a wrapper sits between the component and the part. The kit can change internal classes, element types and wrapper order.

The following table lists the supported hooks. Optional parts appear when you supply the corresponding content.

| Component in `data-hw` | Names in `data-hw-part` |
| --- | --- |
| `app-shell` | `app-shell-bar`, `app-shell-brand`, `app-shell-actions`, `app-shell-navigation`, `app-shell-content` |
| `dialog` | `dialog-header`, `dialog-title`, `dialog-body`, `dialog-actions` |
| `command-palette` | `command-palette-input`, `command-palette-list`, `command-palette-option` |
| `data-grid` | `data-grid-sort`, `data-grid-filters`, `data-grid-filter`, `data-grid-filter-clear`, `data-grid-selection`, `data-grid-select` |
| `date-range` | `date-range-legend`, `date-range-fields`, `date-range-description` |
| `form-summary` | `form-summary-title`, `form-summary-list`, `form-summary-link` |
| `pager` | `pager-status`, `pager-nav`, `pager-sizes` |
| `choice-select-many` | `choice-select-many-select` |
| `combobox` | `combobox-input`, `combobox-list`, `combobox-option`, `combobox-chips`, `combobox-chip`, `combobox-chip-remove` |
| `tree` | `tree-item`, `tree-group` |
| `toast-region` | `toast` items appended inside the region |
| `toast` | `toast-title`, `toast-message`, `toast-actions` |
| `field-affix` | `field-prefix`, `field-input`, `field-suffix` |
| `code-block` | `code-block-toolbar`, `code-block-meta`, `code-block-title`, `code-block-language`, `code-block-copy`, `code-block-pre`, `code-block-code` |
| `button` | `data-hw-variant` identifies `primary`, `accent`, `outline`, `ghost` or `danger`. |
| `card` | A panel includes `panel-title`. |
| `heading`, `label`, `status`, `progress`, `field`, `prose`, `nav-item`, `tabs`, `route-tabs`, `breadcrumbs`, `sheet`, `popover`, `menu`, `tooltip`, `checkbox`, `switch`, `radio-group`, `choice-select` | Use the component selector directly. |

Selection controls (`Checkbox`, `Switch`, `RadioGroup`) and `FieldAffix` respect `WithDensity(...)` through `--ui-control-h` and display `--ui-danger` styling when `invalid: true` sets `aria-invalid="true"`. `Progress` wraps native `<progress>` with a required accessible `label`, supports determinate (`value` and `max`) and indeterminate (`value: null`) states, and disables its slide animation under `prefers-reduced-motion: reduce`.

Place overrides in `hw.app`. Hyper already places rules that you register with `AddCss` or `AddAssets` in this layer. Keep the layer declaration for a standalone stylesheet.

```css
@layer hw.app {
  .docs-shell {
    --hw-shell-nav-width: 16rem;
    --hw-shell-drawer-width: 17rem;
  }

  @container (max-width: 640px) {
    .docs-shell [data-hw-part="app-shell-bar"] {
      --hw-shell-bar-gap: 4px;
      --hw-shell-bar-padding: 6px;
      --hw-shell-actions-gap: 4px;
    }
  }

  .docs-shell [data-hw="nav-item"][aria-current="page"] {
    text-decoration: underline;
  }
}
```

The bar padding applies to both inline edges. The drawer width remains bounded by the viewport. Set `--hw-dialog-width` and `--hw-dialog-padding` on a dialog to change its preferred width and body padding. The body padding is 16 px by default in both dialog variants, and both retain their viewport limits.

Use `Part("invoice-total")` on a widget that you own to publish a part. Choose a component-specific name that starts with a lowercase ASCII letter and contains only lowercase letters, digits and hyphens. Keep each element's part name stable across releases. Use native states such as `:disabled`, `:focus-visible` and `[open]` when they apply.

Wrap a control with `FieldAffix(field, prefix: "£", suffix: "GBP")` to place decorative text alongside it. Include the units in the field label for screen readers. Apply bindings and labels directly to the control.

Use `Kit.Prose(child)` to style document content. Pass the rendered code and its plain text to `Kit.CodeBlock(Text(source), source, "C#")`. To enable copying, register `options.AddAssets(typeof(HyperOptions), "Scripts.hyper-clipboard.js")` once. Pass `showCopy: false` to omit the button.

## Define grid tracks and change spacing at container breakpoints

`GridColumns` applies CSS Grid to the element that a widget renders. The browser places its direct children in source order. `GridColumnSpan` lets a child occupy multiple tracks. The modifier leaves Hyper's server-side layout constraints unchanged.

```csharp
var flexible = GridTrack.MinMax(GridTrack.Fixed(Length.Zero), GridTrack.Fraction());

var form = Column(children: [
    Text("Light"),
    Text("Dark"),
    Text("Both colours").GridColumnSpan(2),
])
.GridColumns(GridTrack.Repeat(2, flexible))
.At(Breakpoint.Md, ResponsiveLength.Gap, Length.Px(12));

return Container(child: form).QueryContainer();
```

`At` uses the nearest ancestor that supports inline size queries. Register custom breakpoints with `AddBreakpoint`. At overlapping widths the larger minimum width takes precedence. Use `ResponsiveLength.Padding` for padding on all four sides. The app stylesheet can override these layout rules.
