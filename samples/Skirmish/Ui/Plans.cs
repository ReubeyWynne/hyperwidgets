using Skirmish.Game;

namespace Skirmish.Ui;

// War plans: an alliance's shared attacks. A plan moves from proposed to scheduled to launched to resolved, members
// pledge a share of their armies, and each control appears enabled only when its action is allowed.

/// <summary>How a plan's state looks: a status colour and its words.</summary>
public static class PlanLook
{
    public static Status Status(PlanState state) => state switch
    {
        PlanState.Scheduled or PlanState.Launched => Hyper.UI.Status.Warning,
        PlanState.Resolved => Hyper.UI.Status.Success,
        PlanState.Cancelled => Hyper.UI.Status.Danger,
        _ => Hyper.UI.Status.Neutral,
    };

    public static string Word(PlanState state) => state.ToString();

    /// <summary>The value of the board's filter that shows this plan, besides "all" and "mine".</summary>
    public static string Filter(PlanState state) => state switch
    {
        PlanState.Proposed or PlanState.Scheduled => "open",
        _ => state.ToString().ToLowerInvariant(),
    };

    public static string Outcome(PlanView p) => p.State switch
    {
        PlanState.Launched => $"{p.Won} won, {p.Lost} lost so far",
        PlanState.Resolved => p.Won + p.Lost == 0 ? "Nobody marched" : $"{p.Won} won, {p.Lost} lost · {Look.Short(p.Kills)} killed, {Look.Short(p.Losses)} lost",
        PlanState.Cancelled => "Cancelled by its author",
        _ => $"{p.Pledges.Length} pledged · {Look.Short(p.PledgedTroops)} troops",
    };
}

/// <summary>The alliance's open plans in the side column, with a button that opens the whole board.</summary>
public sealed partial record PlansPanel(IReadOnlyList<PlanRow> Rows) : Component
{
    public override string? Key => "plans";

    protected override Widget Build(BuildContext context) =>
        Panel("War plans",
            trailing: Button("Board", variant: ButtonVariant.Ghost, command: Command.ShowModal(PlanBoard.DialogKey)),
            child: RowList.WithEmptyNote(List(Rows), "No open plans. Propose one from a rival town's card."));

    private static Widget List(IReadOnlyList<Widget?> rows) => RowList.Rows("plan-rows", rows);

    /// <summary>The rows as a live list, so that a pledge sends the one plan that changed.</summary>
    public static LiveList Live(Snapshot s, TownView own, string token)
    {
        var rows = RowsFor(s, own, token);
        return LiveList.Of("plan-rows", () => List(rows), rows, r => r.Key!, r => r);
    }

    public static PlansPanel For(Snapshot s, TownView own, string token) => new(RowsFor(s, own, token));

    private static PlanRow[] RowsFor(Snapshot s, TownView own, string token) =>
        [.. s.Plans.Where(p => p.Alliance == own.Alliance && p.State is not (PlanState.Resolved or PlanState.Cancelled))
            .Select(p => PlanRow.From(p, own, token, "side"))];
}

/// <summary>One plan in a list. Selecting it opens the plan in the side panel.</summary>
public sealed partial record PlanRow(string RowKey, string Target, Alliance TargetAlliance, Status Status, string State, string Detail,
    bool Mine, long LaunchAtMs, bool Counting, string Url, bool InBoard) : Component
{
    public override string? Key => RowKey;

    protected override Widget Build(BuildContext context)
    {
        var launch = LaunchAtMs;
        return RawButton(
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [
                    Row(spacing: 8, children: [
                        new AllianceChip(TargetAlliance),
                        Expanded(Text(Target, style: TextStyle.Title)),
                        StatusDot(Status, State),
                    ]),
                    Row(spacing: 8, children: [
                        Expanded(Text(Detail, style: TextStyle.Muted)),
                        Mine ? Label("Pledged") : null,
                        Counting
                            ? Text(() => $"in {Math.Max(0, Math.Ceiling((launch - GamePage.Time.Now - GamePage.Time.Skew) / 1000))} s").Class("tabular")
                            : null,
                    ]),
                ]),
                onPressed: Post(Url),
                command: InBoard ? Command.Close(PlanBoard.DialogKey) : null)
            .Class("row-button plan-row");
    }

    public static PlanRow From(PlanView p, TownView own, string token, string list) => new(
        $"plan-{list}-{p.Id}", p.TargetName, p.TargetAlliance, PlanLook.Status(p.State), PlanLook.Word(p.State), PlanLook.Outcome(p),
        p.PledgeOf(own.Id) is not null, p.LaunchAtMs ?? 0, p.State == PlanState.Scheduled, $"/play/{token}/plan/{p.Id}", list == "board");
}

