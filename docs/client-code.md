# Browser code in C#

Code that runs in the browser is written as C# lambdas. The `ClientGenerator` translates each lambda into a Datastar expression at compile time, and the translated code goes into the matching attribute:

```csharp title="CameraSignals.cs"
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

## Signals carry state between the browser and the server

A `Signal<T>` is one named value. The page binds it in the browser, and an endpoint reads it from the request:

```csharp title="TodoSignals.cs"
public static readonly Signal<string> NewTitle = new("newTitle");

// In Build
TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Post("/todos"))

// In the endpoint
site.MapPost("/todos", (Signals signals, TodoStore store) =>
{
    var title = signals.Get(NewTitle)?.Trim();
    // ...
});
```

A `ClientSignals` class is a group of signals. Its name comes from `[SignalName]`, or from the class name in camel case. `signals.Get<Camera>()` reads the group from a request. A group whose name starts with an underscore stays in the browser and never reaches the server.

A single signal needs no group. Declare the same `Signal<T>` that binds the input, and give it its initial value, so the name appears once:

```csharp title="SearchSignals.cs"
public static readonly Signal<string> Query = new("query");

Column(children: [TextField(Query), Text(() => "Searching for " + Query.Value)])
    .Signals(Query, "", ifMissing: true);   // data-signals:query__ifmissing='""'
```

## A request chooses the signals that it sends

`Call`, `Get`, `Post`, `Put` and `Delete` send no signals by default. Pass `SignalFilter.Only(...)` when the endpoint reads signals. `Listen` still defaults to all non-local signals, so filter streams that need fewer.

When upgrading an existing app, match the filter to what its handler reads. For example, Platform's session lab can use `Call(new SaveLabNote(), SignalFilter.Only(Note))` and `Call(new SaveLabNoteHandled(Shown.KeepDraft), SignalFilter.Only(Note))`. Platform's named forms and Finder already use `Submit`, so their transport needs no migration.

```csharp title="SearchButton.cs"
Call(new Search(), SignalFilter.Only(Query, Page))      // two signals
Call(new Search(), SignalFilter.Only(panel))            // every signal in a ClientSignals group
Call(new Save(), SignalFilter.None)                     // nothing
```

`SignalFilter.Only` takes `Signal<T>` values and `ClientSignals` groups, so a rename can't leave a stale name behind. The filter is a server value, so a translated lambda can use it too. Signals whose names start with `_` never leave the browser, and naming one throws. A filter limits what a request sends, but the value still sits in the page. A password therefore stays out of signals altogether.

`Submit(route)` sends form fields and no signals. Region refreshes send no signals. [Region commands](regions.md#signal-parameters) send the signals bound to their parameters. A command taking `Signals` sends the non-local signals declared on that region.

## `InstanceKey` gives each repeated group its own name

Set `InstanceKey` when the page renders several instances of one signal type. The key becomes a suffix of the group's name, so each instance gets its own group, such as `panel_left`:

```csharp title="PanelSignals.cs"
public sealed class Panel : ClientSignals { public int Count { get; set; } }

var left = new Panel { InstanceKey = "left" };
Text("Open").On(Events.Click, () => left.Count++);   // $panel_left.count++

