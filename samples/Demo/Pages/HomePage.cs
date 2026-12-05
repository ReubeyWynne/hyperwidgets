namespace Demo.Pages;

public sealed partial record HomePage(int Count) : Page
{
    public override string Title => "Home";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 24, children: [
            SectionTitle("Home"),
            Text("The counter lives on the server. Each click posts to an endpoint, " +
                 "which re-renders this page and sends back only the element with the key \"counter\".",
                 style: TextStyle.Muted),
            new CounterCard(Count),
            new BadgeDemo(),
        ]);
}

/// <summary>A keyed partial. Endpoints patch it by sending <c>Patch.PageElements(page, "counter")</c>.</summary>
public sealed partial record CounterCard(int Count) : Component
{
    public override string? Key => "counter";

    protected override Widget Build(BuildContext context) =>
        Card(Row(mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
            Button("−", onPressed: Post("/counter/dec"), variant: ButtonVariant.Outline),
            SizedBox(width: 56, child: Center(Mono($"{Count}", style: TextStyle.Title))),
            Button("+", onPressed: Post("/counter/inc")),
        ]));
}

/// <summary>Stack and Positioned: a badge that overlaps the corner of a tile. The badge text contrasts with its colour in the browser.</summary>
public sealed partial record BadgeDemo : Component
{
    protected override Widget Build(BuildContext context) =>
        Stack(children: [
            Container(
                width: 180, height: 96, color: Colors.AccentSoft, radius: Radius.Lg,
                border: new BorderSide(Colors.Accent),
                child: Center(Label("Inbox"))),
            Positioned(top: -8, right: -8, child:
                Container(
                    padding: EdgeInsets.Symmetric(horizontal: 8, vertical: 2),
                    color: Colors.Danger, radius: Radius.Full,
                    child: Text("3", style: new TextStyle(Weight: FontWeight.Bold, Color: Color.ContrastWith(Colors.Danger))))),
        ]);
}
