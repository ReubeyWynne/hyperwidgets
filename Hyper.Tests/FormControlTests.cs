using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>The native form controls: multi-line text, select, radio groups and the common input attributes.</summary>
public sealed class FormControlTests
{
    private static readonly Signal<string> Bio = new("bio");
    private static readonly Signal<string> Plan = new("plan");

    private static readonly ChoiceOption[] Plans =
    [
        new("free", "Free"),
        new("pro", "Pro <best>"),
        new("old", "Legacy \"2019\"", Disabled: true),
    ];

    private static string Html(Widget tree)
    {
        var shared = PageRenderer.Render(tree, new DefaultHttpContext());
        try { return Encoding.UTF8.GetString(shared.Out.Written); }
        finally { shared.Out.Dispose(); }
    }

    [Fact]
    public void ATextAreaBindsItsSignalAndKeepsItsState()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            RawTextArea(Bio, rows: 5, placeholder: "About you", name: "bio", maxLength: 200, readOnly: true, required: true),
        ]));

        Assert.Contains("<textarea", html);
        Assert.Contains("rows=\"5\"", html);
        Assert.Contains("data-bind:bio", html);
        Assert.Contains("maxlength=\"200\"", html);
        Assert.Contains("readonly", html);
        Assert.Contains("required", html);
        Assert.Contains("</textarea>", html);
    }

    [Fact]
    public void ASelectEscapesItsOptions()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [RawSelect(Plan, Plans, name: "plan")]));

        Assert.Contains("data-bind:plan", html);
        Assert.Contains("<option value=\"free\">Free</option>", html);
        Assert.Contains("<option value=\"pro\">Pro &lt;best&gt;</option>", html);
        Assert.Contains("<option value=\"old\" disabled>Legacy \"2019\"</option>", html);
    }

    [Fact]
    public void ARadioGroupSharesOneNameAndOneSignal()
    {
        var html = Html(RawRadioGroup(Plan, Plans, "plan", label: "Plan"));

        Assert.Contains("role=\"radiogroup\"", html);
        Assert.Contains("aria-label=\"Plan\"", html);
        Assert.Equal(3, html.Split("type=\"radio\" name=\"plan\"").Length - 1);
        Assert.Contains("value=\"pro\" data-bind:plan>", html);
        Assert.Contains("value=\"old\" data-bind:plan disabled>", html);
    }

    [Fact]
    public void ADisabledGroupDisablesEveryRadio()
    {
        var html = Html(RawRadioGroup(Plan, Plans, "plan", disabled: true));
        Assert.Equal(3, html.Split(" disabled>").Length - 1);
    }

    [Fact]
    public void AnInputTakesTheCommonAttributes()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            RawInput(Bio, type: InputType.Number, min: "1", max: "9", step: "2", pattern: "[0-9]+", disabled: true, required: true),
        ]));

        Assert.Contains("min=\"1\"", html);
        Assert.Contains("max=\"9\"", html);
        Assert.Contains("step=\"2\"", html);
        Assert.Contains("pattern=\"[0-9]+\"", html);
        Assert.Contains("disabled", html);
        Assert.Contains("required", html);
    }

    [Fact]
    public void ANewControlInsideAnUnboundedRowThrows()
    {
        Assert.Throws<LayoutException>(() => Html(Row(children: [RawTextArea(Bio)])));
        Assert.Throws<LayoutException>(() => Html(Row(children: [RawSelect(Plan, Plans)])));
    }

    [Fact]
    public void ARadioGroupNeedsAName() =>
        Assert.Throws<ArgumentException>(() => RawRadioGroup(Plan, Plans, ""));
}
