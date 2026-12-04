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

    public static FindTownList For(Snapshot s, string token) => new([.. Sorted(s).Select(t => new FindTownRow(t, token))]);

    /// <summary>The keys of the rows in the order that the list shows them, for the live stream.</summary>
    public static IEnumerable<string> Keys(Snapshot s) => Sorted(s).Select(t => t.SearchKey);

    private static IEnumerable<TownView> Sorted(Snapshot s) => s.Towns.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase);
}

/// <summary>One town in the search list. It hides itself when the query matches neither its name nor its alliance.</summary>
public sealed partial record FindTownRow(TownView Town, string Token) : Component
{
    public override string? Key => Town.SearchKey;

    protected override Widget Build(BuildContext context)
    {
        var haystack = $"{Town.Name} {Town.Alliance.Tag}".ToLowerInvariant();
        return Button(
                Row(spacing: 8, children: [
                    new AllianceChip(Town.Alliance),
                    Expanded(Text(Town.Name)),
                    Text($"{Look.Short(Town.Home)} troops", style: TextStyle.Muted).Class("tabular"),
                ]),
                onPressed: TownActions.Select(Town, Token),
                variant: ButtonVariant.Ghost,
                command: Command.Close(FindTown.DialogKey))
            .Class("find-row")
            .Show(() => FindTown.Query.Value == "" || haystack.Contains(FindTown.Query.Value.Trim().ToLower()));
    }
}
