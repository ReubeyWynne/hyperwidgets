using Microsoft.AspNetCore.Antiforgery;
using FromForm = Microsoft.AspNetCore.Mvc.FromFormAttribute;
using Hyper;
using Hyper.Generated;
using Hyper.UI;
using static Hyper.Widgets;
using static Hyper.UI.Kit;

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
app.MapGet("/terminal", () => new TerminalPage());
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
    protected override Widget Scaffold() => Column(children: [
        Text("Plain page"),
        ChoiceSelect<int>("role", [new(3, "Editor")], selected: new(3, "Editor")),
        SearchChoiceMany<int>("roles", [new Choice<int>(3, "Editor"), new Choice<int>(5, "Reviewer")], selected: [3, 5]),
    ]);
}

public sealed record OrdinaryPage : Page
{
    public override string Title => "Ordinary";
    protected override Widget Scaffold() => Text("Ordinary page");
}

[Route("POST /form-scalar")]
public sealed partial record FormScalar
{
    public static IResult Handle(FormScalar route, [FromForm] int quantity, [FromForm] string? note) =>
        TypedResults.Text($"{quantity}:{(note is null ? "<absent>" : note)}");
}

[Route("POST /form-attempt")]
public sealed partial record FormAttemptRoute
{
    public static IResult Handle(FormAttemptRoute route, [FromForm] IFormCollection form)
    {
        var attempt = FormAttempt.Read(form);
        FieldPath lines = new("Lines");
        attempt.TryGetOrder(lines, out var keys);
        var rows = keys.Select(key =>
        {
            var row = lines.Item(key);
            var quantity = attempt.DisplayValue(row.Child("Quantity"), "<absent>");
            var hasTags = attempt.TryGetMany(row.Child("Tags"), out var tags);
            return $"{key}:{quantity}:{(hasTags ? string.Join(",", tags) : "<absent>")}";
        });
        return TypedResults.Text(string.Join(";", rows));
    }
}

#if FORM_COMPLEX_PROBE
[Route("POST /form-complex")]
public sealed partial record FormComplex
{
    public static IResult Handle(FormComplex route, [FromForm] FormInput input) =>
        TypedResults.Text($"{input.Customer}:{input.Lines[0].Quantity}");
}

[Route("POST /form-collection")]
public sealed partial record FormCollectionProbe
{
    public static IResult Handle(FormCollectionProbe route, [FromForm] List<FormLine> lines) =>
        TypedResults.Text(string.Join(",", lines.Select(line => line.Quantity)));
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
