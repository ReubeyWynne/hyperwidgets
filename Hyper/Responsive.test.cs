using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Browser-resolved responsive layout widgets and their LayoutContext rules.</summary>
public sealed partial class ResponsiveTests
{
    private static string Html(Widget tree, IServiceProvider? services = null)
    {
        var shared = PageRenderer.Render(tree, Hosts.Context(services ?? Hosts.Templates));
        try { return Encoding.UTF8.GetString(shared.Out.Written); }
        finally { shared.Out.Dispose(); }
    }

    [Fact]
    public void ConstrainedBoxBoundsAxesForDescendants()
    {
        // Scroll normally fails inside an unbounded Column (inside another Scroll),
        // but ConstrainedBox(maxHeight: 300) bounds the height axis so it succeeds.
        var html = Html(Scroll(ConstrainedBox(maxWidth: 640, maxHeight: 300, child: Scroll(Text("Inside")))));
        Assert.Contains("max-width:640px;max-height:300px", html);
        Assert.Contains("hw-sy", html);
    }

    [Fact]
    public void WrapEmitsWrapClassesAndRejectsExpandedChildren()
    {
        var html = Html(Wrap(spacing: Space.Sm, runSpacing: Space.Md, children: [Text("One"), Text("Two")]));
        Assert.Contains("hw-row hw-wrap", html);
        Assert.Contains("gap:var(--hw-space-md) var(--hw-space-sm)", html);

        Assert.Throws<LayoutException>(() => Html(Wrap(children: [Expanded(Text("Bad"))])));
    }

    [Fact]
    public void WrapAndAutoGridAddBalanceAndHairlineClassesOnlyWhenAsked()
    {
        var plain = Html(Wrap(children: [Text("One")]));
        Assert.DoesNotContain("hw-balance", plain);
        Assert.DoesNotContain("hw-hairlines", plain);

        Assert.Contains("hw-balance", Html(Wrap(balance: true, children: [Text("One")])));
        Assert.Contains("hw-hairlines", Html(Wrap(hairlines: true, children: [Text("One")])));
        Assert.Contains("hw-hairlines", Html(AutoGrid(200, hairlines: true, children: [Text("One")])));
        Assert.Contains("hw-hairlines", Html(Column(hairlines: true, spacing: 8, children: [Text("One"), Text("Two")])));
        Assert.Contains("hw-hairlines", Html(Row(hairlines: true, spacing: 8, children: [Text("One"), Text("Two")])));
        Assert.DoesNotContain("hw-hairlines", Html(Row(children: [Text("One")])));
    }

    [Fact]
    public void TheStylesheetGatesTheNewLayoutFeaturesBehindSupportsQueries()
    {
        var css = HyperOptions.Default.Stylesheet;
        Assert.Matches(@"@supports\s*\(flex-wrap:\s*balance\)\s*\{\s*\.hw-balance\s*\{\s*flex-wrap:\s*balance;", css);
        Assert.Matches(@"@supports\s*\(row-rule:\s*1px solid red\)\s*\{\s*\.hw-hairlines\s*\{", css);
        Assert.Contains("@supports named-feature(single-axis-scroll-container) {", css);
    }

    [Fact]
    public void AutoGridEmitsResponsiveColumnsAndBoundsChildWidth()
    {
        var q = new Signal<string>("q");
        var html = Html(AutoGrid(240, spacing: Space.Md, children: [
            RawInput(q, placeholder: "Search"),
            Text("Card"),
        ]));

        Assert.Contains("hw-grid", html);
        Assert.Contains("grid-template-columns:repeat(auto-fit,minmax(min(100%,240px),1fr))", html);
        Assert.Contains("gap:var(--hw-space-md)", html);
    }

    [Fact]
    public void AutoGridCanUseIntrinsicWidthInARow()
    {
        Assert.Contains("grid-template-columns:repeat(auto-fit", Html(Row(children: [AutoGrid(200, children: [Text("x")])])));
    }

