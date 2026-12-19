using CsCheck;
using Inlay;
using TUnit.Core;

namespace Hyper;

public sealed class FlexTree : IGenerator<(Widget Root, int Count)>
{
    public static Gen<(Widget Root, int Count)> Generate() => Gen.Byte.Array.Select(flags =>
    {
        Widget tree = Widgets.Text("Start", key: "item-0");
        for (var i = 0; i < Math.Min(flags.Length, 32); i++)
        {
            var next = Widgets.Text("Next", key: new Key($"item-{i + 1}"));
            tree = (flags[i] & 1) == 0 ? Widgets.Row([tree, null, next]) : Widgets.Column([tree, next]);
        }
        return (tree, Math.Min(flags.Length, 32) + 1);
    });
}

public class WidgetTreeTests
{
    [Test, ForAll(Iterations = 200)]
    public void LayoutTraversalRetainsLeafOrder([From<(Widget, int), FlexTree>] (Widget Root, int Count) tree)
    {
        var count = 0;
        Visit(tree.Root);
        if (count != tree.Count) throw new InvalidOperationException("Traversal changed the leaf count.");

        void Visit(Widget node)
        {
            if (node.Key is { } key)
            {
                if (key.Value != $"item-{count++}")
                    throw new InvalidOperationException("Traversal skipped or reordered a leaf.");
                return;
            }
            foreach (var child in node.LayoutChildren()) Visit(child);
        }
    }
}
