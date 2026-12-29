# Layout

Hyper renders one HTML tree for every screen width. The browser lays out flex, grid and scrolling content in CSS. The server tracks enough information to report invalid widget placement or a missing bound where it can prove one.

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
3. The renderer throws a `LayoutException` for misplaced flex children, demonstrably unbounded scroll viewports and contradictory explicit pixel bounds. A text input or grid can use its intrinsic width in a row. The page shows the error where the widget would be, and the demo's `/broken` page shows one. The error shows its reason and widget path only in the Development environment, or when `ShowLayoutErrorDetails` is on in `AddHyper`. Elsewhere the page shows a generic message, and the server logs the full error.
4. An element's fill classes say what it fills, `hw-fw` for its width and `hw-fh` for its height, and the parent's CSS decides how: a stretch across a column, a share of a row, or a whole grid cell. A Stack places its children with its own CSS too. An element therefore renders the same alone as inside its parent, which lets a patch render one widget without the page. A flex factor from `Expanded` or `Flexible` is the one class that belongs to the parent.
5. `Patch.PageElements` renders the whole page again inside its layouts and sends only the keyed elements, so a partial gets the same CSS that it had in the full page in every case.
6. Layouts come from route-group metadata, and nested groups nest their layouts.

## Document scrolling

A page normally grows and scrolls with the document. Override `public override bool DocumentScroll => false;` on a page that needs a viewport-bounded layout, such as `AppShell` or a canvas. The page and any route-group layouts receive a bounded width and an unbounded height. A vertical `Expanded` or a widget that asks for infinite height needs a bounded ancestor in that mode. The root still fills at least the viewport, and page-backed patches render with the same constraints. A change between document and viewport modes must replace the root, for example with `Patch.WholePage`, rather than patching individual elements. When migrating, add the false override to each page rendered inside a viewport-bound layout.

`Column` uses CSS flex alignment to stretch children with automatic widths. Explicit child widths and maximum widths still apply. Pass `crossAxisAlignment: CrossAxisAlignment.Center` for centred children. `Row` defaults to centre.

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

A component reads the current path from `context.Request.PagePath`, which is how `NavLink` highlights itself.

## The core has five CSS layers

Hyper declares its layers in this order:

```css
@layer hw.reset, hw.tokens, hw.layout, hw.components, hw.app;
```

A later layer overrides an earlier one without `!important`. The layers give an app these properties:

- `Container` writes its **visual properties** (`color`, `border` and `radius`) as custom properties, such as `--hw-bg`, `--hw-fg`, `--hw-bd` and `--hw-rad`, paired with classes in `@layer hw.layout`. Component CSS from `options.AddComponentCss` goes in `@layer hw.components`, and app CSS from `options.AddCss` goes in `@layer hw.app`, so both can override them.
- The **typed units** `Length`, `Space` and `Radius` accept pixel numbers, such as `16` or `Length.Infinity`, and theme tokens, such as `Space.Md`, `Radius.Lg` and `Radius.Full`.
- The **responsive widgets** `ConstrainedBox`, `Wrap`, `AutoGrid`, `Flexible` and `Split` adapt to the space that they have in CSS alone. `Split` uses a container query, so it reacts to its own width and not to the window's. Compiled templates therefore never split by screen width. `Wrap` takes `balance: true` to even out its lines with `flex-wrap: balance`, and `Column`, `Row`, `Wrap` and `AutoGrid` take `hairlines: true` to draw a rule in each gap with CSS gap decorations. A browser without those features shows the ordinary layout. A `Scroll` uses `overflow: auto clip` or `overflow: clip auto` where the browser has single-axis scroll containers, so a horizontal scroller no longer turns into a vertical one and vertical `position: sticky` inside it keeps working.
- The **semantic primitives** `Main`, `Nav`, `Header`, `Footer`, `Section`, `Heading`, `RawButton`, `RawForm`, `RawInput`, `RawValueInput`, `RawFileInput`, `RawTextArea`, `RawSelect`, `RawRadioGroup`, `RawCheckbox`, `RawTable` and `RichText` give accessible HTML structure without any visual style. A `RawButton` centres its content on both axes, as a native button does, until a class of yours sets `align-items` or `justify-content`.

## The core widgets cover layout, structure and interaction

`using static Hyper.Widgets` brings these factory methods into scope:

`Details(summary, content, open: false)` emits native `<details><summary>…</summary>…</details>`. The browser supplies disclosure state and keyboard activation, including when the page has no script.

