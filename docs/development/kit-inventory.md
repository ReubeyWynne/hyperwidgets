# Kit inventory audit

This read-only audit compares the public `Hyper.UI` surface on `main` ([`docs/hyper-ui-api.md`](../hyper-ui-api.md)) against the public kit gallery ([`samples/Site/Pages/KitGalleryPage.cs`](../../samples/Site/Pages/KitGalleryPage.cs)), the Demo app ([`samples/Demo/Pages/KitPage.cs`](../../samples/Demo/Pages/KitPage.cs) and sibling pages) and the Playwright suite in [`tests/browser/`](../../tests/browser).

It records what already exists so follow-up work in `#184` reuses existing controls instead of adding duplicate variants.

## In-flight Preview 3 additions

These controls have open PRs targeting `main` and are excluded from the baseline table below:

- `CommandPalette`, `CommandPaletteList`, `PaletteCommand` and `UseCommandPalette` (PR `#193`, `#177`)
- `ToastRegion`, `Toast` and `UseToasts` (PR `#194`, `#180`)
- `DateField` and `DateConstraints` (PR `#195`, `#178`)
- `Tree`, `TreeNode` and `UseTree` (PR `#196`, `#182`)

## Existing API coverage matrix

### Typography and layout

| Control | Source | Kit gallery | Demo | Browser tests | Classification |
| --- | --- | --- | --- | --- | --- |
| `Headline` | [Kit.cs](../../Hyper.UI/Kit.cs#L48) | Yes | Used on Site/Demo pages | `site.mjs`, `contrast.mjs` | Covered |
| `Label` | [Kit.cs](../../Hyper.UI/Kit.cs#L52) | Yes | Used via `Field` | `site.mjs`, `contrast.mjs` | Covered |
| `Mono` | [Kit.cs](../../Hyper.UI/Kit.cs#L55) | Yes | Used on Site pages | `site.mjs`, `contrast.mjs` | Covered |
| `Tabular` | [Kit.cs](../../Hyper.UI/Kit.cs#L58) | Yes | Used on Site pages | `site.mjs`, `contrast.mjs` | Covered |
| `Rule` | [Kit.cs](../../Hyper.UI/Kit.cs#L61) | Yes | Used via layout | `contrast.mjs` | Covered |
| `Card` | [Kit.cs](../../Hyper.UI/Kit.cs#L262) | Yes | Used via `Panel` | `site.mjs`, `kit.mjs` | Covered |
| `Panel` | [Kit.cs](../../Hyper.UI/Kit.cs#L266) | Yes | `KitPage.cs` | `kit.mjs`, `site.mjs` | Covered |
| `Prose` | [Kit.cs](../../Hyper.UI/Kit.cs) | No | No (`DocMarkdown.cs`) | Indirect via docs in `site.mjs` | Missing example |
| `WithDensity` | [Kit.cs](../../Hyper.UI/Kit.cs#L286) | Yes | No | `site.mjs`, `contrast.mjs` | Covered |
| `AppShell` | [Kit.cs](../../Hyper.UI/Kit.cs#L394) | Used as frame | `Layouts.cs` | `kit.mjs`, `site.mjs` | Covered |
| `NavItem` | [Kit.cs](../../Hyper.UI/Kit.cs#L296) | Used in shell | `Layouts.cs` | `kit.mjs`, `site.mjs` | Covered |

### Actions and icons

| Control | Source | Kit gallery | Demo | Browser tests | Classification |
| --- | --- | --- | --- | --- | --- |
| `Button` | [Kit.cs](../../Hyper.UI/Kit.cs#L66) | Yes (all variants + disabled) | `KitPage.cs` | `kit.mjs`, `site.mjs` | Covered |
| `SubmitButton` | [Kit.cs](../../Hyper.UI/Kit.cs#L81) | No | `FormsPage.cs` | `forms.mjs` | Missing example (in gallery) |
| `Icon` | [Kit.cs](../../Hyper.UI/Kit.cs#L126) | Used in shell/links | Used in shell/pages | Indirect | Missing example (in gallery) |
| `IconButton` | [Kit.cs](../../Hyper.UI/Kit.cs#L135) | Used in `SiteShell.cs` | No | Indirect | Missing example & test |
| `AdaptiveButton` | [Kit.cs](../../Hyper.UI/Kit.cs#L140) | No (`SiteSettings.cs`) | No | No | Missing example & test |
| `ThemeToggle` | [Kit.cs](../../Hyper.UI/Kit.cs#L107) | No | `Layouts.cs` | `theme.mjs` | Missing example (in gallery) |

### Inputs and forms

| Control | Source | Kit gallery | Demo | Browser tests | Classification |
| --- | --- | --- | --- | --- | --- |
| `Form` | [Kit.cs](../../Hyper.UI/Kit.cs#L194) | No | `FormsPage.cs` | `forms.mjs` | Covered (on `/forms`) |
| `Field` | [Kit.cs](../../Hyper.UI/Kit.cs#L231) | Inside `Dialog` | `FormsPage.cs`, `KitPage.cs` | `kit.mjs`, `forms.mjs` | Covered |
| `FieldAffix` | [Kit.cs](../../Hyper.UI/Kit.cs) | No (`SiteSettings.cs`) | No | No | Missing example & test |
| `TextField` | [Kit.cs](../../Hyper.UI/Kit.cs#L155) | Inside `Dialog` | `FormsPage.cs`, `KitPage.cs` | `kit.mjs`, `forms.mjs` | Covered |
| `InputField<T>` | [Kit.cs](../../Hyper.UI/Kit.cs#L170) | No (`Site/FormsPage.cs`) | `FormsPage.cs` | `forms.mjs` | Covered (on `/forms`) |
| `FileField` | [Kit.cs](../../Hyper.UI/Kit.cs#L182) | No (`Site/FormsPage.cs`) | `FormsPage.cs` | `forms.mjs` | Covered (on `/forms`) |
| `TextArea` | [Kit.cs](../../Hyper.UI/Kit.cs#L198) | No (`Site/FormsPage.cs`) | `FormsPage.cs` | `forms.mjs` | Covered (on `/forms`) |
| `Select` | [Kit.cs](../../Hyper.UI/Kit.cs#L206) | No (`Site/FormsPage.cs`) | No | No dedicated check in `forms.mjs` | Missing example & test |
| `RadioGroup` | [Kit.cs](../../Hyper.UI/Kit.cs#L214) | No (`Site/FormsPage.cs`) | No | No dedicated check in `forms.mjs` | Missing example & test |
| `Checkbox` | [Kit.cs](../../Hyper.UI/Kit.cs#L219) | No (`Site/FormsPage.cs`) | No | No dedicated check in `forms.mjs` | Missing example & test |
| `Switch` | [Kit.cs](../../Hyper.UI/Kit.cs#L223) | No (`SiteSettings.cs`) | No | No | Missing example & test |

### Navigation

| Control | Source | Kit gallery | Demo | Browser tests | Classification |
| --- | --- | --- | --- | --- | --- |
| `Breadcrumbs` | [Kit.cs](../../Hyper.UI/Kit.cs#L317) | No | `KitPage.cs` (LTR + RTL) | `kit.mjs` | Missing example (in gallery) |
| `Tabs` | [Kit.cs](../../Hyper.UI/Kit.cs#L343) | No | `KitPage.cs` | `kit.mjs` | Missing example (in gallery) |
| `RouteTabs` | [Kit.cs](../../Hyper.UI/Kit.cs#L380) | No | `KitPage.cs` | `kit.mjs` | Missing example (in gallery) |

### Overlays

| Control | Source | Kit gallery | Demo | Browser tests | Classification |
| --- | --- | --- | --- | --- | --- |
| `Popover` | [Kit.cs](../../Hyper.UI/Kit.cs#L425) | Yes | `KitPage.cs` | `kit.mjs` | Covered |
| `Tooltip` | [Kit.cs](../../Hyper.UI/Kit.cs#L438) | No | `KitPage.cs` | `kit.mjs` | Missing example (in gallery) |
| `Menu` | [Kit.cs](../../Hyper.UI/Kit.cs#L447) | Yes | `KitPage.cs` | `kit.mjs` | Covered |
| `Dialog` | [Kit.cs](../../Hyper.UI/Kit.cs#L476) | Yes | `KitPage.cs` | `kit.mjs`, `site.mjs` | Covered |
| `ConfirmDialog` | [Kit.cs](../../Hyper.UI/Kit.cs#L486) | No | `KitPage.cs` | `kit.mjs` | Missing example (in gallery) |
| `CompactDialog` | [Kit.cs](../../Hyper.UI/Kit.cs#L494) | No (`SiteSettings.cs`) | No | No | Missing example & test |
| `Sheet` | [Kit.cs](../../Hyper.UI/Kit.cs#L509) | Yes | `KitPage.cs` | `kit.mjs` | Covered |

### Data and feedback

| Control | Source | Kit gallery | Demo | Browser tests | Classification |
| --- | --- | --- | --- | --- | --- |
| `StatusDot` | [Kit.cs](../../Hyper.UI/Kit.cs#L273) | Yes (all 4 statuses) | `KitPage.cs` | `kit.mjs`, `site.mjs` | Covered |
| `CodeBlock` | [CodeBlock.cs](../../Hyper.UI/Nodes/CodeBlock.cs) | Used on `LayoutLabPage.cs` / `StreamsPage.cs` | No | `site.mjs` (copy button) | Covered (on Site) |
| `DataList<T>` | [Kit.cs](../../Hyper.UI/Kit.cs#L540) | Yes (`SiteReleasesRegion`) | `KitPage.cs` | `kit.mjs` | Covered |
| `LazyColumn<T>` | [LazyColumn.cs](../../Hyper.UI/LazyColumn.cs) | No | `LazyPage.cs` | `lazy.mjs` | Covered (on `/lazy`) |
| `VirtualColumn<T>` | [VirtualColumn.cs](../../Hyper.UI/VirtualColumn.cs) | No | `VirtualPage.cs` | `virtual.mjs` | Covered (on `/virtual`) |

### Public-site primitives

| Control | Source | Kit gallery | Demo | Browser tests | Classification |
| --- | --- | --- | --- | --- | --- |
| `SiteHeader` | [Kit.cs](../../Hyper.UI/Kit.cs#L400) | No | `Portfolio.cs` | `portfolio.mjs` | Covered (on `/portfolio`) |
| `SiteSection` | [Kit.cs](../../Hyper.UI/Kit.cs#L404) | No | `Portfolio.cs` | `portfolio.mjs` | Covered (on `/portfolio`) |
| `SiteHero` | [Kit.cs](../../Hyper.UI/Kit.cs#L408) | Yes | `Portfolio.cs` | `portfolio.mjs` | Covered |
| `SiteGallery` | [Kit.cs](../../Hyper.UI/Kit.cs#L412) | Yes | `Portfolio.cs` | `portfolio.mjs` | Covered |
| `SiteFooter` | [Kit.cs](../../Hyper.UI/Kit.cs#L416) | No | `Portfolio.cs` | `portfolio.mjs` | Covered (on `/portfolio`) |

## Focus audit: switches, progress, skeletons, badges and empty states

| Pattern | Current state | Classification | Proposed reuse |
| --- | --- | --- | --- |
| Switches | `Kit.Switch` already exists ([Kit.cs](../../Hyper.UI/Kit.cs#L223)) and is used in [`SiteSettings.cs`](../../samples/Site/Layouts/SiteSettings.cs#L79). | Missing example & test | Add `Kit.Switch` to `KitGalleryPage.cs`, `KitPage.cs` and `tests/browser/kit.mjs`. Do not add a second toggle control. |
| Progress | Hand-rolled `ProgressBar` helpers exist in [`samples/Demo/Pages/ImportPage.cs`](../../samples/Demo/Pages/ImportPage.cs#L97) and [`samples/Site/Pages/StreamsPage.cs`](../../samples/Site/Pages/StreamsPage.cs#L161). No `Hyper.UI` API exists. | Missing functionality | Add one `Kit.Progress` wrapping native `<progress>` (determinate and indeterminate) with accessible labelling and reduced-motion styles. |
| Skeletons | Core primitive `Widgets.Skeleton` exists ([Widgets.cs](../../Hyper/Widgets.cs#L23)) and is used in [`StreamsPage.cs`](../../samples/Site/Pages/StreamsPage.cs#L70). | Missing example & test | Reuse `Widgets.Skeleton` in the gallery and document reduced-motion behaviour before considering any Kit wrapper. |
| Badges | No `Kit.Badge` API exists. Semantic status indicators use `Kit.StatusDot` ([Kit.cs](../../Hyper.UI/Kit.cs#L273)); inline codes and labels use `Kit.Mono` and `Kit.Label`. | Missing functionality (optional) | Avoid decorative category chips. If consumer apps need a compact count or status badge, reuse the `Status` tokens rather than duplicating `StatusDot`. |
| Empty states | `DataList<T>.Empty` ([DataList.cs](../../Hyper.UI/Nodes/DataList.cs#L15)) and `LazyColumn<T>.Empty` ([LazyColumn.cs](../../Hyper.UI/LazyColumn.cs#L85)) expose `Widget? Empty` slots. Inline muted text is composed in `TodosPage.cs`, `LazyPage.cs` and `SearchPage.cs`. | Optional convenience reuse | Keep the existing `Empty` slots and document a short title/message/action pattern. Add a `Kit.EmptyState` helper only if consumer apps repeat the same layout. |

## Ranked follow-up for `#184` and `#143`

### Missing functionality

1. **`Kit.Progress`** (high impact): replaces duplicated `ProgressBar` helpers in Demo and Site with one native, accessible `<progress>` control.
2. **Optional `Kit.Badge` / `Kit.EmptyState`** (low impact): defer until a consumer application exposes a concrete repeated requirement beyond `StatusDot` and `Empty` slots.

### Missing examples and browser tests

1. **`Switch`, `CompactDialog`, `AdaptiveButton`, `FieldAffix` and `IconButton`** (high impact): shipped in `Hyper.UI` and used in `SiteSettings.cs`, but lack dedicated gallery entries and browser assertions.
2. **`Select`, `RadioGroup` and `Checkbox`** (medium impact): exercised in `samples/Site/Pages/FormsPage.cs`, but not covered by dedicated checks in `tests/browser/forms.mjs`.
3. **`Breadcrumbs`, `Tabs`, `RouteTabs`, `ConfirmDialog` and `Tooltip`** (medium impact): covered in Demo and `kit.mjs`, missing from `samples/Site/Pages/KitGalleryPage.cs`.
4. **`Widgets.Skeleton` and `Prose`** (low impact): used in Site docs and `StreamsPage.cs`, missing explicit gallery examples and reduced-motion/visual checks.
