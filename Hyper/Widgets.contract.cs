using static Hyper.Widgets;

namespace Hyper.Contracts;

public static class WidgetContracts
{
    public static Widget ComposeWidgets()
    {
        Key key = "row";
        return Row([Text("Title"), Text(() => "Count")], key: key.Then("items"));
    }

    public static void InferDeferredAndKeyTypes()
    {
        var deferred = Deferred("items", ct => Task.FromResult(42), n => Text(n.ToString()), Text("Loading"));
        var key = Key.From("row 1").Then("title");
        Exact<Widget>(ref deferred);
        Exact<Key>(ref key);
    }

    private static void Exact<T>(ref T value) { }
}
