# Layout

Widgets in hyperwidgets lay out the way that Flutter's widgets do. Each parent tells its children how much space they have, and the renderer turns that into CSS classes. The server renders one tree for every screen width, and the browser resolves the responsive parts in CSS.

## Each parent passes a layout context to its children

A `LayoutContext` says whether each axis is bounded and whether the child must fill it. It is a simplified version of Flutter's box constraints. A `Column` inside a `Scroll` gives its children an unbounded height, for example, so an `Expanded` child there has nothing to fill.

```csharp
Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
    Headline("Todos"),
    Row(spacing: 8, children: [
        Expanded(TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Post("/todos"))),
        Button("Add", onPressed: Post("/todos")),
    ]),
    new TodoList(Todos),
])
```

## These rules decide the CSS that each widget gets

1. Every widget element gets the class `w`, which makes the element a flex column that does not shrink or stretch by default. Structural properties such as `flex`, `flex-direction`, `align-items`, `justify-content`, `align-self`, `display: grid`, `place-items` and `overflow` live as short utility classes in `@layer hw.layout`.
2. Wrapper widgets such as `Expanded`, `Flexible`, `Positioned`, `Show` and `On` render no element. They add classes, styles or attributes to the element that their child renders, so they don't break the chain of flex containers.
3. The renderer throws a `LayoutException` for a tree that Flutter also rejects. Examples are an `Expanded` inside a scrolling `Column` or `Wrap`, and a text input in a `Row` without `Expanded` or `Flexible`. The page shows the error where the widget would be, and the demo's `/broken` page shows one. The error shows its reason and widget path only in the Development environment, or when `ShowLayoutErrorDetails` is on in `AddHyper`. Elsewhere the page shows a generic message, and the server logs the full error.
4. An element's fill classes say what it fills, `hw-fw` for its width and `hw-fh` for its height, and the parent's CSS decides how: a stretch across a column, a share of a row, or a whole grid cell. A Stack places its children with its own CSS too. An element therefore renders the same alone as inside its parent, which lets a patch render one widget without the page. A flex factor from `Expanded` or `Flexible` is the one class that belongs to the parent.
5. `Patch.PageElements` renders the whole page again inside its layouts and sends only the keyed elements, so a partial gets the same CSS that it had in the full page in every case.
6. Layouts come from route-group metadata, and nested groups nest their layouts.

## A layout is an ordinary component with a slot for the page body

A route group names its layout with `WithLayout`. A nested group adds a second layout inside the first:

```csharp
var site = app.MapGroup("").WithLayout((body, _) => new SiteLayout(body));
var settings = site.MapGroup("/settings").WithLayout((body, _) => new SettingsLayout(body));
settings.MapGet("/profile", () => new ProfilePage());
```

The settings layout uses `Split`, which places the sidebar beside the page when it has the space and under the page otherwise:

```csharp
public sealed partial record SettingsLayout(Widget Body) : Component
{
    protected override Widget Build() =>
        Split(Breakpoint.Md, secondaryWidth: 200, spacing: Space.Xl,
            primary: Body,
            secondary: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
                Label("Settings"),
                new NavLink("Profile", "/settings/profile"),
                new NavLink("About", "/settings/about"),
            ]));
}
```

A component reads the current path from `context.PagePath`, which is how `NavLink` highlights itself.

## The core has five CSS layers

Hyper declares its layers in this order:

```css
@layer hw.reset, hw.tokens, hw.layout, hw.components, hw.app;
```

A later layer overrides an earlier one without `!important`. The layers give an app these properties:

- `Container` writes its **visual properties** (`color`, `border` and `radius`) as custom properties, such as `--hw-bg`, `--hw-fg`, `--hw-bd` and `--hw-rad`, paired with classes in `@layer hw.layout`. Component CSS from `options.AddComponentCss` goes in `@layer hw.components`, and app CSS from `options.AddCss` goes in `@layer hw.app`, so both can override them.
- The **typed units** `Length`, `Space` and `Radius` accept pixel numbers, such as `16` or `Length.Infinity`, and theme tokens, such as `Space.Md`, `Radius.Lg` and `Radius.Full`.
- The **responsive widgets** `ConstrainedBox`, `Wrap`, `AutoGrid`, `Flexible` and `Split` adapt to the space that they have in CSS alone. `Split` uses a container query, so it reacts to its own width and not to the window's. Compiled templates therefore never split by screen width. `Wrap` takes `balance: true` to even out its lines with `flex-wrap: balance`, and `Column`, `Row`, `Wrap` and `AutoGrid` take `hairlines: true` to draw a rule in each gap with CSS gap decorations. A browser without those features shows the ordinary layout. A `Scroll` uses `overflow: auto clip` or `overflow: clip auto` where the browser has single-axis scroll containers, so a horizontal scroller no longer turns into a vertical one and vertical `position: sticky` inside it keeps working.
- The **semantic primitives** `Main`, `Nav`, `Header`, `Footer`, `Section`, `Heading`, `RawButton`, `RawInput`, `RawTextArea`, `RawSelect`, `RawRadioGroup`, `RawCheckbox`, `RawTable` and `RichText` give accessible HTML structure without any visual style.

## The core widgets cover layout, structure and interaction

`using static Hyper.Widgets` brings these factory methods into scope:

| Group | Widgets |
|---|---|
| Layout | `Column`, `Row`, `Stack`, `Positioned`, `Expanded`, `Flexible`, `Spacer`, `SizedBox`, `ConstrainedBox`, `Padding`, `Center`, `Align`, `Container`, `Scroll`, `Wrap`, `AutoGrid`, `Split` |
| Structure | `Main`, `Nav`, `Header`, `Footer`, `Section`, `Heading`, `Text`, `RichText`, `Link`, `Svg` |
| Media | `Image`, `Picture` |
| Interaction | `RawButton`, `RawInput`, `RawTextArea`, `RawSelect`, `RawRadioGroup`, `RawCheckbox`, `RawTable`, `RawDialog`, `Deferred`, `Theme` |
| Actions | `Get`, `Post`, `Put`, `Delete`, `Js` |

`Image` writes a native `<img>` with intrinsic width and height. Pass `SrcSet` and `Sizes` on
`ImageSource` when the browser should choose a resolution. `Picture` adds ordered `PictureSource`
entries for a different crop or format. Give each crop its own intrinsic dimensions if its aspect
ratio differs from the fallback's. Use `alt: ""` for decorative images. `ImageLoading.Auto` leaves
the browser default in place; use `Lazy` for off-screen media, and pass `FetchPriority.High` for the
main above-the-fold image (never combined with `Lazy`). Use CSS to set the displayed size and crop.

`Stack` and `Positioned` overlap widgets, for example a badge on the corner of a tile:

```csharp
Stack(children: [
    Container(width: 180, height: 96, color: Colors.AccentSoft, radius: Radius.Lg,
        child: Center(Label("Inbox"))),
    Positioned(top: -8, right: -8, child:
        Container(padding: EdgeInsets.Symmetric(horizontal: 8, vertical: 2),
            color: Colors.Danger, radius: Radius.Full,
            child: Text("3", style: new TextStyle(Weight: FontWeight.Bold, Color: Color.ContrastWith(Colors.Danger))))),
])
```

## The `Svg` widget draws typed shapes

Every attribute of an SVG shape is escaped. `SvgNode.Freeze` encodes shapes that never change, such as a background map, once. A shape with an `id` attribute can be a patch target of its own: Hyper sends it in the SVG namespace, so the browser parses a lone `<g>` as SVG.
