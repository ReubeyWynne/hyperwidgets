namespace Demo.Pages;

public sealed partial record ProfilePage : Page
{
    public static readonly Signal<string> DisplayName = new("displayName");

    public override string Title => "Profile";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 16, children: [
            SectionTitle("Profile"),
            ConstrainedBox(maxWidth: 360, child: Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Field("Display name", TextField(DisplayName, placeholder: "Ada Lovelace"), hint: "Shown on your todos."),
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
            Headline("Themes", HeadingLevel.H2),
            Text("The same card in each theme. The page's own mode doesn't change the first two. " +
                 "The promo theme changes only the accent, the label style and the card style.", style: TextStyle.Muted),
            Wrap(spacing: Space.Md, runSpacing: Space.Md, children: [
                Theme(Brightness.Light, ThemeSample("Always light")),
                Theme(Brightness.Dark, ThemeSample("Always dark")),
                // The card style is a keyword token, which a style query reads from the parent, so the theme wraps the card.
                Theme(Promo, Column(children: [ThemeSample("Promo theme")])),
            ]),
        ]);

    private static Widget ThemeSample(string title) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, children: [
            Label("Sample"),
            Text(title, style: TextStyle.Title),
            Text("Secondary text", style: TextStyle.Muted),
            StatusDot(Status.Success, "Saved"),
            Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
                Button("Primary", onPressed: () => { }),
                Button("Accent", onPressed: () => { }, variant: ButtonVariant.Accent),
                Button("Outline", onPressed: () => { }, variant: ButtonVariant.Outline),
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
