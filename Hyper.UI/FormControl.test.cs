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
    public void SubmitButtonsRenderOnlyTheirOptionalSuccessfulSubmitterAttributes()
    {
        var html = Html(Column(children: [
            Hyper.UI.Kit.SubmitButton("Save", name: "op", value: "save"),
            Hyper.UI.Kit.Button("Cancel"),
        ]));

        var saveLabel = html.IndexOf("Save", StringComparison.Ordinal);
        var submitStart = html.LastIndexOf("<button", saveLabel, StringComparison.Ordinal);
        var submitEnd = html.IndexOf("</button>", saveLabel, StringComparison.Ordinal) + "</button>".Length;
        var submit = html[submitStart..submitEnd];
        Assert.Contains("type=\"submit\"", submit);
        Assert.Contains("name=\"op\"", submit);
        Assert.Contains("value=\"save\"", submit);
        var cancelLabel = html.IndexOf("Cancel", StringComparison.Ordinal);
        var cancelStart = html.LastIndexOf("<button", cancelLabel, StringComparison.Ordinal);
        var cancel = html[cancelStart..];
        Assert.Contains("type=\"button\"", cancel);
        Assert.Contains("disabled", cancel);
        Assert.DoesNotContain("name=\"op\"", cancel);
    }

    [Fact]
    public void DetailsUsesNativeSummaryAndKeepsKeyAttributesAndOpenState()
    {
        var html = Html(Hyper.Widgets.Details(Text("More information"), Text("Details content"), open: true, key: "more")
            .Class("disclosure").Attr("data-example", "native"));

        var detailsStart = html.IndexOf("<details", StringComparison.Ordinal);
        var detailsEnd = html.IndexOf(">", detailsStart, StringComparison.Ordinal) + 1;
        var details = html[detailsStart..detailsEnd];
        Assert.Contains("id=\"more\"", details);
        Assert.Contains("disclosure", details);
        Assert.Contains("data-example=\"native\"", details);
        Assert.Contains("open", details);
        Assert.Contains("<summary", html);
        Assert.Contains("More information", html);
        Assert.Contains("</summary>", html);
        Assert.Contains("Details content", html);
    }

    [Fact]
    public void KitTextFieldAndTextAreaWithoutASignalRenderNoBindingAndKeepTheirValue()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Hyper.UI.Kit.TextField("user", value: "ada", autocomplete: "username", required: true),
            Hyper.UI.Kit.TextField("code", type: InputType.Password, autocomplete: "one-time-code", invalid: true),
            Hyper.UI.Kit.TextArea("note", value: "\nfirst <b>", rows: 2),
        ]));

        Assert.DoesNotContain("data-bind", html);
        Assert.Contains("name=\"user\"", html);
        Assert.Contains("value=\"ada\"", html);
        Assert.Contains("type=\"password\"", html);
        Assert.Contains("aria-invalid=\"true\"", html);
        Assert.Contains("name=\"note\"", html);
        Assert.Contains(">\n\nfirst &lt;b&gt;</textarea>", html);
        Assert.Throws<LayoutException>(() => Html(Column(children: [Hyper.UI.Kit.TextField("pw", type: InputType.Password, value: "secret")])));
        Assert.Throws<ArgumentException>(() => Hyper.UI.Kit.TextArea(""));
    }

    [Fact]
    public void KitChoicesWithoutASignalRenderNoBindingAndKeepTheirState()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Hyper.UI.Kit.Select("plan", Plans, selected: "pro"),
            Hyper.UI.Kit.RadioGroup("tier", Plans, selected: "free", label: "Tier"),
            Hyper.UI.Kit.Checkbox("agree", "Accept", isChecked: true),
            Hyper.UI.Kit.Switch("news", "News", value: "yes"),
        ]));

        Assert.DoesNotContain("data-bind", html);
        Assert.Contains("name=\"plan\"", html);
        Assert.Contains("<option value=\"pro\" selected>", html);
        Assert.Contains("<option value=\"free\">", html);
        Assert.Contains("<input type=\"radio\" name=\"tier\" value=\"free\" checked>", html);
        Assert.Contains("<input type=\"radio\" name=\"tier\" value=\"pro\">", html);
        Assert.Contains("<input type=\"checkbox\" name=\"agree\" value=\"true\" checked>", html);
        Assert.Contains("<input type=\"checkbox\" name=\"news\" value=\"yes\">", html);
        Assert.Throws<ArgumentException>(() => Hyper.UI.Kit.Select("", Plans));
        Assert.Throws<ArgumentException>(() => Hyper.UI.Kit.Checkbox(" ", "x"));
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
        Assert.Contains("data-bind:bio", Html(Row(children: [RawTextArea(Bio)])));
        Assert.Contains("data-bind:plan", Html(Row(children: [RawSelect(Plan, Plans)])));
    }

    [Fact]
    public void ASignalsTypePicksTheInputType()
    {
        Assert.Contains("type=\"number\"", Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [RawValueInput(new Signal<int>("n"), min: "1")])));
        Assert.Contains("type=\"number\"", Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [RawValueInput(new Signal<decimal>("n"), step: "0.01")])));
        Assert.Contains("type=\"date\"", Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [RawValueInput(new Signal<DateOnly>("d"), min: "2026-01-01")])));
        Assert.Contains("type=\"time\"", Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [RawValueInput(new Signal<TimeOnly>("t"))])));
        Assert.Contains("type=\"datetime-local\"", Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [RawValueInput(new Signal<DateTime>("dt"))])));
        Assert.Contains("type=\"range\"", Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [RawValueInput(new Signal<int>("r"), type: InputType.Range, min: "0", max: "10")])));
        Assert.Contains("data-bind:due-date", Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [RawValueInput(new Signal<DateOnly>("dueDate"))])));
        Assert.Throws<ArgumentException>(() => RawValueInput(new Signal<Guid>("g")));
    }

    [Fact]
    public async Task TypedSignalsReadBackFromARequest()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(
            "{\"n\":3,\"d\":\"2026-12-19\",\"t\":\"13:45\",\"dt\":\"2026-12-19T13:45\"}"));
        context.Request.ContentLength = context.Request.Body.Length;
        var signals = (await Signals.BindAsync(context))!;

        Assert.Equal(3, signals.Get(new Signal<int>("n")));
        Assert.Equal(new DateOnly(2026, 12, 19), signals.Get(new Signal<DateOnly>("d")));
        Assert.Equal(new TimeOnly(13, 45), signals.Get(new Signal<TimeOnly>("t")));
        Assert.Equal(new DateTime(2026, 12, 19, 13, 45, 0), signals.Get(new Signal<DateTime>("dt")));
    }

    [Fact]
    public void AFileInputWithNoSignalTakesTheBrowsersFileAttributes()
    {
        var html = Html(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            RawFileInput("photos", accept: "image/*,.pdf", multiple: true, required: true),
        ]));

        Assert.Contains("type=\"file\"", html);
        Assert.DoesNotContain("data-bind", html);
        Assert.Contains("accept=\"image/*,.pdf\"", html);
        Assert.Contains("multiple", html);
        Assert.Contains("name=\"photos\"", html);
        Assert.Contains("required", html);
        Assert.Contains("type=\"file\"", Html(Row(children: [RawFileInput("files")])));
        Assert.Throws<ArgumentException>(() => RawFileInput(" "));
    }

    [Fact]
    public void AMultipartPostFormCarriesAFileFieldWithNoSignal()
    {
        var route = new TestRoute("POST", "/upload");
        var plain = Html(Column(children: [Hyper.UI.Kit.PostForm(route, [Hyper.UI.Kit.TextField("a")])]));
        var multipart = Html(Column(children: [Hyper.UI.Kit.PostForm(route, multipart: true, children: [Hyper.UI.Kit.FileField("doc", accept: ".pdf", invalid: true)])]));

        Assert.DoesNotContain("enctype", plain);
        Assert.Contains("enctype=\"multipart/form-data\"", multipart);
        Assert.Contains("type=\"file\"", multipart);
        Assert.Contains("name=\"doc\"", multipart);
        Assert.Contains("aria-invalid=\"true\"", multipart);
        Assert.DoesNotContain("data-bind", multipart);
    }

    [Fact]
    public void AFormRunsItsActionOnlyAfterTheBrowserValidatesIt()
    {
        var html = Html(RawForm([RawInput(Bio, required: true), RawButton(Text("Save"), submit: true)], new Expr("@post('/save')")));

        Assert.Contains("<form", html);
        Assert.Contains("data-on:submit__prevent=\"@post(&#39;/save&#39;)\"", html.Replace("'", "&#39;"));
        Assert.Contains("type=\"submit\"", html);
        Assert.DoesNotContain("disabled", html);

        var idle = Html(RawButton(Text("Idle"), disabled: true));
        Assert.Contains("type=\"button\"", idle);
        Assert.Contains("disabled", idle);
    }

    [Fact]
    public void ARadioGroupNeedsAName() =>
        Assert.Throws<ArgumentException>(() => RawRadioGroup(Plan, Plans, ""));
}
