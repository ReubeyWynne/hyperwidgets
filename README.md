# hyperwidgets

hyperwidgets is a toy project that renders Flutter-style widget trees in C# to HTML and uses Datastar for interaction. It does not use Blazor or the official Datastar SDK.

Run the demo with .NET 10:

```sh
cd Demo
dotnet run
```

The page loads Datastar 1.0.2 from jsDelivr. To serve a local copy instead, put `datastar.js` in `Demo/wwwroot`.

## Layout

The `Hyper` project contains the library, and the `Demo` project contains an app that uses it.

| File | Contents |
|---|---|
| `Hyper/Widget.cs` | `Widget`, `Component`, `Page`, `BuildContext` and `LayoutException` |
| `Hyper/Layout.cs` | `LayoutContext` (the constraint model), alignment types and the CSS reset |
| `Hyper/Rendering.cs` | `RenderContext` and `El`, which turns constraints into CSS |
| `Hyper/Nodes/*.cs` | The built-in widgets, as records |
| `Hyper/Widgets.cs` | Factory methods for `using static Hyper.Widgets` |
| `Hyper/Client.cs` | `Expr`, typed `Signal<T>` and the `Signals` request binder |
| `Hyper/Http.cs` | Layout metadata, page rendering, `Patch` and the SSE writer |

## Design rules

1. Every widget element gets the class `w`, which makes the element a flex column that does not shrink or stretch by default. The renderer only adds `flex`, `align-self` or `justify-self` to make an element fill an axis.
2. Each parent passes a `LayoutContext` to its children. The context says whether each axis is bounded and whether the child must fill it, which is a simplified version of Flutter's box constraints.
3. Wrapper widgets such as `Expanded`, `Positioned`, `Show` and `On` render no element. They add styles or attributes to the element that their child renders, so they do not break the chain of flex containers.
4. The renderer throws a `LayoutException` for trees that Flutter also rejects, such as an `Expanded` inside a scrolling `Column` or a `TextField` in a `Row` without `Expanded`.
5. A patch re-renders the whole page inside its layouts and sends only the keyed elements. A partial therefore always gets the same CSS that it had in the full page.
6. Layouts come from route-group metadata. Nested groups nest their layouts.
