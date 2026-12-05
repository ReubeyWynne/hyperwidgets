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
        Container(child: Center(Container(child:
            Card(Padding(EdgeInsets.All(16), Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 18, children: [
                SizedBox(width: 64, height: 64).Class("icon crest"),
                Text("Skirmish", style: TextStyle.Display).Class("display brand"),
                Text($"A kingdom of {Towns} towns. {Players} of them belong to players. Raise a banner, pick an alliance, then march on everyone else.", style: TextStyle.Muted).Class("tagline"),
                TextField(TownName, placeholder: "Name your town", onSubmit: Send(new JoinGame())),
                Label("Your alliance"),
                Row(spacing: 8, children: [
                    .. World.Alliances.Select(a =>
                        Button(Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [SizedBox(width: 14, height: 16).Class("icon shield"), Text(a.Tag)]),
                                onPressed: Js(() => AllianceTag.Value = a.Tag), variant: ButtonVariant.Outline)
                            .Class("alliance-pick")
                            .Var("--tint", a.Colour)
                            .Attr("title", a.Name)
                            .ClassWhen("selected", () => AllianceTag.Value == a.Tag)),
                ]),
                Button("Enter the kingdom", onPressed: Send(new JoinGame())),
                Row(children: [
                    Expanded(Text("Open another tab and join again to play against yourself.", style: TextStyle.Muted with { Size = 13 })),
                    ThemeToggle(),
                ]),
            ]))).Class("title-card")).Class("title-wrap"))).Class("title-screen")
        .Signals("{name: '', alliance: 'ASH'}");
}
