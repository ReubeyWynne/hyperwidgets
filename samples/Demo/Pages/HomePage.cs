namespace Demo.Pages;

public sealed partial record HomePage(int Count) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Home";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 24, children: [
            SectionTitle("Counter"),
            new CounterCard(Count),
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
    public override Key? Key => "counter";

    protected override Widget Build() =>
        Card(Row(mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
            Button("−", onPressed: Call(new HomePage.Decrement()), variant: ButtonVariant.Outline).Attr("aria-label", "Decrease count"),
            SizedBox(width: 56, child: Center(Mono($"{Count}", style: TextStyle.Title))),
            Button("+", onPressed: Call(new HomePage.Increment())).Attr("aria-label", "Increase count"),
        ]));
}
