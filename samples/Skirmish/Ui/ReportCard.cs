using Skirmish.Game;
using static Hyper.SvgNode;

namespace Skirmish.Ui;

/// <summary>A battle report: who fought, who won, both armies by round, and the losses on each side.</summary>
public sealed partial record ReportCard(ReportView Report, int OwnId, string Token) : Component
{
    protected override Widget Build(BuildContext context)
    {
        var inIt = Report.AttackerId == OwnId || Report.DefenderId == OwnId;
        // Good news for the player who reads it, or for the attacker when the player wasn't in the battle.
        var good = Report.DefenderId == OwnId ? !Report.AttackerWon : Report.AttackerWon;
        return Panel("Battle report",
            trailing: Button("Close", onPressed: Send(new ClearSelection(Token)), variant: ButtonVariant.Ghost),
            child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Wrap(spacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                    new AllianceChip(Report.AttackerAlliance), Text(Report.AttackerName, style: TextStyle.Title),
                    Text("attacked", style: TextStyle.Muted),
                    new AllianceChip(Report.DefenderAlliance), Text(Report.DefenderName, style: TextStyle.Title),
                ]),
                Text(Report.AttackerWon ? $"{Report.AttackerName} won in {Report.Rounds} rounds." : $"{Report.DefenderName} held in {Report.Rounds} rounds.",
                    style: TextStyle.Title).Class(good ? "good" : "bad"),
                Label("Troops by round"),
                Chart(Report),
                new LossTable("Attacker", Report.AttackerStart, Report.AttackerLeft),
                new LossTable("Defender", Report.DefenderStart, Report.DefenderLeft),
                inIt ? null : Text("You weren't in this battle.", style: TextStyle.Muted),
            ]));
    }

    /// <summary>Both armies' totals by round, as two lines in the alliances' colours.</summary>
    private static Widget Chart(ReportView r)
    {
        const double w = 350, h = 120;
        var max = Math.Max(1, Math.Max(r.AttackerCurve.FirstOrDefault(), r.DefenderCurve.FirstOrDefault()));
        string Line(long[] curve) => Points(curve.Select((v, i) => (i * w / Math.Max(1, curve.Length - 1), h - 4 - v * (h - 8) / max)));
        return Svg(w, h, [
            Rect(0, 0, w, h, ("class", "chart-frame")),
            El("polyline", [("points", Line(r.AttackerCurve)), ("class", "chart-line"), ("stroke", r.AttackerAlliance.Colour)]),
            El("polyline", [("points", Line(r.DefenderCurve)), ("class", "chart-line dashed"), ("stroke", r.DefenderAlliance.Colour)]),
        ], viewBox: $"0 0 {w} {h}").Class("chart");
    }
}

/// <summary>One side's troops before and after the battle, by type.</summary>
public sealed partial record LossTable(string Side, Army Start, Army Left) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 3, children: [
            Label(Side),
            .. Enum.GetValues<TroopType>().Select(t => new LossLine(
                t.ToString(), $"{Look.Number(Start[t])} → {Look.Number(Left[t])}", $"−{Look.Number(Start[t] - Left[t])}")),
        ]);
}

/// <summary>One troop type in a loss table.</summary>
public sealed partial record LossLine(string Type, string Change, string Lost) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(spacing: 8, children: [
            SizedBox(width: 90, child: Text(Type)),
            Expanded(Text(Change, style: TextStyle.Muted).Class("tabular")),
            Text(Lost).Class("tabular bad"),
        ]);
}
