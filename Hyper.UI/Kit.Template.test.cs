using System.Text;
using Hyper.UI;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class KitTemplateTests
{
    [Fact]
    public void KitHelperWithDynamicStyleAppendsAStaticClass() =>
        AssertTemplateParity(value => new StyledTabularHeading(value, TextStyle.Muted), "ui-tabular", "ui-heading");

    [Fact]
    public void KitHelperWithDefaultStyleAppendsAStaticClass() =>
        AssertTemplateParity(value => new TabularHeading(value), "ui-tabular", "ui-heading");

    [Fact]
    public void ConsumerHelperAppendsAStaticClass() =>
        AssertTemplateParity(value => new ConsumerHeading(value), "consumer-base", "heading");

    [Theory]
    [InlineData("ui-heading")]
    [InlineData("x<&\" y")]
    [InlineData("")]
    public void KitHelperKeepsClassOrder(string classes) =>
        AssertTemplateParity(value => new TabularClasses(value, classes), "ui-tabular", Chain(classes));

    [Theory]
    [InlineData("outer")]
    [InlineData("x<&\" y")]
    [InlineData("")]
    public void KitHelperWithDynamicStyleKeepsClassOrder(string classes) =>
        AssertTemplateParity(value => new StyledTabularClasses(value, TextStyle.Muted, classes), "ui-tabular", Chain(classes));

    [Theory]
    [InlineData("outer")]
    [InlineData("x<&\" y")]
    [InlineData("")]
    public void ConsumerHelperKeepsClassOrder(string classes) =>
        AssertTemplateParity(value => new ConsumerClasses(value, classes), "consumer-base", Chain(classes));

    [Fact]
    public void DecoratedWidgetLocalKeepsClassOrder() =>
        AssertTemplateParity(value => new LocalClasses(value), "consumer-base", "heading");

    [Fact]
    public void AppShellAppendsTheBrandPartAfterTheTitleAttributes() =>
        AssertTemplateParity(value => new DecoratedShell(value), "consumer-base", "heading");

    private static string Chain(string classes) => classes.Length == 0 ? "middle last" : $"middle {classes} last";

    private static void AssertTemplateParity(Func<string, Component> build, string firstClass, string classes)
    {
        var verify = Hosts.Services(o => o.VerifyTemplates = true);
        foreach (var value in new[] { "42", "<Zoë & Bo>" })
        {
            var component = build(value);
            Assert.IsAssignableFrom<ITemplated>(component);
            var normal = Render(component, Hosts.NoTemplates);
            var escapedClasses = classes.Replace("&", "&amp;").Replace("<", "&lt;").Replace("\"", "&quot;");
            var expectedClasses = classes.Length == 0 ? "" : " " + escapedClasses;
            Assert.Contains($"class=\"w {firstClass}{expectedClasses}", Encoding.UTF8.GetString(normal));
            Assert.Equal(normal, Render(component, verify));
        }

        Assert.True(TemplateEngine.For(build("").GetType()).Usable > 0);
    }

    private static byte[] Render(Widget widget, IServiceProvider services)
    {
        var shared = PageRenderer.Render(widget, Hosts.Context(services));
        try { return shared.Out.Written.ToArray(); }
        finally { shared.Out.Dispose(); }
    }
}

internal sealed partial record TabularClasses(string Value, string Classes) : Component
{
    protected override Widget Build() =>
        Column(children: [Kit.Tabular(Value).Class("middle").Class(Classes).Class("last")]);
}

internal sealed partial record StyledTabularHeading(string Value, TextStyle Style) : Component
{
    protected override Widget Build() =>
        Column(children: [Kit.Tabular(Value, style: Style).Class("ui-heading")]);
}

internal sealed partial record TabularHeading(string Value) : Component
{
    protected override Widget Build() =>
        Column(children: [Kit.Tabular(Value).Class("ui-heading")]);
}

internal sealed partial record ConsumerHeading(string Value) : Component
{
    private static Widget Label(string value) => Text(value).Class("consumer-base");

    protected override Widget Build() =>
        Column(children: [Label(Value).Class("heading")]);
}

internal sealed partial record StyledTabularClasses(string Value, TextStyle Style, string Classes) : Component
{
    protected override Widget Build() =>
        Column(children: [Kit.Tabular(Value, style: Style).Class("middle").Class(Classes).Class("last")]);
}

internal sealed partial record ConsumerClasses(string Value, string Classes) : Component
{
    private static Widget Label(string value) => Text(value).Class("consumer-base");

    protected override Widget Build() =>
        Column(children: [(Label(Value).Class("middle")).Attr("title", Value).Class(Classes).Class("last")]);
}

internal sealed partial record LocalClasses(string Value) : Component
{
    private static Widget Label(string value) => Text(value).Class("consumer-base");

    protected override Widget Build()
    {
        var label = Label(Value);
        return Column(children: [label.Class("heading")]);
    }
}

internal sealed partial record DecoratedShell(string Value) : Component
{
    private static Widget Label(string value) => Text(value).Class("consumer-base");

    protected override Widget Build() => Kit.AppShell(
        drawer: true, header: Label(Value).Class("heading").Attr("aria-label", Value),
        navigation: [Text("Navigation")],
        body: Text("Body"));
}
