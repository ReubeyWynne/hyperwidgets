namespace Demo.Pages;

public sealed partial record ProfilePage : Page
{
    public static readonly Signal<string> DisplayName = new("displayName");

    public override string Title => "Profile";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 16, children: [
            SectionTitle("Profile"),
            SizedBox(width: 360, child: Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Text("Display name"),
                TextField(DisplayName, placeholder: "Ada Lovelace"),
                // Data-bound text: Datastar updates it as you type, without a request.
                Text(Js("'Hello, ' + ($displayName || 'stranger')"), style: TextStyle.Muted),
            ]))),
        ]);
}

public sealed partial record AboutPage : Page
{
    public override string Title => "About";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 12, children: [
            SectionTitle("About"),
            Text("This page and the profile page share two layouts: the site shell and the settings sidebar."),
            Text("Both layouts come from nested route groups in Program.cs.", style: TextStyle.Muted),
        ]);
}

/// <summary>
/// A deliberate layout error. The page sits inside a Scroll, so its Column has an unbounded height,
/// and an Expanded child has no remaining space to fill. Flutter rejects the same tree.
/// </summary>
public sealed partial record BrokenPage : Page
{
    public override string Title => "Broken";

    protected override Widget Build(BuildContext context) =>
        Column(children: [
            SectionTitle("Broken"),
            Expanded(Text("This never renders.")),
        ]);
}
