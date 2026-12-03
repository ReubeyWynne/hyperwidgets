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
                Text(() => "Hello, " + (string.IsNullOrEmpty(DisplayName.Value) ? "stranger" : DisplayName.Value), style: TextStyle.Muted),
            ]))),
        ]);
}

public sealed partial record AboutPage : Page
{
    public override string Title => "About";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: Space.Sm, children: [
            SectionTitle("About"),
            RichText([
                Span("This page and the "),
                InlineLink("/settings/profile", "profile page"),
                Span(" share two layouts: the "),
                Strong("site shell"),
                Span(" and the "),
                Code("SettingsLayout"),
                Span(" sidebar."),
            ]),
            Text("Both layouts come from nested route groups in Program.cs.", style: TextStyle.Muted),
            SizedBox(height: 12),
            Heading(HeadingLevel.H2, "Themes", style: TextStyle.Title),
            Text("The same card in each theme. The page's own mode doesn't change the first two.", style: TextStyle.Muted),
            Wrap(spacing: Space.Md, runSpacing: Space.Md, children: [
                Theme(Brightness.Light, ThemeSample("Always light")),
                Theme(Brightness.Dark, ThemeSample("Always dark")),
                Theme(Promo, ThemeSample("Promo theme")),
            ]),
        ]);

    private static Widget ThemeSample(string title) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
            Text(title, style: TextStyle.Title),
            Text("Secondary text", style: TextStyle.Muted),
            Text("Saved", style: new TextStyle(Color: Success, Weight: FontWeight.W600)),
            Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
                Button("Filled", onPressed: () => { }),
                Button("Tonal", onPressed: () => { }, variant: ButtonVariant.Tonal),
                Button("Outlined", onPressed: () => { }, variant: ButtonVariant.Outlined),
            ]),
        ]));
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
