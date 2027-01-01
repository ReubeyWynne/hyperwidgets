using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Semantic landmarks, headings, unstyled interactive primitives, and inline RichText.</summary>
public sealed partial class SemanticsTests
{
    private static readonly Signal<string> Email = new("email");
    private static readonly Signal<bool> Agree = new("agree");

    private static string Html(Widget tree)
    {
        var shared = PageRenderer.Render(tree, new DefaultHttpContext());
        try { return Encoding.UTF8.GetString(shared.Out.Written); }
        finally { shared.Out.Dispose(); }
    }

    [Fact]
    public void RawTableRendersNativeTableElements()
    {
        var html = Html(RawTable(
            headers: [Text("Name"), Text("Size")],
            rows: [[Text("a"), Text("1")], [Text("b"), Text("2")]],
            rowKeys: ["row-a", null],
            caption: "Files"));

        Assert.Contains("<table", html);
        Assert.Contains("<caption", html);
        Assert.Contains("<thead", html);
        Assert.Equal(2, html.Split("scope=\"col\"").Length - 1);
        Assert.Equal(4, html.Split("<td").Length - 1);
        Assert.Contains("<tr id=\"row-a\"", html);
        Assert.Matches("<tbody[^>]*><tr id=\"row-a\"", html);
        Assert.DoesNotContain("role=", html);
    }

    [Fact]
    public void RawTableRejectsARowOfTheWrongLength()
    {
        Assert.ThrowsAny<Exception>(() => Html(RawTable(headers: [Text("A"), Text("B")], rows: [[Text("only")]])));
    }

    [Fact]
    public void SemanticLandmarksAndHeadingsRenderNativeTags()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Center, children: [
            Header(Nav(Row(children: [Heading(HeadingLevel.H1, "Site")]))),
            Main(Section(Column(tag: SemanticTag.UnorderedList, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Container(tag: SemanticTag.ListItem, child: Text("One")),
            ]))),
            Footer(Text("Bye")),
        ]));

        Assert.Contains("<header class=\"w hw-fw\">", html);
        Assert.Contains("<nav class=\"w hw-fw\">", html);
        Assert.Contains("<h1 class=\"w hw-t\">Site</h1>", html);
        Assert.Contains("<main class=\"w\">", html);
        Assert.Contains("<section class=\"w\">", html);
        Assert.Contains("<ul class=\"w hw-ai-c\">", html);
        Assert.Contains("<li class=\"w\">", html);
        Assert.Contains("<footer class=\"w\">", html);
    }

    [Fact]
    public void RawButtonRendersAccessibleUnstyledButton()
    {
        var active = Html(RawButton(Text("Open"), onPressed: Js(() => Post("/open"))).Class("row-button"));
        Assert.Contains("<button class=\"w hw-fw hw-fh row-button\" type=\"button\" data-on:click=\"@post(&quot;/open&quot;, {retry: 'never', retryMaxCount: 0, filterSignals: {include: /(?!)/}})\">", active);
        Assert.DoesNotContain("btn", active);

        var disabled = Html(RawButton(Text("Locked"), disabled: true));
        Assert.Contains("<button class=\"w hw-fw hw-fh\" type=\"button\" disabled>", disabled);
    }

    [Fact]
    public void RawInputAndRawCheckboxRenderNativeUnstyledControls()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            RawInput(Email, type: InputType.Email, placeholder: "ada@example.com", name: "email", autocomplete: "email"),
            RawCheckbox(Agree, Text("Accept")),
        ]));

        Assert.Contains("type=\"email\"", html);
        Assert.Contains("data-bind:email", html);
        Assert.Contains("name=\"email\"", html);
        Assert.Contains("autocomplete=\"email\"", html);
        Assert.DoesNotContain("class=\"w hw-fw field\"", html);
        Assert.Matches("<label[^>]*><input type=\"checkbox\" data-bind:agree>", html);

        Assert.Contains("data-bind:email", Html(Row(children: [RawInput(Email)])));
    }

    [Fact]
    public void RawInputWithoutASignalRendersNoBindingAndKeepsItsValue()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            RawInput("user", type: InputType.Email, value: "ada@example.com", autocomplete: "username", required: true),
            RawInput("password", type: InputType.Password, autocomplete: "current-password"),
        ]));

        Assert.DoesNotContain("data-bind", html);
        Assert.Contains("name=\"user\"", html);
        Assert.Contains("value=\"ada@example.com\"", html);
        Assert.Contains("autocomplete=\"current-password\"", html);
        Assert.Throws<ArgumentException>(() => RawInput(" "));
        Assert.Throws<LayoutException>(() => Html(Column(children: [RawInput("password", type: InputType.Password, value: "secret")])));
    }

    [Fact]
    public void HiddenInputRendersAValueWithNoSignal()
    {
        var html = Html(Column(children: [HiddenInput("revision", "7\"<")]));

        Assert.Contains("name=\"revision\" value=\"7&quot;&lt;\"", html);
        Assert.DoesNotContain("data-", html);
    }

    [Fact]
    public void DocumentLinksKeepTheirHrefWithoutInterceptingClicks()
    {
        const string href = "/work?sort=date&page=2";
        var direct = Html(Link(href, Text("Work"), navigation: LinkNavigation.Document));
        var typed = Html(Link(new TestRoute("GET", href), Text("Work"), navigation: LinkNavigation.Document));

        Assert.Contains("href=\"/work?sort=date&amp;page=2\">", direct);
        Assert.Contains("href=\"/work?sort=date&amp;page=2\">", typed);
        Assert.DoesNotContain("data-on:click", direct);
        Assert.DoesNotContain("data-on:click", typed);
        Assert.DoesNotContain("data-on:click", Html(Link(href, Text("Work"))));
        Assert.Contains("data-on:click", Html(Link(href, Text("Work"), navigation: LinkNavigation.Datastar)));
    }

    [Fact]
    public void RichTextRendersInlineSpansWithEscaping()
    {
        var html = Html(RichText([
            Span("Read "),
            Strong("A & B"),
            Span(" in "),
            Code("<docs>"),
            Span(" or "),
            InlineLink("/guide", "the guide"),
            Span("."),
        ]));

        Assert.Contains("<p class=\"w hw-fw hw-fh hw-t hw-prose\">Read <strong>A &amp; B</strong> in <code>&lt;docs&gt;</code> or <a href=\"/guide\">", html);
        Assert.Contains("\">the guide</a>.</p>", html);
    }
}