| Group | Widgets |
|---|---|
| Layout | `Column`, `Row`, `Stack`, `Positioned`, `Expanded`, `Flexible`, `Spacer`, `SizedBox`, `ConstrainedBox`, `Padding`, `Center`, `Align`, `Container`, `Scroll`, `Wrap`, `AutoGrid`, `Split` |
| Structure and prose | `Main`, `Nav`, `Header`, `Footer`, `Section`, `Heading`, `Details`, `Text`, `RichText`, `Span`, `Strong`, `Em`, `Code`, `InlineLink`, `Link`, `Svg` |
| Media | `Image`, `Picture` |
| Interaction | `RawButton`, `RawForm`, `RawInput`, `RawValueInput`, `RawFileInput`, `RawTextArea`, `RawSelect`, `RawRadioGroup`, `RawCheckbox`, `RawTable`, `RawDialog`, `Deferred`, `Theme` |
| Actions | `Call`, `Submit`, `Listen`, `Get`, `Post`, `Put`, `Delete`, `Js` |

`Image` writes a native `<img>` with intrinsic width and height. Pass `SrcSet` and `Sizes` on `ImageSource` when the browser should choose a resolution. `Picture` adds ordered `PictureSource` entries for a different crop or format. Give each crop its own intrinsic dimensions if its aspect ratio differs from the fallback's. Use `alt: ""` for decorative images. `ImageLoading.Auto` leaves the browser default in place; use `Lazy` for off-screen media, and pass `FetchPriority.High` for the main above-the-fold image (never combined with `Lazy`). Use CSS to set the displayed size and crop.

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

## Units, geometry and breakpoints

| Type | Values and factories |
|---|---|
| `Length` | Implicit `int`/`double` px, `Length.Zero`, `Length.Infinity`, `Px(v)`, `Rem(v)`, `Vi(v)`, `Cqi(v)`, `Percent(v)`, `Clamp(min, preferred, max)`, `a + b` (`calc()`) |
| `Space` | Implicit `int`/`double` px, `Space.Zero`, `Space.Xs` to `Space.Xl`, `Space.Px(v)` |
| `Radius` | Implicit `int`/`double` px, `Radius.None`, `Radius.Sm`, `Radius.Md`, `Radius.Lg`, `Radius.Full`, `Radius.Px(v)` |
| `EdgeInsets` | `EdgeInsets.All(space)`, `EdgeInsets.Symmetric(horizontal, vertical)`, `EdgeInsets.Only(left, top, right, bottom)` |
| `BorderSide` | `new BorderSide(color)` (1 px) or `new BorderSide(color, width)` |
| `Alignment` | `TopLeft`, `TopCenter`, `TopRight`, `CenterLeft`, `Center`, `CenterRight`, `BottomLeft`, `BottomCenter`, `BottomRight`, or `new Alignment(x, y)` |
| `Breakpoint` | `Breakpoint.Sm` (480 px), `Breakpoint.Md` (720 px), `Breakpoint.Lg` (1024 px), or `Breakpoint.Custom(name, minWidthPx)` registered via `options.AddBreakpoint(...)` |

## Semantic tags

Pass `SemanticTag` via the `tag` argument on `Column`, `Row`, or `Container` when a box needs a specific HTML5 element instead of `<div>`:

| Group | `SemanticTag` members |
|---|---|
| Landmarks | `Main`, `Nav`, `Header`, `Footer`, `Section`, `Article`, `Aside` |
| Lists and forms | `UnorderedList` (`ul`), `OrderedList` (`ol`), `ListItem` (`li`), `Form` (`form`) |
| Tables | `Table`, `TableHead` (`thead`), `TableBody` (`tbody`), `TableFoot` (`tfoot`), `TableRow` (`tr`), `TableHeaderCell` (`th`), `TableCell` (`td`) |
| Default | `Div` |

## Custom HTML with authored CSS

A custom widget that renders its own HTML can use `context.Element(tag, Key)` for browser sizing and `context.Child()` for content with unknown bounds. Previously a widget such as an accordion often overrode `Expands`, calculated a fill tuple and built a child `LayoutContext` to describe CSS sizing. For a browser-sized wrapper that plumbing can be removed.

```csharp
sealed record Fold(string Title, Widget Content) : Widget
{
    protected override void RenderCore(RenderContext context)
    {
        var root = context.Element("details", Key).Class("fold");
        root.Open();
        var child = context.Child();
        var summary = child.Element("summary");
        summary.Open();
        RenderChild(Text(Title), child);
        summary.Close();
        RenderChild(Content, child);
        root.Close();
    }
}
```

Supply any dimensions in CSS. If a custom widget forwards to a built-in widget without rendering an outer element, continue to use `ForwardKey`. `ExpandsCached` is now internal. Custom widgets that deliberately participate in Hyper's fill calculations can still override `Expands`; custom wrappers sized by CSS can omit it.

