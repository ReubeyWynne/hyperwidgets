namespace Demo;

public sealed record Todo(int Id, string Title, bool Done);

/// <summary>In-memory state. A real app would use a database.</summary>
public sealed class TodoStore
{
    private readonly Lock gate = new();
    private readonly List<Todo> todos = [new(1, "Sketch the widget tree", true), new(2, "Map layout to CSS", false)];
    private int nextId = 3;

    public IReadOnlyList<Todo> All()
    {
        lock (gate) return [.. todos];
    }

    public Todo Add(string title, out bool wasEmpty)
    {
        lock (gate)
        {
            wasEmpty = todos.Count == 0;
            var todo = new Todo(nextId++, title, false);
            todos.Add(todo);
            return todo;
        }
    }

    public void Toggle(int id)
    {
        lock (gate)
        {
            var i = todos.FindIndex(t => t.Id == id);
            if (i >= 0) todos[i] = todos[i] with { Done = !todos[i].Done };
        }
    }

    public bool Remove(int id)
    {
        lock (gate) return todos.RemoveAll(t => t.Id == id) != 0;
    }
}

public sealed class CounterStore
{
    private int value;

    public int Value => Volatile.Read(ref value);

    public int Add(int delta) => Interlocked.Add(ref value, delta);
}
