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
        var status = isOwn ? "Your town" : Town.IsBot ? "Bot" : Town.Online ? "Player, online" : "Player, away";
        var distance = Math.Sqrt(Math.Pow(Town.X - Own.X, 2) + Math.Pow(Town.Y - Own.Y, 2));
        var where = isOwn ? $"X {Town.X} Y {Town.Y}" : $"X {Town.X} Y {Town.Y} · {distance:0.0} tiles, {World.MarchSeconds(Own, Town):0} s away";
        return Panel(Town.Name, trailing: new AllianceChip(Town.Alliance), child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Text($"{status} · {where}", style: TextStyle.Muted),
            Row(mainAxisAlignment: MainAxisAlignment.SpaceBetween, children: [
                new Stat("At home", Look.Number(Town.Home)),
                new Stat("Power", Look.Short(Town.Power)),
                new Stat("Kills", Look.Short(Town.Kills)),
                new Stat("Won · lost", $"{Town.Wins} · {Town.Losses}"),
            ]),
            Attack,
            new TroopTable(Town.Troops),
            new BonusTable(Town.Bonuses),
            Row(spacing: 8, children: [
                Expanded(Text("Heroes: " + string.Join(", ", Town.Heroes.Select(h => $"{h.Name} ({h.Stars}★)")) + ". Their skills are not modelled.",
                    style: TextStyle.Muted)),
                Link($"/players/{Town.Id}/profile", Text("Profile JSON")).Class("ui-btn ui-outline").Attr("target", "_blank"),
            ]),
        ]));
    }
}

/// <summary>
/// The attack controls. Each button appears enabled only when the server would accept the march, and the forecast
/// of the battle streams in after the panel.
/// </summary>
public sealed partial record AttackPanel(bool Allowed, int FreeSlots, string Url, Widget Forecast) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Row(spacing: 8, children: [
                Button("Send 25%", onPressed: Allowed ? Post(Url + "/25") : null, variant: ButtonVariant.Outline),
                Button("Send 50%", onPressed: Allowed ? Post(Url + "/50") : null, variant: ButtonVariant.Outline),
                Button("Send all", onPressed: Allowed ? Post(Url + "/100") : null),
            ]),
            Text($"{FreeSlots} of {World.MarchSlots} march slots free. A march's troops are away until they return.", style: TextStyle.Muted),
            Forecast,
        ]);

    public static AttackPanel For(Snapshot s, TownView own, TownView target, string token, Forecasts forecasts) => new(
        World.CanAttack(own, target, s),
        World.MarchSlots - s.Marches.Count(m => m.OwnerId == own.Id),
        $"/play/{token}/attack/{target.Id}",
        Deferred($"forecast-{target.Id}", ct => forecasts.For(own, target, ct), f => new ForecastView(f), new ForecastPlaceholder()));
}

/// <summary>Grey bars where the forecast will appear, the same size as the forecast.</summary>
public sealed partial record ForecastPlaceholder : Component
{
    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.All(10), border: new BorderSide(Colors.Border), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Text("Simulating battles…", style: TextStyle.Muted),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton short"),
            ]));
}

/// <summary>The forecast: the chance to win with each share of the army, and the smallest army that wins 9 times in 10.</summary>
public sealed partial record ForecastView(ForecastResult Result) : Component
{
    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.All(10), border: new BorderSide(Colors.Border), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Text($"Forecast from {Result.Draws * Result.Rows.Length + Result.SearchDraws:N0} seeded battles in {Result.Elapsed.TotalMilliseconds:0} ms",
                    style: TextStyle.Muted),
                .. Result.Rows.Select(r => new ForecastLine(r.Percent, r.Forecast.Troops, r.Forecast.Win, r.Forecast.WinLow, r.Forecast.WinHigh)),
                Text(Result.Smallest is { } n
                    ? $"About {Look.Number(n)} troops in your mix win 9 times in 10."
                    : "Even twelve times their army doesn't win 9 times in 10.", style: TextStyle.Muted),
            ]));
}

/// <summary>One share of the army in the forecast.</summary>
public sealed partial record ForecastLine(int Percent, long Troops, double Win, double WinLow, double WinHigh) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(spacing: 8, children: [
            SizedBox(width: 46, child: Text($"{Percent}%", style: TextStyle.Muted)),
            Expanded(Text($"{Look.Number(Troops)} troops").Class("tabular")),
            Text($"win {Look.Percent(Win)}").Class(Win >= 0.5 ? "tabular good" : "tabular bad"),
            Text($"({Look.Percent(WinLow)}–{Look.Percent(WinHigh)})", style: TextStyle.Muted with { Size = 12 }).Class("tabular"),
        ]);
}

/// <summary>The troops at home, by type and tier.</summary>
public sealed partial record TroopTable(IReadOnlyList<TroopRow> Rows) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            Label("Troops at home"),
            .. Rows.Select(r => new TroopLine(r.Type.ToString(), $"T{r.Tier}" + (r.Truegold > 0 ? $" · TG{r.Truegold}" : ""), Look.Number(r.Count))),
            Rows.Count == 0 ? Text("Nobody is home.", style: TextStyle.Muted) : null,
        ]);
}

/// <summary>One line of a troop table.</summary>
public sealed partial record TroopLine(string Type, string Tier, string Count) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(spacing: 8, children: [
            SizedBox(width: 90, child: Text(Type)),
            SizedBox(width: 70, child: Text(Tier, style: TextStyle.Muted)),
            Expanded(Align(Alignment.CenterRight, Text(Count).Class("tabular"))),
        ]);
}

/// <summary>The town's bonuses per troop type, as a small grid.</summary>
public sealed partial record BonusTable(Bonuses Bonuses) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            new BonusLine("Bonuses", "Atk", "Def", "Leth", "HP", true),
            .. Enum.GetValues<TroopType>().Select(type =>
            {
                var e = Bonuses.Effective(type);
                return new BonusLine(type.ToString(), $"{e.Attack:0}%", $"{e.Defense:0}%", $"{e.Lethality:0}%", $"{e.Health:0}%", false);
            }),
        ]);
}

/// <summary>One line of the bonus grid. The head line uses micro-labels.</summary>
public sealed partial record BonusLine(string Type, string Attack, string Defence, string Lethality, string Health, bool Head) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(children: [
            SizedBox(width: 90, child: Head ? Label(Type) : Text(Type)),
            Expanded(Align(Alignment.CenterRight, Text(Attack).Class(Head ? "ui-label" : "tabular"))),
            Expanded(Align(Alignment.CenterRight, Text(Defence).Class(Head ? "ui-label" : "tabular"))),
            Expanded(Align(Alignment.CenterRight, Text(Lethality).Class(Head ? "ui-label" : "tabular"))),
            Expanded(Align(Alignment.CenterRight, Text(Health).Class(Head ? "ui-label" : "tabular"))),
        ]);
}
