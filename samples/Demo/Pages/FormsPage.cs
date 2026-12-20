namespace Demo.Pages;

[Route("GET /forms")]
public sealed partial record FormsPage : Page
{
    public LineOrderDraft Draft { get; init; } = DefaultDraft;
    public FormAttempt Attempt { get; init; } = FormAttempt.Empty;
    public FormErrors Errors { get; init; } = FormErrors.Empty;
    public string? SavedSummary { get; init; }

    public static LineOrderDraft DefaultDraft { get; } = new(
        "Ada Lovelace",
        [
            new LineItemDraft("k1", "Brass gear", 2, ["priority"]),
            new LineItemDraft("k2", "Copper spring", 5, []),
        ]);

    public static readonly FormDescriptor<LineOrderDraft> DraftDescriptor =
        new FormDescriptor<LineOrderDraft>()
            .Text(LineOrderDraftFields.Customer)
            .Collection(LineOrderDraftFields.Lines, item => item.Key, item => item
                .Text(LineItemDraftFields.Label)
                .Number(LineItemDraftFields.Quantity)
                .Many(LineItemDraftFields.Tags));

    public override string Title => "Forms";
    public override int StatusCode => Errors.IsEmpty ? StatusCodes.Status200OK : StatusCodes.Status422UnprocessableEntity;

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            SectionTitle("Forms"),
            ConstrainedBox(maxWidth: 480, child: new OrderFormRegion()),
            ConstrainedBox(maxWidth: 640, child: RenderLinesPanel()),
        ]);

    private static string DescribePath(FieldPath path)
    {
        if (path.Value == LineOrderDraftFields.Customer.Path.Value)
            return "Customer";
        if (path.Value.StartsWith("Lines[", StringComparison.Ordinal))
        {
            var close = path.Value.IndexOf(']');
            if (close > 6)
            {
                var key = FieldPath.DecodeKey(path.Value[6..close]);
                if (path.Value.EndsWith(".Label", StringComparison.Ordinal)) return $"Line {key} label";
                if (path.Value.EndsWith(".Quantity", StringComparison.Ordinal)) return $"Line {key} quantity";
            }
        }
        return path.Value;
    }

    private Widget RenderLinesPanel()
    {
        var linesPath = LineOrderDraftFields.Lines.Path;
        var customerPath = LineOrderDraftFields.Customer.Path;
        var lineControls = new List<Widget?>();

        for (var i = 0; i < Draft.Lines.Count; i++)
        {
            var line = Draft.Lines[i];
            var itemPath = linesPath.Item(line.Key);
            var labelPath = itemPath.Child(LineItemDraftFields.Label.Path.Value);
            var qtyPath = itemPath.Child(LineItemDraftFields.Quantity.Path.Value);
            var tagsPath = itemPath.Child(LineItemDraftFields.Tags.Path.Value);

            lineControls.Add(Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                FormOrderMarker(linesPath, line.Key),
                FormPresenceMarker(tagsPath),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.End, children: [
                    ConstrainedBox(maxWidth: 240, child: FormField($"Line {line.Key} label", labelPath, Attempt, Errors,
                        modelValue: line.Label)),
                    ConstrainedBox(maxWidth: 120, child: FormField("Quantity", qtyPath, Attempt, Errors,
                        modelValue: line.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        inputMode: "numeric")),
                ]),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    i > 0 ? new SubmitOpButton("Move up", $"up:{line.Key}", ButtonVariant.Outline) : null,
                    new SubmitOpButton("Remove", $"remove:{line.Key}", ButtonVariant.Ghost),
                ]),
            ]), key: $"line-row-{line.Key}"));
        }

        return Panel("Keyed order lines", PostForm(new SaveOrderLines(), [
            FormSummary(Errors, labelFor: DescribePath, key: "lines-summary-errors"),
            FormField("Customer", customerPath, Attempt, Errors, modelValue: Draft.Customer),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: lineControls),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                new SubmitOpButton("Add line", "add", ButtonVariant.Outline),
                new SubmitOpButton("Save lines", "save", ButtonVariant.Primary),
            ]),
            SavedSummary is not null
                ? Text(SavedSummary, key: "lines-summary", style: TextStyle.Muted)
                : null,
        ], key: "lines-form"));
    }

    public static FormsPage Handle(FormsPage route) => route;

    private sealed record SubmitOpButton(string Label, string Op, ButtonVariant Variant) : Widget
    {
        protected override void RenderCore(RenderContext ctx)
        {
            var variantClass = Variant switch
            {
                ButtonVariant.Primary => "ui-primary",
                ButtonVariant.Accent => "ui-accent",
                ButtonVariant.Outline => "ui-outline",
                ButtonVariant.Danger => "ui-danger",
                _ => "ui-ghost",
            };
            var el = ctx.Element("button", Key, (false, false))
                .Class("ui-btn").Class(variantClass)
                .Attr("data-hw", "button")
                .Attr("type", "submit")
                .Attr("name", "op")
                .Attr("value", Op);
            el.Open();
            RenderChild(Text(Label), ctx.Child(ctx.Layout.SingleChild((false, false))));
            el.Close();
        }
    }
}

