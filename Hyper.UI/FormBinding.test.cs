using Hyper.UI;
using static Hyper.Widgets;

namespace Hyper.Tests;

[FormModel]
public sealed record OrderLineModel(string Key, string Label, int Quantity, IReadOnlyList<string> ReviewerIds);

[FormModel]
public sealed record OrderModel(string Customer, IReadOnlyList<OrderLineModel> Lines);

public sealed class FormBindingTests
{
    private static readonly FormDescriptor<OrderModel> Descriptor =
        new FormDescriptor<OrderModel>()
            .Text(OrderModelFields.Customer)
            .Collection(OrderModelFields.Lines, line => line.Key, line => line
                .Text(OrderLineModelFields.Label)
                .Number(OrderLineModelFields.Quantity)
                .Many(OrderLineModelFields.ReviewerIds));

    private sealed class RecordingValidator : IFormValidator<OrderModel>
    {
        public bool Called { get; private set; }

        public FormErrors Validate(OrderModel model)
        {
            Called = true;
            if (model.Customer.Length < 3)
                return new FormErrors([new FormError([OrderModelFields.Customer.Path], "Customer name is too short.")]);
            return FormErrors.Empty;
        }
    }

    private static OrderModel Parse(FormFieldReader reader) =>
        new(
            reader.Text(OrderModelFields.Customer.Path, required: true),
            reader.Collection(OrderModelFields.Lines.Path, (key, line) =>
                new OrderLineModel(
                    key,
                    line.Text(OrderLineModelFields.Label.Path, required: true),
                    line.Int(OrderLineModelFields.Quantity.Path),
                    line.ManyStrings(OrderLineModelFields.ReviewerIds.Path))));

    [Fact]
    public void GeneratedFieldsAndReversiblePathKeysWorkWithoutReflection()
    {
        Assert.Equal("Customer", OrderModelFields.Customer.Path.Value);
        Assert.Equal("Lines", OrderModelFields.Lines.Path.Value);
        Assert.Equal("Quantity", OrderLineModelFields.Quantity.Path.Value);
        Assert.Equal("ReviewerIds", OrderLineModelFields.ReviewerIds.Path.Value);

        var tricky = "a[0].b%c d";
        var encoded = FieldPath.EncodeKey(tricky);
        Assert.DoesNotContain("[", encoded);
        Assert.DoesNotContain("]", encoded);
        Assert.DoesNotContain(".", encoded);
        Assert.Equal(tricky, FieldPath.DecodeKey(encoded));

        var path = OrderModelFields.Lines.Path.Item(tricky).Child(OrderLineModelFields.Quantity.Path.Value);
        Assert.Equal($"Lines[{encoded}].Quantity", path.Value);
    }

    [Fact]
    public void RoundTripsAddedRemovedAndReorderedKeyedItems()
    {
        var linesPath = OrderModelFields.Lines.Path;
        var k3 = linesPath.Item("k3");
        var k1 = linesPath.Item("k1");
        var submitted = new List<KeyValuePair<string, string>>
        {
            new("Customer", "Ada Lovelace"),
            new(linesPath.OrderFieldName, "k3"),
            new(linesPath.OrderFieldName, "k1"),
            new(k3.Child("Label").Value, "Added line"),
            new(k3.Child("Quantity").Value, "4"),
            new(k3.Child("ReviewerIds").Value, "17"),
            new(k3.Child("ReviewerIds").Value, "42"),
            new(k1.Child("Label").Value, "Original line"),
            new(k1.Child("Quantity").Value, "2"),
            new(k1.Child("ReviewerIds").PresenceMarkerName, "1"),
        };

        var validator = new RecordingValidator();
        var result = FormBinder.Bind(Descriptor, submitted, Parse, validator);

        Assert.True(result.Succeeded);
        Assert.True(validator.Called);
        Assert.Equal(["k3", "k1"], result.Model!.Lines.Select(l => l.Key));
        Assert.Equal("Added line", result.Model.Lines[0].Label);
        Assert.Equal(4, result.Model.Lines[0].Quantity);
        Assert.Equal(["17", "42"], result.Model.Lines[0].ReviewerIds);
        Assert.Empty(result.Model.Lines[1].ReviewerIds);
    }