## Common `LayoutException` errors

| Error | Why it throws | Fix |
|---|---|---|
| `DataList` in `Row` | The kit table needs a bounded width for its responsive layout | Wrap the widget in `Expanded(...)` or `Flexible(...)`, or give it a bounded `SizedBox` |
| `Expanded` or `Flexible` inside `Scroll` or `Wrap` | Scrolling axes and `Wrap` are unbounded, so there is no remaining space to share | Remove `Expanded`, or bound the child with a fixed `SizedBox` |
| `Scroll` inside `Column` or `Row` without bounds | A vertical `Scroll` needs bounded height (`Column`), and a horizontal `Scroll` needs bounded width (`Row`) | Wrap the `Scroll` in `Expanded(...)` or a sized container |
| `Positioned` outside `Stack` | `Positioned` uses grid-stack absolute coordinates | Make `Positioned` a direct child of `Stack` |
| `Container(width: Length.Infinity)` in unbounded parent | Infinite extent cannot resolve without an outer bound | Wrap in `Expanded`, or pass a finite `Length` |
| `ConstrainedBox` has a pixel minimum above its pixel maximum | The declared limits contradict one another | Correct the explicit limits |
| `RawDialog` or `Deferred` without `Key` | Both require an HTML `id` for invoker commands or out-of-order streaming replacement | Pass a non-empty `key` |

## The `Svg` widget draws typed shapes

Every attribute of an SVG shape is escaped. `SvgNode.Freeze` encodes shapes that never change, such as a background map, once. A shape with an `id` attribute can be a patch target of its own: Hyper sends it in the SVG namespace, so the browser parses a lone `<g>` as SVG.


## CoordinateSpace places HTML widgets over an SVG drawing.

Create one space for the drawing and its overlays. The SVG sets the aspect ratio. Coordinates start at the upper left and increase rightwards and downwards.

```csharp
var map = new CoordinateSpace(800, 312);
Widget Marker(double x) => map.Place(x, 156, Text("A1"), key: "train-a1");
var scene = map.Scene([SvgNode.Line(0, 156, 800, 156, ("stroke", "currentColor"))], [Marker(400)]);
var update = Patch.Widgets(Marker(410));
```

Pass the results of `Place` as direct scene children. Each widget keeps its natural size. The centre sits on the point by default. Pass `Alignment.BottomLeft` to place a label above and to the right of the point. A patch can render a keyed placement independently because the space supplies both dimensions.

`Place` also takes `width` and `height` in scene units, so a control needs no percentage rules in app CSS. `map.Units(12)` gives a length of 12 scene units for any other size. Both need `QueryContainer()` on the scene, because they use container query units.

```csharp
var panel = map.Place(400, 156, Button("Stop"), key: "stop", width: 120, height: 40);
var scene = map.Scene([], [panel]).QueryContainer();
```

App CSS cannot override the `position` of a placed widget. A rule such as `position: relative` on a button therefore no longer moves it out of its place.

## The generator registers every static style and animation.

Call `options.AddDeclaredStyles()` once in `AddHyper`. The source generator writes that method, and it registers each static `StyleClass` and `Motion` that the assembly declares, including arrays of them. A declaration must be at least `internal`, or the build warns with `HWD001`. `AddStyles` and `AddMotions` still register a value that is built at startup.

## `Plays` repeats a motion without app CSS.

Declare a `Motion` as a static field and play it with `Plays` on a widget or an SVG shape. Each `Frame` sets only the properties that it names. Hyper writes the CSS inside `prefers-reduced-motion: no-preference`.

```csharp
static readonly Motion Twinkle = Motion.Frames(
    new Frame(Opacity: 0.35), new Frame(Opacity: 1), new Frame(Opacity: 0.35));

var star = SvgNode.Circle(40, 40, 2).Plays(Twinkle, every: TimeSpan.FromSeconds(3), Curve.EaseInOut);
```

A `Frame` can also set `DashOffset`, which makes a dashed line march. Pass `times` to stop after that many plays.

Pass a negative `delay` to start a copy part of the way through. Pass `when: false` to leave the element still. An `InteractiveViewer` pauses the motions that are outside its view.

The kind of animation decides what it costs on a phone. A browser can run `opacity`, `Brightness` and moves of an HTML element away from the page's own code. A move of an `Svg` widget, or of a shape inside one, also runs there, because Hyper writes it as a CSS `transform`. Two things still repaint the drawing on every frame: `DashOffset`, and a move on a shape that has its own `transform` attribute. Put such a shape inside a group and move the group. A `transform` that a style gives an `svg` shape is replaced while its motion plays.

