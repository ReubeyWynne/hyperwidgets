namespace Demo.Pages;

/// <summary>
/// A page of small layout cases with fixed sizes, so that a browser test can compare each rendered box with
/// the position that Flutter's layout rules give. Every case sits in a keyed <c>SizedBox</c> host that passes
/// tight constraints, as it does in Flutter. Keys start with the case name, such as <c>row-expanded-fill</c>.
/// </summary>
public sealed partial record LayoutLabPage : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Layout lab";

    protected override Widget Scaffold() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 24, children: [
            SectionTitle("Layout lab"),

            // Row: Expanded takes what the fixed children leave, and flex factors share it by ratio.
            Host("row-expanded", 400, 200,
                Row(spacing: 10, children: [Box("row-expanded-a", 60, 40), Expanded(Box("row-expanded-b", null, 40)), Box("row-expanded-c", 60, 40)])),
            Host("row-flex", 300, 100,
                Row(children: [Expanded(Box("row-flex-a", null, 20), flex: 1), Expanded(Box("row-flex-b", null, 20), flex: 2)])),
            Host("row-flexible", 300, 100,
                Row(children: [Flexible(Box("row-flexible-loose", 50, 20)), Box("row-flexible-fixed", 50, 20)])),
            Host("row-flexible-shrink", 300, 100,
                Row(children: [Flexible(Box("row-flexible-shrink-a", 400, 20)), Box("row-flexible-shrink-b", 50, 20)])),
            Host("row-flexible-tight", 300, 100,
                Row(children: [Flexible(Box("row-flexible-tight-a", null, 20), fit: FlexFit.Tight), Box("row-flexible-tight-b", 50, 20)])),
            // Known gap: Flutter gives a loose Flexible its share of the free space even when the child needs less.
            Host("row-flexible-mixed", 300, 100,
                Row(children: [
                    Flexible(Box("row-flexible-mixed-loose", 50, 20)),
                    Flexible(Box("row-flexible-mixed-tight", null, 20), fit: FlexFit.Tight),
                    Box("row-flexible-mixed-fixed", 50, 20),
                ])),
            Host("row-end", 300, 100,
                Row(mainAxisAlignment: MainAxisAlignment.End, crossAxisAlignment: CrossAxisAlignment.End,
                    children: [Box("row-end-a", 40, 30), Box("row-end-b", 40, 50)])),

            // Column: main-axis alignment spreads the free height, and Stretch widens children that have no width.
            Host("column-between", 100, 200,
                Column(mainAxisAlignment: MainAxisAlignment.SpaceBetween, crossAxisAlignment: CrossAxisAlignment.Start,
                    children: [Box("column-between-a", 40, 40), Box("column-between-b", 40, 40), Box("column-between-c", 40, 40)])),
            Host("column-center", 100, 200,
                Column(mainAxisAlignment: MainAxisAlignment.Center, crossAxisAlignment: CrossAxisAlignment.Start,
                    children: [Box("column-center-a", 40, 40), Box("column-center-b", 40, 40)])),
            Host("column-evenly", 100, 200,
                Column(mainAxisAlignment: MainAxisAlignment.SpaceEvenly, crossAxisAlignment: CrossAxisAlignment.Start,
                    children: [Box("column-evenly-a", 40, 40), Box("column-evenly-b", 40, 40)])),
            Host("column-stretch", 300, 200,
                Column(children: [
                    Box("column-stretch-a", null, 40),
                    Box("column-stretch-fixed", 60, 40),
                ])),
            Host("column-centred", 300, 200,
                Column(crossAxisAlignment: CrossAxisAlignment.Center, children: [Box("column-centred-a", 60, 40)])),
            Host("column-expanded", 100, 200,
                Column(crossAxisAlignment: CrossAxisAlignment.Start, children: [
                    Box("column-expanded-a", 40, 30), Expanded(Box("column-expanded-b", 40, null)), Box("column-expanded-c", 40, 50)])),
            // A tight host would force the height, so Align loosens it and mainAxisSize min can wrap the children.
            Host("column-min", 100, 200,
                Align(Alignment.TopLeft, Column(key: "column-min-column", mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Start, children: [
                    Box("column-min-a", 40, 30), Box("column-min-b", 40, 50)]))),

            // Stack: Positioned offsets from the edges, and unpositioned children follow the alignment.
            Host("stack", 200, 100,
                Stack(children: [
                    Positioned(left: 10, top: 20, child: Box("stack-tl", 50, 30)),
                    Positioned(right: 5, bottom: 8, child: Box("stack-br", 40, 20)),
                    Positioned(left: 30, right: 40, top: 0, child: Box("stack-span", null, 10)),
                ])),
            Host("stack-center", 200, 100,
                Stack(alignment: Alignment.Center, children: [Box("stack-center-a", 60, 40)])),
            Host("stack-expand", 200, 100,
                Stack(fit: StackFit.Expand, children: [Box("stack-expand-a", null, null)])),

            // Align and Center place a loose child inside the space that they fill.
            Host("align-center", 200, 100, Center(Box("align-center-a", 50, 50))),
            Host("align-br", 200, 100, Align(Alignment.BottomRight, Box("align-br-a", 50, 50))),
            Host("align-tr", 200, 100, Align(Alignment.TopRight, Box("align-tr-a", 50, 50))),

            // ConstrainedBox clamps the incoming constraints.
            Host("constrained-max", 400, 100,
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    ConstrainedBox(maxWidth: 120, child: Box("constrained-max-a", null, 20))])),
            Host("constrained-min", 400, 100,
                Align(Alignment.TopLeft, ConstrainedBox(minWidth: 200, minHeight: 60, child: Box("constrained-min-a", 50, 20)))),

            // Padding and SizedBox.
            Host("padding", 200, 100,
                Padding(EdgeInsets.Only(left: 10, top: 20, right: 30, bottom: 5), Box("padding-a", null, null))),
            Host("sizedbox-loose", 200, 100,
                Align(Alignment.TopLeft, SizedBox(width: 80, height: 40, child: Box("sizedbox-a", null, null)))),

            // Scroll: the viewport keeps its size and the content keeps its own.
            Host("scroll-v", 200, 120, Scroll(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [Box("scroll-v-content", null, 500)]))),
            Host("scroll-h", 200, 60, Scroll(Row(children: [Box("scroll-h-content", 500, 30)]), direction: Axis.Horizontal)),

            new CssViewport("css-scroll-host",
                Scroll(Column(children: [Box("css-scroll-content", null, 500)]), key: "css-scroll")
                    .Class("lab-css-scroll")),

            // Wrap: children fill a run, then start the next one.
            Host("wrap", 200, 150,
                Align(Alignment.TopLeft, Wrap(spacing: 10, runSpacing: 5, children: [
                    Box("wrap-0", 80, 30), Box("wrap-1", 80, 30), Box("wrap-2", 80, 30), Box("wrap-3", 80, 30)]))),

            // AutoGrid: as many columns of at least the minimum width as fit, sharing the width equally.
            Host("autogrid", 320, 200,
                Align(Alignment.TopLeft, AutoGrid(minChildWidth: 100, spacing: 10, runSpacing: 10, children: [
                    Box("autogrid-0", null, 30), Box("autogrid-1", null, 30), Box("autogrid-2", null, 30), Box("autogrid-3", null, 30)]))),

            // Split reacts to the width of its own container, so two hosts of different widths show both states.
            Host("split-wide", 900, 160,
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    Split(Breakpoint.Md, secondaryWidth: 200, spacing: 20, primary: Box("split-wide-primary", null, 50), secondary: Box("split-wide-secondary", null, 50))])),
            Host("split-narrow", 500, 160,
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    Split(Breakpoint.Md, secondaryWidth: 200, spacing: 20, primary: Box("split-narrow-primary", null, 50), secondary: Box("split-narrow-secondary", null, 50))])),

            // A Split that fills the page body, which follows the window width.
            Column(key: "split-page", crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                Split(Breakpoint.Md, secondaryWidth: 200, spacing: 16, primary: Box("split-page-primary", null, 50), secondary: Box("split-page-secondary", null, 50))]),
        ]);

    // A custom HTML widget delegates sizing to CSS and passes no invented bounds to its content.
    private sealed record CssViewport(string Id, Widget Content) : Widget
    {
        protected override void RenderCore(RenderContext context)
        {
            var viewport = context.Element("section", Id).Style("width", "200px").Style("height", "120px");
            viewport.Open();
            RenderChild(Content, context.Child());
            viewport.Close();
        }
    }

    private static Widget Host(string key, double width, double height, Widget child) =>
        Container(key: key + "-host", width: width, height: height, color: Colors.Border, child: child);

    private static Widget Box(string key, double? width, double? height) =>
        Container(key: key, width: width, height: height, color: Colors.AccentSoft);

    [Route("GET /layout-lab")]
    public sealed partial record Show
    {
        public static LayoutLabPage Handle(Show route) => new();
    }
}
