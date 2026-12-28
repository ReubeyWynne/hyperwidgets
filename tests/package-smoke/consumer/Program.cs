using Hyper;
using Hyper.UI;
using static Hyper.Widgets;
using static Hyper.UI.Kit;

var descriptor = new FormDescriptor<Receipt>()
    .Collection(ReceiptFields.Lines, line => line.Key, line => line.Number(ReceiptLineFields.Quantity));
var lines = ReceiptFields.Lines.Path;
KeyValuePair<string, string>[] submitted =
[
    new(lines.OrderFieldName, FieldPath.EncodeKey("added.2")),
    new(lines.OrderFieldName, "first"),
    new(lines.Item("first").Child("Quantity").Value, "1"),
    new(lines.Item("removed").Child("Quantity").Value, "99"),
    new(lines.Item("added.2").Child("Quantity").Value, "2"),
];
var bound = FormBinder.Bind(descriptor, submitted, reader =>
    new Receipt(reader.Collection(lines, (key, row) => new ReceiptLine(key, row.Int(ReceiptLineFields.Quantity.Path)))));
if (!bound.Succeeded || bound.Model?.Lines is not [ReceiptLine("added.2", 2), ReceiptLine("first", 1)])
    throw new InvalidOperationException("The native form binder changed the submitted row order or values.");

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHyper(options => options.UseHyperUI(Drafting.Theme).AddModule(typeof(Smoke.Plugin), "plugin.js"));

var app = builder.Build();
app.MapHyperAssets();
app.MapGet("/", () => new HomePage(3));
app.Run();

// A page and a compiled component: the generator package must produce the template, and the route tool must run.
public sealed partial record HomePage(int Count) : Page
{
    public override string Title => "Smoke";

    protected override Widget Scaffold() => Column(spacing: 8, children: [Headline("Smoke test"), new CountCard(Count)]);
}

public sealed partial record CountCard(int Count) : Component
{
    protected override Widget Build() => Card(Text($"Count is {Count}"));
}

[FormModel]
public sealed record Receipt(IReadOnlyList<ReceiptLine> Lines);

[FormModel]
public sealed record ReceiptLine(string Key, int Quantity);
