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

/// <summary>An alliance's tag in its own colour. The colour is a custom property, so every alliance shares one template.</summary>
public sealed partial record AllianceChip(Alliance Alliance) : Component
{
    protected override Widget Build(BuildContext context) =>
        Text(Alliance.Tag).Class("chip").Var("--tint", Alliance.Colour).Attr("title", Alliance.Name);
}
