namespace Demo.Pages;

public sealed partial record TodosPage(IReadOnlyList<Todo> Todos) : Page
{
    private static readonly Signal<string> NewTitle = new("newTitle");
    internal static readonly Signal<bool> ShowDone = new("showDone");

    private const string TodoListKey = "todo-list";
    private const string EmptyKey = "todo-list-empty";

    public override string Title => "Todos";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Todos"),
            Row(spacing: 8, children: [
                Expanded(TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Send(new Add()))),
                Button("Add", onPressed: Send(new Add())),
            ]),
            Row(children: [
                Checkbox(ShowDone, "Show completed"),
                Spacer(),
                new TodoSummary(Todos),
            ]),
            Column(key: TodoListKey, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8,
                children: Todos.Count == 0 ? [Empty()] : [.. Todos.Select(Item)]),
        ]);

    [Route("GET /todos")]
    public sealed partial record Show
    {
        public static TodosPage Handle(Show route, TodoStore store) => new(store.All());
    }

    [Route("POST /todos")]
    public sealed partial record Add
    {
        public static IResult Handle(Add route, Signals signals, TodoStore store)
        {
            var title = signals.Get(NewTitle)?.Trim();
            if (string.IsNullOrEmpty(title)) return Results.NoContent();

            var todo = store.Add(title, out var wasEmpty);
            return (wasEmpty ? Patch.Remove(EmptyKey) : Patch.None)
                + Patch.Append(TodoListKey, Item(todo))
                + Patch.Widgets(new TodoSummary(store.All()))
                + Patch.Signals(NewTitle, "");
        }
    }

    [Route("POST /todos/{Id}/toggle")]
    public sealed partial record Toggle(int Id)
    {
        public static Patch Handle(Toggle route, TodoStore store)
        {
            store.Toggle(route.Id);
            var todos = store.All();
            var todo = todos.FirstOrDefault(t => t.Id == route.Id);
            return todo is null ? Patch.None : Patch.Widgets(Item(todo), new TodoSummary(todos)).WithViewTransition();
        }
    }

    [Route("POST /todos/{Id}/delete")]
    public sealed partial record Delete(int Id)
    {
        public static Patch Handle(Delete route, TodoStore store)
        {
            if (!store.Remove(route.Id)) return Patch.None;
            var todos = store.All();
            return Patch.Remove(TodoItem.KeyFor(route.Id))
                + (todos.Count == 0 ? Patch.Append(TodoListKey, Empty()) : Patch.None)
                + Patch.Widgets(new TodoSummary(todos));
        }
    }

    private static Widget Empty() => Text("Nothing to do.", key: EmptyKey, style: TextStyle.Muted);
    private static TodoItem Item(Todo todo) => new(todo, Send(new Toggle(todo.Id)), Send(new Delete(todo.Id)));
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
        ])).ViewTransition(KeyFor(Todo.Id));

        return Todo.Done ? card.Show(TodosPage.ShowDone) : card;
    }
}
