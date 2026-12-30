# Kit styling migration checkpoint

Every `UseHyperUI` host now composes the Kit contract. Core-only applications still use `AddHyper` without Kit. Card has one host recipe plus adjacent structural CSS. Button has one adjacent stylesheet for its base treatment, variants and states. The shared Kit stylesheet still supplies cross-component motion and density rules. The addressable hooks `.ui-card`, `.ui-btn`, and `data-hw` remain in place.

## Consumer changes

The former root preference was a keyword whose value was also read by descendant style queries.

```csharp
// Before
options.UseHyperUI(Drafting.Theme.With(Tokens.PanelStyle, "ruled"));

// After
options.UseHyperUI(Drafting.Theme.UseRuledCards());
```

Demo's About page and Site's skins keep their local ruled treatment in app CSS. The named themes still supply colour, type and motion. Site's settings editor no longer exports the removed keyword. The shared Button treatment uses background-only state changes and the contrast-aware danger foreground.

Drop House keeps its real claim action and native button. The label uses typed typography; the art-directed shadow, palette, hover and focus live in the existing scene stylesheet.

```csharp
// Before
RawButton(Text("Fix floor"), Call(new DropHousePage.ClaimJammed(floor.Id)))
    .Styled(DropHouseLook.FixBtn);

// After
RawButton(Text("Fix floor", style: new TextStyle(Size: Length.Rem(.8125), Weight: FontWeight.Bold)),
    Call(new DropHousePage.ClaimJammed(floor.Id))).Class("dh-fix-btn");
```

## Inventory

The table counts matching source lines in production C# immediately before this slice at `a2c324d`. It includes declarations and argument usage. Drop House and Clockwork UI live in Site.

| Project | BoxStyle | StyleClass | BoxDecoration / Decorate | Container | TextStyle | PanelStyle |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Hyper.UI | 0 | 0 | 0 | 20 | 27 | 3 |
| Demo | 0 | 0 | 0 | 8 | 34 | 1 |
| Site | 23 | 143 | 12 | 53 | 141 | 5 |
| Skirmish | 0 | 0 | 0 | 11 | 26 | 1 |
| DropHouse and Clockwork simulation projects | 0 | 0 | 0 | 0 | 0 | 0 |

The generated API baseline moves Hyper.UI from 699 to 698 declared members across the same 59 types. The single removal is `Tokens.PanelStyle`. Core remains at 177 types and 1,621 declared members. Production C# decreases by 38 lines. The removed Kit Card and Button branches and adjacent replacements reduce Kit CSS by 61 lines. The two sample treatments and Drop House's extracted control add 34 lines of sample CSS.

## Remaining cuts to validate

- `BoxStyle`, `StyleClass` and `StyleClassExtensions.Styled` account for 95 declared members across three types before counting companion enums. The major references are [DropHouseLook](../../samples/Site/Pages/DropHouseLook.cs), [ClockworkLayout](../../samples/Site/Pages/ClockworkLayout.cs), [ClockworkLook](../../samples/Site/Pages/ClockworkLook.cs), [ClockworkEffects](../../samples/Site/Pages/ClockworkEffects.cs) and the [Rail map](../../samples/Site/Pages/RailMap.cs). Prioritize CSS-shaped slots such as viewport branches, pseudo-states, descendant selectors, cursor and touch behavior. Retain typed lengths, colours, borders, radii and typography where the widget API consumes them. Preserve paint, transform, key and hit-target behavior before deleting shared types.
- `Container`, `TextStyle` and layout widgets express useful typed intent and remain active in all rendering samples. The compatible target is fewer overlapping root styling paths, with actual migration evidence for each removal.

## Root decoration and CSS cleanup

Rail keeps its existing viewer, map, station button and marker roots. Static spacing and separators live in [HyperRail.css](../../samples/Site/Pages/HyperRail.css). Dynamic train paint still comes from a typed colour:

```csharp
// Before
Text(train.Service.Code, caption)
    .Decorate(new BoxDecoration { Color = colour, Padding = EdgeInsets.All(2), Radius = 2 });

// After
Text(train.Service.Code, caption)
    .Class("rail-train-number").Var("--rail-train-colour", colour.Css);
```

Clockwork passes the dynamic room wash colour directly to its existing Container, and its responsive controls and sound visuals use [Clockwork.css](../../samples/Site/Pages/Clockwork.css). Drop House keeps its typed SVG strokes and `ClassWhen` sound state, with the visibility rules in [DropHouse.css](../../samples/Site/Pages/DropHouse.css). The scene-specific paint and drag recipes still use StyleClass where migrating them requires additional browser evidence. BoxShadow remains available for paints and effects.

The cut removes BoxDecoration and DecorationExtensions, taking Core from 177 types and 1,621 declared members to 175 types and 1,612 members. Kit stays at 59 types and 698 members. This slice removes 94 production C# lines and adds 128 CSS lines under the repository formatter. Against base main `66ec616`, the combined draft adds 428 production C# lines and 143 CSS lines, and the canonical baselines still show 77 additional Core members and four additional Kit members. The draft has more public surface overall until the remaining BoxStyle and StyleClass consumers are migrated.

Site skin CSS uses the app-owned `site-ruled-cards` class and the public Card hook. Disabled Kit buttons use canvas-toned fills, readable ink and dashed borders, with a system GrayText treatment in forced colours.