// In the endpoint
var panel = signals.Get<Panel>("left");
```

A key must start with an ASCII letter or digit, and it may contain single underscores. The key isn't written into the group's JSON.

## These rules decide what a lambda can contain

1. A property of a `ClientSignals` class becomes a signal in that group, and `Signal<T>.Value` becomes the signal itself. Assignment, compound assignment, `++` and `--` work only on signals.
2. The event object is typed by its `EventName`. `Events.Wheel` gives a `WheelEvent`, so `e.DeltaY` becomes `evt.deltaY`. Members of `DomEvent`, `DomElement` and their subclasses become the same members in camel case.
3. Operators, `?:`, `??`, `?.`, `if` statements, blocks and string interpolation translate. So do `Math` methods, common `string` methods, `Css.Translate`, `Css.Scale`, `Browser.Now`, and the actions `Get`, `Post`, `Put` and `Delete`. `Call(route)`, `Submit(route)` and `Listen(route)` translate too, for a route record that you declare, with no `: IRoute` in the source, because the route generator adds it. The route's URL is a server value, and its verb picks the action, as in `onPressed: () => Call(new ToggleTodo(todo.Id))`. Write verbs (`POST`, `PUT`, `PATCH`, `DELETE`) emit `{retry: 'never', retryMaxCount: 0}` so neither HTTP errors (`retry: 'never'`) nor network errors (`retryMaxCount: 0`) resend a write automatically. A call that the translator can't bind reports `HW0002`. `Listen` takes `reopen` as a constant `true` or `false`. Integer division becomes `Math.trunc`. The bitwise operators `&`, `|`, `^`, `<<` and `>>` translate for `int` and smaller types only, because JavaScript runs them on 32-bit integers and a `long`, `uint` or `bool` would give another answer. The `F0` to `F9` formats become `toFixed`. [Routes](routes.md) explains route records.
4. Any part that doesn't touch the browser is a server value. A constant becomes a literal, and anything else is evaluated on each render and written as a JSON literal. Hyper escapes `@`, `$` and the backtick in that JSON, because Datastar rewrites `@name(` even inside strings. A server value can therefore never end a string early or add code.
5. Anything else is a compile error, [`HW0002`](diagnostics.md#hw0002), that names the construct.

A lambda that uses server values reads them from its closure, so the type that declares it must be `partial`. The generator adds a method to that type that reads the values, which lets it read private members too. A lambda in a compiled component becomes part of the template, with its server values as string holes. A lambda inside a hole, such as a click handler on each row of a collection spread, is translated in place in the generated code.

## The generator replaces each call with an interceptor

Each method that takes a lambda has an `Expr` overload, which the interceptor calls. `Js(() => ...)` turns a lambda into an `Expr` for any other parameter. `Js("...")` still takes raw code, but raw code must never contain interpolated data.

> [!WARNING]
> Always prefer compiled lambdas (`() => ...`) over raw `Js("...")` strings. The analyser emits [`HW0004`](diagnostics.md#hw0004) whenever `Js(string)` or `Patch.Script(string)` receives non-constant strings so interpolated user data cannot inject executable script. If a raw literal contains server-formatted numbers or JSON, document the suppression reason in a comment.

The `Hyper.Generators` package enables the interceptors for you. Its `buildTransitive/Hyper.Generators.targets` file adds `Hyper.Generated` to `InterceptorsNamespaces`, so an app that references the package needs no extra setting.

An app that doesn't use the package, such as one that references the generator project as an analyzer without importing the targets file, must add the namespace itself:

```xml
<InterceptorsNamespaces>$(InterceptorsNamespaces);Hyper.Generated</InterceptorsNamespaces>
```

## Chainable methods add Datastar attributes to a widget's element

A whole chain becomes one wrapper widget, and the element gets the attributes in the order of the calls:

| Method | Attribute |
|---|---|
| `On(event, action, modifiers)` | `data-on:event`, with a suffix such as `__window` for each `EventModifiers` flag |
| `Every(interval, action)` | `data-on-interval__duration.250ms` |
| `Init(action)` | `data-init` |
| `OnIntersect(action, edge, thresholdPercent, once)` | `data-on-intersect`, with `__exit`, `__once` and `__threshold.N` |
| `Show(when)` | `data-show` |
| `Signals(signal, initial, ifMissing)` | `data-signals:name` for one typed `Signal<T>` |
| `Signals(group, ifMissing)` | `data-signals:name`, so one element can declare several groups |
| `ClassWhen(name, when)`, `Style(() => new() { ... })`, `StyleFrom(prop, expr)`, `AttrFrom(name, value)` | `data-class:name`, `data-style`, `data-style:prop`, `data-attr:name` |
| `Popover(mode)`, `Var(property, value)`, `MovesAs(name)` | `popover`, `--property` inline style, `view-transition-name: hw-...` |
| `Class(names)`, `Attr(name, value)` | A CSS class, or any other attribute |

## Typed events, modifiers and `CssStyle`

| Helper or type | Members |
|---|---|
| `Events` | `Click`, `DoubleClick`, `PointerDown`, `PointerMove`, `PointerUp`, `Wheel`, `KeyDown`, `KeyUp`, `Input`, `Change`, `Submit` |
| `DomEvent` | `Target`, `CurrentTarget`, `PreventDefault()`, `StopPropagation()` |
| `MouseEvent` / `PointerEvent` | `ClientX`, `ClientY`, `Button`, `ShiftKey`, `CtrlKey`, `AltKey`, `MetaKey`, `PointerId` |
| `WheelEvent` / `KeyboardEvent` | `DeltaX`, `DeltaY` on `WheelEvent`; `Key`, `ShiftKey`, `CtrlKey`, `MetaKey` on `KeyboardEvent` |
| `DomElement` / `DomStringMap` | `Id`, `ClientWidth`, `ClientHeight`, `Dataset[key]`, `Closest(selector)`, `Focus()` |
| `EventModifiers` flags | `None`, `Window`, `Prevent`, `Stop`, `Once`, `Passive`, `Capture`, `Outside` |
| `CssStyle` properties | `Transform`, `Opacity`, `Display`, `Width`, `Height`, `Left`, `Top`, `Color`, `BackgroundColor`, `Cursor`, `PointerEvents` |

## Complex behaviour belongs in a Datastar plugin

A plugin is written in JavaScript. A `static partial` method declares it in C#, and the generator writes the method's body (an invalid plugin signature or name reports `HW0003`; see [Diagnostics](diagnostics.md#hw0003)):

```csharp
[DatastarAttribute("pan-zoom")]
public static partial Widget PanZoom(this Widget child, Camera camera, double centreX, double centreY, double minZoom = 0.3);

[DatastarAction("zoomTo")]
public static partial void ZoomTo(Camera camera, double zoom);
```

An attribute plugin method adds `data-pan-zoom` with a JSON object of its arguments. A `ClientSignals` argument becomes the group's name, so the plugin can find the signals in Datastar's `root`. Inside a translated lambda, `ZoomTo(Cam, 2)` becomes `@zoomTo("_camera", 2)`.

`options.AddModule("/map.js")` loads the plugin's module on every page. The page shell writes an import map that points `datastar` at `HyperOptions.DatastarUrl`, so the module can `import { attribute, effect, root } from 'datastar'` and get the page's own copy.

## A viewer keeps its position in the browser.

Register `options.UseInteractiveViewer()` inside `AddHyper`. The host includes the Datastar module only when registered. A viewer needs no signals. To display the zoom, bind a local signal through the usual translated event handler.

```csharp
static readonly Signal<double> Zoom = new("_zoom");

Widget Map(Widget scene) =>
    InteractiveViewer("network", "Rail network", scene)
        .On(Viewer.Changed, e => Zoom.Value = e.Scale);

Widget Reset() => Button("Fit", onPressed: () => Viewer.Fit("network"));
```

Drag, pinch or focus the viewer and use the wheel, arrow keys, plus, minus or Home. `Viewer.ZoomBy(id, factor)` zooms around the centre. `Viewer.Focus(id, targetId, scale)` centres a descendant within the available pan range. Scale limits must include 1.

`Viewer.Started` and `Viewer.Ended` bracket a gesture. `Viewer.Changed` reports the visible rectangle in unscaled CSS pixels at most once per animation frame. Use `Viewer.Settled` for server work after 140 ms of inactivity. Resize also updates the rectangle. The viewer keeps its position when a patch morphs it, its parent or its children, because the layer carries `data-preserve-attr="style"` and Datastar then leaves the layer's inline transform alone. Changing the scale limits restarts the plugin, which reads the transform back and clamps it to the new limits. To protect another attribute that browser code owns, add `.Attr("data-preserve-attr", "name")` to that widget. Hyper has no separate preserve modifier.

Call `Viewer.Follow("network", "train-42", 3)` in a translated button handler to track a moving element at three times the normal scale. Tracking stays in the browser. Moving the view manually, clicking the diagram, fitting the view or removing the target ends tracking.

`.TouchTarget(46)` gives a control a tap area of at least 46 screen pixels on touch devices, at any zoom. `panFromControls: true` lets a drag that starts on a button or link pan the view. A drag of more than 8 pixels does not press the control.

`glide: TimeSpan.FromMilliseconds(380)` eases a jump that `Viewer.Focus` makes. A drag, a pinch, the wheel and the keys still move at once. The view does not glide for a viewer who asks for reduced motion.

## Local preferences can persist across visits.

Bind a browser-local signal or `ClientSignals` group to local storage on the parent of the controls that use it. The initial value applies when storage is unavailable or empty. For a group, stored properties merge over the initial values so newly added properties keep their defaults. Prefix the signal or group name with an underscore to keep it out of requests.

```csharp
var alerts = new Signal<bool>("_alerts");
var panel = new PanelPrefs(); // [SignalName("_panelPrefs")]

Column(children: [Switch(alerts, "Notifications")])
    .PersistedSignals(alerts, true, "preferences.alerts")
    .PersistedSignals(panel, "preferences.panel");
```

Each binding uses a keyed `data-hyper-persist` attribute plugin, so one element can bind several signals and still use `data-effect`. Store only non-sensitive preferences.

Datastar loads as an async module, so the browser can paint the server HTML before `PersistedSignals` restores a value from local storage. Pick the storage to match whether first paint matters:

- Use a cookie and render the right HTML on the server when zero flash matters, as `ThemeToggle` does for `hw-theme` (see [Theming](theming.md)).
- Use a small `<head>` script for CSS-driven `localStorage` preferences, as `samples/Site` does for its token overrides.
- Use `PersistedSignals` for low-stakes browser-local state where a brief update after load is fine, such as the active tab inside a closed dialog.

## Components can register embedded assets at startup.

Embed the files as resources and call `options.AddAssets(typeof(MyComponent), "Filter.css", "Filter.js")`. Hyper resolves the names relative to the type’s namespace. It appends the CSS to the application layer and the classic script to `hyper.js`. The files load once per document, so use delegated events when pages can patch the controls.

Register `options.AddAssets(typeof(HyperOptions), "Scripts.hyper-clipboard.js")` to enable copy actions. Set `data-copy` to the text, `data-copy-url` to a text resource or `data-copy-href` on a link. Mark the label with `data-copy-label` and place a live region beside the button. The helper reports success only when the clipboard write completes.

## Hyper emits a navigation event when the URL changes.

Listen for `hyper:navigate` on `window`. Its detail includes `previousUrl`, `url`, `type` (`'push'` or `'pop'`), and for pushes `scope` (`'page'` for a returned `Page`, `'patch'` for `Patch.PushUrl`). A bounded app shell resets its scrolling body for a new page (`scope: 'page'`) without a fragment. Patches (`Patch.PushUrl` and plain patches) leave the scroll position intact. See [URL, scroll, focus and history](patches-and-streams.md#url-scroll-focus-and-history) for the full contract.

Use `hyperTheme.set('light')`, `hyperTheme.set('dark')` or `hyperTheme.set('system')` to select a colour mode directly. The existing toggle uses the same method.

### Clipboard actions

Register the optional clipboard behaviour with `options.UseClipboard()`. An ordinary native button can opt into an external behaviour without an inline Datastar action:

```csharp
RawButton(Text("Copy").Attr("data-copy-label", ""), enabled: true)
    .Attr("data-copy", value)
```

Place a sibling with `aria-live="polite"` beside the button to announce success or failure. The browser requires clipboard permission and a secure context. When JavaScript is unavailable, present the value itself so it can still be selected and copied.
