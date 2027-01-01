# Core, Kit and sample boundaries

Implementation for [#319](https://github.com/ReubeyWynne/hyperwidgets/issues/319), within the HTML-first direction in [#155](https://github.com/ReubeyWynne/hyperwidgets/issues/155).

## Marketing pages

Demo's [Portfolio](../../../samples/Demo/Pages/Portfolio.cs) used all five factories. Site's [Kit gallery](../../../samples/Site/Pages/KitGalleryPage.cs) used the hero and gallery, and [Settings](../../../samples/Site/Layouts/SiteSettings.cs) edited their layout values. Site's Benchmarks and Showcase pages described the portfolio. The Benchmarks executable and the Platform checkout at `c26452e2` had no production references to the factories or their tokens.

Replace the custom rendering hierarchy with [sample source](../../../samples/Shared/Marketing.cs). `Header`, `Nav`, `Details`, `Section`, `Footer` and semantic lists provide the markup. Authored CSS controls measure, grid, scrim and responsive disclosure. `PagePath` keeps the active document link request-dependent. The two sample hosts link the same source and register its stylesheet in the app layer. Site theme export refers to `SampleMarketing.SiteLayoutTokens`. Existing saved edits to the eight layout properties carry forward to the sample's `--site-layout-*` properties.

For example, the portfolio overlay migrates from:

```csharp
Kit.SiteSection(Kit.SiteHero(copy, picture, SiteHeroLayout.Overlay), fullBleed: true)
```

to:

```csharp
Marketing.SiteSection(Marketing.SiteHero(copy, picture, overlay: true), fullBleed: true)
```

Apps can copy or adapt that composition and its CSS. Apps with a simple gallery can use `Column(tag: SemanticTag.UnorderedList, children: items)` with list-item children and their own CSS Grid rule.

## Graphics and recovery

- Retain [CoordinateSpace](../../../Hyper/CoordinateSpace.cs) and [PathGeometry](../../../Hyper/PathGeometry.cs). [Drop House](../../../samples/Site/Pages/DropHouseFloor.cs) uses the coordinate space for SVG and keyed HTML controls. [Rail Map](../../../samples/Site/Pages/RailMap.cs) and [Clockwork](../../../samples/Site/Pages/ClockworkScene.cs) place HTML along the same logical paths as SVG. They require common view-box and positioning semantics across independent patches.
- Retain the optional [viewer](../../../Hyper/Viewer.cs) in Core. [Site](../../../samples/Site/Program.cs) explicitly registers it with `UseInteractiveViewer`. Typed viewer events and Datastar actions let the app keep camera behaviour as the scene changes. The reviewer can evaluate a separate viewer boundary if a consumer demonstrates an install, asset or API-discovery cost.
- Retain typed `Paint`, `Stroke` and the narrow SVG attribute escape hatch. The samples use both reusable colour and stroke values and SVG-specific attributes. A broader typed attribute vocabulary needs evidence from repeated call sites.
- Remove the two Kit classes from the Core retry button. Core supplies its own border, padding and focus treatment. A failed read still exposes a native button in the alert, and a failed write still requires a fresh submission.

## Names grounded in current use

| Names | Decision and consumer |
| --- | --- |
| `RawForm`, `Form`, `PostForm` | Keep the unstyled enhanced form, the Kit wrapper with its spacing default, and the native POST with typed action, CSRF, and form state. Platform's Session Lab uses the enhanced form, and its shared `Ui/Forms.cs` uses the native POST. |
| `TextField`, `InputField<T>`, `FormTextInput`, `FormField`, `RawInput`, `RawValueInput<T>` | Keep the distinction between raw and Kit styling, string and typed codecs, and signal-bound and named overloads. Demo's Guest Book uses a path-named input with a stable ID. Its order form uses the labelled path field to redisplay attempted text and validation. |
| `RawButton`, `Button`, `SubmitButton`, `IconButton`, `AdaptiveButton` | Preserve native and styled actions, the named submitter and the accessible icon presentations. Platform's Top Bar uses a raw sign-out submitter. Site Settings uses adaptive controls in a constrained dialog. |
| `DataList`, `DataGrid`, `RawTable` | Keep display tables, route-driven query controls and semantic table markup. Platform's Workforce screens show lists, Demo's grid owns URL navigation and filters, and Site's Markdown renderer emits tables with caller-supplied cells. |
| `Card`, `Panel` | Keep the recipe slot and its titled composition. Demo Kit and Skirmish use panels. Unifying them would move heading, trailing-action and markup decisions into every use. |

The audited head has already removed `BoxStyle` and its mixed alignment property names. `Container(child: summary, color: Colors.Surface)` still names a background colour. A possible call after a parameter-only rename is `Container(child: summary, background: Colors.Surface)`. Named arguments in Site, Demo, and Platform make this a source break. Defer that vocabulary decision to the owner alongside the other Core landmark factories that forward the same parameter.
