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
        ProductionAssembly.Load(Library)
            .ExcludesFixturesFrom(typeof(ConsumerTests).Assembly)
            .ExcludesReferences("Inlay", "TUnit", "CsCheck");
    }

    [Test]
    public void PatchesAreHttpResults() =>
        new Consumer("using Hyper; using Microsoft.AspNetCore.Http;", Library)
            .WithAspNetCore().Compiles("IResult result = Patch.None;");
}