/// <summary>A single keyed line item in the plain POST forms demo.</summary>
[FormModel]
public sealed record LineItemDraft(string Key, string Label, int Quantity, IReadOnlyList<string> Tags);

/// <summary>An order draft composed of a customer name and keyed line items.</summary>
[FormModel]
public sealed record LineOrderDraft(string Customer, IReadOnlyList<LineItemDraft> Lines);

/// <summary>Handles plain POST add, remove, reorder and save operations for keyed order lines.</summary>
[Route("POST /forms/lines")]
public sealed partial record SaveOrderLines
{
    private static int nextKey = 2;

    public static async Task<FormsPage> Handle(SaveOrderLines route, HttpRequest http)
    {
        var form = await http.ReadFormAsync();
        var op = form["op"].ToString();

        var bind = FormBinder.Bind(FormsPage.DraftDescriptor, form, reader =>
        {
            var customer = reader.Text(LineOrderDraftFields.Customer.Path, required: true);
            var lines = reader.Collection(LineOrderDraftFields.Lines.Path, (key, lineReader) =>
                new LineItemDraft(
                    key,
                    lineReader.Text(LineItemDraftFields.Label.Path, required: op == "save"),
                    lineReader.Int(LineItemDraftFields.Quantity.Path, required: op == "save"),
                    lineReader.ManyStrings(LineItemDraftFields.Tags.Path)));
            return new LineOrderDraft(customer, lines);
        }, validator: op == "save" ? new LineOrderValidator() : null);

        var currentLines = bind.Model?.Lines.ToList() ?? [];
        if (bind.Model is null)
        {
            bind.Attempt.TryGetOrder(LineOrderDraftFields.Lines.Path, out var rawKeys);
            currentLines = [.. rawKeys.Select(k =>
            {
                var itemPath = LineOrderDraftFields.Lines.Path.Item(k);
                var label = bind.Attempt.DisplayValue(itemPath.Child(LineItemDraftFields.Label.Path.Value), "") ?? "";
                var qtyRaw = bind.Attempt.DisplayValue(itemPath.Child(LineItemDraftFields.Quantity.Path.Value), "1") ?? "1";
                _ = int.TryParse(qtyRaw, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var qty);
                return new LineItemDraft(k, label, qty, []);
            })];
        }

        if (op == "add")
        {
            var addedKey = $"k{Interlocked.Increment(ref nextKey)}";
            currentLines.Add(new LineItemDraft(addedKey, "", 1, []));
            return new FormsPage { Draft = new LineOrderDraft(bind.Attempt.DisplayValue(LineOrderDraftFields.Customer.Path, "") ?? "", currentLines) };
        }

        if (op.StartsWith("remove:", StringComparison.Ordinal))
        {
            var target = op["remove:".Length..];
            currentLines.RemoveAll(l => l.Key == target);
            return new FormsPage { Draft = new LineOrderDraft(bind.Attempt.DisplayValue(LineOrderDraftFields.Customer.Path, "") ?? "", currentLines) };
        }

        if (op.StartsWith("up:", StringComparison.Ordinal))
        {
            var target = op["up:".Length..];
            var idx = currentLines.FindIndex(l => l.Key == target);
            if (idx > 0)
            {
                (currentLines[idx - 1], currentLines[idx]) = (currentLines[idx], currentLines[idx - 1]);
            }
            return new FormsPage { Draft = new LineOrderDraft(bind.Attempt.DisplayValue(LineOrderDraftFields.Customer.Path, "") ?? "", currentLines) };
        }

        if (!bind.Succeeded)
        {
            return new FormsPage
            {
                Draft = new LineOrderDraft(bind.Attempt.DisplayValue(LineOrderDraftFields.Customer.Path, "") ?? "", currentLines),
                Attempt = bind.Attempt,
                Errors = bind.Errors,
            };
        }

        var summary = $"Saved {bind.Model!.Lines.Count} lines for {bind.Model.Customer}: "
            + string.Join(", ", bind.Model.Lines.Select(l => $"{l.Key}={l.Label}({l.Quantity})"));
        return new FormsPage { Draft = bind.Model, SavedSummary = summary };
    }
}

