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

## Root decoration and CSS cleanup

Rail keeps its existing viewer, map, station button and marker roots. Static spacing and separators live in [HyperRail.hyper.css](../../samples/Site/Pages/HyperRail.hyper.css). Dynamic train paint still comes from a typed colour:

```csharp
// Before
Text(train.Service.Code, caption)
    .Decorate(new BoxDecoration { Color = colour, Padding = EdgeInsets.All(2), Radius = 2 });

// After
Text(train.Service.Code, caption)
    .Class("rail-train-number").Var("--rail-train-colour", colour.Css);
```

Clockwork passes the dynamic room wash colour directly to its existing Container, and its responsive controls and sound visuals use [ClockworkPage.hyper.css](../../samples/Site/Pages/ClockworkPage.hyper.css). Drop House keeps its typed SVG strokes and `ClassWhen` sound state, with the visibility rules in [DropHousePage.hyper.css](../../samples/Site/Pages/DropHousePage.hyper.css). The scene-specific paint and drag rules now live in the adjacent scene stylesheets described below.

The cut removes BoxDecoration and DecorationExtensions, taking Core from 177 types and 1,621 declared members to 175 types and 1,612 members. Kit stays at 59 types and 698 members. This slice removes 94 production C# lines and adds 128 CSS lines under the repository formatter. Against base main `66ec616`, the combined draft adds 428 production C# lines and 143 CSS lines, and the canonical baselines still show 77 additional Core members and four additional Kit members. Those figures describe the intermediate checkpoint before the scene migration.

Site skin CSS uses the app-owned `site-ruled-cards` class and the public Card hook. Disabled Kit buttons use canvas-toned fills, readable ink and dashed borders, with a system GrayText treatment in forced colours.

## Scene stylesheet migration and API retirement

Clockwork and Drop House now keep their static paint, state selectors, focus, touch and viewport rules in [ClockworkPage.hyper.css](../../samples/Site/Pages/ClockworkPage.hyper.css) and [DropHousePage.hyper.css](../../samples/Site/Pages/DropHousePage.hyper.css). The two stylesheets keep the old cascade position relative to app overrides. The app’s existing interaction classes and SVG element hierarchy stay in place. The former generated styling classes become app-owned scene classes.

```csharp
// Before
bumperBody.Styled(DropHouseLook.BumperBody).Eases(Eased.Scale, 90.Ms(), Curve.EaseOut);

// After
bumperBody.Class("scene-dh-bumper-body").Eases(Eased.Scale, 90.Ms(), Curve.EaseOut);
```

The SVG `Class` overload adds a stylesheet hook to a typed shape or group. The bumper still uses typed geometry and strokes, `Eases` sets the scale transition, and `ClassWhen` responds to the bumper’s live signal. Rail continues to pass its typed train colour through `Var`. Clockwork’s viewer coordinates, room-wash paint and signals continue to be computed in C#. Static gradients, layered backgrounds, shadows and pseudo-elements use CSS.

The retired API includes `BoxStyle`, `StyleClass`, `Styled`, `AddStyles`, and their paint, shadow and CSS-shaped enum types. Declaration generation now handles only Motion through `AddDeclaredMotions`. Core's canonical baseline is **159 types and 1,436 members**, down 176 members from the preceding checkpoint. Compared with main at `66ec616`, Core has 99 fewer declared members and Kit has four more, for a net reduction of 95. Across the whole draft, production C# decreases by 1,462 lines and CSS increases by 1,733 lines. The stylesheet increase reflects the authored scene rules under the repository formatter.

The remaining styling paths serve distinct call sites. `Container` and `TextStyle` handle typed widget arguments, Kit recipes handle host-wide treatment, and named value scopes and CSS handle local state and responsive changes. No generalized appearance mirror remains in the public API.

### Scene cascade and shared rules

Clockwork and Drop House use their scene root class plus the local style hook for component rules. This preserves the former two-class specificity without repeating a class. Descendant defaults still use a single component class and `:where(...)` so they yield to the controls' own styles. The first Clockwork layout overrides share a narrow-screen query. Later media rules stay beside their components where moving them would change cascade order.

Clockwork shares tube state rules, with a pilot modifier for the first tube. Lit remains the winning state when blackout and lit are both set. The two popover buttons and the desktop rail and sound controls share their common declarations. Drop House's wood, theme and back controls share materials, hover, focus and press styling. Their sizes and the later danger and selected treatments keep their original precedence.

This cleanup adds one production C# line and removes 122 CSS lines from the retirement checkpoint. The full draft is now 1,461 production C# lines smaller and 1,611 CSS lines larger than main. The public API baseline is unchanged from the retirement checkpoint, with 95 fewer declared members across Core and Kit than main.

A Chromium comparison swapped the two stylesheet versions on the same rendered pages and matched computed styles across 512 scene elements at desktop and mobile widths. It also checked pilot, blackout and lit precedence explicitly. The browser journeys exercised Clockwork mobile focus, Drop House claim and add-part live patches, and Rail inspection.

The convention uses `.hyper.css`, so embedded resource names avoid the `.cs` culture suffix. Site includes its adjacent stylesheet contract in the active theme. The three scene bundles are embedded once and declare `hw.app`, while Site still registers its ordinary stylesheets and scripts explicitly.
