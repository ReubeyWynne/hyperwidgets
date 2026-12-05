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
            Link(new Portfolio.Show(), Text("Fieldwork Studio portfolio"), navigation: LinkNavigation.Document),
        ]);

    /// <summary>The home page, with the counter's current value.</summary>
    [Route("GET /")]
    public sealed partial record Show
    {
        public static HomePage Handle(Show route, CounterStore counter) => new(counter.Value);
    }

    /// <summary>Adds one to the counter and sends back only the counter card.</summary>
    [Route("POST /counter/inc")]
    public sealed partial record Increment
    {
        public static Patch Handle(Increment route, CounterStore counter) =>
            Patch.PageElements(new HomePage(counter.Add(1)), "counter");
    }

    /// <summary>Subtracts one from the counter and sends back only the counter card.</summary>
    [Route("POST /counter/dec")]
    public sealed partial record Decrement
    {
        public static Patch Handle(Decrement route, CounterStore counter) =>
            Patch.PageElements(new HomePage(counter.Add(-1)), "counter");
    }
}

/// <summary>A keyed partial. Endpoints patch it by sending <c>Patch.PageElements(page, "counter")</c>.</summary>
public sealed partial record CounterCard(int Count) : Component
{
    public override string? Key => "counter";

    protected override Widget Build(BuildContext context) =>
        Card(Row(mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
            Button("−", onPressed: Send(new HomePage.Decrement()), variant: ButtonVariant.Outline),
            SizedBox(width: 56, child: Center(Mono($"{Count}", style: TextStyle.Title))),
            Button("+", onPressed: Send(new HomePage.Increment())),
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
