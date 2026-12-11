using Hyper;
using Hyper.UI;
using static Hyper.Widgets;
using static Hyper.UI.Kit;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHyper(options => options.UseHyperUI(Drafting.Theme));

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