/// <summary>
/// Every plan of the player's alliance, in a dialog with filters. The filters run in the browser: each row shows or
/// hides itself from one signal, so switching a filter sends no request.
/// </summary>
public sealed partial record PlanBoard(PlanBoardList List) : Component
{
    public const string DialogKey = "plan-board";

    /// <summary>The board's filter: all, open, launched, resolved, cancelled or mine.</summary>
    public static readonly Signal<string> Filter = new("_planFilter");

    protected override Widget Build(BuildContext context) =>
        Dialog(DialogKey, "War plans",
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Wrap(spacing: Space.Xs, runSpacing: Space.Xs, children: [
                    FilterChip("All", "all"),
                    FilterChip("Open", "open"),
                    FilterChip("Launched", "launched"),
                    FilterChip("Resolved", "resolved"),
                    FilterChip("Cancelled", "cancelled"),
                    FilterChip("Mine", "mine"),
                ]).Attr("role", "group").Attr("aria-label", "Filter plans"),
                List,
            ]));

    private static Widget FilterChip(string label, string value) =>
        Button(label, onPressed: Js(() => Filter.Value = value), variant: ButtonVariant.Outline)
            .ClassWhen("selected", () => Filter.Value == value)
            .AttrFrom("aria-pressed", () => Filter.Value == value);
}

/// <summary>The board's rows. The list is a live key, so plans change while the dialog is open.</summary>
public sealed partial record PlanBoardList(IReadOnlyList<PlanBoardRow> Rows) : Component
{
    public override string? Key => "plan-board-list";

    protected override Widget Build(BuildContext context) =>
        RowList.WithEmptyNote(List(Rows), "Your alliance hasn't planned anything yet.").Class("find-list");

    private static Widget List(IReadOnlyList<Widget?> rows) => RowList.Rows("plan-board-rows", rows);

    /// <summary>The rows as a live list, so that plans change one at a time while the dialog is open.</summary>
    public static LiveList Live(Snapshot s, TownView own, string token)
    {
        var rows = RowsFor(s, own, token);
        return LiveList.Of("plan-board-rows", () => List(rows), rows, r => r.Key!, r => r);
    }

    public static PlanBoardList For(Snapshot s, TownView own, string token) => new(RowsFor(s, own, token));

    private static PlanBoardRow[] RowsFor(Snapshot s, TownView own, string token) =>
        [.. s.Plans.Where(p => p.Alliance == own.Alliance).Select(p => new PlanBoardRow(PlanRow.From(p, own, token, "board"), PlanLook.Filter(p.State)))];
}

/// <summary>One plan on the board. It shows itself when the filter is "all", its state, or "mine" for a plan that the player joined.</summary>
public sealed partial record PlanBoardRow(PlanRow Row, string State) : Component
{
    public override string? Key => $"plan-board-row-{Row.RowKey}";

    protected override Widget Build(BuildContext context)
    {
        var state = State;
        var mine = Row.Mine;
        return Container(child: Row)
            .Attr("data-plan-state", state)
            .Show(() => PlanBoard.Filter.Value == "all" || PlanBoard.Filter.Value == state || (PlanBoard.Filter.Value == "mine" && mine));
    }
}

