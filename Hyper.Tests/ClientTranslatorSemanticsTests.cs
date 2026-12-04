using System.Text;

namespace Hyper.Tests;

public sealed partial class ClientTranslatorSemanticsTests
{
    private static readonly Camera Camera = new();

    [Fact]
    public void IntegerDivideAssignmentTruncatesTowardsZero()
    {
        var widget = Hyper.Widgets.Text("x").On(Hyper.Events.Click, () => Camera.Clicks /= 2);
        Assert.Equal("$_camera.clicks = Math.trunc($_camera.clicks / 2)", Attribute(widget, "data-on:click"));
    }

    [Fact]
    public async Task CachedTemplateReadsAChangedStaticValueAgain()
    {
        StaticTemplateValue.Current = "first";
        var page = new StaticValuePage();
        Assert.IsAssignableFrom<Hyper.ITemplated>(page);
        var first = await Render(page);
        StaticTemplateValue.Current = "second";
        var second = await Render(page);

        Assert.Contains("first", first);
        Assert.Contains("second", second);
    }

    private static async Task<string> Render(Hyper.Page page)
    {
        var http = Hosts.Context(Hosts.Templates);
        var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    private static string Attribute(Hyper.Widget widget, string name)
    {
        var node = Assert.IsType<Hyper.Nodes.Attributes>(widget);
        return node.Attrs.Single(attribute => attribute.Name == name).Value!;
    }
}

internal static class StaticTemplateValue
{
    public static string Current { get; set; } = "";
}

public sealed partial record StaticValuePage : Hyper.Page
{
    public override string Title => "Static value";

    protected override Hyper.Widget Build(Hyper.BuildContext context) => Hyper.Widgets.Text(StaticTemplateValue.Current);
}
