# hyperwidgets

hyperwidgets is a toy project that renders Flutter-style widget trees in C# to HTML and uses Datastar for interaction. It does not use Blazor or the official Datastar SDK.

Run the demo with .NET 11:

```sh
cd Demo
dotnet run
```

The page loads Datastar 1.0.2 from jsDelivr. To serve a local copy instead, put `datastar.js` in `Demo/wwwroot`.

## Layout

The `Hyper` project contains the unstyled core, `Hyper.UI` contains the styled widget kit, `Hyper.Generators` contains the template compiler, `Demo` contains an app that uses them, `Benchmarks` measures them, and `Hyper.Tests` tests them.

| File | Contents |
|---|---|
| `Hyper/Widget.cs` | `Widget`, `Component`, `Page`, `BuildContext` and `LayoutException` |
| `Hyper/Units.cs` | Value types for CSS lengths (`Length`), spacing (`Space`), radii (`Radius`), semantic tags, input types and breakpoints |
| `Hyper/Layout.cs` | `LayoutContext` (the constraint model), alignment types, `TextStyle` and the layered CSS rules |
| `Hyper/Theme.cs` | `Color`, tokens (`ColorToken`, `LengthToken`, `FontToken`, `KeywordToken`, `TextRole`), `CoreTokens`, `ThemeData` and the layered stylesheet builder |
| `Hyper/Overlays.cs`, `Hyper/Nodes/Overlays.cs` | Invoker commands (`Command`), `RawDialog`, popover modes and custom properties on an element |
| `Hyper/Rendering.cs` | `RenderContext` and `El`, which turns constraints into CSS classes and styles |
| `Hyper/HtmlBuffer.cs` | The render output, encoded as UTF-8 while it is written |
| `Hyper/Nodes/*.cs` | Built-in layout, responsive, semantic and interactive widgets, as records |
| `Hyper/Widgets.cs` | Factory methods for `using static Hyper.Widgets` |
| `Hyper/Client.cs` | `Expr`, typed `Signal<T>` and the `Signals` request binder |
| `Hyper/Modifiers.cs` | Chainable methods that add Datastar attributes and classes to a widget's element |
| `Hyper/ClientCode.cs` | Signals groups, plugin declarations and the runtime half of translated lambdas |
| `Hyper/Dom.cs` | Typed browser objects and events for translated lambdas |
| `Hyper/Http.cs` | Layout metadata, versioned asset endpoints (`MapHyperAssets`), page rendering, `Patch`, live streams and the SSE writer |
| `Hyper/Deferred.cs` | Deferred sections: loading, streaming and assembling them |
| `Hyper/Templates.cs` | The runtime half of compiled templates: recording, caching and writing |
| `Hyper.Generators/TemplateGenerator.cs` | The source generator that compiles components into templates |
| `Hyper.Generators/ClientTranslator.cs`, `ClientGenerator.cs` | The translation of lambdas into Datastar expressions, the interceptors and the plugin methods |
| `Hyper.UI/Tokens.cs`, `Drafting.cs` | The kit's token schema and its default theme, Drafting, with `UseHyperUI` to register both |
| `Hyper.UI/Kit.cs`, `KitCss.cs` | The kit's widgets, its CSS in `@layer hw.components` and its small client script |
| `Hyper.UI/Nodes/*.cs` | `AppShell` and `DataList`, which need their own render code |

## Design rules

1. Every widget element gets the class `w`, which makes the element a flex column that does not shrink or stretch by default. Structural layout properties (`flex`, `flex-direction`, `align-items`, `justify-content`, `align-self`, `display: grid`, `place-items`, `overflow`) live as short utility classes in `@layer hw.layout`.
2. Each parent passes a `LayoutContext` to its children. The context says whether each axis is bounded and whether the child must fill it, which is a simplified version of Flutter's box constraints.
3. Wrapper widgets such as `Expanded`, `Flexible`, `Positioned`, `Show` and `On` render no element. They add classes, styles or attributes to the element that their child renders, so they do not break the chain of flex containers.
4. The renderer throws a `LayoutException` for trees that Flutter also rejects, such as an `Expanded` inside a scrolling `Column` or `Wrap`, or a text input in a `Row` without `Expanded` or `Flexible`.
5. A patch re-renders the whole page inside its layouts and sends only the keyed elements. A partial therefore always gets the same CSS that it had in the full page.
6. Layouts come from route-group metadata. Nested groups nest their layouts.

