using System.Text;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class DocumentScrollTests
{
    private sealed record TestPage(bool Scroll) : Page
    {
        public override string Title => "Document";
        public override bool DocumentScroll => Scroll;
        protected override Widget Scaffold() => Container(Center(Column(children: [Text("End", key: "end")])), key: "background");
    }

    private sealed record DefaultPage : Page
    {
        public override string Title => "Default";
        protected override Widget Scaffold() => Text("Article");
    }

    [Fact]
    public void BrowserFriendlyDefaultsKeepRowCentred()
    {
        Assert.True(new DefaultPage().DocumentScroll);
        Assert.Equal(CrossAxisAlignment.Stretch, ((Nodes.Flex)Column([])).CrossAxisAlignment);
        Assert.Equal(CrossAxisAlignment.Center, ((Nodes.Flex)Row([])).CrossAxisAlignment);
        Assert.Equal(CrossAxisAlignment.Center, ((Nodes.Flex)Column([], crossAxisAlignment: CrossAxisAlignment.Center)).CrossAxisAlignment);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FullPageAndPatchesUseTheSameDocumentConstraint(bool templates)
    {
        var services = Hosts.For(templates);
        var page = new TestPage(true);
        var http = Hosts.Context(services);
        using var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        var html = Encoding.UTF8.GetString(body.ToArray());
        Assert.Contains("id=\"app\" class=\"w hw-document\"", html);
        Assert.Contains("id=\"background\" class=\"w hw-fw\"", html);
        var whole = Assert.Single(await Patch.WholePage(page).RenderAsync(services));
        Assert.Contains("id=\"app\" class=\"w hw-document\"", whole.Html);
        var partial = Assert.Single(await Patch.PageElements(page, "background").RenderAsync(services));
        Assert.Contains("id=\"background\" class=\"w hw-fw\"", partial.Html);
        var sseHttp = Hosts.Context(services);
        using var sseBody = new MemoryStream();
        sseHttp.Response.Body = sseBody;
        await Patch.PageElements(page, "background").ExecuteAsync(sseHttp);
        Assert.Contains("id=\"background\" class=\"w hw-fw\"", Encoding.UTF8.GetString(sseBody.ToArray()));
        var wholeHttp = Hosts.Context(services);
        using var wholeBody = new MemoryStream();
        wholeHttp.Response.Body = wholeBody;
        await Patch.WholePage(page).ExecuteAsync(wholeHttp);
        Assert.Contains("id=\"app\" class=\"w hw-document\"", Encoding.UTF8.GetString(wholeBody.ToArray()));
        var viewport = Assert.Single(await Patch.WholePage(new TestPage(false)).RenderAsync(services));
        Assert.Contains("id=\"app\" class=\"w\"", viewport.Html);
        Assert.Contains("id=\"background\" class=\"w hw-fw hw-fh\"", viewport.Html);
    }
}
