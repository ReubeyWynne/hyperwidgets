namespace Demo.Pages;

public sealed partial record VirtualPage : Page
{
    private const int Total = 100_000;

    public override string Title => "Virtual column";

    private static VirtualColumn<int> List() =>
        new("vwin", LazyPage.NumberRow, LazyPage.RowHeight, new Range());

    private static IReadOnlyList<int> Read(int offset, int count) => [.. Enumerable.Range(offset, count)];

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Virtual column"),
            Text("Stars: 0", key: "star-count").Attr("data-text", "'Stars: ' + $_stars"),
            Text("Scroll through 100,000 rows. Drag the scrollbar to jump to a distant row."),
            SizedBox(height: 520, child: Scroll(List().First(Total, Read), key: "vscroll")),
        ]).Signals("{_stars: 0}", ifMissing: true);

    [Route("GET /virtual")]
    public sealed partial record Show
    {
        public static VirtualPage Handle(Show route) => new();
    }

    [Route("GET /virtual/range")]
    public sealed partial record Range(int First = 0, int Count = 40, int Request = 0)
    {
        public static Patch Handle(Range route) =>
            List().Next(route.First, route.Count, route.Request, Total, Read);
    }
}
