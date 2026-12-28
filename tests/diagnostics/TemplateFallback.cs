using Hyper;
using static Hyper.Widgets;

namespace ConsumerFixtures;

public sealed partial record TemplateFallback(string? Name) : Component
{
    protected override Widget Build()
    {
        if (Name is null) return Text("Nobody");
        var greeting = $"Hello, {Name}";
        return Text(greeting);
    }
}
