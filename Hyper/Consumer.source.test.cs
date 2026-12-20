using Inlay;
using TUnit.Core;

namespace Hyper.Tests.Inlay;

public class ConsumerTests
{
    private static string Library => Path.Combine(AppContext.BaseDirectory, "inspection", "Hyper.dll");

    [Test]
    public void ConsumersCannotUseInvalidCalls()
    {
        var consumer = new Consumer("using Hyper; using static Hyper.Widgets;", Library);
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

}
