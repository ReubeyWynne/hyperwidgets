namespace Benchmarks;

/// <summary>The widget trees that every benchmark renders. Components are partial, so the generator compiles them.</summary>
public static class Scenarios
{
    public static readonly LayoutBuilder Layout = (body, _) => new AppShell(body);
}

/// <summary>A site shell like the demo's: a nav bar and a scrolling body.</summary>
public sealed partial record AppShell(Widget Body) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Theme(Brightness.Dark, key: "nav", child: Container(
                color: Colors.SurfaceContainer,
                padding: EdgeInsets.Symmetric(horizontal: 24, vertical: 12),
                child: Row(spacing: 20, children: [
                    Text("hyperwidgets", style: TextStyle.Title with { Weight = FontWeight.Bold }),
                    Spacer(),
                    Link("/", Text("Home")),
                    Link("/todos", Text("Todos")),
                    Link("/settings", Text("Settings")),
                    ThemeToggle(),
                ]))),
            Expanded(Scroll(Padding(EdgeInsets.All(24), Body))),
        ]);
}

/// <summary>A todo page with a form and a handful of items: the typical size of an interactive page.</summary>
public sealed partial record SmallPage(int Items = 10) : Page
{
    public override string Title => "Small";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Text("Todos", style: TextStyle.Headline),
            Row(spacing: 8, children: [
                Expanded(TextField(new Signal<string>("newTitle"), placeholder: "What needs doing?", onSubmit: Post("/todos"))),
                Button("Add", onPressed: Post("/todos")),
            ]),
            Column(key: "list", crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                .. Enumerable.Range(1, Items).Select(i => new TodoRow(i)),
            ]),
        ]);
}

public sealed partial record TodoRow(int Number) : Component
{
    public override string? Key => $"todo-{Number}";

    protected override Widget Build(BuildContext context) =>
        Container(
            padding: EdgeInsets.All(16), color: Colors.SurfaceContainer, radius: 12, border: new BorderSide(Colors.OutlineVariant),
            child: Row(spacing: 12, children: [
                Button("Done", onPressed: Post($"/todos/{Number}/toggle")),
                Expanded(Text($"Todo item number {Number}")),
                Button("Delete", onPressed: Post($"/todos/{Number}/delete"), variant: ButtonVariant.Tonal),
            ]));
}

/// <summary>A data table: four cells and an action button per row.</summary>
public sealed partial record TablePage(int Rows) : Page
{
    public override string Title => "Table";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            .. Enumerable.Range(1, Rows).Select(i => new TableRow(i)),
        ]);
}

public sealed partial record TableRow(int Number) : Component
{
    public override string? Key => $"row-{Number}";

    protected override Widget Build(BuildContext context) =>
        Row(spacing: 8, children: [
            SizedBox(width: 60, child: Text($"{Number}")),
            Expanded(Text($"Customer {Number}")),
            Expanded(Text($"customer{Number}@example.com", style: TextStyle.Muted)),
            SizedBox(width: 90, child: Text(Number % 3 == 0 ? "Overdue" : "Paid")),
            Button("Edit", onPressed: Post($"/rows/{Number}/edit"), variant: ButtonVariant.Tonal),
        ]);
}

/// <summary>A chain of nested boxes, to show how cost grows with depth. Its Build is a loop, so it isn't compiled.</summary>
public sealed record DeepPage(int Depth) : Page
{
    public override string Title => "Deep";

    protected override Widget Build(BuildContext context)
    {
        Widget w = Text("Bottom");
        for (var i = 0; i < Depth; i++)
            w = Padding(EdgeInsets.All(1), w);
        return w;
    }
}

/// <summary>A small page whose panel changes on every tick of a stream.</summary>
public sealed partial record TickPage(int Tick) : Page
{
    public override string Title => "Tick";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: [
            Text("Progress", style: TextStyle.Headline),
            Container(key: "panel", padding: EdgeInsets.All(16), color: Colors.SurfaceContainer, radius: 12, child:
                Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 8, children: [
                    Container(width: 300, height: 10, color: Colors.OutlineVariant, radius: 5, child:
                        Row(children: [Container(width: 3 * (Tick % 101), height: 10, color: Colors.Primary, radius: 5)])),
                    Text($"Importing… {Tick % 101}%"),
                    Button("Cancel", onPressed: Post("/cancel"), variant: ButtonVariant.Tonal),
                ])),
        ]);
}

/// <summary>
/// A page of components whose Build is a block: local variables, a widget local and if statements. The generator
/// compiles these too, and the tests check that their output matches normal rendering.
/// </summary>
public sealed partial record StatusPage(int Count) : Page
{
    public override string Title => "Status";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            .. Enumerable.Range(0, Count).Select(i => new StatusRow(i, i % 4 == 0 ? null : i % 7 == 0 ? $"<Zoë & \"Bo\" {i}> 😀" : $"Owner {i}")),
        ]);
}

public sealed partial record StatusRow(int Number, string? Owner) : Component
{
    public override string? Key => $"status-{Number}";

