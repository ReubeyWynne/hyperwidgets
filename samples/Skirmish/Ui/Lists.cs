using Skirmish.Game;

namespace Skirmish.Ui;

// The lists in the side column. Each panel and each row is a compiled component, so a render copies stored text
// and fills in a few strings. The rows are keyed, so the page's live stream can compare them one by one.

/// <summary>The marches to and from the player's town, soonest first.</summary>
public sealed partial record MarchesPanel(IReadOnlyList<MarchRow> Rows) : Component
{
    public override string? Key => "marches";

    protected override Widget Build(BuildContext context) =>
        Panel("Marches", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            Rows.Count == 0 ? Text("No marches to or from your town.", style: TextStyle.Muted) : null,
            .. Rows,
        ]));

    public static MarchesPanel For(Snapshot s, TownView own) => new([
        .. s.Marches
            .Where(m => m.OwnerId == own.Id || (m.ToId == own.Id && m.Phase == MarchPhase.Outbound))
            .OrderBy(m => m.ArriveMs)
            .Select(m =>
            {
                var incoming = m.OwnerId != own.Id;
                var other = s.Town(incoming || m.Phase == MarchPhase.Returning ? m.FromId : m.ToId)?.Name ?? "a ruin";
                var label = incoming ? $"{other} attacks you" : m.Phase == MarchPhase.Outbound ? $"To {other}" : $"Back from {other}";
                return new MarchRow(m.Id, label, incoming, m.Troops, m.ArriveMs);
            }),
    ]);
}

/// <summary>One march. The countdown runs in the browser from the page's clock signals.</summary>
public sealed partial record MarchRow(int Id, string Label, bool Incoming, long Troops, long ArriveMs) : Component
{
    public override string? Key => $"march-row-{Id}";

    protected override Widget Build(BuildContext context)
    {
        var arrive = ArriveMs;
        return Row(spacing: 8, children: [
            Expanded(Text(Label).Class(Incoming ? "incoming" : "outgoing")),
            Text(Look.Short(Troops), style: TextStyle.Muted).Class("tabular"),
            SizedBox(width: 44, child: Align(Alignment.CenterRight,
                Text(() => $"{Math.Max(0, Math.Ceiling((arrive - GamePage.Time.Now - GamePage.Time.Skew) / 1000))} s").Class("tabular"))),
        ]);
    }
}

/// <summary>The player's own battle reports, then the latest battles across the kingdom.</summary>
public sealed partial record ReportsPanel(IReadOnlyList<ReportRow> Mine, IReadOnlyList<ReportRow> Feed) : Component
{
    public override string? Key => "reports";

    protected override Widget Build(BuildContext context) =>
        Panel("Battle reports", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
            Label("Yours"),
            Mine.Count == 0 ? Text("You haven't fought yet.", style: TextStyle.Muted) : null,
            .. Mine,
            SizedBox(height: 8),
            Label("Across the kingdom"),
            .. Feed,
        ]));

    public static ReportsPanel For(Snapshot s, TownView own, string token) => new(
        [.. s.Reports.Where(r => r.AttackerId == own.Id || r.DefenderId == own.Id).Take(5).Select(r => ReportRow.From(r, token, "mine"))],
        [.. s.Reports.Take(6).Select(r => ReportRow.From(r, token, "feed"))]);
}

/// <summary>One battle in a list. Selecting it opens the report in the side panel.</summary>
public sealed partial record ReportRow(string RowKey, string Title, bool AttackerWon, string Losses, string Url) : Component
{
    public override string? Key => RowKey;

    protected override Widget Build(BuildContext context) =>
        RawButton(
            Row(spacing: 6, children: [
                Text(AttackerWon ? "⚔" : "⛨").Class(AttackerWon ? "won" : "held"),
                Expanded(Text(Title)),
                Text(Losses, style: TextStyle.Muted).Class("tabular"),
            ]),
            onPressed: Post(Url))
        .Class("row-button");

    public static ReportRow From(ReportView r, string token, string list) => new(
        $"report-{list}-{r.Id}",
        $"{r.AttackerName} → {r.DefenderName}",
        r.AttackerWon,
        $"−{Look.Short(r.AttackerStart.Total - r.AttackerLeft.Total)} / −{Look.Short(r.DefenderStart.Total - r.DefenderLeft.Total)}",
        $"/play/{token}/report/{r.Id}");
}

/// <summary>The towns with the most kills.</summary>
public sealed partial record Leaderboard(IReadOnlyList<LeaderRow> Rows) : Component
{
    public override string? Key => "leaderboard";

    protected override Widget Build(BuildContext context) =>
        Panel("Most kills", Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [.. Rows]));

    public static Leaderboard For(Snapshot s, TownView own, string token) => new([
        .. s.Towns.OrderByDescending(t => t.Kills).Take(8).Select((t, i) => new LeaderRow(i + 1, t, t.Id == own.Id, token)),
    ]);
}

/// <summary>One town on the leaderboard. Selecting it scrolls the map to the town and opens its card.</summary>
public sealed partial record LeaderRow(int Rank, TownView Town, bool IsOwn, string Token) : Component
{
    public override string? Key => $"leader-{Town.Id}";

    protected override Widget Build(BuildContext context) =>
        RawButton(
            Row(spacing: 8, children: [
                SizedBox(width: 18, child: Text($"{Rank}", style: TextStyle.Muted)),
                new AllianceChip(Town.Alliance),
                Expanded(Text(Town.Name)),
                IsOwn ? Label("You") : Town.Online ? StatusDot(Status.Success, "Online") : null,
                Text(Look.Short(Town.Kills)).Class("tabular"),
            ]),
            onPressed: TownActions.Select(Town, Token))
        .Class(IsOwn ? "row-button own" : "row-button");
}

/// <summary>Actions that more than one component sends.</summary>
public static partial class TownActions
{
    /// <summary>Scrolls the map to a town and asks the server to select it.</summary>
    public static Expr Select(TownView town, string token)
    {
        var (x, y) = Iso.TownCentre(town.X, town.Y);
        double cx = Math.Round(x, 1), cy = Math.Round(y, 1);
        var url = $"/play/{token}/select/{town.Id}";
        return Js(() =>
        {
            Plugins.FocusOn(MapView.Cam, cx, cy);
            Post(url);
        });
    }
}
