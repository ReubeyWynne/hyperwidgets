using System.Globalization;

namespace Demo.Pages;

/// <summary>
/// A lazy column over a generated source of 100,000 numbers, with filters, for <c>tests/browser/lazy.mjs</c>. The source
/// counts every item that it produces, so a test can check that a page never reads the whole source. The page
/// route's <c>Delay</c> slows each load, and <see cref="LazyLab.Failures"/> makes the next loads fail.
/// </summary>
public sealed partial record LazyPage(string Query = "", int Delay = 0) : Page
{
    public const int BatchSize = 20;

    public override string Title => "Lazy column";

    /// <summary>One row of the lazy and virtual lists, with a control so that tests can check keyboard focus.</summary>
    internal static Widget NumberRow(int n) =>
        Container(key: $"number-{n}", height: RowHeight, child: Row(crossAxisAlignment: CrossAxisAlignment.Center, spacing: 12, children: [
            Mono($"{n:N0}"), Expanded(Text(n % 2 == 0 ? "even" : "odd")),
            Button("Star", Js("$_stars++"), variant: ButtonVariant.Ghost, key: $"star-{n}"),
        ]));

    public const int RowHeight = 48;

    private static LazyColumn<int> Define(string query, int delay) =>
        new("numbers", NumberRow, cursor => new More(cursor, query, delay))
        {
            Empty = Text("No numbers match this filter.", key: "numbers-empty"),
        };

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Lazy column"),
            Row(spacing: 8, children: [
                Filter("all", "All"), Filter("even", "Even"), Filter("few", "Five"), Filter("exact", "Exactly one batch"), Filter("sixty", "Sixty"), Filter("none", "None"),
            ]),
            Text($"Filter: {(Query == "" ? "all" : Query)}", key: "lazy-query"),
            Define(Query, Delay).First(Batch(Query, 0), Query),
        ]).Signals("{_stars: 0}", ifMissing: true);

    private Widget Filter(string query, string label) =>
        Button(label, () => Send(new FilterRoute(query, Delay)), ButtonVariant.Outline, key: $"filter-{query}");

    /// <summary>The batch of a query at an offset. It reads only as far as the batch and one item more.</summary>
    internal static LazyBatch<int> Batch(string query, int offset) => LazyBatch.Offset(LazyLab.Source(query), offset, BatchSize);

    [Route("GET /lazy")]
    public sealed partial record Show(string? Query = null, int Delay = 0)
    {
        public static LazyPage Handle(Show route) => new(route.Query ?? "", route.Delay);
    }

    /// <summary>The next batch of a query. It is a GET request, so the browser can send it again safely.</summary>
    [Route("GET /lazy/more")]
    public sealed partial record More(string? Cursor = null, string? Query = null, int Delay = 0)
    {
        public static async Task<Patch> Handle(More route)
        {
            var cursor = route.Cursor ?? "0";
            var query = route.Query ?? "";
            LazyLab.Requests.Add(cursor);
            if (route.Delay > 0) await Task.Delay(route.Delay);
            if (LazyLab.TakeFailure()) throw new InvalidOperationException("The lazy lab was told to fail.");
            var offset = int.Parse(cursor, CultureInfo.InvariantCulture);
            return Define(query, route.Delay).Next(cursor, Batch(query, offset), query);
        }
    }

    /// <summary>Shows the first batch of another query in place of the list.</summary>
    [Route("POST /lazy/filter")]
    public sealed partial record FilterRoute(string? Query = null, int Delay = 0)
    {
        public static Patch Handle(FilterRoute route)
        {
            var query = route.Query ?? "";
            return Patch.Widgets(
                Define(query, route.Delay).First(Batch(query, 0), query),
                Text($"Filter: {query}", key: "lazy-query"));
        }
    }
}

/// <summary>The numbers behind the lazy column, and the switches that the browser test uses.</summary>
public static class LazyLab
{
    public const int Total = 100_000;

    private static long produced;
    private static int failures;

    public static long Produced => Interlocked.Read(ref produced);

    public static System.Collections.Concurrent.ConcurrentBag<string> Requests { get; } = [];

    public static void Reset(int fail)
    {
        Interlocked.Exchange(ref produced, 0);
        Interlocked.Exchange(ref failures, fail);
        Requests.Clear();
    }

    public static bool TakeFailure()
    {
        while (true)
        {
            var current = Volatile.Read(ref failures);
            if (current <= 0) return false;
            if (Interlocked.CompareExchange(ref failures, current - 1, current) == current) return true;
        }
    }

    /// <summary>A source that counts every item that it produces, like a query that is read as far as it is used.</summary>
    public static IEnumerable<int> Source(string query)
    {
        var all = Numbers();
        return query switch
        {
            "even" => all.Where(n => n % 2 == 0),
            "few" => all.Take(5),
            "exact" => all.Take(LazyPage.BatchSize),
            "sixty" => all.Take(60),
            "none" => all.Take(0),
            _ => all,
        };
    }

    private static IEnumerable<int> Numbers()
    {
        for (var n = 0; n < Total; n++)
        {
            Interlocked.Increment(ref produced);
            yield return n;
        }
    }
}