    [Fact]
    public void FlexibleLooseEmitsHwFaAndBoundsMainAxis()
    {
        var q = new Signal<string>("q");
        var html = Html(Row(children: [
            Flexible(Text("Shrinkable")),
            Flexible(RawInput(q)),
        ]));

        Assert.Contains("hw-fa hw-t", html);
        Assert.Contains("hw-f1", html);
        Assert.Throws<LayoutException>(() => Html(Scroll(Column(children: [Flexible(Text("Bad"))]))));
    }

    [Fact]
    public void CssSizedFlexAndScrollCanUseBoundsTheServerCannotKnow()
    {
        var flex = Column(children: [Expanded(Text("CSS sized"))]).Class("css-flex");
        Assert.Contains("hw-f1", Html(Column(children: [flex])));

        var scroll = Scroll(Text("Scroll content")).Class("css-scroll");
        Assert.Contains("hw-sy", Html(Column(children: [scroll])));

        Assert.Contains("hw-sy", Html(Column(children: [
            Container(Scroll(Text("CSS sized parent"))).Class("scroll-viewport"),
        ])));
        Assert.Throws<LayoutException>(() => Html(Column(children: [Scroll(Text("Missing bound"))])));
        Assert.Throws<LayoutException>(() => Html(Expanded(Text("Missing flex parent")).Class("authored")));
    }

    [Fact]
    public void ContradictoryPixelBoundsReportTheAxisAndCssExpressionsRemainLegal()
    {
        Assert.Contains("minWidth exceeds maxWidth", Assert.Throws<LayoutException>(
            () => Html(ConstrainedBox(minWidth: 200, maxWidth: 120))).Message);
        Assert.Contains("minHeight exceeds maxHeight", Assert.Throws<LayoutException>(
            () => Html(ConstrainedBox(minHeight: 100, maxHeight: 80))).Message);
        Assert.Contains("min-width:200px", Html(ConstrainedBox(minWidth: 200, maxWidth: Length.Rem(20))));
    }

    [Fact]
    public void SplitEmitsContainerQueryWrapperAndInnerGrid()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Expanded(Split(Breakpoint.Md, primary: Text("Main"), secondary: Text("Side"), secondaryWidth: 360, spacing: Space.Md)),
        ]));

        Assert.Contains("class=\"w hw-f1 hw-fw hw-cq\"", html);
        Assert.Contains("class=\"w hw-fw hw-fh hw-split hw-split-md hw-split-fill\"", html);
        Assert.Contains("--hw-side:360px;gap:var(--hw-space-md)", html);
    }

    [Fact]
    public void CustomBreakpointRequiresRegistrationAndAddsContainerRule()
    {
        var unregistered = Breakpoint.Custom("never-added", 900);
        Assert.Throws<InvalidOperationException>(() => Html(Split(unregistered, Text("A"), Text("B"), 300)));

        var wide = Breakpoint.Custom("tests-wide", 880);
        var services = Hosts.Services(o => o.AddBreakpoint(wide));

        var html = Html(Split(wide, Text("A"), Text("B"), 300), services);
        Assert.Contains("hw-split-tests-wide", html);
        Assert.Contains("@container (min-width:880px){.hw-split-tests-wide{", services.Options().Stylesheet);
    }

    [Fact]
    public async Task ResponsiveComponentCompilesToIdenticalTemplateOutput()
    {
        var page = new ResponsiveSamplePage("Hello", 240);
        var normal = await RenderPage(page, Hosts.NoTemplates);
        var recorded = await RenderPage(page, Hosts.Templates);
        var cached = await RenderPage(page, Hosts.Templates);

        Assert.Equal(normal, recorded);
        Assert.Equal(normal, cached);
    }

    private static async Task<string> RenderPage(Page page, IServiceProvider services)
    {
        var http = Hosts.Context(services);
        var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }
}

public sealed partial record ResponsiveSamplePage(string Label, int MinCardWidth) : Page
{
    public override string Title => "Responsive";

    protected override Widget Scaffold() =>
        ConstrainedBox(maxWidth: 960, child: Split(
            Breakpoint.Md,
            primary: AutoGrid(MinCardWidth, spacing: Space.Md, children: [
                Text(Label),
                Wrap(spacing: Space.Sm, children: [Text("Tag A"), Text("Tag B")]),
            ]),
            secondary: Text("Sidebar"),
            secondaryWidth: 280));
}
