namespace Demo.Pages;

public sealed partial record TodosPage(IReadOnlyList<Todo> Todos) : Page
{
    // Typed signals. The page binds them in the browser, and the endpoints read them from the request.
    public static readonly Signal<string> NewTitle = new("newTitle");
    public static readonly Signal<bool> ShowDone = new("showDone");

    public static TodosPage From(TodoStore store) => new(store.All());

    public override string Title => "Todos";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Todos"),
            Row(spacing: 8, children: [
                // Without Expanded this throws, as in Flutter: a TextField in a Row has no bounded width.
                Expanded(TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Post("/todos"))),
                Button("Add", onPressed: Post("/todos")),
            ]),
            Row(children: [
                // Client-only state: toggling this never contacts the server.
                Checkbox(ShowDone, "Show completed"),
                Spacer(),
                new TodoSummary(Todos),
            ]),
            new TodoList(Todos),
        ]);
}

public sealed partial record TodoSummary(IReadOnlyList<Todo> Todos) : Component
{
    public override string? Key => "todo-summary";

    protected override Widget Build(BuildContext context)
    {
        var done = Todos.Count(t => t.Done);
        return Text($"{Todos.Count - done} open, {done} done", style: TextStyle.Muted);
    }
}

public sealed partial record TodoList(IReadOnlyList<Todo> Todos) : Component
{
    public override string? Key => "todo-list";

    protected override Widget Build(BuildContext context) =>
        Todos.Count == 0
            ? Text("Nothing to do.", style: TextStyle.Muted)
            : Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                .. Todos.Select(t => new TodoItem(t)),
            ]);
}

/// <summary>One row. The key comes from the data, so an endpoint can patch a single item.</summary>
public sealed partial record TodoItem(Todo Todo) : Component
{
    public override string? Key => KeyFor(Todo.Id);

    public static string KeyFor(int id) => $"todo-{id}";

    protected override Widget Build(BuildContext context)
    {
        // The view transition name lets a patch animate the row from its old box to its new one.
        var card = Card(Row(spacing: 12, children: [
            Button(Todo.Done ? "Undo" : "Done", onPressed: Post($"/todos/{Todo.Id}/toggle"),
                variant: Todo.Done ? ButtonVariant.Outline : ButtonVariant.Primary),
            Expanded(Text(Todo.Title, style: Todo.Done ? new TextStyle(Color: Colors.InkMuted, Decoration: TextDecoration.LineThrough) : null)),
            Button("Delete", onPressed: Post($"/todos/{Todo.Id}/delete"), variant: ButtonVariant.Danger),
        ])).ViewTransition(KeyFor(Todo.Id));

        // Server state decides whether the condition applies. Client state decides the result.
        return Todo.Done ? Show(TodosPage.ShowDone, card) : card;
    }
}
