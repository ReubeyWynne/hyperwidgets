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
| Text | `Headline`, `Label`, `Mono`, `Rule` |
| Controls | `Button`, `TextField`, `Checkbox`, `Field`, `ThemeToggle` |
| Surfaces | `Card`, `Panel`, `StatusDot`, `WithDensity` |
| Navigation | `AppShell`, `NavItem` |
| Public sites | `SiteHeader`, `SiteSection`, `Hero`, `MediaGallery`, `SiteFooter` |
| Overlays | `Popover`, `Menu`, `Dialog`, `Sheet` |
| Data | `DataList` with `DataColumn<T>` |

`Button` takes a `ButtonVariant`: `Primary`, `Accent`, `Outline`, `Ghost` or `Danger`. `onPressed: null` disables it.

## Overlays open through invoker commands

`Popover`, `Menu`, `Dialog` and `Sheet` use `popover` and `<dialog>` elements, and buttons open and close them with `commandfor` and `command`. They need no script and no round trip to the server. `Escape`, the back gesture and light dismiss work as the browser defines them:

```csharp
Button("Sheet", variant: ButtonVariant.Accent, command: Command.ShowModal("kit-sheet")),

Sheet("kit-sheet", "Filters",
    Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
        StatusDot(Status.Success, "Synced 2 minutes ago"),
        StatusDot(Status.Warning, "One source is slow"),
    ]),
    actions: [Button("Done", command: Command.Close("kit-sheet"))]),
```

A popover sits next to its trigger through CSS anchor positioning, and it flips when there is no room. A button can carry both an action and a command, so "Send invite" in the demo's dialog sets a signal and closes the dialog in one click.

## The shell and the list adapt to their container

`AppShell` takes a title, the navigation, optional actions and the body. It shows the navigation as a column beside the body when it has 900 px, and as a drawer behind a menu button otherwise:

```csharp
AppShell(
    title: Text("hyperwidgets", style: TextStyle.Title).Class("ui-mono"),
    navigation: new SiteNav(),
    actions: ThemeToggle(),
    body: Padding(EdgeInsets.All(Space.Lg), Body));
```

`DataList` is a grid with subgrid rows, which turns into one card per row below 40 rem. The column headers stay in the accessibility tree when they are hidden. Both widgets render the same HTML for every width.

![The /kit page narrowing to phone width: the navigation becomes a drawer, the data list stacks its columns, and the sheet docks at the bottom](images/responsive.gif)

## The public-site kit uses normal document flow

`SiteHeader` displays document links in a horizontal navigation on wide screens and a native
disclosure on narrow screens. It marks the current page. `SiteSection` and `SiteFooter` centre their
contents on a shared measure. Use `SiteSection(child, fullBleed: true)` for an edge-to-edge section.
`Hero` places copy beside its media by default and can overlay the copy with `HeroLayout.Overlay`.
`MediaGallery` keeps its items in reading order and adds columns as space allows.

Site tokens control the measure, gutters, spacing and media aspect ratios. The app chooses the fonts,
colours, copy and imagery. See the [portfolio sample](../samples/Demo/Pages/Portfolio.cs) for both hero
layouts, an art-directed picture and project links.

## These rules shape every widget in the kit

1. Every widget is a core primitive with a class, such as `RawButton(...).Class("ui-btn")`. The look lives in `@layer hw.components`, so an app can override any of it in `@layer hw.app` without `!important`.
2. Controls follow the pointer, not the screen width. Under `pointer: coarse`, every control grows to a 44 px target, and text fields use at least 16 px text so that a phone doesn't zoom into them. `WithDensity` makes a subtree compact or comfortable.
3. Text sizes are fluid. The Drafting text roles use `clamp()` with container units, so headings scale with the space that they have.
4. Keyword tokens switch styles through container style queries. `Tokens.LabelStyle`, `IndicatorStyle` and `PanelStyle` hold words such as `mono` or `ruled`, and rules such as `@container style(--ui-panel: ruled)` read them.
5. Gestures are native scrolls. On a narrow screen a `Sheet` docks at the bottom inside a scroll-snap container, so a swipe down scrolls it away and closes it with the browser's own momentum. On a wide screen the same HTML is a centred dialog. The kit's script only watches the scroll position and the on-screen keyboard.
6. The kit respects user preferences. `prefers-contrast`, `forced-colors` and `prefers-reduced-motion` each have rules.
7. The kit depends only on Baseline web features, including invoker commands, popover, anchor positioning, `contrast-color()`, container style queries and view transitions.

## The browser tests check the kit on a desktop and a phone

`tests/browser/kit.mjs` opens each overlay, checks its position and accessible name, and checks the drawer, the stacked data list rows and the sheet's swipe on an emulated iPhone 13. `tests/browser/record-kit.mjs` recorded the first GIF, and `tests/browser/record-responsive.mjs` recorded the second. Each script drives the page and writes a WebM video. The header of `record-kit.mjs` has the `ffmpeg` command that turns a video into a GIF.
