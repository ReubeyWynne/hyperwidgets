using Microsoft.AspNetCore.Antiforgery;
using FromForm = Microsoft.AspNetCore.Mvc.FromFormAttribute;
using Hyper;
using Hyper.Generated;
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
var optional = Environment.GetEnvironmentVariable("SMOKE_OPTIONAL") != "0";
if (optional)
    builder.Services.AddHyper(options => options
        .UseHyperUI(Drafting.Theme.Include(CountCard.AppStyles).UseRuledCards())
        .AddThemeValues(CountCard.Vault)
        .AddModule(typeof(Smoke.Plugin), "plugin.js"));
else
    builder.Services.AddHyper();

builder.Services.AddAntiforgery();
var app = builder.Build();
app.UseAntiforgery();
app.MapGet("/form-token", (HttpContext context, IAntiforgery antiforgery) =>
    antiforgery.GetAndStoreTokens(context).RequestToken!);
app.MapHyperAssets();
if (optional) app.MapGet("/", () => new HomePage(3));
else app.MapGet("/", () => new OrdinaryPage());
app.MapGet("/no-script", () => new PlainPage());
app.MapRoutes();
app.Run();

// A page and a compiled component: the generator package must produce the template, and the route tool must run.
public sealed partial record HomePage(int Count) : Page
{
    public override string Title => "Smoke";

    protected override Widget Scaffold() => Column(spacing: 8, children: [Headline("Smoke test"), new CountCard(Count)]);
}

public sealed partial record CountCard(int Count) : Component
{
    internal static StyleContract AppStyles { get; } = StyleContract.Adjacent("smoke.app",
        new ThemeData(), typeof(CountCard), [KitStyles.Contract]);

    internal static ThemeValues Vault { get; } = ThemeValues.Named("smoke-vault")
        .With(Colors.Surface, "#eeeeee", "#222222");

    protected override Widget Build() => ThemeScope(Vault, Card(Text($"Count is {Count}")));
}

[FormModel]
public sealed record Receipt(IReadOnlyList<ReceiptLine> Lines);

[FormModel]
public sealed record ReceiptLine(string Key, int Quantity);

// This endpoint is mapped only by the generated route registration.
[Route("GET /typed/{Id}")]
public sealed partial record TypedRoute(int Id)
{
    public static Page Handle(TypedRoute route) => new TypedPage(route.Id);
}

public sealed record TypedPage(int Id) : Page
{
    public override string Title => "Typed route";
    protected override Widget Scaffold() => Text($"Typed value: {Id}");
}

public sealed record PlainPage : Page
{
    public override string Title => "Plain";
    public override PageScripts Scripts => PageScripts.None;
    protected override Widget Scaffold() => Text("Plain page");
}

public sealed record OrdinaryPage : Page
{
    public override string Title => "Ordinary";
    protected override Widget Scaffold() => Text("Ordinary page");
}

[Route("POST /form-scalar")]
public sealed partial record FormScalar
{
    public static string Handle(FormScalar route, [FromForm] int quantity, [FromForm] string? note) =>
        $"{quantity}:{(note is null ? "<absent>" : note)}";
}

#if FORM_COMPLEX_PROBE
[Route("POST /form-complex")]
public sealed partial record FormComplex
{
    public static string Handle(FormComplex route, [FromForm] FormInput input) =>
        $"{input.Customer}:{input.Lines[0].Quantity}";
}

[Route("POST /form-collection")]
public sealed partial record FormCollectionProbe
{
    public static string Handle(FormCollectionProbe route, [FromForm] List<FormLine> lines) =>
        string.Join(",", lines.Select(line => line.Quantity));
}

public sealed class FormInput
{
    public string Customer { get; set; } = "";
    public List<FormLine> Lines { get; set; } = [];
}

public sealed class FormLine
{
    public int Quantity { get; set; }
}
#endif
