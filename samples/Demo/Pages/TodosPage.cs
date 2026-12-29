namespace Demo.Pages;

[Route("GET /todos")]
public sealed partial record TodosPage : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Todos";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Todos"),
            new TodosRegion(),
        ]);

    public static TodosPage Handle(TodosPage route) => route;
}

[Region("/regions/todos")]
public sealed partial record TodosRegion : Region
{
    private static readonly Signal<string> NewTitle = new("newTitle");
    internal static readonly Signal<bool> ShowDone = new("showDone");

    private const string TodoListKey = "todo-list";
    private const string EmptyKey = "todo-list-empty";

    protected override Widget Placeholder() =>
        Text("Loading todos...", style: TextStyle.Muted);

    [Load]
    public Widget Load(TodoStore store) => Content(store.All());

    [Command("POST /")]
    public IResult Add(Signals signals, TodoStore store)
    {
        var title = signals.Get(NewTitle)?.Trim();
        if (string.IsNullOrEmpty(title)) return Results.NoContent();

        var todo = store.Add(title, out var wasEmpty);
        return (wasEmpty ? Patch.Remove(EmptyKey) : Patch.None)
            + Patch.Append(TodoListKey, Item(todo))
            + Patch.Widgets(new TodoSummary(store.All()))
            + Patch.Signals(NewTitle, "");
    }

    [Command("POST /{id}/toggle")]
    public Patch Toggle(int id, TodoStore store)
    {
        store.Toggle(id);
        var todos = store.All();
        var todo = todos.FirstOrDefault(t => t.Id == id);
        return todo is null ? Patch.None : Patch.Widgets(Item(todo), new TodoSummary(todos)).WithViewTransition(this);
    }

    [Command("POST /{id}/delete")]
    public Patch Delete(int id, TodoStore store)
    {
        if (!store.Remove(id)) return Patch.None;
        var todos = store.All();
        return Patch.Remove(TodoItem.KeyFor(id))
            + (todos.Count == 0 ? Patch.Append(TodoListKey, Empty()) : Patch.None)
            + Patch.Widgets(new TodoSummary(todos));
    }

    private Widget Content(IReadOnlyList<Todo> todos) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Row(spacing: 8, children: [
                Expanded(TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Actions.Add())),
                Button("Add", onPressed: Actions.Add()),
            ]),
            Row(spacing: 12, children: [
                Checkbox(ShowDone, "Show completed"),
                Spacer(),
                new TodoSummary(todos),
                Button("Refresh", onPressed: Actions.Refresh(), variant: ButtonVariant.Outline),
            ]),
            Column(key: TodoListKey, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8,
                children: todos.Count == 0 ? [Empty()] : [.. todos.Select(Item)]),
        ]);

    private static Widget Empty() => Text("Nothing to do.", key: EmptyKey, style: TextStyle.Muted);
    private TodoItem Item(Todo todo) => new(todo, Actions.Toggle(todo.Id), Actions.Delete(todo.Id));
}

public sealed partial record TodoSummary(IReadOnlyList<Todo> Todos) : Component
{
    public override Key? Key => "todo-summary";

    protected override Widget Build()
    {
        var done = Todos.Count(t => t.Done);
        return Text($"{Todos.Count - done} open, {done} done", style: TextStyle.Muted);
    }
}

/// <summary>A keyed, independently renderable row with its data and actions supplied by the region.</summary>
public sealed partial record TodoItem(Todo Todo, Expr Toggle, Expr Delete) : Component
{
    public override Key? Key => KeyFor(Todo.Id);

    public static string KeyFor(int id) => $"todo-{id}";

    protected override Widget Build()
    {
        var card = Card(Row(spacing: 12, children: [
            Button(Todo.Done ? "Undo" : "Done", onPressed: Toggle,
                variant: Todo.Done ? ButtonVariant.Outline : ButtonVariant.Primary),
            Expanded(Text(Todo.Title, style: Todo.Done ? new TextStyle(Color: Colors.InkMuted, Decoration: TextDecoration.LineThrough) : null)),
            Button("Delete", onPressed: Delete, variant: ButtonVariant.Danger),
        ])).MovesAs(KeyFor(Todo.Id));

        return Todo.Done ? card.Show(TodosRegion.ShowDone) : card;
    }
}
