namespace Demo.Pages;

[Route("GET /forms")]
public sealed partial record FormsPage : Page
{
    public override string Title => "Forms";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Forms"),
            ConstrainedBox(maxWidth: 480, child: new OrderFormRegion()),
        ]);

    public static FormsPage Handle(FormsPage route) => route;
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
