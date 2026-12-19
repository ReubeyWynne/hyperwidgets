using System.Reflection;
using Inlay;
using TUnit.Core;

namespace Hyper.Tests.Inlay;

public class ConsumerTests
{
    private static string Library => Path.Combine(AppContext.BaseDirectory, "inspection", "Hyper.dll");

    [Test]
    public void ConsumersCanComposeWidgetsAndInferDeferredData()
    {
        var consumer = new Consumer("using Hyper; using static Hyper.Widgets; using System.Threading.Tasks;", Library);
        consumer.Compiles("""
            Key key = "row";
            Widget row = Row([Text("Title"), Text(() => "Count")], key: key.Then("items"));
            """);
        consumer.Infers<Widget>("""Deferred("items", ct => Task.FromResult(42), n => Text(n.ToString()), Text("Loading"))""");
        consumer.Infers<Key>("""Key.From("row 1").Then("title")""");
        consumer.Rejects("CS1503", """Column(Text("Title"));""");
        consumer.Rejects("CS0122", "HtmlBuffer buffer;");
    }

    [Test]
    public void ProductionExcludesFixturesAndTestDependencies()
    {
        var library = System.Reflection.Assembly.LoadFile(Library);
        var types = library.GetTypes().Select(type => type.FullName).ToHashSet();
        if (!types.Contains(typeof(HtmlBuffer).FullName))
            throw new InvalidOperationException("The inspected assembly does not contain Hyper.HtmlBuffer.");

        foreach (var type in typeof(ConsumerTests).Assembly.GetTypes())
        {
            if (type.GetMethods().Any(method => method.IsDefined(typeof(TestAttribute))) && types.Contains(type.FullName))
                throw new InvalidOperationException($"Hyper contains test fixture {type.FullName}.");
        }

        foreach (var reference in library.GetReferencedAssemblies())
        {
            if (reference.Name is "CsCheck" or "TUnit" or "Inlay" ||
                reference.Name!.StartsWith("Inlay.", StringComparison.Ordinal) ||
                reference.Name.StartsWith("TUnit.", StringComparison.Ordinal))
                throw new InvalidOperationException($"Hyper references {reference}.");
        }
    }
}
