using Skirmish.Game;

namespace Skirmish.Ui;

// The side panel's three states: no selection, a town, and a battle report. GamePage picks one from the player's
// selection, and each is a compiled component.

/// <summary>The side panel when nothing is selected.</summary>
public sealed partial record WelcomePanel(TownView Own, string Token) : Component
{
    protected override Widget Build(BuildContext context) =>
        Panel("Your town", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Text("Scroll or drag to pan, and pinch or hold Ctrl and scroll to zoom. Select a town to see its army and to march on it.",
                style: TextStyle.Muted),
            Row(spacing: 8, children: [
                Button("Show my town", onPressed: TownActions.Select(Own, Token), variant: ButtonVariant.Outline),
                Button("Find a town", variant: ButtonVariant.Ghost, command: Command.ShowModal(FindTown.DialogKey)),
            ]),
        ]));
}

/// <summary>A selected town: its numbers, the attack controls when an attack is allowed, its troops and bonuses.</summary>
public sealed partial record TownCard(TownView Town, TownView Own, Widget? Attack) : Component
{
    protected override Widget Build(BuildContext context)
    {
        var isOwn = Town.Id == Own.Id;
        var status = isOwn ? "Your seat" : Town.IsBot ? "Held by a computer lord" : Town.Online ? "Held by a player, online" : "Held by a player, away";
        var where = isOwn ? "" : $" · a {World.MarchSeconds(Own, Town):0}-second march away";
        return Panel(Town.Name, trailing: new AllianceChip(Town.Alliance), child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Text(status + where, style: TextStyle.Muted),
            Row(mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                new Stat("At home", Look.Short(Town.Home), Look.Icon("banner")),
                new Stat("Power", Look.Short(Town.Power), Look.Icon("crown")),
                new Stat("Kills", Look.Short(Town.Kills), Look.Icon("swords")),
                new Stat("Walls", $"{Town.Walls} of 5", Look.Icon("tower")),
                new Stat("Record", $"{Town.Wins}–{Town.Losses}", Look.Icon("shield")),
            ]).Class("stat-row"),
            Attack,
            new TroopTable(Town.Troops, Town.Drill),
        ]));
    }
}

/// <summary>
/// The attack controls. Each button appears enabled only when the server would accept the march, and the forecast
/// of the battle streams in after the panel.
/// </summary>
public sealed partial record AttackPanel(bool Allowed, int FreeSlots, string Token, int TargetId, Widget Forecast, bool CanPropose) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Row(spacing: 8, children: [
                Button("Send 25%", onPressed: Allowed ? Send(new Attack(Token, TargetId, 25)) : null, variant: ButtonVariant.Outline),
                Button("Send 50%", onPressed: Allowed ? Send(new Attack(Token, TargetId, 50)) : null, variant: ButtonVariant.Outline),
                Button("Send all", onPressed: Allowed ? Send(new Attack(Token, TargetId, 100)) : null),
            ]),
            Row(spacing: 8, children: [
                Expanded(Text("Or plan a joint attack, and your alliance can pledge troops to it.", style: TextStyle.Muted)),
                Button("Propose a war plan", onPressed: CanPropose ? Send(new ProposePlan(Token, TargetId)) : null, variant: ButtonVariant.Accent),
            ]),
            Text($"{FreeSlots} of {World.MarchSlots} war bands ready. Troops on the march are away until they return.", style: TextStyle.Muted),
            Forecast,
        ]);

    public static AttackPanel For(Snapshot s, TownView own, TownView target, string token, Forecasts forecasts) => new(
        World.CanAttack(own, target, s),
        World.MarchSlots - s.Marches.Count(m => m.OwnerId == own.Id),
        token,
        target.Id,
        Deferred($"forecast-{target.Id}", ct => forecasts.For(own, target, ct), f => new ForecastView(f), new ForecastPlaceholder()),
        World.CanPropose(own, target, s));
}

/// <summary>Grey bars where the scouts' report will appear, the same size as the report.</summary>
public sealed partial record ForecastPlaceholder : Component
{
    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.All(10), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Label("Scouts are riding out…"),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton short"),
            ])).Class("forecast");
}

/// <summary>
/// The scouts' report: the odds with each share of the army, in words and as a bar, and roughly how many troops
/// would make victory near certain. The simulation behind it stays out of sight.
/// </summary>
public sealed partial record ForecastView(ForecastResult Result) : Component
{
    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.All(10), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Label("Scouts' report"),
                .. Result.Rows.Select(r => new ForecastLine(r.Percent, r.Forecast.Troops, r.Forecast.Win)),
                Text(Result.Smallest is { } n
                    ? $"Your scouts reckon {Look.Short(n)} of your troops would carry the day."
                    : "Your scouts say no army of yours could take this town.", style: TextStyle.Muted),
            ])).Class("forecast");
}

/// <summary>One share of the army in the scouts' report: the troops it sends, the odds in words, and a bar for the odds.</summary>
public sealed partial record ForecastLine(int Percent, long Troops, double Win) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(spacing: 10, children: [
            SizedBox(width: 64, child: Text(Look.Short(Troops)).Class("tabular")),
            Expanded(SizedBox(height: 6).Class("odds").Var("--odds", Look.Percent(Win))),
            SizedBox(width: 112, child: Align(Alignment.CenterRight, Text(Odds(Win)).Class(Win >= 0.5 ? "good" : "bad"))),
        ]);

    /// <summary>The odds as a herald would put them.</summary>
    public static string Odds(double win) => win switch
    {
        < 0.05 => "Certain defeat",
        < 0.3 => "Long odds",
        < 0.7 => "Even fight",
        < 0.95 => "Likely victory",
        _ => "Certain victory",
    };
}

/// <summary>The troops at home by type, with each type's drill.</summary>
public sealed partial record TroopTable(Army Troops, Drill Drill) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            new TroopLine("Troops at home", "Drill", "Count", true),
            .. Enum.GetValues<TroopType>().Select(t => new TroopLine(t.ToString(), $"+{8 * Drill[t]}% attack", Look.Number(Troops[t]), false)),
        ]);
}

/// <summary>One line of the troop table. The head line uses micro-labels.</summary>
public sealed partial record TroopLine(string Type, string Drill, string Count, bool Head) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(spacing: 8, children: [
            Expanded(Head ? Label(Type) : Text(Type)),
            SizedBox(width: 100, child: Head ? Label(Drill) : Text(Drill, style: TextStyle.Muted)),
            SizedBox(width: 80, child: Align(Alignment.CenterRight, Head ? Label(Count) : Text(Count).Class("tabular"))),
        ]);
}