## Settings and content security policy

Each host registers its own settings with `AddHyper`, and every request reads them from the host's services. Two hosts in one process, such as two test servers, therefore keep separate themes, CSS and switches. A host that doesn't call `AddHyper` renders with `HyperOptions.Default`, which can't be changed.

```csharp
builder.Services.AddHyper(options =>
{
    options.Theme = Ui.AppTheme;
    options.AddTheme(Ui.Promo);
    options.VerifyTemplates = builder.Environment.IsDevelopment();
});
```

`app.UseScriptNonces()` gives each response a new nonce and sends a `Content-Security-Policy` header that allows only the scripts that carry it. Hyper writes the nonce on every script tag that it emits, including the scripts that move streamed sections into place. A patch that runs code, such as `Patch.Script` or the title and URL update after a link click, appends an element whose `data-init` runs the code, because a script element patched into the page can't know the page's nonce. Datastar evaluates its expressions with `Function`, so the policy still needs `'unsafe-eval'`. An app with its own policy middleware calls `http.SetScriptNonce(nonce)` instead.

## CSS layers, responsive layout and assets

Hyper declares five CSS layers in order:

```css
@layer hw.reset, hw.tokens, hw.layout, hw.components, hw.app;
```

- **Overridable visual properties.** `Container` writes dynamic visual properties (`color`, `border`, `radius`) as custom properties (`--hw-bg`, `--hw-fg`, `--hw-bd`, `--hw-rad`) paired with classes in `@layer hw.layout`. Component styles (`options.AddComponentCss` in `@layer hw.components`) and app styles (`options.AddCss` in `@layer hw.app`) override them cleanly without `!important`.
- **Typed units.** `Length`, `Space` and `Radius` accept both pixel numbers (`16`, `Length.Infinity`) and theme tokens (`Space.Md`, `Radius.Lg`, `Radius.Full`).
- **Browser-resolved responsive layout.** `ConstrainedBox`, `Wrap`, `AutoGrid`, `Flexible` and container-query `Split` adapt to available space in CSS alone. The server renders one viewport-agnostic tree, so compiled templates never split by screen width.
- **Unstyled semantic primitives.** `Main`, `Nav`, `Header`, `Footer`, `Section`, `Heading`, `RawButton`, `RawInput`, `RawCheckbox` and inline `RichText` provide accessible HTML structure and prose wrapping without imposing visual chrome.
- **Cacheable assets.** Call `app.MapHyperAssets()` to serve `/_hyper/styles.css?v=<hash>` and `/_hyper/hyper.js?v=<hash>` with `ETag` and `Cache-Control: public, max-age=31536000, immutable`. Apps that skip `MapHyperAssets()` fall back to inline `<style>` and `<script>` tags automatically.

## Theming

Widgets refer to named design tokens instead of fixed colours, and the browser picks the light or dark value of each token. The server never works out which mode is active, so a page or a patch has the same HTML in both modes, and compiled templates keep every colour in their static parts.

The core knows how to store and write tokens, but it names only a few: `CoreTokens` holds the canvas and ink colours, the focus ring, the font family, the body text role, five spacing steps and three radii. A kit or an app declares the rest. A `ColorToken` such as `new ColorToken("app-success")` renders as `var(--app-success)`, and it converts to a `Color`. A colour token can name the token for the text on top of it, so that a `Container` with that colour also sets the text colour. `LengthToken`, `FontToken`, `KeywordToken` and `TextRole` work in the same way for sizes, font stacks, keywords and text sizes.

`ThemeData` holds the values. `With` sets one token, with a light and a dark value for a colour, and the stylesheet writes each token once as a custom property:

```css
:root { color-scheme: light dark; --app-success: light-dark(#15803d, #4ade80); /* one line per token */ }
```

A colour value can be any CSS colour, including `contrast-color()`, `color-mix()` and relative colours, so a theme can derive colours in the browser instead of listing both modes. A fixed colour in widget code goes through `Color.Hex("#4f46e5")`, which checks the value. `Color.Mix`, `Color.WithAlpha` and `Color.ContrastWith` derive a colour in the browser, so they work on tokens too.

