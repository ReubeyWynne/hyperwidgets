using Skirmish.Game;

namespace Skirmish.Ui;

// Small compiled components that the panels share. Each one takes plain strings, so its template has short holes.

/// <summary>An icon beside a micro-label over a number with digits of equal width. The icon is a mask from <see cref="Look.Icon"/>.</summary>
public sealed partial record Stat(string Caption, string Value, string Icon) : Component
{
    protected override Widget Build(BuildContext context) =>
        Row(mainAxisSize: MainAxisSize.Min, spacing: 7, children: [
            SizedBox(width: 20, height: 20).Class("icon").Var("--icon", Icon),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, children: [
                Label(Caption),
                Text(Value, style: TextStyle.Title).Class("tabular"),
            ]),
        ]).Class("stat");
}

/// <summary>A <see cref="Stat"/> whose number reads a signal, for numbers that the live stream patches as signals.</summary>
public sealed partial record LiveStat(string Caption, Signal<string> Value, string Icon) : Component
{
    protected override Widget Build(BuildContext context)
    {
        var value = Value;
        return Row(mainAxisSize: MainAxisSize.Min, spacing: 7, children: [
            SizedBox(width: 20, height: 20).Class("icon").Var("--icon", Icon),
            Column(crossAxisAlignment: CrossAxisAlignment.Start, children: [
                Label(Caption),
                Text(() => value.Value, style: TextStyle.Title).Class("tabular"),
            ]),
        ]).Class("stat");
    }
}

/// <summary>An alliance's tag in its own colour. The colour is a custom property, so every alliance shares one template.</summary>
public sealed partial record AllianceChip(Alliance Alliance) : Component
{
    protected override Widget Build(BuildContext context) =>
        Text(Alliance.Tag).Class("chip").Var("--tint", Alliance.Colour).Attr("title", Alliance.Name);
}

/// <summary>
/// Keyed rows that the live stream patches one at a time. The rows sit alone in their keyed column, so a new row goes
/// in after the row before it. The note for an empty list sits after the column, and CSS hides it while the column
/// has rows, so the first or last row needs no other patch.
/// </summary>
public static class RowList
{
    public static Widget Rows(string key, IReadOnlyList<Widget?> rows, double spacing = 2) =>
        Column(key: key, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: spacing, children: [.. rows]).Class("rows");

    public static Widget WithEmptyNote(Widget rows, string note) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [rows, Text(note, style: TextStyle.Muted).Class("empty-note")]);
}
