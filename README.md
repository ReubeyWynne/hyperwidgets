# hyperwidgets

hyperwidgets is a toy project that renders Flutter-style widget trees in C# to HTML and uses Datastar for interaction. It does not use Blazor or the official Datastar SDK.

Run the demo with .NET 11:

```sh
cd Demo
dotnet run
```

The page loads Datastar 1.0.2 from jsDelivr. To serve a local copy instead, put `datastar.js` in `Demo/wwwroot`.

## Layout

The `Hyper` project contains the library, `Hyper.Generators` contains the template compiler, `Demo` contains an app that uses them, `Benchmarks` measures them, and `Hyper.Tests` tests them.

| File | Contents |
|---|---|
| `Hyper/Widget.cs` | `Widget`, `Component`, `Page`, `BuildContext` and `LayoutException` |
| `Hyper/Layout.cs` | `LayoutContext` (the constraint model), alignment types and the CSS reset |
| `Hyper/Rendering.cs` | `RenderContext` and `El`, which turns constraints into CSS |
| `Hyper/HtmlBuffer.cs` | The render output, encoded as UTF-8 while it is written |
| `Hyper/Nodes/*.cs` | The built-in widgets, as records |
| `Hyper/Widgets.cs` | Factory methods for `using static Hyper.Widgets` |
| `Hyper/Client.cs` | `Expr`, typed `Signal<T>` and the `Signals` request binder |
| `Hyper/Http.cs` | Layout metadata, page rendering, `Patch` and the SSE writer |
| `Hyper/Templates.cs` | The runtime half of compiled templates: recording, caching and writing |
| `Hyper.Generators/TemplateGenerator.cs` | The source generator that compiles components into templates |

## Design rules

1. Every widget element gets the class `w`, which makes the element a flex column that does not shrink or stretch by default. The renderer only adds `flex`, `align-self` or `justify-self` to make an element fill an axis.
2. Each parent passes a `LayoutContext` to its children. The context says whether each axis is bounded and whether the child must fill it, which is a simplified version of Flutter's box constraints.
3. Wrapper widgets such as `Expanded`, `Positioned`, `Show` and `On` render no element. They add styles or attributes to the element that their child renders, so they do not break the chain of flex containers.
4. The renderer throws a `LayoutException` for trees that Flutter also rejects, such as an `Expanded` inside a scrolling `Column` or a `TextField` in a `Row` without `Expanded`.
5. A patch re-renders the whole page inside its layouts and sends only the keyed elements. A partial therefore always gets the same CSS that it had in the full page.
6. Layouts come from route-group metadata. Nested groups nest their layouts.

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

On first use, the runtime renders the tree once with markers in the holes and splits the output at the markers. The marker for a string carries a probe of every ASCII character, so the runtime learns how the library escaped that hole, for example for HTML or a JavaScript string. After that, rendering the component copies the stored text, which is already encoded as UTF-8, and fills in the holes. Each template is specific to the component's layout context, so the CSS is always the same as normal rendering produces.

A block body compiles like a single expression. The generator turns `if (c) return a; return b;` into `c ? a : b`, so the condition is a structure value. A local whose type is a widget, such as `var card = Card(...)`, becomes part of the marked tree. Any other local is data: the generated code evaluates it on every render, and the expressions after it can use it. Local variables must come before the first `if` statement, because a local inside a branch would only be evaluated when that branch runs.

These rules keep the output identical to normal rendering:

1. Every child component is a hole, even one with constant arguments, because its `Build` can read the `BuildContext`.
2. Holes inside a branch of `? :` are only evaluated when that branch is taken.
3. A component falls back to normal rendering when its template can't be proven correct. Examples are a `Stack` whose children are holes, a hole that disappears from the output, and escaping that isn't character by character.
4. A `Patch.Keys` request that needs an element inside a template renders that component normally. A request for the template's root element uses the template.

Components that aren't compiled report an info diagnostic, `HW0001`, with the reason. Set `HyperConfig.VerifyTemplates = true` in development to render every templated component both ways and throw if the outputs differ. The demo turns it on in the Development environment. `HyperConfig.CompiledTemplates = false` turns templates off.

The generator targets modern .NET only, so it runs in `dotnet build` but not in compilers that run on .NET Framework. `Hyper.Tests` checks the generated code against stored snapshots and checks that templated output is byte-identical to normal rendering.

Templates make the benchmark's todo page (`SmallPage` with 10 items) render about 2.7 times as fast as normal rendering, and they cut its allocations from 58 KB to 21 KB. Run `dotnet run -c Release -- --filter '*PageBenchmarks*'` in `Benchmarks` to measure them on your machine.
