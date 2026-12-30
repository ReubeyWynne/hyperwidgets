using System.Globalization;

namespace Demo.Pages;

[Route("GET /forms")]
public sealed partial record FormsPage : Page
{
    public override bool DocumentScroll => false;

    public LineOrderDraft Draft { get; init; } = DefaultDraft;
    public FormAttempt Attempt { get; init; } = FormAttempt.Empty;
    public FormErrors Errors { get; init; } = FormErrors.Empty;
    public string? SavedSummary { get; init; }

    /// <summary>The version of the saved order that this form was rendered from. Saving sends it back.</summary>
    public string? Version { get; init; }

    /// <summary>Set when another save changed the order after this form was rendered.</summary>
    public FormConflict<LineOrderDraft>? Conflict { get; init; }

    public static LineOrderDraft DefaultDraft { get; } = new(
        "Ada Lovelace",
        [
            new LineItemDraft("k1", "Brass gear", 2, ["priority"]),
            new LineItemDraft("k2", "Copper spring", 5, []),
        ]);

    internal static readonly FieldPath CustomerPath = new(nameof(LineOrderDraft.Customer));
    internal static readonly FieldPath LinesPath = new(nameof(LineOrderDraft.Lines));

    public override string Title => "Forms";
    public override int StatusCode => Errors.IsEmpty && Conflict is null ? StatusCodes.Status200OK : StatusCodes.Status422UnprocessableEntity;

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
            SectionTitle("Forms"),
            Details(Text("About these forms"), Text("The line actions are ordinary named submit buttons. This section uses the browser's built-in disclosure behaviour.")),
            ConstrainedBox(maxWidth: 480, child: new OrderFormRegion()),
            ConstrainedBox(maxWidth: 480, child: AttachmentUpload.Panel()),
            ConstrainedBox(maxWidth: 640, child: RenderLinesPanel()),
            ConstrainedBox(maxWidth: 640, child: RenderOtherUserPanel()),
            ConstrainedBox(maxWidth: 640, child: GuestBook.Panel()),
        ]);

    private string DescribePath(FieldPath path)
    {
        if (path == CustomerPath) return "Customer";
        if (path == LinesPath) return "Order lines";
        foreach (var line in Draft.Lines)
        {
            var item = LinesPath.Item(line.Key);
            if (path == item.Child(nameof(LineItemDraft.Label))) return $"Line {line.Key} label";
            if (path == item.Child(nameof(LineItemDraft.Quantity))) return $"Line {line.Key} quantity";
        }
        return path.Value;
    }

    private Widget RenderLinesPanel()
    {
        var lineControls = new List<Widget?>();

        for (var i = 0; i < Draft.Lines.Count; i++)
        {
            var line = Draft.Lines[i];
            var itemPath = LinesPath.Item(line.Key);
            var labelPath = itemPath.Child(nameof(LineItemDraft.Label));
            var qtyPath = itemPath.Child(nameof(LineItemDraft.Quantity));
            var tagsPath = itemPath.Child(nameof(LineItemDraft.Tags));

            lineControls.Add(Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                FormOrderMarker(LinesPath, line.Key),
                FormPresenceMarker(tagsPath),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.End, children: [
                    ConstrainedBox(maxWidth: 240, child: FormField($"Line {line.Key} label", labelPath, Attempt, Errors,
                        modelValue: line.Label)),
                    ConstrainedBox(maxWidth: 120, child: FormField("Quantity", qtyPath, Attempt, Errors,
                        modelValue: line.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        inputMode: "numeric")),
                ]),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    Checkbox(tagsPath.Value, "Priority", isChecked: line.Tags.Contains("priority"), value: "priority"),
                    Checkbox(tagsPath.Value, "Gift", isChecked: line.Tags.Contains("gift"), value: "gift"),
                ]),
                Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                    i > 0 ? SubmitButton("Move up", ButtonVariant.Outline, name: "op", value: $"up:{line.Key}") : null,
                    SubmitButton("Remove", ButtonVariant.Ghost, name: "op", value: $"remove:{line.Key}"),
                ]),
            ]), key: $"line-row-{line.Key}"));
        }

        return Panel("Keyed order lines", PostForm(new SaveOrderLines(), [
            FormVersion(Version ?? OrderStore.Read().Version),
            Conflict is { } conflict
                ? FormConflictNotice(conflict, RenderSavedOrder, key: "lines-conflict")
                : null,
            FormSummary(Errors, labelFor: DescribePath, key: "lines-summary-errors"),
            FormField("Customer", CustomerPath, Attempt, Errors, modelValue: Draft.Customer),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: lineControls, key: LinesPath.ElementId),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                SubmitButton("Add line", ButtonVariant.Outline, name: "op", value: "add"),
                SubmitButton("Save lines", ButtonVariant.Primary, name: "op", value: "save"),
            ]),
            SavedSummary is not null
                ? Text(SavedSummary, key: "lines-summary", style: TextStyle.Muted)
                : null,
        ], key: "lines-form", state: Conflict is null ? FormState.Clean : FormState.Conflict));
    }

    private static Widget RenderSavedOrder(LineOrderDraft order) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            Text($"Customer: {order.Customer}"),
            .. order.Lines.Select(l => Text($"{l.Label} \u00d7 {l.Quantity}")),
        ]);

    private static Widget RenderOtherUserPanel() =>
        Panel("Concurrent edit", PostForm(new SaveAsOtherUser(), [
            Text("Save a change as another user, then save the form above to see a conflict.", style: TextStyle.Muted),
            SubmitButton("Save as another user", ButtonVariant.Outline, name: "op", value: "other"),
        ], key: "other-user-form"));

    public static FormsPage Handle(FormsPage route)
    {
        var current = OrderStore.Read();
        return route with { Draft = current.Draft, Version = current.Version, SavedSummary = current.Summary };
    }

}

