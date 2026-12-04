using Skirmish.Game;

namespace Skirmish.Ui;

// The lists in the side column. Each panel and each row is a compiled component, so a render copies stored text
// and fills in a few strings. The rows are keyed, so the page's live stream can compare them one by one.

/// <summary>The marches to and from the player's town, soonest first.</summary>
public sealed partial record MarchesPanel(IReadOnlyList<MarchRow> Rows) : Component
{
    public override string? Key => "marches";

    protected override Widget Build(BuildContext context) =>
        Panel("Marches", RowList.WithEmptyNote(List(Rows), "No marches to or from your town."));

    private static Widget List(IReadOnlyList<Widget?> rows) => RowList.Rows("march-rows", rows, spacing: 6);

    /// <summary>The rows as a live list, so that a march that starts or ends sends one row.</summary>
    public static LiveList Live(Snapshot s, TownView own)
    {
        var rows = RowsFor(s, own);
        return LiveList.Of("march-rows", () => List(rows), rows, r => r.Key!, r => r);
    }

    public static MarchesPanel For(Snapshot s, TownView own) => new(RowsFor(s, own));

    private static MarchRow[] RowsFor(Snapshot s, TownView own) => [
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
    ];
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
            RowList.WithEmptyNote(MineList(Mine), "You haven't fought yet."),
            SizedBox(height: 8),
            Label("Across the kingdom"),
            FeedList(Feed),
        ]));

    private static Widget MineList(IReadOnlyList<Widget?> rows) => RowList.Rows("reports-mine", rows);

    private static Widget FeedList(IReadOnlyList<Widget?> rows) => RowList.Rows("reports-feed", rows);

    /// <summary>The two lists as live lists. A report never changes, so a battle sends its new row and removes the oldest.</summary>
    public static LiveList[] Live(Snapshot s, TownView own, string token)
    {
        return [
            LiveList.Of("reports-mine", () => MineList(MineFor(s, own, token)), MineOf(s, own), r => $"report-mine-{r.Id}", r => ReportRow.From(r, token, "mine")),
            LiveList.Of("reports-feed", () => FeedList(FeedFor(s, token)), s.Reports.Take(6), r => $"report-feed-{r.Id}", r => ReportRow.From(r, token, "feed")),
        ];
    }

    public static ReportsPanel For(Snapshot s, TownView own, string token) => new(MineFor(s, own, token), FeedFor(s, token));

    private static IEnumerable<ReportView> MineOf(Snapshot s, TownView own) =>
        s.Reports.Where(r => r.AttackerId == own.Id || r.DefenderId == own.Id).Take(5);

    private static ReportRow[] MineFor(Snapshot s, TownView own, string token) => [.. MineOf(s, own).Select(r => ReportRow.From(r, token, "mine"))];

    private static ReportRow[] FeedFor(Snapshot s, string token) => [.. s.Reports.Take(6).Select(r => ReportRow.From(r, token, "feed"))];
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

    protected override Widget Build(BuildContext context) => Panel("Most kills", List(Rows));

    private static Widget List(IReadOnlyList<Widget?> rows) => RowList.Rows("leader-rows", rows);

    /// <summary>The rows as a live list. A change of rank moves the rows that changed places, not the whole board.</summary>
    public static LiveList Live(Snapshot s, TownView own, string token) =>
        LiveList.Of("leader-rows", () => List(RowsFor(s, own, token)), Ranked(s), r => $"leader-{r.Town.Id}",
            r => LeaderRow.From(r.Rank, r.Town, r.Town.Id == own.Id, token));

    private static IEnumerable<(int Rank, TownView Town)> Ranked(Snapshot s) =>
        s.Towns.OrderByDescending(t => t.Kills).Take(8).Select((t, i) => (i + 1, t));

    public static Leaderboard For(Snapshot s, TownView own, string token) => new(RowsFor(s, own, token));

    private static LeaderRow[] RowsFor(Snapshot s, TownView own, string token) =>
        [.. Ranked(s).Select(r => LeaderRow.From(r.Rank, r.Town, r.Town.Id == own.Id, token))];
}

/// <summary>One town on the leaderboard. Selecting it scrolls the map to the town and opens its card.</summary>
/// <remarks>
/// The row holds only what it shows, not the whole town view, so a change to the town's troops leaves the row equal
/// to the last one and the live stream skips it.
/// </remarks>
public sealed partial record LeaderRow(int Rank, int TownId, Alliance Alliance, string Town, bool IsOwn, bool Online, string Kills, Expr Select) : Component
{
    public override string? Key => $"leader-{TownId}";

    protected override Widget Build(BuildContext context) =>
        RawButton(
            Row(spacing: 8, children: [
                SizedBox(width: 18, child: Text($"{Rank}", style: TextStyle.Muted)),
                new AllianceChip(Alliance),
                Expanded(Text(Town)),
                IsOwn ? Label("You") : Online ? StatusDot(Status.Success, "Online") : null,
                Text(Kills).Class("tabular"),
            ]),
            onPressed: Select)
        .Class(IsOwn ? "row-button own" : "row-button");

    public static LeaderRow From(int rank, TownView town, bool isOwn, string token) =>
        new(rank, town.Id, town.Alliance, town.Name, isOwn, town.Online, Look.Short(town.Kills), TownActions.Select(town, token));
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
