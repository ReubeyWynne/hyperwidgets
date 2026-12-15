namespace Demo.Pages;

/// <summary>
/// The #95 experiment: a list of 10,000 fixed-height rows that keeps only the rows near the viewport mounted. The plugin
/// in <c>wwwroot/virtual.js</c> keeps the scroll geometry in the browser and asks for a range when the mounted rows stop
/// covering the view. The server answers with one keyed element that holds the rows and two spacers, so Datastar
/// morphs rows that stay, and a focused row that stays keeps its focus. This is a prototype for measurement, not a kit widget.
/// </summary>
public sealed partial record VirtualPage(int Delay = 0) : Page
{
    public const int Total = 10_000;
    public const int Overscan = 20;
    public const int InitialCount = 50;
    public const int ViewportHeight = 520;

    public override string Title => "Virtual column";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            SectionTitle("Virtual column"),
            SizedBox(height: ViewportHeight, child: Scroll(Window(0, InitialCount), key: "vscroll")),
        ]).Signals("{_stars: 0}", ifMissing: true);

    private static Widget Window(int first, int count) =>
        Column(key: "vwin", crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Container(key: "vwin-top", height: first * LazyPage.RowHeight),
            .. Enumerable.Range(first, count).Select(LazyPage.NumberRow),
            Container(key: "vwin-bottom", height: (Total - first - count) * LazyPage.RowHeight),
        ])
        .Attr("data-vfirst", first.ToString(System.Globalization.CultureInfo.InvariantCulture))
        .Attr("data-vcount", count.ToString(System.Globalization.CultureInfo.InvariantCulture))
        .VirtualWindow(LazyPage.RowHeight, Overscan, Total)
        .On("hw-range", Js("@get('/virtual/range?' + evt.detail.query)"));

    [Route("GET /virtual")]
    public sealed partial record Show(int Delay = 0)
    {
        public static VirtualPage Handle(Show route) => new(route.Delay);
    }

    /// <summary>The rows of one range. A newer request from the same element cancels the browser's read of an older one.</summary>
    [Route("GET /virtual/range")]
    public sealed partial record Range(int First = 0, int Count = InitialCount, int Delay = 0)
    {
        public static async Task<Patch> Handle(Range route)
        {
            VirtualLab.Requests.Add(route.First);
            if (route.Delay > 0) await Task.Delay(route.Delay);
            var count = Math.Clamp(route.Count, 1, 200);
            var first = Math.Clamp(route.First, 0, Total - count);
            return Patch.Widgets(Window(first, count));
        }
    }
}

/// <summary>The plugin of the virtual list. The generator writes the body and adds <c>data-virtual-window</c> with these arguments.</summary>
public static partial class VirtualPlugins
{
    [DatastarAttribute("virtual-window")]
    public static partial Widget VirtualWindow(this Widget child, int rowHeight, int overscan, int total);
}

/// <summary>Counts the range requests that the virtual list makes, for the measurements.</summary>
public static class VirtualLab
{
    public static System.Collections.Concurrent.ConcurrentBag<int> Requests { get; } = [];
}