`Motion.WhileClass` declares a one-shot motion that plays whenever the element gets a class, such as one that `ClassWhen` or a script adds. Play it with `PlaysWhile`. The element holds its last pose, and removing the class and adding it again plays it again.

```csharp
static readonly Motion Pop = Motion.WhileClass("popped",
    new Frame(Opacity: 0, Scale: 0.35), new Frame(Opacity: 1, Scale: 1.16), new Frame(Opacity: 0, Y: Length.Px(-14)));

var burst = SvgNode.Group(shapes).PlaysWhile(Pop, TimeSpan.FromMilliseconds(580), Curve.EaseOut);
```

Pass a `ScrollTimeline` in place of a time, and the scroll moves the motion on. `Entering`, `Leaving` and `Crossing` follow the element through the view. `Scroller` follows the nearest scrolling box. A browser without scroll timelines shows the element as it is.

```csharp
static readonly Motion Reveal = Motion.Frames(new Frame(Opacity: 0, Y: Length.Px(24)), new Frame(Opacity: 1));

var card = Card(title).Plays(Reveal, ScrollTimeline.Entering);
```

## Typed styles apply to the existing element.

Use `Decorate` to add a background, outline, radius, minimum width, padding or bottom border without adding a wrapper element. Use `TextStyle` for unitless line height, letter spacing, tabular figures and single-line labels.

```csharp
var ink = Color.Hex("#102131");
var stroke = new Stroke(Color.Hex("#54e2c5"), 4);
var map = new CoordinateSpace(800, 312);
var label = Text("A1", new TextStyle { NoWrap = true, Tabular = true }).HideBelow(Breakpoint.Sm);
var marker = Container(label, padding: EdgeInsets.All(4), color: stroke.Color, radius: Radius.Full);
var scene = map.Scene([SvgNode.Circle(400, 156, 7, stroke, ink)],
    [map.Place(400, 156, marker, key: "service")]).QueryContainer();
```

The browser hides the label when the nearest inline-size container is narrower than 480 pixels. The marker keeps its key and padding. Register custom breakpoints with `AddBreakpoint`. Hidden content also leaves the accessibility tree, so keep essential information available elsewhere.

## A `StyleClass` covers hover, pressed, focus and narrow screens.

Inline styles cannot express a state or a screen width. Declare a `StyleClass` as a static field beside the widget that uses it, and apply it with `Styled`. Each state is a `BoxStyle`, which sets only the properties that it names.

```csharp
static readonly StyleClass Plate = new("plate", new()
{
    Background = Paint.Linear(180, new(Color.Hex("#3a2a16")), new(Color.Hex("#261b0e"))),
    Border = new BorderSide(Color.Hex("#b88b43")),
    Padding = EdgeInsets.Symmetric(12, 6),
})
{
    Hover = new() { Color = Color.Hex("#fdf3d4") },
    Narrow = new() { Display = BoxDisplay.None },
    When = [("selected", new() { Color = Color.Hex("#f2d28a") })],
};

var button = Button("Fit").Styled(Plate);
```

`Narrow` applies at 760 pixels and below. `When` applies while the element has that class, and `NarrowWhen` does the same on a narrow screen. No rule depends on a class of an ancestor, so declare the state on each element that changes, with `ClassWhen`. When one state drives many shapes, patch it as a number with `Patch.Signals(group, values)`, such as `_state.p4x12 = 2`, and let each shape test the bits it cares about, as in `ClassWhen("tired", () => (state.Value & 2) != 0)`. `ClassWhen` works on SVG shapes too. A `StyleClass` overrides the classes of the same element in app CSS, such as `.panel button`.

A `BoxStyle` also covers effects and layout: `Translate`, `Scale`, `Saturation`, `Brightness`, `Glow`, `Margin`, `Overflow`, `AspectRatio`, `LabelColumn`, `MaxLines` and `SizeContainer`. `Cursor` sets a grab or grabbing hand, `TouchAction` hands touch gestures to the page (`BoxTouch.None`) or keeps vertical scrolling (`BoxTouch.PanY`), and `SelectText = false` stops a drag from selecting what it crosses.

A `StyleClass` can also style what the app doesn't build one by one:

- `Before` and `After` paint a box under or over the content, such as a backdrop or a vignette.
- `Parts` styles the buttons, links, drawings or direct children inside the box.
- `Touch` and `TouchAfter` apply on a touch screen.
- `NarrowParts` applies `Parts` on a narrow screen.

