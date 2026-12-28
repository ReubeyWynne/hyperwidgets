using Hyper;
using static Hyper.Widgets;

namespace Demo.Pages;

/// <summary>A standalone page used to check document scrolling without a site layout.</summary>
public sealed partial record DocumentScrollPage : Page
{
    public override string Title => "Document scroll";
    public override bool DocumentScroll => true;

    protected override Widget Scaffold() => Container(
        Center(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            SizedBox(height: 1100, child: Text("Tall document")),
            Text("End of document", key: "document-end"),
        ])), color: Colors.AccentSoft, key: "document-background");

    [Route("GET /document-scroll", Group = "document-scroll")]
    public sealed partial record Show
    {
        public static DocumentScrollPage Handle(Show route) => new();
    }
}
