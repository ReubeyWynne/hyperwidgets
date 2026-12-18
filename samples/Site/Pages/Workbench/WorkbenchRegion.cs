using Site.Docs;

namespace Site.Pages;

/// <summary>
/// The interactive workbench: four small apps that each do one job a real page does, with the code that runs them and
/// the HTML that the server sends. The selected tab lives in the query string, so a link restores it.
/// </summary>
[Region("/regions/workbench")]
public sealed partial record WorkbenchRegion(string? Tab = null) : Region
{
    protected override Widget Placeholder() => Text("Loading the workbench...", style: TextStyle.Muted);

    [Load]
    public Widget Load(TeamStore teams)
    {
        var active = NormalizeTab(Tab);
        (Widget demo, Widget code) = active switch
        {
            "search" => ((Widget)new SearchRegion(), CodeFor(("SearchRegion.cs", "search", "A command that takes signals and a service"))),
            "theme" => ((Widget)new ThemeDemo(), CodeFor(("SiteUi.cs", "scoped-themes", "Define two scoped themes"), ("ThemeDemo.cs", "theme", "Apply them to a component"))),
            "helpers" => ((Widget)new SupportRegion(), CodeFor(("SupportRegion.cs", "form", "Browser-only behaviour in components"), ("SupportRegion.cs", "send", "The server check"))),
            _ => ((Widget)new TeamRegion(teams.Create()), CodeFor(("TeamRegion.cs", "invite", "Validate an invite"), ("TeamRegion.cs", "remove", "Remove a member"), ("TeamRegion.cs", "content", "The widgets"))),
        };

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Wrap(spacing: Space.Sm, runSpacing: Space.Sm, children: [
                TabButton("Team and invites", null, active == "team"),
                TabButton("Live search", "search", active == "search"),
                TabButton("Scoped themes", "theme", active == "theme"),
                TabButton("Browser-only form", "helpers", active == "helpers"),
            ]),
            Split(Breakpoint.Md, primary: demo, secondary: code, secondaryWidth: Length.Percent(50), spacing: Space.Lg),
        ]);
    }

    private Widget TabButton(string label, string? tab, bool selected) =>
        Button(label, onPressed: Actions.Refresh(this with { Tab = tab }, history: true),
            variant: selected ? ButtonVariant.Primary : ButtonVariant.Outline);

    private static string NormalizeTab(string? tab) => tab switch
    {
        "search" or "theme" or "helpers" => tab,
        _ => "team",
    };

    private static Widget CodeFor(params (string File, string Name, string Title)[] blocks) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            .. blocks.Select(b => (Widget)new SourceExcerptBlock(b.File, b.Name, b.Title)),
        ]);
}

/// <summary>An excerpt of the file that runs an example, with a link to the whole file.</summary>
public sealed record SourceExcerptBlock(string File, string Name, string Title) : Component
{
    protected override Widget Build() =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            new CodeBlock(SourceExcerpts.Read(File, Name), "csharp", ShowCopy: true, Title: Title),
            Link(SourceExample.RepositoryBlobBase + SourceExcerpts.PathOf(File),
                Text("View " + File + " on GitHub"), navigation: LinkNavigation.Document).Class("site-anchor"),
        ]).Class("site-source-example");
}
