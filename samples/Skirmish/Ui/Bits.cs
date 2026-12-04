using Skirmish.Game;

namespace Skirmish.Ui;

// Small compiled components that the panels share. Each one takes plain strings, so its template has short holes.

/// <summary>A micro-label over a number with digits of equal width.</summary>
public sealed partial record Stat(string Caption, string Value) : Component
{
    protected override Widget Build(BuildContext context) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, children: [
            Label(Caption),
            Text(Value, style: TextStyle.Title).Class("tabular"),
        ]);
}

/// <summary>An alliance's tag in its own colour. The colour is a custom property, so every alliance shares one template.</summary>
public sealed partial record AllianceChip(Alliance Alliance) : Component
{
    protected override Widget Build(BuildContext context) =>
        Text(Alliance.Tag).Class("chip").Var("--tint", Alliance.Colour).Attr("title", Alliance.Name);
}
