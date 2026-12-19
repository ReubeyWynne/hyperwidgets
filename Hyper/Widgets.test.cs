using CsCheck;
using Inlay;
using TUnit.Core;
using static Hyper.Widgets;

namespace Hyper;

public sealed class Children : IGenerator<Widget?[]>
{
    public static Gen<Widget?[]> Generate() => Gen.Bool.Array[0, 32].Select(flags =>
        flags.Select((present, i) => present ? Text($"item-{i}") : null).ToArray());
}

public class WidgetTreeTests
{
    [Test, ForAll]
    public bool LayoutExposesDirectChildrenInOrder([From<Children>] Widget?[] children)
    {
        Widget[] layouts = [Row(children), Column(children), Stack(children), Wrap(children), AutoGrid(100, children)];
        return layouts.All(layout => layout.LayoutChildren().SequenceEqual(children.OfType<Widget>()));
    }

    [Test, ForAll]
    public bool AWrapperPreservesTheNestedLayout([From<Children>] Widget?[] children)
    {
        var row = Row(children, key: "nested");
        return ReferenceEquals(row, Expanded(row).LayoutChildren().Single());
    }
}