The `Theme` widget changes the tokens for one subtree, and CSS inheritance carries the change to every descendant. `Theme(Brightness.Dark, child)` renders the subtree in dark mode whatever mode the page is in. `Theme(promoTheme, child)` applies a scoped theme, which the app registers with `options.AddTheme` in `AddHyper`, so that every page's stylesheet has its class. Each scope also sets `color` again, because the text colour that a subtree inherits was resolved further up the tree.

The page follows the operating system's mode by default. The kit's `ThemeToggle` cycles between system, light and dark in the browser alone: it sets `data-theme` on the `<html>` element and stores the choice in the `hw-theme` cookie. Patches never replace the `<html>` element, so the mode survives link navigation. On the next full page load, the shell reads the cookie and writes the attribute into the first response, so the page never shows the wrong mode first. A component that must know the mode on the server can read `BuildContext.ThemeMode`, but its output then differs between requests.

Browsers from before May 2024 don't support `light-dark()`. The stylesheet gives them the light values.

## Hyper.UI, the widget kit

`Hyper.UI` is an optional kit on top of the core. It adds a token schema, a default theme called Drafting, and widgets such as buttons, fields, cards, panels, navigation, overlays, an app shell and a data list. An app registers it in `AddHyper`:

```csharp
builder.Services.AddHyper(options => options.UseHyperUI(Drafting.Theme.With(Colors.Accent, "#c2410c", "#fb923c")));
```

```csharp
Card(Column(spacing: 10, children: [
    Text("Saved", style: TextStyle.Muted),
    Button("Clear", onPressed: Post("/todos/clear"), variant: ButtonVariant.Outline),
]))
```

The kit follows these rules:

1. Every widget is a core primitive with a class, such as `RawButton(...).Class("ui-btn")`. The look lives in `@layer hw.components`, so an app can override any of it in `@layer hw.app` without `!important`.
2. **Controls follow the pointer, not the screen width.** Under `pointer: coarse`, every control grows to a 44 px target and text fields use at least 16 px text, so that a phone doesn't zoom into them. `WithDensity` makes a subtree compact or comfortable.
3. **Text sizes are fluid.** The Drafting roles use `clamp()` with container units, so headings scale with the space that they have.
4. **Keyword tokens switch styles through container style queries.** `Tokens.LabelStyle`, `IndicatorStyle` and `PanelStyle` hold words such as `mono` or `ruled`, and rules such as `@container style(--ui-panel: ruled)` read them. A style query reads the parent element, so a keyword token set by `Theme` changes the elements inside the themed element, not that element itself.
5. **Overlays use the platform.** `Popover`, `Menu`, `Dialog` and `Sheet` open and close through invoker commands (`commandfor` and `command`) on `popover` and `<dialog>` elements, so they need no script and no round trip. A popover sits next to its trigger through CSS anchor positioning. `Escape`, the back gesture and light dismiss work as the browser defines them.
6. **Gestures are native scrolls.** On a narrow screen a `Sheet` docks at the bottom inside a scroll-snap container, so a swipe down scrolls it away and closes it, with the browser's own momentum. On a wide screen the same HTML is a centred dialog. The kit's script only watches the scroll position and the on-screen keyboard.
7. **The shell and the list adapt to their container.** `AppShell` shows the navigation as a column beside the body when it has 900 px, and as a drawer behind a menu button otherwise. `DataList` is a grid with subgrid rows, which turns into one card per row below 40 rem. Both render the same HTML for every width.
8. **The kit respects user preferences.** `prefers-contrast`, `forced-colors` and `prefers-reduced-motion` each have rules.

`Patch.WithViewTransition()` asks Datastar to apply the keyed elements inside one view transition, and `.ViewTransition(name)` gives an element a name, so that it slides from its old box to its new one. Inserts and removals in the same patch are separate events, which apply without animation. To animate a new or removed item, patch its whole list by key.

## Browser code in C#

Lambdas that run in the browser are written in C#. The `ClientGenerator` translates each one into a Datastar expression at compile time, and the translated code goes into the matching attribute:

