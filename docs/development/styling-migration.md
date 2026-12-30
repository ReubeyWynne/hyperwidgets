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

- `BoxDecoration` and `DecorationExtensions.Decorate` account for nine declared members across two types. The remaining instances are in [RailMap](../../samples/Site/Pages/RailMap.cs), [HyperRailPage](../../samples/Site/Pages/HyperRailPage.cs) and [ClockworkScene](../../samples/Site/Pages/ClockworkScene.cs). Preserve element identity and dynamic colour on markers and room washes when migrating. Static padding, separators and state-independent button treatments can move to authored classes. A wrapper changes the DOM, so verify the viewer and targeted patches before replacing root decoration with a `Container`.
- `BoxStyle`, `StyleClass` and `StyleClassExtensions.Styled` account for 95 declared members across three types before counting companion enums. The major references are [DropHouseLook](../../samples/Site/Pages/DropHouseLook.cs), [ClockworkLayout](../../samples/Site/Pages/ClockworkLayout.cs), [ClockworkLook](../../samples/Site/Pages/ClockworkLook.cs), [ClockworkEffects](../../samples/Site/Pages/ClockworkEffects.cs) and the [Rail map](../../samples/Site/Pages/RailMap.cs). Prioritize CSS-shaped slots such as viewport branches, pseudo-states, descendant selectors, cursor and touch behavior. Retain typed lengths, colours, borders, radii and typography where the widget API consumes them. Preserve paint, transform, key and hit-target behavior before deleting shared types.
- `Container`, `TextStyle` and layout widgets express useful typed intent and remain active in all rendering samples. The compatible target is fewer overlapping root styling paths, with actual migration evidence for each removal.
