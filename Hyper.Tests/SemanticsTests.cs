using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Semantic landmarks, headings, unstyled interactive primitives, and inline RichText.</summary>
[Collection(nameof(HyperConfig))]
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
    public void SemanticLandmarksAndHeadingsRenderNativeTags()
    {
        var html = Html(Column(children: [
            Header(Nav(Row(children: [Heading(HeadingLevel.H1, "Site")]))),
            Main(Section(Column(tag: SemanticTag.UnorderedList, children: [
                Container(tag: SemanticTag.ListItem, child: Text("One")),
            ]))),
            Footer(Text("Bye")),
        ]));

        Assert.Contains("<header class=\"w hw-as-s\">", html);
        Assert.Contains("<nav class=\"w hw-as-s\">", html);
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
        var active = Html(RawButton(Text("Open"), onPressed: () => Post("/open")).Class("row-button"));
        Assert.Contains("<button class=\"w hw-f1 hw-as-s row-button\" type=\"button\" data-on:click=\"@post(&quot;/open&quot;)\">", active);
        Assert.DoesNotContain("btn", active);

        var disabled = Html(RawButton(Text("Locked")));
        Assert.Contains("<button class=\"w hw-f1 hw-as-s\" type=\"button\" disabled>", disabled);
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
        Assert.DoesNotContain("class=\"w hw-as-s field\"", html);
        Assert.Contains("<label class=\"w hw-as-s hw-row hw-ai-c\"><input type=\"checkbox\" data-bind:agree>", html);

        Assert.Throws<LayoutException>(() => Html(Row(children: [RawInput(Email)])));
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

        Assert.Contains("<p class=\"w hw-f1 hw-as-s hw-t hw-prose\">Read <strong>A &amp; B</strong> in <code>&lt;docs&gt;</code> or <a href=\"/guide\" data-on:click=\"if (evt.button === 0 &amp;&amp; !evt.metaKey &amp;&amp; !evt.ctrlKey &amp;&amp; !evt.shiftKey &amp;&amp; !evt.altKey) { evt.preventDefault(); @get(&quot;/guide&quot;) }\">the guide</a>.</p>", html);
    }
}