```csharp
[SignalName("_camera")]                       // an underscore keeps the signals out of requests
public sealed class Camera : ClientSignals { public double Zoom { get; set; } = 0.9; public bool Moved { get; set; } }

static readonly Camera Cam = new();           // names the group and holds its initial values

Container(key: "map", child: world)
    .Signals(Cam, ifMissing: true)                                    // data-signals:_camera__ifmissing='{"zoom":0.9,"moved":false}'
    .On(Events.Wheel, e => Cam.Zoom *= e.DeltaY < 0 ? 1.15 : 0.87)    // $_camera.zoom *= (evt.deltaY < 0) ? 1.15 : 0.87
    .Show(() => Cam.Zoom > 0.5);

Button("Done", onPressed: () => Post($"/todos/{Todo.Id}/toggle"));   // @post("/todos/5/toggle")
Text(() => $"Hello, {DisplayName.Value}");                           // "Hello, " + $displayName
```

Set `InstanceKey` when the page renders several instances of one signal type. The key is checked as a signal-name suffix, so each instance gets its own group such as `panel_left`. Read that request group with `signals.Get<Panel>("left")`.

These rules decide what a lambda can contain:

1. A property of a `ClientSignals` class becomes a signal in that group, and `Signal<T>.Value` becomes the signal itself. Assignment, compound assignment, `++` and `--` work only on signals.
2. The event object is typed by its `EventName`: `Events.Wheel` gives a `WheelEvent`, so `e.DeltaY` becomes `evt.deltaY`. Members of `DomEvent`, `DomElement` and their subclasses become the same members in camelCase.
3. Operators, `?:`, `??`, `?.`, `if` statements, blocks and string interpolation translate, as do `Math` methods, common `string` methods, `Css.Translate`, `Css.Scale`, `Browser.Now` and `Get`, `Post`, `Put`, `Patch` and `Delete`. Integer division becomes `Math.trunc`, and the `F0` to `F9` formats become `toFixed`.
4. Any part that doesn't touch the browser is a server value. A constant becomes a literal, and anything else is evaluated on each render and written as a JSON literal. `@`, `$` and the backtick are escaped in that JSON, because Datastar rewrites `@name(` even inside strings. A server value can therefore never end a string early or add code.
5. Anything else is a compile error, `HW0002`, that names the construct.

A lambda that uses server values reads them from its closure, so its type must be `partial`: the generator adds a method that reads the values to the type, which lets it read private members too. A lambda in a compiled component becomes part of the template instead, with its server values as string holes. A lambda inside a hole, such as a click handler on each row of a collection spread, is translated in place in the generated code.

The generator replaces each call with C# interceptors. `Directory.Build.props` enables them with `<InterceptorsNamespaces>$(InterceptorsNamespaces);Hyper.Generated</InterceptorsNamespaces>`, and an app outside this repository needs the same line. Each method that takes a lambda has an `Expr` overload, which the interceptor calls. `Js(() => ...)` turns a lambda into an `Expr` for any other parameter, and `Js("...")` still takes raw code.

The chainable methods add the attributes to the element that a widget renders. A whole chain becomes one wrapper widget, and the element gets the attributes in the order of the calls:

| Method | Attribute |
|---|---|
| `On(event, action, modifiers)` | `data-on:event`, with a suffix such as `__window` for each `EventModifiers` flag |
| `Every(interval, action)` | `data-on-interval__duration.250ms` |
| `Init(action)` | `data-init` |
| `Show(when)` | `data-show` |
| `Signals(group, ifMissing)` | `data-signals:name`, so one element can declare several groups |
| `ClassWhen(name, when)`, `Style(() => new() { ... })`, `AttrFrom(name, value)` | `data-class:name`, `data-style`, `data-attr:name` |
| `Class(names)`, `Attr(name, value)` | A CSS class, or any other attribute |

### Datastar plugins

Behaviour that is too complex for an expression belongs in a Datastar plugin, written in JavaScript. A partial method declares the plugin in C#, and the generator writes its body:

```csharp
[DatastarAttribute("pan-zoom")]
public static partial Widget PanZoom(this Widget child, Camera camera, double centreX, double centreY, double minZoom = 0.3);

[DatastarAction("zoomTo")]
public static partial void ZoomTo(Camera camera, double zoom);
```

An attribute plugin method adds `data-pan-zoom` with a JSON object of its arguments. A `ClientSignals` argument becomes the group's name, so the plugin can find the signals in Datastar's `root`. Inside a translated lambda, `ZoomTo(Cam, 2)` becomes `@zoomTo("_camera", 2)`.

