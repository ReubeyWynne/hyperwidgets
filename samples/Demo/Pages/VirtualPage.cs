namespace Demo.Pages;

/// <summary>
/// A <see cref="VirtualColumn{T}"/> of 10,000 rows, for <c>tests/browser/virtual.mjs</c> and the benchmark. The route's
/// <c>Delay</c> slows each response, and <see cref="VirtualLab"/> counts the rows that the server sends.
/// </summary>
public sealed partial record VirtualPage(int Delay = 0) : Page
{
    public const int Total = 10_000;
    public const int ViewportHeight = 520;

    public override string Title => "Virtual column";

    private static VirtualColumn<int> List(int delay) =>
        new("vwin", LazyPage.NumberRow, LazyPage.RowHeight, new Range(Delay: delay));

    private static IReadOnlyList<int> Read(int offset, int count)
    {
        VirtualLab.Sent(count);
        return [.. Enumerable.Range(offset, count)];
    }

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Virtual column"),
            SizedBox(height: ViewportHeight, child: Scroll(List(Delay).First(Total, Read), key: "vscroll")),
        ]).Signals("{_stars: 0}", ifMissing: true);

    [Route("GET /virtual")]
    public sealed partial record Show(int Delay = 0)
    {
        public static VirtualPage Handle(Show route) => new(route.Delay);
    }

    /// <summary>The rows that the list asks for. The route carries the four range properties that the list adds to the URL.</summary>
    [Route("GET /virtual/range")]
    public sealed partial record Range(int First = 0, int Count = 40, int From = 0, int Have = 0, int Delay = 0)
    {
        public static async Task<Patch> Handle(Range route)
        {
            VirtualLab.Requests.Add(route.First);
            if (route.Delay > 0) await Task.Delay(route.Delay);
            return List(route.Delay).Next(route.First, route.Count, route.From, route.Have, Total, Read);
        }
    }
}

/// <summary>Counts what the virtual list asks for, for the measurements.</summary>
public static class VirtualLab
{
    private static long rowsSent;

    public static System.Collections.Concurrent.ConcurrentBag<int> Requests { get; } = [];

    public static long RowsSent => Interlocked.Read(ref rowsSent);

    public static void Sent(int rows) => Interlocked.Add(ref rowsSent, rows);

    public static void Reset()
    {
        Interlocked.Exchange(ref rowsSent, 0);
        Requests.Clear();
    }
}