/// <summary>A single keyed line item in the plain POST forms demo.</summary>
public sealed record LineItemDraft(string Key, string Label, int Quantity, IReadOnlyList<string> Tags);

/// <summary>An order draft composed of a customer name and keyed line items.</summary>
public sealed record LineOrderDraft(string Customer, IReadOnlyList<LineItemDraft> Lines);

/// <summary>Handles plain POST add, remove, reorder and save operations for keyed order lines.</summary>
[Route("POST /forms/lines")]
public sealed partial record SaveOrderLines
{
    private static int nextKey = 2;

    public static async Task<IResult> Handle(SaveOrderLines route, HttpRequest http)
    {
        if (!http.HasFormContentType)
            return TypedResults.StatusCode(StatusCodes.Status415UnsupportedMediaType);

        var form = await http.ReadFormAsync();
        var op = form["op"].ToString();
        var version = form["__version"].FirstOrDefault();
        var attempt = FormAttempt.Read(form);
        var (draft, errors) = ReadDraft(attempt, OrderStore.Read().Draft);

        var lines = draft.Lines.ToList();
        if (op == "add")
        {
            string key;
            do
            {
                key = $"k{Interlocked.Increment(ref nextKey)}";
            } while (lines.Any(line => line.Key == key));
            lines.Add(new LineItemDraft(key, "", 1, []));
        }
        else if (op.StartsWith("remove:", StringComparison.Ordinal))
        {
            lines.RemoveAll(line => line.Key == op["remove:".Length..]);
        }
        else if (op.StartsWith("up:", StringComparison.Ordinal))
        {
            var index = lines.FindIndex(line => line.Key == op["up:".Length..]);
            if (index > 0)
                (lines[index - 1], lines[index]) = (lines[index], lines[index - 1]);
        }
        else if (op != "save")
        {
            return TypedResults.BadRequest();
        }

        if (op != "save")
            return new FormsPage { Draft = draft with { Lines = lines }, Attempt = attempt, Version = version };

        if (errors.IsEmpty)
            errors = Validate(draft);
        if (!errors.IsEmpty)
            return new FormsPage { Draft = draft, Attempt = attempt, Errors = errors, Version = version };

        var summary = $"Saved {draft.Lines.Count} lines for {draft.Customer}: "
            + string.Join(", ", draft.Lines.Select(l => $"{l.Key}={l.Label}({l.Quantity})"));
        if (!OrderStore.TrySave(version, draft, summary, out var current))
        {
            // Keep the attempt, show the server's values beside it, and carry the server's version so that saving again replaces them on purpose.
            return new FormsPage
            {
                Draft = draft,
                Attempt = attempt,
                Version = current.Version,
                Conflict = new FormConflict<LineOrderDraft>(current.Draft, current.Version),
            };
        }
        return Patch.Redirect("/forms");
    }

    private static (LineOrderDraft Draft, FormErrors Errors) ReadDraft(FormAttempt attempt, LineOrderDraft saved)
    {
        var errors = new List<FormError>();

        string Scalar(FieldPath path, string problem)
        {
            if (attempt.Values.TryGetValue(path, out var values) && values.Count > 1)
                errors.Add(new FormError([path], "Only one value is allowed."));
            var value = attempt.DisplayValue(path, "") ?? "";
            if (string.IsNullOrWhiteSpace(value))
                errors.Add(new FormError([path], problem));
            return value;
        }

        var customer = Scalar(FormsPage.CustomerPath, "This field is required.");
        var lines = new List<LineItemDraft>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var savedTags = saved.Lines.ToDictionary(line => line.Key, line => line.Tags, StringComparer.Ordinal);
        attempt.TryGetOrder(FormsPage.LinesPath, out var keys);
        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(key) || !seen.Add(key))
            {
                errors.Add(new FormError([FormsPage.LinesPath], "Order lines must have distinct, non-empty keys."));
                continue;
            }

