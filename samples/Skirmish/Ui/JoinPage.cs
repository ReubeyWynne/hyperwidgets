using Skirmish.Game;
using static Skirmish.Ui.Look;

namespace Skirmish.Ui;

/// <summary>The front door. Each join makes a new town, so each browser tab can be a different player.</summary>
public sealed partial record JoinPage : Page
{
    public override bool DocumentScroll => false;

    public override string Title => "Skirmish";

    public static readonly Signal<string> TownName = new("name");
    public static readonly Signal<string> AllianceTag = new("alliance");

    protected override Widget Scaffold() =>
        Container(child: Center(Container(child:
            Card(Padding(EdgeInsets.All(16), Column(crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: 18, children: [
                SizedBox(width: 64, height: 64).Class("icon crest"),
                Heading(HeadingLevel.H1, "Skirmish", style: TextStyle.Display).Class("display brand"),
                Field("Town name", TextField(TownName, onSubmit: Call(new JoinGame(), SignalFilter.Only(TownName, AllianceTag)))),
                Label("Your alliance"),
                Row(spacing: 8, children: [
                    .. World.Alliances.Select(a =>
                        Button(Row(mainAxisSize: MainAxisSize.Min, spacing: 8, children: [SizedBox(width: 14, height: 16).Class("icon shield"), Text(a.Tag)]),
                                onPressed: Js(() => AllianceTag.Value = a.Tag), variant: ButtonVariant.Outline)
                            .Class("alliance-pick")
                            .Var("--tint", a.Colour)
                            .Attr("title", a.Name)
                            .ClassWhen("selected", () => AllianceTag.Value == a.Tag)
                            .AttrFrom("focusgroupstart", () => AllianceTag.Value == a.Tag)),
                ]).Attr("focusgroup", "radiogroup wrap nomemory").Attr("role", "group").Attr("aria-label", "Your alliance"),
                Button("Enter the kingdom", onPressed: Call(new JoinGame(), SignalFilter.Only(TownName, AllianceTag))),
                Row(mainAxisAlignment: MainAxisAlignment.End, children: [ThemeToggle()]),
            ]))).Class("title-card")).Class("title-wrap"))).Class("title-screen")
        .Signals("{name: '', alliance: 'ASH'}");
}
