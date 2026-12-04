using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// The bar across the top: the game's crest, the search button, the player's town and its numbers, and the theme toggle.
/// </summary>
public sealed partial record TopBar(TownView Own) : Component
{
    public override string? Key => "topbar";

    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.Symmetric(horizontal: 16, vertical: 8), child:
            Row(spacing: 20, children: [
                Row(mainAxisSize: MainAxisSize.Min, spacing: 10, children: [
                    SizedBox(width: 30, height: 30).Class("icon crest"),
                    Text("Skirmish", style: TextStyle.Headline).Class("display brand"),
                ]),
                Label("Kingdom #" + World.Kingdom).Class("hide-narrow"),
                Spacer(),
                Button(Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [
                        SizedBox(width: 16, height: 16).Class("icon"),
                        Text("Find a town"),
                        Text("Ctrl K").Class("kbd"),
                    ]).Class("find-button"), variant: ButtonVariant.Ghost, command: Command.ShowModal(FindTown.DialogKey))
                    .Attr("aria-keyshortcuts", "Control+K Meta+K").Attr("title", "Ctrl+K or ⌘K").Class("hide-narrow"),
                new AllianceChip(Own.Alliance),
                Text(Own.Name, style: TextStyle.Title).Class("town-name"),
                new Stat("At home", Look.Number(Own.Home), Look.Icon("banner")),
                new Stat("Marching", Look.Number(Own.MarchingTroops), Look.Icon("march")),
                new Stat("Power", Look.Short(Own.Power), Look.Icon("crown")),
                new Stat("Kills", Look.Short(Own.Kills), Look.Icon("swords")),
                ThemeToggle(),
            ])).Class("topbar");
}
