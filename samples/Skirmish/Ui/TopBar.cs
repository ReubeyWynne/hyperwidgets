using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// The bar across the top: the game's crest, the search button, the player's town and its numbers, and the theme toggle.
/// </summary>
/// <remarks>
/// The numbers read signals that the live stream patches, so the bar holds only its alliance and name and the stream
/// sends it again only if those change.
/// </remarks>
public sealed partial record TopBar(Alliance Alliance, string Town) : Component
{
    public override string? Key => "topbar";

    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.Symmetric(horizontal: 16, vertical: 8), child:
            // On a phone the row wraps: the crest, search and theme on the first line, and the player's numbers on
            // the second. The CSS reorders the parts, so the markup is the same at every width.
            Row(spacing: 20, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 10, children: [
                    SizedBox(width: 30, height: 30).Class("icon crest"),
                    Text("Skirmish", style: TextStyle.Headline).Class("display brand"),
                ]),
                Label("Kingdom #" + World.Kingdom).Class("hide-narrow"),
                Row(spacing: 20, children: [
                    new AllianceChip(Alliance),
                    Text(Town, style: TextStyle.Title).Class("town-name"),
                    new LiveStat("At home", OwnStats.Home, Look.Icon("banner")),
                    new LiveStat("Marching", OwnStats.Marching, Look.Icon("march")),
                    new LiveStat("Power", OwnStats.Power, Look.Icon("crown")),
                    new LiveStat("Kills", OwnStats.Kills, Look.Icon("swords")),
                ]).Class("player-strip"),
                Button(Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
                        SizedBox(width: 16, height: 16).Class("icon"),
                        Text("Find a town").Class("find-label"),
                        Text("Ctrl K").Class("kbd"),
                    ]).Class("find-button"), variant: ButtonVariant.Ghost, command: Command.ShowModal(FindTown.DialogKey))
                    .Attr("aria-keyshortcuts", "Control+K Meta+K").Attr("title", "Find a town (Ctrl+K or ⌘K)").Attr("aria-label", "Find a town")
                    .Class("find-open"),
                ThemeToggle().Class("theme-toggle"),
            ]).Class("topbar-row")).Class("topbar");
}
