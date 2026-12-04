using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// One player's view of the kingdom. The page renders from one snapshot, so every panel shows the same moment.
/// The live stream renders this page again after each change and sends only the keyed parts that changed.
/// </summary>
public sealed partial record GamePage(Snapshot S, Player Player, Forecasts Forecasts) : Page
{
    public override string Title => "Skirmish";

    /// <summary>
    /// The parts that the live stream keeps up to date. Each one builds its own widget, so a change renders the parts
    /// and rows that it touches instead of the whole page. The panels are regions, and every list sends its rows one
    /// at a time: towns, marches and search rows, and the rows of the side column's lists.
    /// </summary>
    public override LiveParts Live => new(
        [
            LiveParts.Region("topbar", () => new TopBar(Own.Alliance, Own.Name)),
            LiveParts.Region("map-selection", () => MapView.SelectionLayer(S, Own, Player)),
            LiveParts.Region("side-panel", SidePanelBox),
        ],
        [
            MapView.TownList(S, Own, Token),
            MapView.MarkList(S, Own),
            MapView.MarchList(S, Own),
            FindTownList.Live(S, Token),
            MarchesPanel.Live(S, Own),
            .. ReportsPanel.Live(S, Own, Token),
            Leaderboard.Live(S, Own, Token),
            PlansPanel.Live(S, Own, Token),
            PlanBoardList.Live(S, Own, Token),
        ])
    {
        Signals = [Troops.For(S), OwnStats.For(Own)],
    };

    private string Token => Player.Token;
    private TownView Own => S.Town(Player.TownId)!;

    protected override Widget Build(BuildContext context) =>
        Container(color: Colors.Canvas, child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            new TopBar(Own.Alliance, Own.Name),
            Expanded(Split(
                Breakpoint.Md,
                primary: MapView.Viewport(S, Own, Player, Token),
                // On a phone the side column is a bottom sheet under the map. Its handle makes it taller or shorter.
                secondary: Container(child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    RawButton(SizedBox(width: 44, height: 5).Class("grip"), onPressed: Js(() => Sheet.Value = !Sheet.Value))
                        .Class("sheet-handle").Attr("aria-label", "Show more or less of the panel"),
                    Expanded(Scroll(Padding(EdgeInsets.All(12), Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
                        SidePanelBox(),
                        PlansPanel.For(S, Own, Token),
                        MarchesPanel.For(S, Own),
                        ReportsPanel.For(S, Own, Token),
                        Leaderboard.For(S, Own, Token),
                    ]))).Class("side-scroll")),
                ])).Class("side"),
                secondaryWidth: 420).Class("game-split").ClassWhen("sheet-open", () => Sheet.Value)),
            new FindTown(FindTownList.For(S, Token)),
            new PlanBoard(PlanBoardList.For(S, Own, Token)),
        ]))
        .Signals(Troops.For(S))
        .Signals(OwnStats.For(Own))
        .Signals(Time, ifMissing: true)
        .Signals(Sent, ifMissing: true)
        .Signals("{_findTown: '', _planFilter: 'open', _hud: false, _sheet: false}", ifMissing: true)
        .Init(() =>
        {
            Time.Now = Browser.Now;
            Time.Skew = S.NowMs - Browser.Now;
            Get($"/play/{Token}/live", closeWhenRemoved: true);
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

    /// <summary>The browser's clock. The instances only name the signal groups and hold their initial values.</summary>
    public static readonly Clock Time = new();

    /// <summary>Whether the bottom sheet on a phone is tall.</summary>
    public static readonly Signal<bool> Sheet = new("_sheet");

    /// <summary>Whether the developer overlay with the stream's numbers shows. F3 toggles it.</summary>
    public static readonly Signal<bool> Hud = new("_hud");

    /// <summary>What the live stream has sent.</summary>
    public static readonly Meter Sent = new();

    private Widget SidePanelBox() => Container(key: "side-panel", child: SidePanel());

    /// <summary>The panel for whatever the player selected.</summary>
    private Widget SidePanel() => Player.Selection switch
    {
        Selection.Town { Id: var id } when S.Town(id) is { } town => new TownCard(town, Own,
            town.Id == Own.Id ? null : AttackPanel.For(S, Own, town, Token, Forecasts)),
        Selection.Plan { Id: var id } when S.Plan(id) is { } plan && plan.Alliance == Own.Alliance => new PlanCard(plan, Own, Token),
        Selection.Report { Id: var id } when S.Reports.FirstOrDefault(r => r.Id == id) is { } report => new ReportCard(report, Own.Id, Token),
        _ => new WelcomePanel(Own, Token),
    };
}