/// <summary>
/// A selected plan: its target, its progress through the four states, who pledged what, and the controls. Pledging is
/// open to the alliance while the plan is open, and only the author can schedule, launch or cancel it.
/// </summary>
public sealed partial record PlanCard(PlanView Plan, TownView Own, string Token) : Component
{
    protected override Widget Build(BuildContext context)
    {
        var url = $"/play/{Token}/plans/{Plan.Id}";
        var isAuthor = Plan.AuthorId == Own.Id;
        var pledge = Plan.PledgeOf(Own.Id);
        var launch = Plan.LaunchAtMs ?? 0;
        var scheduled = Plan.State == PlanState.Scheduled;
        return Panel("War plan",
            trailing: Button("Close", onPressed: Post($"/play/{Token}/select/none"), variant: ButtonVariant.Ghost),
            child: Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
                Row(spacing: 8, children: [
                    new AllianceChip(Plan.TargetAlliance),
                    Expanded(Text(Plan.TargetName, style: TextStyle.Title)),
                    StatusDot(PlanLook.Status(Plan.State), PlanLook.Word(Plan.State)),
                ]),
                new PlanSteps(Plan.State),
                Text($"Proposed by {Plan.AuthorName}. {PlanLook.Outcome(Plan)}.", style: TextStyle.Muted),
                scheduled
                    ? Text(() => $"Launches in {Math.Max(0, Math.Ceiling((launch - GamePage.Time.Now - GamePage.Time.Skew) / 1000))} s").Class("tabular launch-countdown")
                    : null,
                Label("Pledges"),
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 3, children: [
                    .. Plan.Pledges.Select(p => new PledgeLine(p.Name, $"{p.Percent}%", Look.Number(p.Troops), p.TownId == Own.Id)),
                ]),
                Plan.IsOpen ? Label(pledge is null ? "Pledge your army" : $"You pledged {pledge.Percent}%") : null,
                Plan.IsOpen
                    ? Wrap(spacing: Space.Xs, runSpacing: Space.Xs, children: [
                        Button("25%", onPressed: Plan.CanPledge(Own) ? Post(url + "/pledge/25") : null, variant: ButtonVariant.Outline),
                        Button("50%", onPressed: Plan.CanPledge(Own) ? Post(url + "/pledge/50") : null, variant: ButtonVariant.Outline),
                        Button("100%", onPressed: Plan.CanPledge(Own) ? Post(url + "/pledge/100") : null, variant: ButtonVariant.Outline),
                        Button("Withdraw", onPressed: Plan.CanWithdraw(Own) ? Post(url + "/withdraw") : null, variant: ButtonVariant.Ghost),
                    ])
                    : null,
                isAuthor && Plan.IsOpen
                    ? Wrap(spacing: Space.Xs, runSpacing: Space.Xs, children: [
                        Button("Launch in 30 s", onPressed: Plan.CanSchedule(Own) ? Post(url + "/schedule/30") : null, variant: ButtonVariant.Outline),
                        Button("Launch now", onPressed: Plan.CanLaunch(Own) ? Post(url + "/launch") : null),
                        Button("Cancel plan", onPressed: Plan.CanCancel(Own) ? Post(url + "/cancel") : null, variant: ButtonVariant.Danger),
                    ])
                    : null,
            ]));
    }
}

/// <summary>The four steps of a plan, with the steps that it has reached filled in. A cancelled plan shows no progress.</summary>
public sealed partial record PlanSteps(PlanState State) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(spacing: 4, children: [
            Expanded(Step("Proposed", State != PlanState.Cancelled)),
            Expanded(Step("Scheduled", State is PlanState.Scheduled or PlanState.Launched or PlanState.Resolved)),
            Expanded(Step("Launched", State is PlanState.Launched or PlanState.Resolved)),
            Expanded(Step("Resolved", State == PlanState.Resolved)),
        ]).Attr("aria-label", $"Plan progress: {State}");

    private static Widget Step(string label, bool reached) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 4, children: [
            SizedBox(height: 3).Class(reached ? "step-bar reached" : "step-bar"),
            Label(label),
        ]);
}

/// <summary>One pledge on a plan.</summary>
public sealed partial record PledgeLine(string Town, string Percent, string Troops, bool IsOwn) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(spacing: 8, children: [
            Expanded(Text(Town).Class(IsOwn ? "own-name" : "town-name")),
            SizedBox(width: 50, child: Text(Percent, style: TextStyle.Muted).Class("tabular")),
            SizedBox(width: 80, child: Align(Alignment.CenterRight, Text(Troops).Class("tabular"))),
        ]);
}
