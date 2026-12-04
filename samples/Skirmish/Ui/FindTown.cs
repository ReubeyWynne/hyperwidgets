using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// A search dialog over every town, opened from the top bar or with Ctrl+K or ⌘K. Typing filters the list in the
/// browser, and choosing a town scrolls the map to it and selects it. The list is keyed, so the live stream adds new
/// players' towns while the dialog is open.
/// </summary>
public sealed partial record FindTown(FindTownList List) : Component
{
    public const string DialogKey = "find-town";

    /// <summary>What the player has typed. The name starts with an underscore, so Datastar keeps it out of requests.</summary>
    public static readonly Signal<string> Query = new("_findTown");

    protected override Widget Build(BuildContext context) =>
        Dialog(DialogKey, "Find a town",
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                TextField(Query, placeholder: "Name or alliance", autocomplete: "off").Attr("autofocus"),
                List,
            ]));
}

/// <summary>Every town, sorted by name.</summary>
public sealed partial record FindTownList(IReadOnlyList<FindTownRow> Rows) : Component
{
    public override string? Key => "find-town-list";

    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, children: [.. Rows]).Class("find-list");

    public static FindTownList For(Snapshot s, string token) => new([.. Sorted(s).Select(t => FindTownRow.From(t, token))]);

    /// <summary>The rows as a live list, so that a change to a town's troops sends that town's row.</summary>
    public static LiveList Live(Snapshot s, string token) =>
        LiveList.Of("find-town-list", () => For(s, token), Sorted(s), t => $"find-{t.Id}", t => FindTownRow.From(t, token));

    private static IEnumerable<TownView> Sorted(Snapshot s) => s.Towns.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase);
}

/// <summary>One town in the search list. It hides itself when the query matches neither its name nor its alliance.</summary>
public sealed partial record FindTownRow(int TownId, string Town, Alliance Alliance, Expr Select) : Component
{
    public override string? Key => $"find-{TownId}";

    public static FindTownRow From(TownView town, string token) =>
        new(town.Id, town.Name, town.Alliance, TownActions.Select(town, token));

    protected override Widget Build(BuildContext context)
    {
        var haystack = $"{Town} {Alliance.Tag}".ToLowerInvariant();
        var troops = Troops.Of(TownId);
        return Button(
                Row(spacing: 8, children: [
                    new AllianceChip(Alliance),
                    Expanded(Text(Town)),
                    Text(() => troops.Value + " troops", style: TextStyle.Muted).Class("tabular"),
                ]),
                onPressed: Select,
                variant: ButtonVariant.Ghost,
                command: Command.Close(FindTown.DialogKey))
            .Class("find-row")
            .Show(() => FindTown.Query.Value == "" || haystack.Contains(FindTown.Query.Value.Trim().ToLower()));
    }
}
