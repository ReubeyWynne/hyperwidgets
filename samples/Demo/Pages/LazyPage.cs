using System.Globalization;

namespace Demo.Pages;

public sealed partial record LazyPage(string Query = "") : Page
{
    public override bool DocumentScroll => false;

    public const int BatchSize = 20;

    public override string Title => "Lazy column";

    /// <summary>One row of the lazy and virtual lists, with a control so that tests can check keyboard focus.</summary>
    internal static Widget NumberRow(int n) =>
        Container(key: $"number-{n}", height: RowHeight, child: Row(crossAxisAlignment: CrossAxisAlignment.Center, spacing: 12, children: [
            Mono($"{n:N0}"), Expanded(Text(n % 2 == 0 ? "even" : "odd")),
            Button("Star", Js("$_stars++"), variant: ButtonVariant.Ghost, key: $"star-{n}"),
        ]));

    public const int RowHeight = 48;

    private static LazyColumn<int> Define(string query) =>
        new("numbers", NumberRow, cursor => new More(cursor, query))
        {
            Empty = Text("No numbers match this filter.", key: "numbers-empty"),
        };

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Lazy column"),
            Text("Stars: 0", key: "star-count").Attr("data-text", "'Stars: ' + $_stars"),
            Row(spacing: 8, children: [
                Filter("all", "All"), Filter("even", "Even"), Filter("few", "Five"), Filter("exact", "Exactly one batch"), Filter("sixty", "Sixty"), Filter("none", "None"),
            ]),
            Text($"Filter: {(Query == "" ? "all" : Query)}", key: "lazy-query"),
            Define(Query).First(Batch(Query, 0), Query),
        ]).Signals("{_stars: 0}", ifMissing: true);

    private Widget Filter(string query, string label) =>
        Button(label, () => Call(new FilterRoute(query)), ButtonVariant.Outline, key: $"filter-{query}");

    /// <summary>The batch of a query at an offset. It reads only as far as the batch and one item more.</summary>
    private static LazyBatch<int> Batch(string query, int offset)
    {
        var count = query switch { "few" => 5, "exact" => BatchSize, "sixty" => 60, "none" => 0, "even" => 50_000, _ => 100_000 };
        var length = Math.Clamp(count - offset, 0, BatchSize);
        var items = Enumerable.Range(offset, length).Select(i => query == "even" ? 2 * i : i).ToArray();
        return new(items, offset + length < count ? (offset + length).ToString(CultureInfo.InvariantCulture) : null);
    }

    [Route("GET /lazy")]
    public sealed partial record Show(string? Query = null)
    {
        public static LazyPage Handle(Show route) => new(route.Query ?? "");
    }

    /// <summary>The next batch of a query. It is a GET request, so the browser can send it again safely.</summary>
    [Route("GET /lazy/more")]
    public sealed partial record More(string? Cursor = null, string? Query = null)
    {
        public static Patch Handle(More route)
        {
            var cursor = route.Cursor ?? "0";
            var query = route.Query ?? "";
            if (!int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out var offset) || offset > 100_000)
                return Patch.None;
            return Define(query).Next(cursor, Batch(query, offset), query);
        }
    }

    /// <summary>Shows the first batch of another query in place of the list.</summary>
    [Route("POST /lazy/filter")]
    public sealed partial record FilterRoute(string? Query = null)
    {
        public static Patch Handle(FilterRoute route)
        {
            var query = route.Query ?? "";
            return Patch.Widgets(
                Define(query).First(Batch(query, 0), query),
                Text($"Filter: {query}", key: "lazy-query"));
        }
    }
}
