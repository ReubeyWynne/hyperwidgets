using System.Text;
using Microsoft.AspNetCore.Http;
using Hyper.UI;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>
/// A template key must tell apart every hole, not only the first 32 or 64, and a string hole must escape every ASCII
/// character the way normal rendering does.
/// </summary>
public sealed class TemplateHoleTests
{
    private static ManyHolesPage Page(int? nullAt = null, int? centreAt = null) =>
        new([.. Enumerable.Range(0, ManyHolesPage.Count).Select(i =>
            i == nullAt ? null : i == centreAt ? Center(Text($"c{i}")) : Text($"t{i}"))]);

    [Theory]
    [InlineData(66, null)]
    [InlineData(null, 40)]
    public async Task AHolePastTheFirstWordGetsItsOwnTemplate(int? nullAt, int? centreAt)
    {
        var expected = await Render(Page(nullAt, centreAt), Hosts.NoTemplates);

        // The first render records the template for the plain page. The second must not reuse it.
        await Render(Page());
        Assert.Equal(expected, await Render(Page(nullAt, centreAt)));
    }

    [Fact]
    public async Task AStringHoleEscapesControlCharacters()
    {
        var url = "/go?q=\u0001\b\f\u001f\u007f\0";
        var expected = await Render(new UrlHolePage(url), Hosts.NoTemplates);
        await Render(new UrlHolePage("/plain"));
        Assert.Equal(expected, await Render(new UrlHolePage(url)));
        Assert.Contains("\\u0001\\u0008\\u000c\\u001f", expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AConditionalWithoutItsOwnTypeSelectsATemplate(bool closes)
    {
        // `closes ? Command.Close(...) : null` has only the type that the parameter gives it, so the generated
        // template code must name that type to record it as a structure value.
        var expected = await Render(new ConditionalCommandPage(closes), Hosts.NoTemplates);
        await Render(new ConditionalCommandPage(!closes));
        Assert.Equal(expected, await Render(new ConditionalCommandPage(closes)));
        Assert.Equal(closes, expected.Contains("commandfor=\"board\""));
    }

    [Fact]
    public async Task AnExprFromAHelperIsAStringHole()
    {
        // An Expr built by the app's own helper used to turn its whole button into a hole, and the template was dropped.
        var expected = await Render(new HelperExprPage(7, "Seven"), Hosts.NoTemplates);
        await Render(new HelperExprPage(1, "One"));
        Assert.Equal(expected, await Render(new HelperExprPage(7, "Seven")));
        Assert.Contains("@post(&quot;/items/7&quot;, {retry: 'never', retryMaxCount: 0, filterSignals: {include: /(?!)/}})", expected);
        Assert.Equal(1, TemplateEngine.For(typeof(HelperExprPage)).Usable);
    }

    [Fact]
    public void TheProbeCoversEveryAsciiCharacter()
    {
        for (var c = 0; c < 128; c++)
            Assert.Contains(((char)c).ToString(), Markers.ProbeElements);
    }

    private static async Task<string> Render(Page page, IServiceProvider? services = null)
    {
        var http = Hosts.Context(services ?? Hosts.Templates);
        http.Request.Method = "GET";
        http.Request.Path = "/test";
        var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }
}

public sealed partial record UrlHolePage(string Url) : Page
{
    public override string Title => "Url";

    protected override Widget Scaffold() => Kit.Button("Go", onPressed: Post(Url));
}

/// <summary>Seventy widget holes, more than one 64-bit word of flags can hold.</summary>
public sealed partial record ManyHolesPage(IReadOnlyList<Widget?> Children) : Page
{
    public const int Count = 70;

    public override string Title => "Holes";

    protected override Widget Scaffold() => SizedBox(width: 400, height: 400, child: Row(children: [
            Container(child: Children[0]),
            Container(child: Children[1]),
            Container(child: Children[2]),
            Container(child: Children[3]),
            Container(child: Children[4]),
            Container(child: Children[5]),
            Container(child: Children[6]),
            Container(child: Children[7]),
            Container(child: Children[8]),
            Container(child: Children[9]),
            Container(child: Children[10]),
            Container(child: Children[11]),
            Container(child: Children[12]),
            Container(child: Children[13]),
            Container(child: Children[14]),
            Container(child: Children[15]),
            Container(child: Children[16]),
            Container(child: Children[17]),
            Container(child: Children[18]),
            Container(child: Children[19]),
            Container(child: Children[20]),
            Container(child: Children[21]),
            Container(child: Children[22]),
            Container(child: Children[23]),
            Container(child: Children[24]),
            Container(child: Children[25]),
            Container(child: Children[26]),
            Container(child: Children[27]),
            Container(child: Children[28]),
            Container(child: Children[29]),
            Container(child: Children[30]),
            Container(child: Children[31]),
            Container(child: Children[32]),
            Container(child: Children[33]),
            Container(child: Children[34]),
            Container(child: Children[35]),
            Container(child: Children[36]),
            Container(child: Children[37]),
            Container(child: Children[38]),
            Container(child: Children[39]),
            Container(child: Children[40]),
            Container(child: Children[41]),
            Container(child: Children[42]),
            Container(child: Children[43]),
            Container(child: Children[44]),
            Container(child: Children[45]),
            Container(child: Children[46]),
            Container(child: Children[47]),
            Container(child: Children[48]),
            Container(child: Children[49]),
            Container(child: Children[50]),
            Container(child: Children[51]),
            Container(child: Children[52]),
            Container(child: Children[53]),
            Container(child: Children[54]),
            Container(child: Children[55]),
            Container(child: Children[56]),
            Container(child: Children[57]),
            Container(child: Children[58]),
            Container(child: Children[59]),
            Container(child: Children[60]),
            Container(child: Children[61]),
            Container(child: Children[62]),
            Container(child: Children[63]),
            Container(child: Children[64]),
            Container(child: Children[65]),
            Container(child: Children[66]),
            Container(child: Children[67]),
            Container(child: Children[68]),
            Container(child: Children[69])
        ]));
}

public sealed partial record ConditionalCommandPage(bool Closes) : Page
{
    public override string Title => "Command";

    protected override Widget Scaffold() =>
        RawButton(Text("Open"), onPressed: Post("/open"), command: Closes ? Command.Close("board") : null);
}

public sealed record ItemRef(int Id, string Name);

public sealed partial record HelperExprPage(int Id, string Label) : Page
{
    public override string Title => "Expr";

    protected override Widget Scaffold() =>
        RawButton(Text(Label), onPressed: Open(new ItemRef(Id, Label)));

    private static Expr Open(ItemRef item) => Post($"/items/{item.Id}");
}
