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
                new Stat("At home", Look.Short(Town.Home), Look.Icon("banner")),
                new Stat("Power", Look.Short(Town.Power), Look.Icon("crown")),
                new Stat("Kills", Look.Short(Town.Kills), Look.Icon("swords")),
                new Stat("Walls", $"{Town.Walls} of 5", Look.Icon("tower")),
                new Stat("Record", $"{Town.Wins}–{Town.Losses}", Look.Icon("shield")),
            ]),
            Attack,
            new TroopTable(Town.Troops, Town.Drill),
        ]));
    }
}

/// <summary>
/// The attack controls. Each button appears enabled only when the server would accept the march, and the forecast
/// of the battle streams in after the panel.
/// </summary>
public sealed partial record AttackPanel(bool Allowed, int FreeSlots, string Url, Widget Forecast, bool CanPropose, string ProposeUrl) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
            Row(spacing: 8, children: [
                Button("Send 25%", onPressed: Allowed ? Post(Url + "/25") : null, variant: ButtonVariant.Outline),
                Button("Send 50%", onPressed: Allowed ? Post(Url + "/50") : null, variant: ButtonVariant.Outline),
                Button("Send all", onPressed: Allowed ? Post(Url + "/100") : null),
            ]),
            Row(spacing: 8, children: [
                Expanded(Text("Or plan a joint attack, and your alliance can pledge troops to it.", style: TextStyle.Muted)),
                Button("Propose a war plan", onPressed: CanPropose ? Post(ProposeUrl) : null, variant: ButtonVariant.Accent),
            ]),
            Text($"{FreeSlots} of {World.MarchSlots} march slots free. A march's troops are away until they return.", style: TextStyle.Muted),
            Forecast,
        ]);

    public static AttackPanel For(Snapshot s, TownView own, TownView target, string token, Forecasts forecasts) => new(
        World.CanAttack(own, target, s),
        World.MarchSlots - s.Marches.Count(m => m.OwnerId == own.Id),
        $"/play/{token}/attack/{target.Id}",
        Deferred($"forecast-{target.Id}", ct => forecasts.For(own, target, ct), f => new ForecastView(f), new ForecastPlaceholder()),
        World.CanPropose(own, target, s),
        $"/play/{token}/plans/propose/{target.Id}");
}

/// <summary>Grey bars where the forecast will appear, the same size as the forecast.</summary>
public sealed partial record ForecastPlaceholder : Component
{
    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.All(10), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Text("Simulating battles…", style: TextStyle.Muted),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton"),
                SizedBox(height: 14).Class("skeleton short"),
            ])).Class("forecast");
}

/// <summary>The forecast: the chance to win with each share of the army, and the smallest army that wins 9 times in 10.</summary>
public sealed partial record ForecastView(ForecastResult Result) : Component
{
    protected override Widget Build(BuildContext context) =>
        Container(padding: EdgeInsets.All(10), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, children: [
                Text($"Forecast from {Result.Draws * Result.Rows.Length + Result.SearchDraws:N0} seeded battles in {Result.Elapsed.TotalMilliseconds:0} ms",
                    style: TextStyle.Muted),
                .. Result.Rows.Select(r => new ForecastLine(r.Percent, r.Forecast.Troops, r.Forecast.Win, r.Forecast.WinLow, r.Forecast.WinHigh)),
                Text(Result.Smallest is { } n
                    ? $"About {Look.Number(n)} troops in your mix win 9 times in 10."
                    : "Even twelve times their army doesn't win 9 times in 10.", style: TextStyle.Muted),
            ])).Class("forecast");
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
