using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// The bar across the top: the player's town, its numbers, the search button, the live meter and the theme toggle.
/// The live meter reads signals that the stream sets after each render, so it changes without a patch.
/// </summary>
public sealed partial record TopBar(TownView Own) : Component
{
    public override string? Key => "topbar";

    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.Symmetric(horizontal: 16, vertical: 8), color: Colors.Surface, border: new BorderSide(Colors.Border), child:
            Row(spacing: 18, children: [
                Text("Skirmish", style: TextStyle.Headline).Class("display brand"),
                Label("Kingdom #" + World.Kingdom).Class("hide-narrow"),
                Spacer(),
                Button("Find a town", variant: ButtonVariant.Ghost, command: Command.ShowModal(FindTown.DialogKey))
                    .Attr("aria-keyshortcuts", "Control+K Meta+K").Attr("title", "Ctrl+K or ⌘K").Class("hide-narrow"),
                new AllianceChip(Own.Alliance),
                Text(Own.Name, style: TextStyle.Title),
                new Stat("At home", Look.Number(Own.Home)),
                new Stat("Marching", Look.Number(Own.MarchingTroops)),
                new Stat("Power", Look.Short(Own.Power)),
                new Stat("Kills", Look.Short(Own.Kills)),
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    SizedBox(width: 8, height: 8).Class("live-dot"),
                    Text(() => $"live · {GamePage.Sent.Patches} patches · {GamePage.Sent.Kb:F1} KB · {GamePage.Sent.Ms:F2} ms render",
                        style: TextStyle.Muted with { Size = 12 }).Class("tabular"),
                ]).Class("hide-narrow"),
                ThemeToggle(),
            ]));
}