    [Fact]
    public void PresenceMarkerDistinguishesDeliberateClearFromAbsentField()
    {
        var linesPath = OrderModelFields.Lines.Path;
        var k1 = linesPath.Item("k1");
        var k2 = linesPath.Item("k2");
        var submitted = new List<KeyValuePair<string, string>>
        {
            new("Customer", "Ada"),
            new(linesPath.OrderFieldName, "k1"),
            new(linesPath.OrderFieldName, "k2"),
            new(k1.Child("Label").Value, "Cleared"),
            new(k1.Child("Quantity").Value, "1"),
            new(k1.Child("ReviewerIds").PresenceMarkerName, "1"),
            new(k2.Child("Label").Value, "Omitted"),
            new(k2.Child("Quantity").Value, "1"),
        };

        var attempt = FormBinder.ReadAttempt(Descriptor, submitted, out var errors);
        Assert.True(errors.IsEmpty);
        Assert.True(attempt.TryGetMany(k1.Child("ReviewerIds"), out var cleared));
        Assert.Empty(cleared);
        Assert.False(attempt.TryGetMany(k2.Child("ReviewerIds"), out _));
    }

    [Fact]
    public void PreservesMalformedNumbersAndRejectsDuplicatesBeforeValidation()
    {
        var linesPath = OrderModelFields.Lines.Path;
        var qtyPath = linesPath.Item("k3").Child("Quantity");
        var submitted = new List<KeyValuePair<string, string>>
        {
            new("Customer", "A"),
            new(linesPath.OrderFieldName, "k3"),
            new(linesPath.Item("k3").Child("Label").Value, "Widget"),
            new(qtyPath.Value, "12x"),
        };

        var validator = new RecordingValidator();
        var result = FormBinder.Bind(Descriptor, submitted, Parse, validator);

        Assert.False(result.Succeeded);
        Assert.False(validator.Called);
        Assert.Equal("12x", result.Attempt.DisplayValue(qtyPath, "99"));
        Assert.Single(result.Errors.ForPath(qtyPath));

        var dupScalar = new List<KeyValuePair<string, string>>
        {
            new("Customer", "Ada"),
            new("Customer", "Grace"),
        };
        var scalarResult = FormBinder.Bind(Descriptor, dupScalar, Parse);
        Assert.False(scalarResult.Succeeded);
        Assert.Single(scalarResult.Errors.ForPath(OrderModelFields.Customer.Path));

        var dupKey = new List<KeyValuePair<string, string>>
        {
            new("Customer", "Ada"),
            new(linesPath.OrderFieldName, "k1"),
            new(linesPath.OrderFieldName, "k1"),
        };
        var keyResult = FormBinder.Bind(Descriptor, dupKey, Parse);
        Assert.False(keyResult.Succeeded);
        Assert.Contains(keyResult.Errors.ForPath(linesPath), m => m.Contains("Duplicate"));
    }

    [Fact]
    public void ValidatorRunsOnlyWhenParsingSucceeds()
    {
        var submitted = new List<KeyValuePair<string, string>>
        {
            new("Customer", "Al"),
        };
        var validator = new RecordingValidator();
        var result = FormBinder.Bind(Descriptor, submitted, Parse, validator);

        Assert.False(result.Succeeded);
        Assert.True(validator.Called);
        Assert.Contains("Customer name is too short.", result.Errors.ForPath(OrderModelFields.Customer.Path));
    }

    [Theory]
    [InlineData("Lines[ ].Label")]
    [InlineData("Lines[].Label")]
    public void InvalidInferredKeysReturnACollectionError(string field)
    {
        KeyValuePair<string, string>[] input = [new("Customer", "Ada"), new(field, "Item")];
        var result = FormBinder.Bind(Descriptor, input, Parse);
        Assert.False(result.Succeeded);
        Assert.NotEmpty(result.Errors.ForPath(OrderModelFields.Lines.Path));
    }

    [Fact]
    public void FormFieldAndFormSummaryAssociateSingleAndCrossFieldErrors()
    {
        var linesPath = OrderModelFields.Lines.Path;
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
    public void TheVersionTokenRoundTripsThroughAPost()
    {
        var form = new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["Customer"] = "Ada",
            [FormBinder.VersionFieldName] = "7",
        };
        Assert.Equal("7", FormBinder.ReadVersion(form));
        Assert.Null(FormBinder.ReadVersion(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues> { ["Customer"] = "Ada" }));
    }

    [Fact]
    public void AConflictNoticeShowsTheServerValuesAsAnAlert()
    {
        var conflict = new FormConflict<OrderModel>(new OrderModel("Grace", []), "8");
        var html = KitRendering.Html(Kit.FormConflictNotice(conflict, order => Text($"Customer: {order.Customer}"), key: "conflict"));
        Assert.Contains("role=\"alert\"", html);
        Assert.Contains("data-hw=\"form-conflict\"", html);
        Assert.Contains("Someone else saved this record first", html);
        Assert.Contains("Customer: Grace", html);
    }
}
