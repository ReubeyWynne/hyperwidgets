using Skirmish.Game;
using static Skirmish.Ui.Look;

namespace Skirmish.Ui;

/// <summary>The front door. Each join makes a new town, so each browser tab can be a different player.</summary>
public sealed partial record JoinPage(int Players, int Towns) : Page
{
    public override string Title => "Skirmish";

    public static readonly Signal<string> TownName = new("name");
    public static readonly Signal<string> AllianceTag = new("alliance");

    protected override Widget Build(BuildContext context) =>
        Container(color: Colors.Canvas, child: Center(
            Container(width: 460, padding: EdgeInsets.All(28), color: Colors.Surface, border: new BorderSide(Colors.Border), child:
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 16, children: [
                    Text("Skirmish", style: TextStyle.Headline with { Size = 34 }).Class("display brand"),
                    Text($"A kingdom of {Towns} towns. {Players} of them belong to players. Pick a name and an alliance, then march on everyone else.", style: TextStyle.Muted),
                    TextField(TownName, placeholder: "Your town's name", onSubmit: Post("/join")),
                    Row(spacing: 8, children: [
                        .. World.Alliances.Select(a =>
                            Button(a.Tag, onPressed: () => AllianceTag.Value = a.Tag, variant: ButtonVariant.Outline)
                                .Class($"alliance-pick pick-{a.Tag.ToLowerInvariant()}")
                                .ClassWhen("selected", () => AllianceTag.Value == a.Tag)),
                    ]),
                    Button("Enter the kingdom", onPressed: Post("/join")),
                    Text("Open another tab and join again to play against yourself.", style: TextStyle.Muted),
                    Align(Alignment.CenterRight, ThemeToggle()),
                ]))))
        .Signals("{name: '', alliance: 'ASH'}");
}
