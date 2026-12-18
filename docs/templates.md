# Compiled templates

A component whose record is `partial` compiles into a template. The generator renders the static parts once and stores them as UTF-8 text, and each request fills in only the holes that depend on data. Nothing else changes in the code that you write:

```csharp title="TodoRow.cs"
public sealed partial record TodoRow(int Number) : Component
{
    public override Key? Key => $"todo-{Number}";

    protected override Widget Build() =>
        Row(spacing: 12, children: [
            Button("Done", onPressed: Post($"/todos/{Number}/toggle")),
            Expanded(Text($"Todo item number {Number}")),
        ]);
}
```

On the benchmark's todo page, `SmallPage` with 10 items, templates render about 2.7 times as fast as normal rendering and cut allocations from 58 KB to 21 KB. Run `dotnet run -c Release -- --filter '*PageBenchmarks*'` in `Benchmarks` to measure them on your machine.

## The generator sorts each part of `Build` into one of three kinds

| Kind | Examples | What happens |
|---|---|---|
| Static part | `Button("Done", ...)`, `spacing: 12` | Rendered once per template and stored as text |
| Hole | Text that depends on the data, child components, collection spreads | Filled in on every render |
| Structure value | `subtle: Todo.Done`, the condition of a `? :` between widgets | Selects a template, so each combination gets its own |

Only a value with a small, fixed set of values can be a structure value. That means a `bool`, an enum, or a `? :` whose branches are such values or don't depend on the data, such as `overdue ? TextStyle.Muted : null`. A number, a record or any other data would give each distinct value its own template. Instead, the smallest widget around such a value becomes a hole. `Badge(owner)` or `Container(width: Width)` therefore renders normally on each request while the rest of the component stays compiled.

Each component type keeps at most `HyperOptions.MaxTemplatesPerComponent` templates, 64 by default, and renders new combinations normally after that.

## A block body compiles like a single expression

A `Build` can be a single expression, or a block of local variables followed by `if` and `return` statements:

```csharp
protected override Widget Build()
{
    var card = Card(Row(spacing: 12, children: [
        Button(Todo.Done ? "Undo" : "Done", onPressed: Post($"/todos/{Todo.Id}/toggle")),
        Expanded(Text(Todo.Title)),
    ]));
    return Todo.Done ? card.Show(TodosPage.ShowDone) : card;
}
```

The generator turns `if (c) return a; return b;` into `c ? a : b`, so the condition is a structure value. A local whose type is a widget, such as `card` above, becomes part of the marked tree. Any other local is data: the generated code evaluates it on every render, and the expressions after it can use it.

Local variables must come before the first `if` statement, because a local inside a branch would only be evaluated when that branch runs. A `Build` with loops or `switch` statements doesn't compile. Every component in the demo compiles.

## A method that returns a widget compiles too

A region needs no setup. Every instance or static method of a `Region` that returns `Widget` compiles, and you write it as you would write `Build`:

```csharp
private Widget TicketForm() =>
    Form(onSubmit: Actions.Send(), children: [
        Field("What went wrong?", TextArea(Message, rows: 4, name: "message")),
        SubmitButton("Send ticket"),
    ]);
```

Outside a region, mark the method with `[Template]`. Its containing type must be a `partial` class, record or (for a static method) struct:

```csharp
public static partial class Cards
{
    [Template]
    public static Widget Invoice(string number, bool paid) =>
        Card(Row(children: [Text($"Invoice {number}"), paid ? Text("Paid") : Text("Due")]));
}
```

The generator adds a component type to the containing type for each such method and intercepts each call to the method, so a call such as `TicketForm()` returns the compiled widget with no change at the call site. The same rules apply as for `Build`, and parameters count as data. The compiled component takes its key from the `key:` argument of the root widget, so a patch can still carry it.

Calls that the compiler can't intercept render normally: a method group such as `items.Select(Row)`, a call through a delegate, and a call in generated code. Write `items.Select(i => Row(i))` instead. `[Load]` and `[Command]` methods aren't compiled, because the generated routes call them directly. `HW0001` reports a method that can't compile.

## The runtime records each template on first use

The runtime renders the tree once with markers in the holes and splits the output at the markers. The marker for a string carries a probe of every ASCII character, so the runtime learns how the library escaped that hole, for example for HTML or a JavaScript string. After that, rendering the component copies the stored text and fills in the holes. Each template is specific to the component's layout context, so the CSS is always the same as normal rendering produces.

## These rules keep the output identical to normal rendering

1. Child components and custom widget types are holes, even with constant inputs. Components use their own templates, and custom primitives render in the current layout and request context. A call to a method of your own app that returns a widget is a hole as well, because the method can read or change its arguments. Only calls into Hyper and Hyper.UI stay in the template.
2. Holes inside a branch of `? :` are only evaluated when that branch is taken.
3. A component falls back to normal rendering when its template can't be proven correct. Examples are a `Stack` whose children are holes, a `Deferred` section in the static parts, a widget that opts out of static recording through `CanBakeTemplate`, a hole that disappears from the output, and escaping that isn't character by character.
4. A `Patch.PageElements` request that needs an element inside a template renders that component normally. A request for the template's root element uses the template.

## Diagnostics and verification catch mistakes

A component that doesn't compile reports an info diagnostic, [`HW0001`](diagnostics.md#hw0001), with the reason.

> [!NOTE]
> Enable `options.VerifyTemplates = true` in Development and CI (`HYPER_VERIFY=1`). Every templated component renders both ways and throws immediately if static baking diverges from uncompiled rendering. Set `options.CompiledTemplates = false` to disable template baking globally.

`Hyper.Tests` checks the generated code against stored snapshots and checks that templated output is byte-identical to normal rendering. After an intended generator change, `UPDATE_SNAPSHOTS=1 dotnet test` rewrites the snapshots.

The generator targets modern .NET only, so it runs in `dotnet build` but not in compilers that run on .NET Framework.
