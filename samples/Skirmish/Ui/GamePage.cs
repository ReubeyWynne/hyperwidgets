using Skirmish.Game;
using static Skirmish.Ui.Look;

namespace Skirmish.Ui;

/// <summary>
/// One player's view of the kingdom. The page renders from one snapshot, so every panel shows the same moment.
/// The live stream renders this page again after each change and sends only the keyed parts that changed.
/// </summary>
public sealed partial record GamePage(Snapshot S, Player Player, Forecasts Forecasts) : Page
{
    public override string Title => "Skirmish";

    /// <summary>The keyed parts that the live stream compares and patches.</summary>
    /// <summary>The parts that the live stream keeps up to date: the panels, and the towns as a keyed list.</summary>
    public override LiveParts Live => new(LiveKeys, new LiveList("map-towns", TownKeys(S)));

    private static readonly string[] LiveKeys = ["topbar", "map-marches", "map-selection", "side-panel", "marches", "reports", "leaderboard"];

    /// <summary>
    /// The keys of the towns on the map, in the order that the map draws them. The live stream keeps them as a keyed
    /// list, so a battle sends the two towns that fought and a new player's town is inserted in its place.
    /// </summary>
    private static IEnumerable<string> TownKeys(Snapshot s) => MapView.TownOrder(s).Select(t => t.Key);

    private string Token => Player.Token;

    /// <summary>Scrolls the map to the player's town and selects it.</summary>
    private Expr ShowOwn()
    {
        var (x, y) = Iso.TownCentre(Own.X, Own.Y);
        double cx = Math.Round(x, 1), cy = Math.Round(y, 1);
        var url = $"/play/{Token}/select/{Own.Id}";
        return Js(() =>
        {
            Plugins.FocusOn(MapView.Cam, cx, cy);
            Post(url);
        });
    }
    private TownView Own => S.Town(Player.TownId)!;