            var row = FormsPage.LinesPath.Item(key);
            var label = Scalar(row.Child(nameof(LineItemDraft.Label)), "This field is required.");
            var quantityPath = row.Child(nameof(LineItemDraft.Quantity));
            var quantityText = Scalar(quantityPath, "Enter a whole number.");
            if (!int.TryParse(quantityText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity)
                && !string.IsNullOrWhiteSpace(quantityText))
                errors.Add(new FormError([quantityPath], "Enter a whole number."));

            if (!attempt.TryGetMany(row.Child(nameof(LineItemDraft.Tags)), out var tags))
                tags = savedTags.GetValueOrDefault(key) ?? [];
            lines.Add(new LineItemDraft(key, label, quantity, tags));
        }
        return (new LineOrderDraft(customer, lines), new FormErrors(errors));
    }

    private static FormErrors Validate(LineOrderDraft model)
    {
        var items = new List<FormError>();
        long total = 0;
        var qtyPaths = new List<FieldPath>(model.Lines.Count);
        foreach (var line in model.Lines)
        {
            var qtyPath = FormsPage.LinesPath.Item(line.Key).Child(nameof(LineItemDraft.Quantity));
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

/// <summary>Saves a change as if another user had edited the order, so that a stale form conflicts.</summary>
[Route("POST /forms/other-user")]
public sealed partial record SaveAsOtherUser
{
    public static Patch Handle(SaveAsOtherUser route)
    {
        OrderStore.SaveElsewhere();
        return Patch.Redirect("/forms");
    }
}

/// <summary>The saved order and its version, kept in memory for the demo.</summary>
internal static class OrderStore
{
    private static readonly Lock Gate = new();
    private static LineOrderDraft draft = FormsPage.DefaultDraft;
    private static int version = 1;
    private static string? summary;

    public static (LineOrderDraft Draft, string Version, string? Summary) Read()
    {
        lock (Gate) return (draft, version.ToString(System.Globalization.CultureInfo.InvariantCulture), summary);
    }

    /// <summary>Saves <paramref name="next"/> only when <paramref name="expectedVersion"/> is still current.</summary>
    public static bool TrySave(string? expectedVersion, LineOrderDraft next, string nextSummary,
        out (LineOrderDraft Draft, string Version, string? Summary) current)
    {
        lock (Gate)
        {
            current = (draft, version.ToString(System.Globalization.CultureInfo.InvariantCulture), summary);
            if (expectedVersion != current.Version) return false;
            draft = next;
            summary = nextSummary;
            version++;
            current = (draft, version.ToString(System.Globalization.CultureInfo.InvariantCulture), summary);
            return true;
        }
    }

    public static void SaveElsewhere()
    {
        lock (Gate)
        {
            draft = draft with { Customer = "Grace Hopper" };
            summary = "Saved by another user.";
            version++;
        }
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

    private const string ResultKey = "order-result";

    protected override Widget Placeholder() => Text("Loading the order form...", style: TextStyle.Muted);

    [Load]
    public Widget Load() =>
        Card(Form(spacing: Space.Md, onSubmit: Actions.Place(), children: [
            Field("Name", TextField(Name, required: true, name: "name", autocomplete: "name")),
            Field("Quantity", InputField(Quantity, required: true, min: "1", max: "20", step: "1", name: "quantity"), hint: "From 1 to 20."),
            Field("Delivery date", InputField(Delivery, required: true, name: "delivery")),
            Field("Notes", TextArea(Notes, rows: 3, maxLength: 200, name: "notes")),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: Space.Sm, children: [
                SubmitButton("Place order"),
                Text("Nothing placed yet.", key: ResultKey, style: TextStyle.Muted),
            ]),
        ]).Signals($"{{orderName: '', orderQuantity: 1, orderDelivery: '{DateOnly.FromDateTime(DateTime.Today.AddDays(7)):yyyy-MM-dd}', orderNotes: ''}}", ifMissing: true));

    [Command("POST /")]
    public Patch Place(Signals signals)
    {
        var name = signals.Get(Name)?.Trim();
        var quantity = signals.Get(Quantity);
        var delivery = signals.Get(Delivery);
        if (string.IsNullOrEmpty(name) || quantity is < 1 or > 20)
            return Patch.Widgets(Text("The order needs a name and a quantity from 1 to 20.", key: ResultKey, style: TextStyle.Muted));

        return Patch.Widgets(Text($"Placed {quantity} for {name}, due {delivery:d MMMM yyyy}.", key: ResultKey));
    }
}
