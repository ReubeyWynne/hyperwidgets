namespace Demo.Pages;

[PageRoute("/todos")]
public sealed partial record TodosPage : Page
{
    private static readonly Signal<string> NewTitle = new("newTitle");
    internal static readonly Signal<bool> ShowDone = new("showDone");

    public override string Title => "Todos";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Todos"),
            Regions.Todos.Mount(Text("Loading todos…", style: TextStyle.Muted)),
        ]);

    [Load("todos")]
    public Task<Widget> LoadTodos(TodoStore store, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var todos = store.All();
        var content = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Row(spacing: 8, children: [
                Expanded(TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Regions.Add())),
                Button("Add", onPressed: Regions.Add()),
            ]),
            Row(spacing: 8, children: [
                Checkbox(ShowDone, "Show completed"),
                Spacer(),
                new TodoSummary(todos),
                Button("Refresh", onPressed: Regions.RefreshTodos(), variant: ButtonVariant.Outline),
            ]),
            Column(key: TodoListKey, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8,
                children: todos.Count == 0 ? [Empty()] : [.. todos.Select(Item)]),
        ]);
        return Task.FromResult(content);
    }

    [Command("todos", "POST /")]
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

    [Command("todos", "POST /{id}/toggle")]
    public Patch Toggle(int id, TodoStore store)
    {
        store.Toggle(id);
        var todos = store.All();
        var todo = todos.FirstOrDefault(t => t.Id == id);
        return todo is null ? Patch.None : Patch.Widgets(Item(todo), new TodoSummary(todos));
    }

    [Command("todos", "POST /{id}/delete")]
    public Patch Delete(int id, TodoStore store)
    {
        if (!store.Remove(id)) return Patch.None;
        var todos = store.All();
        return Patch.Remove(TodoItem.KeyFor(id))
            + (todos.Count == 0 ? Patch.Append(TodoListKey, Empty()) : Patch.None)
            + Patch.Widgets(new TodoSummary(todos));
    }

    private const string TodoListKey = "todo-list";
    private const string EmptyKey = "todo-list-empty";
    private static Widget Empty() => Text("Nothing to do.", key: EmptyKey, style: TextStyle.Muted);
    private TodoItem Item(Todo todo) => new(todo, Regions.Toggle(todo.Id), Regions.Delete(todo.Id));
}

public sealed partial record TodoSummary(IReadOnlyList<Todo> Todos) : Component
{
    public override string? Key => "todo-summary";

    protected override Widget Build()
    {
        var done = Todos.Count(t => t.Done);
        return Text($"{Todos.Count - done} open, {done} done", style: TextStyle.Muted);
    }
}

/// <summary>A keyed, independently renderable row with its data and actions supplied by the page.</summary>
public sealed partial record TodoItem(Todo Todo, Expr Toggle, Expr Delete) : Component
{
    public override string? Key => KeyFor(Todo.Id);

    public static string KeyFor(int id) => $"todo-{id}";

    protected override Widget Build()
    {
        var card = Card(Row(spacing: 12, children: [
            Button(Todo.Done ? "Undo" : "Done", onPressed: Toggle,
                variant: Todo.Done ? ButtonVariant.Outline : ButtonVariant.Primary),
            Expanded(Text(Todo.Title, style: Todo.Done ? new TextStyle(Color: Colors.InkMuted, Decoration: TextDecoration.LineThrough) : null)),
            Button("Delete", onPressed: Delete, variant: ButtonVariant.Danger),
        ]));

        return Todo.Done ? card.Show(TodosPage.ShowDone) : card;
    }
}