    protected override Widget Build(BuildContext context) =>
        Container(color: Colors.Canvas, child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            TopBar(),
            Expanded(Split(
                Breakpoint.Md,
                primary: MapView.Viewport(S, Own, Player, Token),
                secondary: Container(border: new BorderSide(Colors.Border), color: Colors.Canvas, child:
                    Scroll(Padding(EdgeInsets.All(12), Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 12, children: [
                        SidePanel(),
                        MarchesPanel(),
                        ReportsPanel(),
                        Leaderboard(),
                    ])))),
                secondaryWidth: 410)),
        ]))
        .Signals(Time, ifMissing: true)
        .Signals(Sent, ifMissing: true)
        .Init(() =>
        {
            Time.Now = Browser.Now;
            Time.Skew = S.NowMs - Browser.Now;
            Get($"/play/{Token}/live");
        })
        .Every(TimeSpan.FromMilliseconds(250), () => Time.Now = Browser.Now);

    /// <summary>The browser's clock. The instances only name the signal groups and hold their initial values.</summary>
    public static readonly Clock Time = new();

    /// <summary>What the live stream has sent.</summary>
    public static readonly Meter Sent = new();

    // The bar across the top

    private Widget TopBar()
    {
        var own = Own;
        return Container(key: "topbar", padding: EdgeInsets.Symmetric(horizontal: 16, vertical: 8), color: Colors.Surface,
            border: new BorderSide(Colors.Border), child:
            Row(spacing: 18, children: [
                Class("display", Text("Skirmish", style: TextStyle.Headline with { Color = Look.Gold })),
                Muted($"Kingdom #{World.Kingdom}"),
                Spacer(),
                Chip(own.Alliance),
                Text(own.Name, style: TextStyle.Title),
                Stat("At home", Number(own.Home)),
                Stat("Marching", Number(own.Marching.Sum(r => r.Count))),
                Stat("Power", Short(own.Power)),
                Stat("Kills", Short(own.Kills)),
                Row(mainAxisSize: MainAxisSize.Min, spacing: 6, children: [
                    Class("live-dot", SizedBox(width: 8, height: 8)),
                    Class("tabular", Text(() => $"live · {Sent.Patches} patches · {Sent.Kb:F1} KB · {Sent.Ms:F2} ms render",
                        style: TextStyle.Muted with { Size = 12 })),
                ]),
                ThemeToggle(),
            ]));
    }

    // The panel for whatever the player selected

    private Widget SidePanel() => Container(key: "side-panel", child: Player.Selection switch
    {
        Selection.Town { Id: var id } when S.Town(id) is { } town => TownCard(town),
        Selection.Report { Id: var id } when S.Reports.FirstOrDefault(r => r.Id == id) is { } report => ReportCard(report),
        _ => Panel("Your town", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Muted("Scroll or drag to pan, and pinch or hold Ctrl and scroll to zoom. Select a town to see its army and to march on it."),
            Button("Show my town", onPressed: ShowOwn(), variant: ButtonVariant.Outline),
        ])),
    });

    private Widget TownCard(TownView t)
    {
        var own = Own;
        var isOwn = t.Id == own.Id;
        var distance = Math.Sqrt(Math.Pow(t.X - own.X, 2) + Math.Pow(t.Y - own.Y, 2));
        var status = isOwn ? "Your town" : t.IsBot ? "Bot" : t.Online ? "Player, online" : "Player, away";
        return Panel(t.Name, trailing: Chip(t.Alliance), child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Muted($"{status} · X {t.X} Y {t.Y}" + (isOwn ? "" : $" · {distance:0.0} tiles, {Math.Max(3, distance / World.TilesPerSecond):0} s away")),
            Row(mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                Stat("At home", Number(t.Home)), Stat("Power", Short(t.Power)), Stat("Kills", Short(t.Kills)), Stat("Won · lost", $"{t.Wins} · {t.Losses}"),
            ]),
            isOwn ? null : Attack(t),
            TroopTable(t),
            BonusTable(t),
            Row(spacing: 8, children: [
                Expanded(Muted("Heroes: " + string.Join(", ", t.Heroes.Select(h => $"{h.Name} ({h.Stars}★)")) + ". Their skills are not modelled.")),
                Button("Profile JSON", onPressed: () => Browser.Open($"/players/{t.Id}/profile", "_blank"), variant: ButtonVariant.Outline),
            ]),
        ]));
    }

    private Widget Attack(TownView target)
    {
        var own = Own;
        var allowed = World.CanAttack(own, target, S);
        Expr? Send(int percent) => allowed ? Post($"/play/{Token}/attack/{target.Id}/{percent}") : null;
        var slots = World.MarchSlots - S.Marches.Count(m => m.OwnerId == own.Id);
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Row(spacing: 8, children: [
                Button("Send 25%", onPressed: Send(25), variant: ButtonVariant.Outline),
                Button("Send 50%", onPressed: Send(50), variant: ButtonVariant.Outline),
                Button("Send all", onPressed: Send(100)),
            ]),
            Muted($"{slots} of {World.MarchSlots} march slots free. A march's troops are away until they return."),
            Deferred($"forecast-{target.Id}",
                ct => Forecasts.For(own, target, ct),
                ForecastView,
                ForecastPlaceholder()),
        ]);
    }

    private static Widget ForecastPlaceholder() =>
        Container(padding: EdgeInsets.All(10), border: new BorderSide(Colors.Border), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Muted("Simulating battles…"),
                Skeleton(300, 14), Skeleton(300, 14), Skeleton(300, 14), Skeleton(220, 14),
            ]));

    private static Widget ForecastView(ForecastResult f) =>
        Container(padding: EdgeInsets.All(10), border: new BorderSide(Colors.Border), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Muted($"Forecast from {f.Draws * f.Rows.Length + f.SearchDraws:N0} seeded battles in {f.Elapsed.TotalMilliseconds:0} ms"),
                .. f.Rows.Select(r => Row(spacing: 8, children: [
                    SizedBox(width: 46, child: Text($"{r.Percent}%", style: TextStyle.Muted)),
                    Expanded(Class("tabular", Text($"{Number(r.Forecast.Troops)} troops"))),
                    Class("tabular", Text($"win {Percent(r.Forecast.Win)}",
                        style: new TextStyle(Weight: FontWeight.Bold, Color: r.Forecast.Win >= 0.5 ? Look.Win : Look.Danger))),
                    Class("tabular", Text($"({Percent(r.Forecast.WinLow)}–{Percent(r.Forecast.WinHigh)})", style: TextStyle.Muted with { Size = 12 })),
                ])),
                Muted(f.Smallest is { } n
                    ? $"About {Number(n)} troops in your mix win 9 times in 10."
                    : "Even twelve times their army doesn't win 9 times in 10."),
            ]));

    private static Widget TroopTable(TownView t) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            Class("display", Text("Troops at home", style: TextStyle.Muted with { Size = 11 })),
            .. t.Troops.Select(r => Row(spacing: 8, children: [
                SizedBox(width: 90, child: Text(r.Type.ToString())),
                SizedBox(width: 70, child: Muted($"T{r.Tier}" + (r.Truegold > 0 ? $" · TG{r.Truegold}" : ""))),
                Expanded(Align(Alignment.CenterRight, Class("tabular", Text(Number(r.Count))))),
            ])),
            t.Troops.Length == 0 ? Muted("Nobody is home.") : null,
        ]);

    private static Widget BonusTable(TownView t)
    {
        static Widget Cell(string text, bool head = false) =>
            Expanded(Align(Alignment.CenterRight, Class("tabular", Text(text, style: head ? TextStyle.Muted with { Size = 11 } : new TextStyle(Size: 13)))));
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            Row(children: [SizedBox(width: 90, child: Class("display", Text("Bonuses", style: TextStyle.Muted with { Size = 11 }))),
                Cell("Attack", true), Cell("Defence", true), Cell("Lethality", true), Cell("Health", true)]),
            .. Enum.GetValues<TroopType>().Select(type =>
            {
                var e = t.Bonuses.Effective(type);
                return Row(children: [SizedBox(width: 90, child: Text(type.ToString())),
                    Cell($"{e.Attack:0}%"), Cell($"{e.Defense:0}%"), Cell($"{e.Lethality:0}%"), Cell($"{e.Health:0}%")]);
            }),
        ]);
    }

    private Widget ReportCard(ReportView r)
    {
        var ownSide = r.AttackerId == Own.Id || r.DefenderId == Own.Id;
        // Green when the outcome is good for the player who reads it, or for the attacker when they weren't in it.
        var good = r.DefenderId == Own.Id ? !r.AttackerWon : r.AttackerWon;
        return Panel("Battle report", trailing: Button("Close", onPressed: Post($"/play/{Token}/select/none"), variant: ButtonVariant.Ghost), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Row(spacing: 8, children: [Chip(r.AttackerAlliance), Text(r.AttackerName, style: TextStyle.Title), Muted("attacked"),
                    Chip(r.DefenderAlliance), Text(r.DefenderName, style: TextStyle.Title)]),
                Text(r.AttackerWon ? $"{r.AttackerName} won in {r.Rounds} rounds." : $"{r.DefenderName} held in {r.Rounds} rounds.",
                    style: new TextStyle(Weight: FontWeight.Bold, Color: good ? Look.Win : Look.Danger)),
                Chart(r),
                SideTable("Attacker", r.AttackerStart, r.AttackerLeft),
                SideTable("Defender", r.DefenderStart, r.DefenderLeft),
                ownSide ? null : Muted("You weren't in this battle."),
            ]));
    }

    private static Widget SideTable(string label, long[] start, long[] left) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 3, children: [
            Class("display", Text(label, style: TextStyle.Muted with { Size = 11 })),
            .. Enum.GetValues<TroopType>().Select(t => Row(spacing: 8, children: [
                SizedBox(width: 90, child: Text(t.ToString())),
                Expanded(Class("tabular", Muted($"{Number(start[(int)t])} → {Number(left[(int)t])}"))),
                Class("tabular", Text($"−{Number(start[(int)t] - left[(int)t])}", style: new TextStyle(Color: Look.Danger))),
            ])),
        ]);

    /// <summary>Both armies' totals by round, as two lines.</summary>
    private static Widget Chart(ReportView r)
    {
        const double w = 350, h = 120;
        var max = Math.Max(1, Math.Max(r.AttackerCurve.FirstOrDefault(), r.DefenderCurve.FirstOrDefault()));
        string Line(long[] curve) => SvgNode.Points(curve.Select((v, i) => (i * w / Math.Max(1, curve.Length - 1), h - 4 - v * (h - 8) / max)));
        return Svg(w, h, [
            SvgNode.Rect(0, 0, w, h, ("fill", "none"), ("stroke", "var(--ui-border)")),
            SvgNode.El("polyline", [("points", Line(r.AttackerCurve)), ("fill", "none"), ("stroke", r.AttackerAlliance.Colour), ("stroke-width", "2")]),
            SvgNode.El("polyline", [("points", Line(r.DefenderCurve)), ("fill", "none"), ("stroke", r.DefenderAlliance.Colour), ("stroke-width", "2"), ("stroke-dasharray", "5 3")]),
            SvgNode.Text(6, 14, "Troops by round", ("fill", "var(--ui-ink-muted)"), ("font-size", "11")),
        ]);
    }

    // Lists

    private Widget MarchesPanel()
    {
        var own = Own;
        var mine = S.Marches.Where(m => m.OwnerId == own.Id || (m.ToId == own.Id && m.Phase == MarchPhase.Outbound)).OrderBy(m => m.ArriveMs).ToList();
        return Panel("Marches", key: "marches", child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            mine.Count == 0 ? Muted("No marches to or from your town.") : null,
            .. mine.Select(m =>
            {
                var incoming = m.OwnerId != own.Id;
                var other = S.Town(incoming ? m.FromId : m.Phase == MarchPhase.Outbound ? m.ToId : m.FromId);
                var label = incoming ? $"{other?.Name} attacks you" : m.Phase == MarchPhase.Outbound ? $"To {other?.Name}" : $"Back from {other?.Name}";
                return Row(spacing: 8, children: [
                    Expanded(Text(label, style: incoming ? new TextStyle(Color: Look.Danger, Weight: FontWeight.Bold) : null)),
                    Class("tabular", Muted(Short(m.Troops))),
                    SizedBox(width: 44, child: Align(Alignment.CenterRight, Class("tabular", Text(() => $"{Math.Max(0, Math.Ceiling((m.ArriveMs - Time.Now - Time.Skew) / 1000))} s")))),
                ]);
            }),
        ]));
    }

    private Widget ReportsPanel()
    {
        var own = Own;
        var mine = S.Reports.Where(r => r.AttackerId == own.Id || r.DefenderId == own.Id).Take(5).ToList();
        var feed = S.Reports.Take(6).ToList();
        Widget Item(ReportView r) =>
            RawButton(
                Padding(EdgeInsets.Symmetric(horizontal: 4, vertical: 3),
                    Row(spacing: 6, children: [
                        Text(r.AttackerWon ? "⚔" : "⛨", style: new TextStyle(Color: r.AttackerWon ? Look.Win : Look.Danger)),
                        Expanded(Text($"{r.AttackerName} → {r.DefenderName}")),
                        Class("tabular", Muted($"−{Short(r.AttackerStart.Sum() - r.AttackerLeft.Sum())} / −{Short(r.DefenderStart.Sum() - r.DefenderLeft.Sum())}")),
                    ])),
                onPressed: () => Post($"/play/{Token}/report/{r.Id}"))
            .Class("row-button");
        return Panel("Battle reports", key: "reports", child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            Muted("Yours"),
            mine.Count == 0 ? Muted("You haven't fought yet.") : null,
            .. mine.Select(Item),
            SizedBox(height: 6),
            Muted("Across the kingdom"),
            .. feed.Select(Item),
        ]));
    }

    private Widget Leaderboard()
    {
        var top = S.Towns.OrderByDescending(t => t.Kills).Take(8).ToList();
        return Panel("Most kills", key: "leaderboard", child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            .. top.Select((t, i) => RawButton(
                Row(spacing: 8, children: [
                    SizedBox(width: 18, child: Muted($"{i + 1}")),
                    Chip(t.Alliance),
                    Expanded(Text(t.Name + (t.Id == Own.Id ? " (you)" : t.IsBot ? "" : t.Online ? " ●" : ""),
                        style: t.Id == Own.Id ? new TextStyle(Weight: FontWeight.Bold, Color: Look.Gold) : null)),
                    Class("tabular", Text(Short(t.Kills))),
                ]),
                onPressed: () => Post($"/play/{Token}/select/{t.Id}"))
            .Class("row-button")),
        ]));
    }
}