`options.AddModule("/map.js")` loads the plugin's module on every page. The page shell writes an import map that points `datastar` at `HyperOptions.DatastarUrl`, so the module can `import { attribute, effect, root } from 'datastar'` and get the page's own copy. Skirmish's `wwwroot/map.js` is a complete example.

## Keyed lists

A patch can add and remove the items of a keyed list, so a new item doesn't make the whole list go again. Each new item renders inside the page like any other key, so it gets the same CSS as in the full page:

```csharp
Patch.Keys(page, "todo-summary").Append("todo-list", $"todo-{todo.Id}")   // also Prepend and InsertAfter
Patch.Keys(page, "todo-summary").Remove($"todo-{id}")
```

`PatchStream.List` keeps a keyed list in step on a live stream. The app passes the list's key and its items' keys in the order that the page renders them. The first call sends the whole list. Each later call removes the items that left, inserts each new item after the item before it, and sends the existing items whose HTML changed. When the items that stayed change their order, it sends the whole list again. Skirmish keeps its map's towns this way, so a new player's town arrives as one shape.

## Streaming

A page can send its shell before its slow parts are ready. Hyper has three tools for this, and the `Skirmish` game uses all of them.

A `Deferred` section renders a placeholder at once and loads its content afterwards:

```csharp
Deferred("forecast", ct => forecasts.For(own, target, ct), ForecastView, placeholder: ForecastSkeleton())
```

These rules decide how a section reaches the browser:

1. A full page load writes the page with its placeholders and flushes it. The response stays open, and each section follows as soon as it has loaded, in whatever order the sections finish. A short inline script moves each one into its placeholder.
2. A link click and a `Patch.Keys` response send their elements with placeholders first, then each section as a patch of its own.
3. The content renders with the layout context that the placeholder had, so its CSS is the same as in a page that waited. The placeholder and the content must therefore fill the same axes, or the section shows a layout error.
4. A section that fails or takes longer than `HyperOptions.SectionTimeout` shows an error in its place. The rest of the page is unaffected.
5. A page that sets `StreamSections` to false waits for every section and sends the finished page. The result is byte-for-byte the same as a streamed page after its scripts have run, and the tests check this.
6. A patch loads only the sections inside the elements that it sends. A section elsewhere loads only when a requested key isn't found outside it.

`Patch.Live` keeps a page live over one SSE stream. The app publishes to a `ChangeFeed` after it changes its state, with the keys of the rows that the change touched. The page names its live parts by overriding `Page.Live`: keyed elements, which the stream sends when their HTML changes, and keyed lists. After each change, the stream renders the page once with the latest state. Of the rows that stayed in a list, it sends only the rows that the change names, so a battle in Skirmish sends the two towns that fought. A burst of changes costs one render, because a busy stream merges the changes that it missed.

```csharp
// In GamePage
public override LiveParts Live => new(LiveKeys, new LiveList("map-towns", TownKeys(S)));

// In Program.cs
play.MapGet("/live", (string token, World w, Forecasts f) =>
{
    if (w.Find(token) is not { } player) return Results.NoContent();
    return Patch.Live(w.Changes, () => new GamePage(w.Snapshot, player, f))
        .AtMostEvery(TimeSpan.FromMilliseconds(100))
        .While(() => w.Connect(player))
        .OnSent(stream => stream.Signals(Meter.Of(stream.Stats)));
});
```

`AtMostEvery` caps the renders for each browser, `While` holds a resource for as long as the stream is open, and `OnSent` runs after each render that sent something. A plain `Publish()` names no rows, so every row renders and the stream compares its HTML. `PatchStream.Update` does the same work inside a handler that needs more control.

The `Svg` widget draws typed shapes, so every attribute is escaped. `SvgNode.Freeze` encodes shapes that never change, such as terrain, once. A shape with an `id` attribute can be a patch target of its own: Hyper sends it in the SVG namespace, so the browser parses a lone `<g>` as SVG.

## Compiled templates

A component whose record is `partial` is compiled into a template when its `Build` is a single expression, or a block of local variables followed by `if` and `return` statements. Nothing else changes in the code that you write:

```csharp
public sealed partial record TodoRow(int Number) : Component
{
    public override string? Key => $"todo-{Number}";

    protected override Widget Build(BuildContext context) =>
        Row(spacing: 12, children: [
            Button("Done", onPressed: Post($"/todos/{Number}/toggle")),
            Expanded(Text($"Todo item number {Number}")),
        ]);
}
```

