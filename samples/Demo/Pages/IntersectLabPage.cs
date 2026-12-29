namespace Demo.Pages;

/// <summary>
/// A tall page of intersection targets inside the scrolling AppShell body, for the browser test in
/// <c>tests/browser/intersect.mjs</c>. Each target counts its own runs in a signal that the page shows, so that the
/// test can read the counts. The last target loads a row and replaces itself with a new keyed target.
/// </summary>
public sealed partial record IntersectLabPage : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Intersect lab";

    protected override Widget Scaffold() =>
        Column(key: "lab", crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 0, children: [
            SectionTitle("Intersect lab"),
            Text("0", key: "enter-count").Attr("data-text", "$_enter"),
            Text("0", key: "once-count").Attr("data-text", "$_once"),
            Text("0", key: "half-count").Attr("data-text", "$_half"),
            Text("0", key: "full-count").Attr("data-text", "$_full"),
            Text("0", key: "exit-count").Attr("data-text", "$_exit"),
            Text("0", key: "next-count").Attr("data-text", "$_next"),
            Gap(1200),
            Target("enter-target", 60, Js("$_enter++")),
            Gap(800),
            Target("once-target", 60, Js("$_once++"), once: true),
            Gap(800),
            Target("half-target", 300, Js("$_half++"), thresholdPercent: 50),
            Gap(800),
            Target("full-target", 300, Js("$_full++"), thresholdPercent: 100),
            Gap(800),
            Target("exit-target", 60, Js("$_exit++"), IntersectEdge.Exit),
            Gap(1200),
            Column(key: "rows", crossAxisAlignment: CrossAxisAlignment.Stretch, children: [new LabSentinel(0)]),
            Gap(1200),
        ]).Signals("{_enter: 0, _once: 0, _half: 0, _full: 0, _exit: 0, _next: 0}", ifMissing: true);

    private static Widget Gap(double height) => SizedBox(height: height);

    private static Widget Target(string key, double height, Expr action, IntersectEdge edge = IntersectEdge.Enter,
        int thresholdPercent = 0, bool once = false) =>
        Container(key: key, height: height, color: Colors.AccentSoft, child: Text(key))
            .OnIntersect(action, edge, thresholdPercent, once);

    /// <summary>Loads the row after a sentinel, and replaces the sentinel with a new one under a new key.</summary>
    [Route("POST /intersect-lab/next/{After}")]
    public sealed partial record Next(int After)
    {
        public static Patch Handle(Next route) =>
            Patch.After(LabSentinel.KeyFor(route.After),
                Container(key: $"lab-row-{route.After}", height: 80, color: Colors.Border, child: Text($"Row {route.After}")),
                new LabSentinel(route.After + 1))
            + Patch.Remove(LabSentinel.KeyFor(route.After));
    }

    [Route("GET /intersect-lab")]
    public sealed partial record Show
    {
        public static IntersectLabPage Handle(Show route) => new();
    }
}

/// <summary>A target that asks for the next row when it scrolls into view.</summary>
public sealed partial record LabSentinel(int Index) : Component
{
    public static string KeyFor(int index) => $"lab-next-{index}";

    public override Key? Key => KeyFor(Index);

    protected override Widget Build() =>
        Container(height: 40, child: Text($"Loading row {Index}"))
            .OnIntersect(() => Call(new IntersectLabPage.Next(Index)));
}
