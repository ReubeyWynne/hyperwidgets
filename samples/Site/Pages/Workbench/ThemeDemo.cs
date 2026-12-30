namespace Site.Pages;

/// <summary>The same invoice card in three themes. Each card keeps its own paid state in the browser.</summary>
public sealed record ThemeDemo : Component
{
    // excerpt: theme
    protected override Widget Build() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            new InvoiceCard("Drafting", new Signal<bool>("invoicePaidDrafting")),
            Theme(WarmScoped, new InvoiceCard("Warm", new Signal<bool>("invoicePaidWarm")).Class("site-ruled-cards")),
            Theme(MonoRuledScoped, new InvoiceCard("Blueprint", new Signal<bool>("invoicePaidBlueprint")).Class("site-ruled-cards")),
        ]);
    // end excerpt
}

/// <summary>An invoice with a button that marks it as paid. It uses the tokens of whichever theme surrounds it.</summary>
public sealed partial record InvoiceCard(string ThemeName, Signal<bool> Paid) : Component
{
    protected override Widget Build()
    {
        var paid = Paid;
        return Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
            Label($"Invoice 1042 · {ThemeName}"),
            Text("Studio retainer, January", style: TextStyle.Title),
            Tabular("£2,400.00", style: TextStyle.Headline),
            Text(() => paid.Value ? "Paid on 9 January" : "Due on 14 January", style: TextStyle.Muted),
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                Button("Mark as paid", onPressed: Js(() => paid.Value = true), variant: ButtonVariant.Accent).Show(() => !paid.Value),
                Button("Undo", onPressed: Js(() => paid.Value = false), variant: ButtonVariant.Outline).Show(() => paid.Value),
            ]),
        ])).Signals(paid, false, ifMissing: true);
    }
}