The generator sorts each part of the `Build` expression into one of three kinds:

| Kind | Examples | What happens |
|---|---|---|
| Static part | `Button("Done", ...)`, `spacing: 12` | Rendered once per template and stored as text |
| Hole | Text that depends on the data, child components, collection spreads | Filled in on every render |
| Structure value | `subtle: Todo.Done`, the condition of a `? :` between widgets | Selects a template, so each combination gets its own |

Only a value with a small, fixed set of values can be a structure value: a `bool`, an enum, or a `? :` whose branches are such values or don't depend on the data, such as `overdue ? TextStyle.Muted : null`. A number, a record or any other data would give each distinct value its own template. Instead, the smallest widget around such a value becomes a hole, so `Badge(owner)` or `Container(width: Width)` renders normally on each request while the rest of the component stays compiled. As a safety net, each component type keeps at most `HyperOptions.MaxTemplatesPerComponent` templates, 64 by default, and renders new combinations normally after that.

On first use, the runtime renders the tree once with markers in the holes and splits the output at the markers. The marker for a string carries a probe of every ASCII character, so the runtime learns how the library escaped that hole, for example for HTML or a JavaScript string. After that, rendering the component copies the stored text, which is already encoded as UTF-8, and fills in the holes. Each template is specific to the component's layout context, so the CSS is always the same as normal rendering produces.

A block body compiles like a single expression. The generator turns `if (c) return a; return b;` into `c ? a : b`, so the condition is a structure value. A local whose type is a widget, such as `var card = Card(...)`, becomes part of the marked tree. Any other local is data: the generated code evaluates it on every render, and the expressions after it can use it. Local variables must come before the first `if` statement, because a local inside a branch would only be evaluated when that branch runs.

These rules keep the output identical to normal rendering:

1. Every child component is a hole, even one with constant arguments, because its `Build` can read the `BuildContext`.
2. Holes inside a branch of `? :` are only evaluated when that branch is taken.
3. A component falls back to normal rendering when its template can't be proven correct. Examples are a `Stack` whose children are holes, a `Deferred` section in the static parts, a hole that disappears from the output, and escaping that isn't character by character.
4. A `Patch.Keys` request that needs an element inside a template renders that component normally. A request for the template's root element uses the template.

Components that aren't compiled report an info diagnostic, `HW0001`, with the reason. Set `options.VerifyTemplates = true` in development to render every templated component both ways and throw if the outputs differ. The demo turns it on in the Development environment. `options.CompiledTemplates = false` turns templates off.

The generator targets modern .NET only, so it runs in `dotnet build` but not in compilers that run on .NET Framework. `Hyper.Tests` checks the generated code against stored snapshots and checks that templated output is byte-identical to normal rendering.

Templates make the benchmark's todo page (`SmallPage` with 10 items) render about 2.7 times as fast as normal rendering, and they cut its allocations from 58 KB to 21 KB. Run `dotnet run -c Release -- --filter '*PageBenchmarks*'` in `Benchmarks` to measure them on your machine.

## Native AOT

The demo and the game publish with `dotnet publish -c Release -r linux-x64 -p:PublishAot=true`, without trim or AOT warnings. Native AOT turns off reflection-based JSON, so Hyper writes and reads JSON through source-generated metadata.

Hyper's own context covers strings, numbers and other primitives. An app that sends its own types to the browser registers a `JsonSerializerContext` for them with `options.AddJsonTypes`. The metadata describes the program's types, so every host in the process shares it. Skirmish registers `SkirmishJson`, which lists its `ClientSignals` groups. Set `UseStringEnumConverter = true` on the context to write enums as strings, because Hyper's general enum converter needs code that it generates at run time. When reflection is on, as in a normal JIT build, Hyper falls back to it for types that no context lists.

Translated lambdas read captured variables from the compiler's closure classes by field name. The compiler puts those classes inside the type that declares the lambda, and the generated code passes that type to Hyper with a `[DynamicallyAccessedMembers(NonPublicNestedTypes)]` annotation. Native AOT then keeps the nested closure classes with their fields, and still trims the rest of the app. Hyper checks that each closure is nested in the annotated type before it reads a field.