A `StyleClass` styles SVG shapes too. Call `Styled` on the `SvgNode`, and set `Fill`, `Stroke`, `StrokeWidth` or `StopColor`. `Paint.Image` tiles a picture, such as a sheet of rain.

A shape that needs its own outline takes a typed `Stroke` and a fill, so that a drawing holds colour tokens and no repeated attribute strings. `SvgNode.Circle`, `Line`, `Path`, `Polygon` and `Rect` all have that form, and `Rect` also takes a `radius`. Pass a `ColorToken` as the colour, and the shape writes `var(--token)`.

```csharp
var wheel = SvgNode.Circle(0, 0, 9, new Stroke(Ink, 2.4), Cream);
var plate = SvgNode.Rect(0, 0, 40, 12, new Stroke(Ink, 2, StrokeCap.Round, StrokeJoin.Round), Cream, radius: 4);
```

## Open a popover beside its control with `Anchor`.

Call `.Anchor(key)` on the control and `.AnchoredTo(key)` on the popover. Pick a side with `AnchorSide` and set the `gap` in pixels. The popover flips to the other side when there is no room. A browser without CSS anchor positioning centres it on the screen.

## `Eases` moves a value smoothly when it changes.

Call `Eases` on the element that changes, once for each property. Give it a time, such as `250.Ms()`, or a `MotionRole` that the theme times.

```csharp
Widget Train(double x) => map.Place(x, 156, Text("A1"), key: "train-a1")
    .Eases(Eased.Position, 250.Ms(), Curve.Linear);
```

Keep the same key when patching. The browser then moves the marker to its new left and top offsets over 250 milliseconds. Leave the call out for a jump such as a reset. `Eased` also names `Color`, `Background`, `Opacity`, `Filter`, `Transform` and more. The browser applies updates immediately when the user requests reduced motion.

`Eases` works on SVG shapes too, such as a gradient's stop with `Eased.StopColor`. It replaces every other transition on that element.

## `Enters` and `Leaves` animate an element that appears or hides.

Give `Enters` the pose that the element starts from, and `Leaves` the pose that it ends in. A pose is a `Frame` with opacity, place, scale or rotation. Without a time, the theme's `Enter` and `Exit` roles set it.

```csharp
note.Popover()
    .Enters(new Frame(Opacity: 0, Scale: 0.94), 180.Ms())
    .Leaves(new Frame(Opacity: 0), 120.Ms());
```

`Enters` runs when a popover or dialog opens, and when a patch adds the element. `Leaves` runs when a popover or dialog closes, and when `Show` hides the element. An element that a patch removes goes at once, so use `MovesAs` with `Patch.WithViewTransition` for that. A `StyleClass` that sets the same property overrides the pose. A browser without `@starting-style` shows the element at once.

The kit's popovers, menus and dialogs use these verbs, so calling one of them again replaces the kit's pose or time.

### A pose and a time can come from the theme.

`Opacity`, `Scale` and `Rotate` take a number or a `NumberToken`. `X` and `Y` take a length or a `LengthToken`. A time takes a `TimeSpan` or a `DurationToken`. The theme sets the value, and the browser reads it.

```csharp
static readonly NumberToken EntryScale = new("app-entry-scale");
static readonly DurationToken Quick = new("app-quick");

var theme = Drafting.Theme.With(EntryScale, 0.94).With(Quick, 180.Ms());
panel.Enters(new Frame(Opacity: 0, Scale: EntryScale), Quick);
```

## `MovesAs` moves an element from its old place to its new one.

Give the element a name that is unique on the page, and send the patch with `WithViewTransition`.

```csharp
Row(todo).MovesAs($"todo-{todo.Id}");
```

## Use one path for a track and its markers.

```csharp
var route = PathGeometry.Begin(10, 40).LineTo(90, 40).QuadraticTo(120, 40, 120, 70);
var track = route.Draw(new Stroke(Color.Current, 2));
var train = map.Follow(route, .4, Text("›"), orient: true, key: "train").Eases(Eased.Position, 250.Ms(), Curve.Linear);
```

Build each route once. Progress runs from zero to one by distance. Each quadratic adds 24 straight segments. The browser interpolates directly between successive samples, so send a sample at sharp turns. Use `SvgNode.Group` for drawing layers and `SvgNode.Freeze` for static artwork.

## SVG transforms

`BoxStyle` supports `ScaleXY`, `Rotate`, `Origin` or `OriginXY`, and `TransformBox`. Individual CSS transforms apply in translate, rotate, scale order. Preserve an SVG part's placement `transform` on an outer group and put effects on a separate inner group; CSS transforms and motion on the same SVG element can replace its placement. `CubicBezier` supplies validated control points to `Eases`, alongside the existing `Curve` choices.
