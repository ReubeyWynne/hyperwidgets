using Hyper.UI;
using static Hyper.Widgets;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Hyper.Tests;

public sealed class FormBindingTests
{
    [Fact]
    public void CapturesStandardIndexNamesAndReversibleKeys()
    {
        FieldPath lines = new("Lines");
        const string tricky = "a[0].b%c d";
        var encoded = FieldPath.EncodeKey(tricky);
        Assert.Equal("a%5B0%5D%2Eb%25c d", encoded);
        Assert.Equal("Lines.index", lines.OrderFieldName);
        var quantity = lines.Item(tricky).Child("Quantity");
        Assert.Equal($"Lines[{encoded}].Quantity", quantity.Value);

        var attempt = FormAttempt.Read(new FormCollection(new Dictionary<string, StringValues>
        {
            ["Lines.index"] = new([encoded, "k1"]),
            [quantity.Value] = "12x",
        }));

        Assert.True(attempt.TryGetOrder(lines, out var keys));
        Assert.Equal([tricky, "k1"], keys);
        Assert.Equal("12x", attempt.DisplayValue(quantity, "99"));
    }

    [Fact]
    public void CapturesRepeatedValuesAndDistinguishesClearFromAbsent()
    {
        var attempt = FormAttempt.Read(new FormCollection(new Dictionary<string, StringValues>
        {
            ["Lines[k1].Tags.__present"] = "1",
            ["Lines[k2].Tags.__present"] = "1",
            ["Lines[k2].Tags"] = new(["priority", "gift"]),
            ["Customer"] = "",
        }));

        Assert.True(attempt.TryGetMany(new("Lines[k1].Tags"), out var cleared));
        Assert.Empty(cleared);
        Assert.True(attempt.TryGetMany(new("Lines[k2].Tags"), out var selected));
        Assert.Equal(["priority", "gift"], selected);
        Assert.False(attempt.TryGetMany(new("Lines[k3].Tags"), out _));
        Assert.Equal("", attempt.DisplayValue(new("Customer"), "Ada"));
        Assert.Equal("Ada", attempt.DisplayValue(new("Absent"), "Ada"));
    }

    [Fact]
    public void ReadsMarkersFromFormsOpenedBeforeTheNameChange()
    {
        var attempt = FormAttempt.Read(new FormCollection(new Dictionary<string, StringValues>
        {
            ["__order:Lines"] = "k1",
            ["__present:Lines[k1].Tags"] = "1",
        }));

        Assert.True(attempt.TryGetOrder(new("Lines"), out var keys));
        Assert.Equal(["k1"], keys);
        Assert.True(attempt.TryGetMany(new("Lines[k1].Tags"), out var cleared));
        Assert.Empty(cleared);
    }

    [Fact]
    public void FormFieldAndFormSummaryAssociateSingleAndCrossFieldErrors()
    {
        FieldPath linesPath = new("Lines");
        var q1 = linesPath.Item("k1").Child("Quantity");
        var q2 = linesPath.Item("k2").Child("Quantity");
        var attempt = new FormAttempt(new Dictionary<FieldPath, IReadOnlyList<string>>
        {
            [q1] = ["12x"],
            [q2] = ["10"],
        });
        var errors = new FormErrors([
            new FormError([q1], "Enter a whole number."),
            new FormError([q1, q2], "Total quantity cannot exceed 20."),
        ]);

        var fieldHtml = KitRendering.Html(Kit.FormField("Line k1 quantity", q1, attempt, errors, modelValue: "1"));
        Assert.Contains("value=\"12x\"", fieldHtml);
        Assert.Contains($"id=\"{q1.ElementId}\"", fieldHtml);
        Assert.Contains($"aria-describedby=\"{q1.ElementId}-description\"", fieldHtml);
        Assert.Equal(1, fieldHtml.Split("aria-invalid=").Length - 1);
        Assert.Contains("Enter a whole number.", fieldHtml);
        Assert.Contains("Total quantity cannot exceed 20.", fieldHtml);

        var q2Html = KitRendering.Html(Kit.FormField("Line k2 quantity", q2, attempt, errors, modelValue: "1"));
        Assert.Contains("Total quantity cannot exceed 20.", q2Html);
        Assert.Equal(1, q2Html.Split("aria-invalid=").Length - 1);

        var summaryHtml = KitRendering.Html(Kit.FormSummary(errors,
            labelFor: p => p.Value == q1.Value ? "Line k1 quantity" : "Line k2 quantity",
            key: "summary"));
        Assert.Contains("data-hw=\"form-summary\"", summaryHtml);
        Assert.Contains("role=\"alert\"", summaryHtml);
        Assert.Contains("data-hw-part=\"form-summary-title\"", summaryHtml);
        Assert.Contains("data-hw-part=\"form-summary-list\"", summaryHtml);
        Assert.Contains("data-hw-part=\"form-summary-link\"", summaryHtml);
        Assert.Contains($"href=\"#{q1.ElementId}\"", summaryHtml);
        Assert.Contains($"href=\"#{q2.ElementId}\"", summaryHtml);
        Assert.DoesNotContain("data-on:click", summaryHtml);

        var emptyHtml = KitRendering.Html(Kit.FormSummary(FormErrors.Empty, key: "empty-summary"));
        Assert.Contains("ui-form-summary-empty", emptyHtml);
        Assert.DoesNotContain("role=\"alert\"", emptyHtml);
    }

    private sealed record SaveRoute : IRoute
    {
        public string Method => "POST";
        public string Url => "/orders/save";
    }

    [Fact]
    public void PostFormReportsItsStateForTheScriptAndTheServer()
    {
        var clean = KitRendering.Html(Kit.PostForm(new SaveRoute(), [Kit.FormVersion("7")], key: "order"));
        Assert.Contains("data-ui-form", clean);
        Assert.Contains("data-state=\"clean\"", clean);
        Assert.Contains("name=\"__version\"", clean);
        Assert.Contains("value=\"7\"", clean);

        var conflicted = KitRendering.Html(Kit.PostForm(new SaveRoute(), [], key: "order", state: FormState.Conflict));
        Assert.Contains("data-state=\"conflict\"", conflicted);
    }

    [Fact]
    public void AConflictNoticeShowsTheServerValuesAsAnAlert()
    {
        var conflict = new FormConflict<string>("Grace", "8");
        var html = KitRendering.Html(Kit.FormConflictNotice(conflict, order => Text($"Customer: {order}"), key: "conflict"));
        Assert.Contains("role=\"alert\"", html);
        Assert.Contains("data-hw=\"form-conflict\"", html);
        Assert.Contains("Someone else saved this record first", html);
        Assert.Contains("Customer: Grace", html);
    }
}