internal sealed class LineOrderValidator : IFormValidator<LineOrderDraft>
{
    public FormErrors Validate(LineOrderDraft model)
    {
        var items = new List<FormError>();
        var total = 0;
        var qtyPaths = new List<FieldPath>(model.Lines.Count);
        foreach (var line in model.Lines)
        {
            var qtyPath = LineOrderDraftFields.Lines.Path.Item(line.Key).Child(LineItemDraftFields.Quantity.Path.Value);
            qtyPaths.Add(qtyPath);
            if (line.Quantity < 1)
                items.Add(new FormError([qtyPath], "Quantity must be at least 1."));
            total += line.Quantity;
        }

        if (total > 20 && qtyPaths.Count > 0)
            items.Add(new FormError(qtyPaths, "Total quantity across lines cannot exceed 20."));

        return items.Count == 0 ? FormErrors.Empty : new FormErrors(items);
    }
}

/// <summary>
/// A form with typed signals. The browser checks <c>required</c>, <c>min</c> and <c>max</c> before the action runs, and
/// the command answers with a patch, as every action does.
/// </summary>
[Region("/regions/order")]
public sealed partial record OrderFormRegion : Region
{
    private static readonly Signal<string> Name = new("orderName");
    private static readonly Signal<int> Quantity = new("orderQuantity");
    private static readonly Signal<DateOnly> Delivery = new("orderDelivery");
    private static readonly Signal<string> Notes = new("orderNotes");
    private static readonly Signal<UploadedFile[]> Attachment = new("orderAttachment");

    private const string ResultKey = "order-result";

    protected override Widget Placeholder() => Text("Loading the order form...", style: TextStyle.Muted);

    [Load]
    public Widget Load() =>
        Card(Form(spacing: Space.Md, onSubmit: Actions.Place(), children: [
            Field("Name", TextField(Name, required: true, name: "name", autocomplete: "name")),
            Field("Quantity", InputField(Quantity, required: true, min: "1", max: "20", step: "1", name: "quantity"), hint: "From 1 to 20."),
            Field("Delivery date", InputField(Delivery, required: true, name: "delivery")),
            Field("Notes", TextArea(Notes, rows: 3, maxLength: 200, name: "notes")),
            Field("Attachment", FileField(Attachment, accept: "image/*,.pdf", name: "attachment"), hint: "An image or a PDF."),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: Space.Sm, children: [
                SubmitButton("Place order"),
                Text("Nothing placed yet.", key: ResultKey, style: TextStyle.Muted),
            ]),
        ]).Signals($"{{orderName: '', orderQuantity: 1, orderDelivery: '{DateOnly.FromDateTime(DateTime.Today.AddDays(7)):yyyy-MM-dd}', orderNotes: '', orderAttachment: []}}", ifMissing: true));

    [Command("POST /")]
    public Patch Place(Signals signals)
    {
        var name = signals.Get(Name)?.Trim();
        var quantity = signals.Get(Quantity);
        var delivery = signals.Get(Delivery);
        var file = signals.Get(Attachment)?.FirstOrDefault();
        if (string.IsNullOrEmpty(name) || quantity is < 1 or > 20)
            return Patch.Widgets(Text("The order needs a name and a quantity from 1 to 20.", key: ResultKey, style: TextStyle.Muted));

        var attachment = file is null ? "" : $", with {file.Name} ({file.ReadBytes().Length} bytes)";
        return Patch.Widgets(Text($"Placed {quantity} for {name}, due {delivery:d MMMM yyyy}{attachment}.", key: ResultKey));
    }
}