    protected override Widget Build(BuildContext context)
    {
        var overdue = Number % 3 == 0;
        var label = overdue ? $"Item {Number} is overdue" : $"Item {Number}";
        var row = Row(spacing: 8, children: [
            Expanded(Text(label, style: overdue ? TextStyle.Muted : null)),
            Button("Open", onPressed: Post($"/items/{Number}")),
        ]);

        if (Owner is null) return Container(padding: EdgeInsets.All(4), child: row);
        if (Number % 5 == 0)
        {
            return Column(children: [row, Text($"Owner: {Owner}, flagged")]);
        }
        else
            return Column(children: [row, Text($"Owner: {Owner}")]);
    }
}

/// <summary>
/// Rows that add attributes with the chainable methods. The widgets that the methods are called on depend on the
/// data, so the generator must keep them in the marked tree.
/// </summary>
public sealed partial record ChainPage(int Count) : Page
{
    public override string Title => "Chain";

    protected override Widget Build(BuildContext context) =>
        Column(key: "chain-list", crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            .. Enumerable.Range(0, Count).Select(i => new ChainRow(i, i % 3 == 0 ? $"<Zoë & \"Bo\" {i}>" : $"Row {i}")),
        ]).Signals("{picked: -1}", ifMissing: true);
}

public sealed partial record ChainRow(int Number, string Label) : Component
{
    public override string? Key => $"chain-{Number}";

    protected override Widget Build(BuildContext context) =>
        Row(spacing: 8, children: [
            Expanded(Number % 2 == 0 ? Text(Label) : Text(Label).Class("odd")),
            Button("Pick", onPressed: Js($"$picked = {Number}"))
                .ClassWhen("picked", Js($"$picked === {Number}"))
                .Attr("title", Label),
        ])
        .On("click", Post($"/rows/{Number}"), EventModifiers.Stop)
        .Every(TimeSpan.FromSeconds(1), Js("void 0"));
}

public sealed class RowSignals : ClientSignals
{
    public int Picked { get; set; } = -1;
}

/// <summary>Rows whose actions are translated lambdas. Server values in the lambdas become string holes in the template.</summary>
public sealed partial record LambdaPage(int Count) : Page
{
    public static readonly RowSignals Rows = new();

    public override string Title => "Lambdas";

    protected override Widget Build(BuildContext context) =>
        Column(key: "lambda-list", crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Text(() => $"Picked row {Rows.Picked}"),
            .. Enumerable.Range(0, Count).Select(i => new LambdaRow(i, i % 3 == 0 ? $"<Zoë & \"Bo\" {i}>" : $"Row {i}")),
        ]).Signals(Rows, ifMissing: true);
}

public sealed partial record LambdaRow(int Number, string Label) : Component
{
    public override string? Key => $"lambda-{Number}";

    protected override Widget Build(BuildContext context) =>
        Row(spacing: 8, children: [
            Expanded(Text(Label).ClassWhen("picked", () => LambdaPage.Rows.Picked == Number)),
            Button("Pick", onPressed: () => LambdaPage.Rows.Picked = Number),
            Button("Open", onPressed: () => Post($"/rows/{Label}")),
        ])
        .On(Events.KeyDown, e => { if (e.Key == "Escape" && LambdaPage.Rows.Picked == Number) LambdaPage.Rows.Picked = -1; });
}

/// <summary>
/// A list whose rows are built inline, each with a click handler that runs in the browser. The generator translates
/// the handlers inside the list hole, so the page still compiles.
/// </summary>
public sealed partial record LambdaListPage(int Count) : Page
{
    public override string Title => "Lambda list";

    protected override Widget Build(BuildContext context) =>
        Column(key: "lambda-rows", spacing: 4, children: [
            Text($"{Count} rows"),
            .. Enumerable.Range(0, Count).Select(i =>
                Text(i % 3 == 0 ? $"<Zoë & \"Bo\" {i}>" : $"Row {i}", key: $"lambda-row-{i}")
                    .On(Events.Click, e => Post($"/rows/{i}/{(i % 3 == 0 ? "x@alert(" : "plain")}"))),
        ]);
}

/// <summary>Data that a page passes to a static helper. A record has value equality but far too many possible values.</summary>
public sealed record Owner(int Id, string Name);

public static class Badges
{
    public static Widget Badge(Owner owner, TextStyle? style = null) => Text($"{owner.Name} #{owner.Id}", style: style);
}

/// <summary>
/// A page that passes a record and a number to widgets. Each becomes a hole rather than a structure value, so the
/// page keeps one template however many owners and widths it renders.
/// </summary>
public sealed partial record OwnerPage(Owner Owner, int Width, bool Bold) : Page
{
    public override string Title => "Owner";

    protected override Widget Build(BuildContext context) =>
        Column(key: "owner", spacing: 4, children: [
            Badges.Badge(Owner, style: Bold ? TextStyle.Title : null),
            Container(width: Width, height: 4, color: Colors.Primary),
            Text(Owner.Name),
        ]);
}
