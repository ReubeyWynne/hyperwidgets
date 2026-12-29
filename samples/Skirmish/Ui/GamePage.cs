using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// One player's view of the kingdom. The page renders from one snapshot, so every panel shows the same moment.
/// The live stream doesn't render this page again: <see cref="GameView"/> turns each change into the patches it needs.
/// </summary>
public sealed partial record GamePage(Snapshot S, Player Player, Forecasts Forecasts) : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Skirmish";

    private string Token => Player.Token;
    private TownView Own => S.Town(Player.TownId)!;
    private Live LiveRoute => new(Token, S.Revision);

    protected override Widget Scaffold()
    {
        var own = Own;
        return Container(color: Colors.Canvas, child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            new TopBar(own.Alliance, own.Name),
            Expanded(Split(
                Breakpoint.Md,
                primary: MapView.Viewport(S, own, Player, Token),
                // On a phone the side column is a bottom sheet under the map. Its handle makes it taller or shorter.
                secondary: Container(child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    RawButton(SizedBox(width: 44, height: 5).Class("grip"), onPressed: Js(() => Sheet.Value = !Sheet.Value))
                        .Class("sheet-handle").Attr("aria-label", "Show more or less of the panel"),
                    Expanded(Scroll(Padding(EdgeInsets.All(12), Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
                        SidePanelBox(S, Player, Forecasts),
                        PlansPanel.For(S, own, Token),
                        MarchesPanel.For(S, own),
                        ReportsPanel.For(S, own, Token),
                        Leaderboard.For(S, own, Token),
                    ]))).Class("side-scroll")),
                ])).Class("side"),
                secondaryWidth: 420).Class("game-split").ClassWhen("sheet-open", () => Sheet.Value)),
            new FindTown(FindTownList.For(S, Token)),
            new PlanBoard(PlanBoardList.For(S, own, Token)),
        ]))
        .Signals(Troops.Group, Troops.For(S))
        .Signals(OwnStats.Group, OwnStats.For(own))
        .Signals(Time, ifMissing: true)
        .Signals(Sent, ifMissing: true)
        .Signals("{_findTown: '', _planFilter: 'open', _hud: false, _sheet: false}", ifMissing: true)
        .Init(() =>
        {
            Time.Now = Browser.Now;
            Time.Skew = S.NowMs - Browser.Now;
            // The stream starts from the revision that this page shows, so nothing that happens in between is lost.
            Listen(LiveRoute);
        })
        .Every(TimeSpan.FromMilliseconds(250), () => Time.Now = Browser.Now)
        .On(Events.KeyDown, e =>
        {
            if ((e.CtrlKey || e.MetaKey) && e.Key == "k")
            {
                e.PreventDefault();
                Plugins.ShowDialog(FindTown.DialogKey);
            }
            if (e.Key == "F3")
            {
                e.PreventDefault();
                Hud.Value = !Hud.Value;
            }
        }, EventModifiers.Window);
    }

    /// <summary>The browser's clock. The instances only name the signal groups and hold their initial values.</summary>
    public static readonly Clock Time = new();

    /// <summary>Whether the bottom sheet on a phone is tall.</summary>
    public static readonly Signal<bool> Sheet = new("_sheet");

    /// <summary>Whether the developer overlay with the stream's numbers shows. F3 toggles it.</summary>
    public static readonly Signal<bool> Hud = new("_hud");

    /// <summary>What the live stream has sent.</summary>
    public static readonly Meter Sent = new();

    /// <summary>The panel for whatever the player selected, in a keyed box that patches replace.</summary>
    public static Widget SidePanelBox(Snapshot s, Player player, Forecasts forecasts) =>
        Container(key: "side-panel", child: SidePanel(s, player, forecasts));

    internal static Widget SidePanel(Snapshot s, Player player, Forecasts forecasts)
    {
        var own = s.Town(player.TownId)!;
        var token = player.Token;
        return player.Selection switch
        {
            Selection.Town { Id: var id } when s.Town(id) is { } town => new TownCard(town, own,
                town.Id == own.Id ? null : AttackPanel.For(s, own, town, token, forecasts)),
            Selection.Plan { Id: var id } when s.Plan(id) is { } plan && plan.Alliance == own.Alliance => new PlanCard(plan, own, token),
            Selection.Report { Id: var id } when s.Reports.FirstOrDefault(r => r.Id == id) is { } report => new ReportCard(report, own.Id, token),
            _ => new WelcomePanel(own, token),
        };
    }
}
