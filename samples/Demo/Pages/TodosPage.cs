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
                Expanded(TextField(NewTitle, placeholder: "What needs doing?", onSubmit: Send(new Add()))),
                Button("Add", onPressed: Send(new Add())),
            ]),
            Row(children: [
                // Client-only state: toggling this never contacts the server.
                Checkbox(ShowDone, "Show completed"),
                Spacer(),
                new TodoSummary(Todos),
            ]),
            new TodoList(Todos),
        ]);

    /// <summary>The todo list page.</summary>
    [Route("GET /todos")]
    public sealed partial record Show
    {
        public static TodosPage Handle(Show route, TodoStore store) => From(store);
    }

    /// <summary>Adds the todo whose title is in the <c>newTitle</c> signal.</summary>
    [Route("POST /todos")]
    public sealed partial record Add
    {
        public static IResult Handle(Add route, Signals signals, TodoStore store)
        {
            var title = signals.Get(NewTitle)?.Trim();
            if (string.IsNullOrEmpty(title)) return Results.NoContent();

            var todo = store.Add(title);
            var page = From(store);
            // The first todo replaces the "Nothing to do" text, so the whole list goes. After that, only the new row goes.
            var patch = page.Todos.Count == 1
                ? Patch.PageElements(page, "todo-list", "todo-summary")
                : Patch.PageElements(page, "todo-summary") + Patch.Append("todo-list", page.Element(TodoItem.KeyFor(todo.Id)));
            return patch + Patch.Signals(NewTitle, "");
        }
    }

    /// <summary>Flips the done state of one todo and patches its row and the summary.</summary>
    [Route("POST /todos/{Id}/toggle")]
    public sealed partial record Toggle(int Id)
    {
        public static Patch Handle(Toggle route, TodoStore store)
        {
            store.Toggle(route.Id);
            return Patch.PageElements(From(store), TodoItem.KeyFor(route.Id), "todo-summary").WithViewTransition();
        }
    }

    /// <summary>Removes one todo and patches the list and the summary.</summary>
    [Route("POST /todos/{Id}/delete")]
    public sealed partial record Delete(int Id)
    {
        public static Patch Handle(Delete route, TodoStore store)
        {
            store.Remove(route.Id);
            // The whole list goes, so that the rows below the removed one slide up inside the view transition.
            // A separate removal event would apply before the transition captures the old state.
            return Patch.PageElements(From(store), "todo-list", "todo-summary").WithViewTransition();
        }
    }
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
            Button(Todo.Done ? "Undo" : "Done", onPressed: Send(new TodosPage.Toggle(Todo.Id)),
                variant: Todo.Done ? ButtonVariant.Outline : ButtonVariant.Primary),
            Expanded(Text(Todo.Title, style: Todo.Done ? new TextStyle(Color: Colors.InkMuted, Decoration: TextDecoration.LineThrough) : null)),
            Button("Delete", onPressed: Send(new TodosPage.Delete(Todo.Id)), variant: ButtonVariant.Danger),
        ])).ViewTransition(KeyFor(Todo.Id));

        // Server state decides whether the condition applies. Client state decides the result.
        return Todo.Done ? Show(TodosPage.ShowDone, card) : card;
    }
}
