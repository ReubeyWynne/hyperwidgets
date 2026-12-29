namespace Demo.Pages;

public sealed partial record VirtualPage(bool Measured = false) : Page
{
    public override bool DocumentScroll => false;

    private const int Total = 100_000;

    public override string Title => "Virtual column";

    private static VirtualColumn<int> List(bool measured) =>
        measured
            ? new("vwin", Message, 80, new Range(Mode: "messages")) { VariableHeight = true }
            : new("vwin", LazyPage.NumberRow, LazyPage.RowHeight, new Range());

    private static Widget Message(int n) =>
        Column(spacing: 4, crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Text($"Message {n + 1:N0}"),
            Text((n % 3) switch
            {
                0 => "I’ll bring the maps.",
                1 => "The path by the river is closed this weekend. Shall we meet by the station instead?",
                _ => "The train gets in at ten. We can pick up lunch at the market, take the long route through the woods and still reach the lake before the last boat leaves.",
            }),
            SizedBox(height: 8),
        ]);

    private static IReadOnlyList<int> Read(int offset, int count) => [.. Enumerable.Range(offset, count)];

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Virtual column"),
            Link(new Show(Measured ? "fixed" : "messages"),
                Text(Measured ? "Show fixed-height rows" : "Show messages with variable heights"),
                navigation: LinkNavigation.Document),
            Measured ? Text("Messages wrap to fit the available width.") :
                Text("Stars: 0", key: "star-count").Attr("data-text", "'Stars: ' + $_stars"),
            Text("Scroll through 100,000 rows. Drag the scrollbar to jump to a distant row."),
            SizedBox(height: 520, child: Scroll(List(Measured).First(Total, Read), key: "vscroll")),
        ]).Signals("{_stars: 0}", ifMissing: true);

    [Route("GET /virtual")]
    public sealed partial record Show(string Mode = "fixed")
    {
        public static VirtualPage Handle(Show route) => new(route.Mode == "messages");
    }

    [Route("GET /virtual/range")]
    public sealed partial record Range(int First = 0, int Count = 40, int Request = 0, string Mode = "fixed")
    {
        public static Patch Handle(Range route) =>
            List(route.Mode == "messages").Next(route.First, route.Count, route.Request, Total, Read);
    }
}
