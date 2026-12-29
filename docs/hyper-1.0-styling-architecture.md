# Hyper 1.0 styling and theme architecture

**Stage A approved · [#314](https://github.com/ReubeyWynne/hyperwidgets/issues/314) · 29 December 2026**

## Decision

Proceed with a bounded proof of composition-first theming. Keep layout in Hyper widgets, test a five-field typed appearance value, and let component authors write CSS beside their C#. A root theme chooses treatments for named component slots. A nested scope can change values only.

The practical test is whether a designer can give every Card a ruled edge, change four colours inside Vault, and still write `Card(child)` everywhere. A second test is whether Button keeps its behaviour and accessibility across variants without a C# selector language.

All API signatures and generated CSS are illustrative; the Vault palette is drawn from Platform.

## 1. What a page author writes

```csharp
Column(children: [
    Card(summary),
    Card(details, style: new Style(Edge: Edge.None)),
    Button("Refresh", onPressed: Call(refresh)),
    Button("Archive", variant: ButtonVariant.Danger,
           disabled: locked, onPressed: Call(archive))
])
```

Keep Row, Column, Expanded, padding, gaps, alignment and sizing in their existing semantic APIs. Preserve document flow and unknown CSS bounds. A style applies to the element a widget already owns. A fragment cannot accept a style by silently inserting a wrapper.

**Cap the proof at five optional fields** on one immutable `Style` value. Use named arguments and qualified choices. No static imports for style operations, fluent operation chain, generic conditions or repeated styling wrapper. Keep the proposed `Fill.None` and `Ink.Inherit` named-argument forms; verify them in a compile fixture alongside normal `using static Hyper.Widgets` / `Hyper.UI.Kit`, existing BoxStyle.Fill and typical consumer imports. If a concrete ambiguity exists, qualify the choice types or name them `StyleFill` / `StyleInk` without altering their semantics.

| Field | Accepted choice | Effect on the owning element |
|---|---|---|
| Fill | Colour role or `Fill.None` | Background colour, or explicitly transparent |
| Ink | Colour role or `Ink.Inherit` | Foreground colour, or explicitly inherited foreground |
| Edge | None, Hairline, RuleBlock, RuleStart, RuleEnd | No border, one-pixel solid border, or hairline on both block edges, block-start, or block-end, using the border role |
| Corners | Square, Soft, Pill | Zero, standard radius, or fully rounded |
| Elevation | Flat, Raised | No shadow or standard shadow |

Each field owns its entire effect. Every rule-only Edge clears all other border edges before setting its named logical edges. An omitted field contributes nothing; `Fill.None` means transparent (not missing), `Ink.Inherit` means inherited foreground (not transparent), and `Edge.None`, `Corners.Square` and `Elevation.Flat` expressly clear earlier treatments. These are finite typed alternatives, not synthetic palette roles. `a.Merge(b)` takes each supplied field from b and retains the rest from a. Resolve to one choice per field per layer before emission. Two classes never compete to decide the same field within a composed caller Style. Literal classes remain independent CSS hooks. A complete replacement recipe does not inherit omitted declarations from a previous recipe; structural component CSS still applies.

**Static and dynamic use the same bounded rule model.** Emit the finite choice rules and registered colour-role rules once in the host stylesheet. A cached style and a render-time expression such as `new Style(Ink: failed ? Core.Error : Core.Ink)` select the same stable classes. Changing data selects other classes on the next render. No request adds a rule, hashes arbitrary values, runs a theme callback or grows a global cache. A client template can select among those same classes. A registered colour-role reference is the only dynamic colour input in this first Style contract. A genuinely arbitrary per-record colour or other value uses the existing validated explicit styling path or authored CSS; it must not generate new classes or stylesheet rules per request. Gradients, specialised typography treatments, media conditions and transitions remain authored HTML/CSS concerns. Non-colour theme constants remain supported independently of Style. No raw CSS strings in Style.

This is a deliberately small test vocabulary, not a new permanent parallel styling system. In Stage A measure whether it pulls its weight against today's Container arguments, TextStyle, BoxDecoration and CSS. Stage C must reconcile overlapping colour, border, radius, elevation and text colour semantics with the same underlying operation and one coherent public route per use case; remove redundant alternative APIs only after migration evidence, or drop the proposed field if existing facilities are clearer. Do not add generic padding or structural layout operations to Style to solve one component. Keep today's units. HTML lowering is the 1.0 contract. Another renderer could reinterpret semantic choices; selectors, CSS values and browser effects carry no portability promise.

## 2. One declaration per role, one contract per package

`ThemeData` is immutable. Its **values** map contains typed constants: colour roles (including light/dark colour pairs), length roles (spacing, padding, size, radius and density), font roles, text roles (at least size and weight; preserve existing supported typography attributes), duration/motion roles and existing typed theme values needed by consumers. Its **recipes** map binds stable slots to complete Style values. A recipe is simply a named Style. It cannot render children, select descendants or run during rendering. A slot names an element's default appearance. Behaviour, structure and variant selectors stay with the component. Values and recipes are separate maps even when a pure C# theme preset sets entries in both. No nullable mirror of each palette or scale is necessary.

Expose a package's contract as one discoverable object. Below, `Core`, `Kit` and `Charts` are local aliases for those objects. In real code a consumer can use `HyperKit.Styles.Card` directly. Completion on the contract lists its typed members. No matching palette class, global enum or second list of bindings.

```csharp
var Core = HyperStyles.Contract;
var Kit = HyperKit.Styles;
var Charts = AcmeCharts.Styles;

// Core only. No Kit dependency or stylesheet.
var plain = Core.Defaults
    .With(Core.Ink, "#24211c", "#eee8dc");

// A custom theme that supports every Kit component.
var paper = plain.Include(Kit)
    .UseRuledCards()
    .With(Kit.Border, "#cfc6b5", "#3d352d");

// An independent package can also extend plain directly.
var dashboard = paper.Include(Charts)
    .With(Charts.Axis, ChartRecipes.Muted);

var vault = ThemeValues.Named("vault")
    .With(Kit.Surface, "#ede8de", "#211d19")
    .With(Kit.SurfaceSubtle, "#e5dfd2", "#2a2520")
    .With(Kit.Border, "#cfc6b5", "#3d352d")
    .With(Kit.BorderStrong, "#8c2424", "#e07668");

// A separate, optional value-only density/typography scope.
var compact = ThemeValues.Named("compact")
    .With(Kit.ControlHeight, 34)
    .With(Kit.CardPadding, 12)
    .With(Core.BodyFont, "system-ui, sans-serif")
    .With(Core.BodyText, Length.Rem(.875), FontWeight.W400)
    .With(Core.MotionDuration, TimeSpan.FromMilliseconds(120));

ThemeScope(vault, child: Card(summary));
```

Core owns the shared values needed by core widgets: canvas, ink, focus, spacing/radii, body font and typography, and shared motion/shadow values where justified. Kit owns component slots, its existing surface/border and expanded palette, additional text roles, control/touch sizes and component density values. Preserve existing role ownership and published CSS variable identities. Core-only edges may use a Core border default where needed; Kit components bind their existing border role as the local edge colour. Do not move Kit's surface/border roles to Core or duplicate values gratuitously. Charts can depend on Core alone. A theme author may use base classes privately to construct data. Hyper consumes only the resulting data. The proof must show the non-colour roles explicitly; a core-only consumer does not reference or include Kit.

### Extension and validation

An independent package declares keys and defaults together. Here is a possible authoring surface using a constructor and read-only properties.

```csharp
public sealed class ChartStyles : StyleContract
{
    public ColourRole Grid { get; }
    public LengthRole TickGap { get; }
    public FontRole LabelFont { get; }
    public TextRole LabelText { get; }
    public DurationRole Transition { get; }
    public StyleSlot Axis { get; }

    public ChartStyles() : base("com.acme.charts")
    {
        Grid = Colour("grid", "#ddddee", "#454555");
        TickGap = Length("tick-gap", Hyper.Length.Px(6));
        LabelFont = Font("label-font", "system-ui, sans-serif");
        LabelText = Text("label-text", Hyper.Length.Rem(.875), FontWeight.W500);
        Transition = Duration("transition", TimeSpan.FromMilliseconds(150));
        Axis = Slot("axis", new Style(Ink: Grid));
    }
}
```

The declaration methods record entries as they return typed handles. Publish an immutable, sealed declaration through the package entry point. Each typed role carries its stable key and declared value kind; a text role may lower into multiple CSS custom properties while retaining one public handle. Motion role declarations preserve existing duration/easing capability where the package uses it; Stage A verifies actual font, text, length and duration overrides. A role may refer to another compatible role (such as a component padding default referencing a common padding constant), with missing references and alias cycles diagnosed at startup. Explicit scope values of zero or transparent are distinct from omission. This small declaration helper imposes no inheritance on consumer themes. `ChartRecipes.Muted` must express appearance only. Axis geometry belongs to the chart.

- **Identity.** Use package namespace plus local name, independent of CLR names or assembly versions. Require lowercase ASCII dotted namespace segments and lowercase hyphenated local names. Reserve Hyper namespaces. Core (`hyper.core`) keeps `--hw-*` and Kit (`hyper.kit`) keeps `--ui-*`; preserve each currently published CSS property exactly, including Kit accessors that reference Core roles like Canvas, Ink or Focus. Existing `--ui-surface`, `--ui-border`, `--ui-card-pad` and multi-property text-role identities remain valid without aliases. New reserved roles follow the corresponding prefix and cannot collide with existing roles or local backing properties. Third-party namespaces use injective encoding: dotted namespace segments become underscore-separated, followed by a double underscore and the hyphenated local name, e.g. `com.acme.charts` + `grid` becomes `--com_acme_charts__grid`. Validate generated CSS identities for collisions. Reject duplicate declarations, conflicting kinds and competing owners of a namespace within a host. Re-including the same immutable contract is idempotent. Registration, dependency ordering, CSS compilation, validation and asset identity caches are host-local; two independent test hosts may register the same contract type in the same process with different themes. There must be no mutable global registry or cross-host contamination.
- **Composition.** Include declared dependencies first, reject cycles, then fill missing values and slots from package defaults. Existing overrides survive. Explicit With replaces a named entry, with the last explicit binding winning. Replacing a slot replaces its whole Style. Component base CSS still applies. A single colour supplies both modes. A pair supplies each explicitly.
- **Compatibility.** The package declarations define its required set. The theme's included contracts are the authoritative package list; register their manifests automatically at host startup and validate the final theme once. Require every role and slot declared by those contracts, valid typed values including non-colour values, both colour modes, resolved defaults/aliases and recipe references. Report missing package and key together. No silent fallback to a different theme. Defaults provide fallback during composition. A Kit host configured explicitly with a core-only theme must either explicitly include Kit (or use the default Kit configuration) or fail validation. A package adding a role ships its default. A package may depend only on Core; including Kit is a deliberate consumer choice, not a universal requirement.
- **Scopes.** Register named partial value sets with the host (e.g. `ThemeValues.Named("vault")`), validate names/keys against the root and emit only explicitly supplied properties. Duplicate scope names within a host must be diagnosed. Omitted values inherit from the nearest ancestor. Scope APIs cannot accept slots. Use a variant or caller Style for a local exception. No nested recipe switching or selector boundaries. `ThemeScope(scope, child)` decorates the child's single owning element with `data-palette="{name}"`, preserving its class, key, attributes and legacy theme hook where applicable; no wrapper or sibling. A fragment, text-only result or widget without exactly one owning element is diagnosed and requires an explicit container or separate scopes on individual roots. The same palette identity on that root is idempotent; a different identity is an error, never silent overwrite. Compose the values into one named scope or explicitly nest elements instead. A keyed replacement of the scoped root must render the same scoped widget/attributes as a fresh render; descendants patched separately inherit from the surviving scoped root.

## 3. Card's appearance and structural padding

The current Kit ruled Card retains both block edges, removes inline borders and inline padding, has square corners and a transparent background. Platform also has section rules using block-end only, so do not overload one ambiguous Ruled edge name. Use `Edge.RuleBlock` for Card and `Edge.RuleEnd` for a bottom rule. Keep these independently useful finite choices, not arbitrary per-side border declarations.

Padding is already a layout concern; do not grow Style into a second layout API just to accommodate Card. Give Kit a typed `CardPaddingInline` length role whose default references the existing `CardPadding` role. Card's block padding keeps the existing `CardPadding` constant; its inline padding reads `CardPaddingInline`. A named built-in root preset configures both the appearance slot and the appropriate structural constant as two ordinary immutable With operations, not a new recipe DSL or a keyword selector:

```csharp
// Within Kit: a reusable Style plus a fluent extension
// for the accompanying component density setting.
public static readonly Style RuledRecipe = new(
    Fill: Fill.None, Edge: Edge.RuleBlock,
    Corners: Corners.Square, Elevation: Elevation.Flat);

public static ThemeData UseRuledCards(this ThemeData theme) => theme
    .With(Kit.Card, RuledRecipe)
    .With(Kit.CardPaddingInline, Length.Zero);
```

Boxed uses the surface fill, hairline border and soft radius, and resets the inline-padding role to its declared `CardPadding` reference. The preset is a pure, fluent extension on immutable ThemeData, evaluated when constructing the root theme. `UseBoxedCards()` is the corresponding boxed preset; both chain with package inclusion and explicit `.With(...)` overrides. Consumers may independently set either binding. `Card(child)` stays unchanged. Local `style: new Style(Edge: Edge.None)` changes the edge without implicitly changing padding; if only one Card needs flush insets, use an explicit semantic Card variant or a value-only scope for that spacing, not structural recipe swapping. Stage A must show actual boxed/ruled parity for fill, both border edges, radius, block and inline padding, including explicit Fill and Ink clearing.

## 4. Rendering and the cascade

Preserve current Kit hooks: `.ui-card`, `.ui-btn`, `data-hw="card"`, `data-hw="button"` and existing supported variant/state hooks. Document any new stable variant attribute alongside existing selectors; do not rename existing roots as a side effect of styling changes (#151). Card never asks which theme is active. At host startup lower the selected Card recipe to declarations targeting its existing hook. Use the same field lowering for callers and recipes, in different layers. Button remains a native button, with its current semantics, type, disabled state, accessible name and keyboard activation.

Declare this order before any rules, weakest to strongest for normal author declarations.

```css
@layer hw.base, hw.components, hw.theme, hw.variants,
       hw.caller, hw.states, hw.app, hw.accessibility;
```

Base includes shared defaults. Components provide structural CSS. Theme supplies root recipes and scoped values. Variants refine recipes. An explicit caller wins over the variant. Component state rules follow caller styles for properties they intentionally change. The app layer follows normal state rules, so applications can directly customise hover, active, disabled and focus-visible through documented hooks without unlayered CSS or `!important`. Only accessibility guardrails such as forced-colours and reduced motion are last. Keep focus and disabled rules out of replaceable recipes.

**Local appearance variables must not inherit.** Unlike palette constants, `--hw-bg` and `--hw-fg` are element-local backing variables. Register both once via `@property` with universal syntax and `inherits: false`. Reset them on every appearance-owning component root in its base/component layer before theme, variant or caller declarations: `--hw-bg: transparent; --hw-fg: initial;`, with `color: var(--hw-fg, inherit)` where applicable. `initial` resets the local value; `--hw-fg: inherit` would explicitly inherit from the parent and is not a reset. Core and Kit roots establish their local edge-colour binding to the appropriate role as well. Explicitly reset ghost and outline fills to transparent as a fallback without `@property`. Fill/Ink clearing writes the same local defaults. Inherited theme constants and ordinary inherited text colour remain intact. Audit existing uses of these backing variables before applying global registration; verify no legacy regression.

A later-layer rule for the same property still wins regardless of selector specificity: an app's unconditional `background-color` can also replace a component hover background. To customise the base fill while preserving state treatment, expose a documented background custom-property hook; state CSS derives its colour from that value. Direct app state rules and direct app declarations remain deliberate overrides. Do not use a blanket brightness filter that dims foreground content along with the background, and do not assume a fixed brightness multiplier is perceptible on near-black buttons.

**Conceptual Paper output**, retaining existing Hyper CSS identifiers.

```css
@property --hw-bg { syntax: "*"; inherits: false; }
@property --hw-fg { syntax: "*"; inherits: false; }

@layer hw.theme {
  :root {
    color-scheme: light dark;
    --ui-surface: light-dark(#fffdf8, #191714);
    --ui-border: light-dark(#cfc6b5, #3d352d);
  }
  html[data-theme="light"], .hw-light { color-scheme: light }
  html[data-theme="dark"], .hw-dark  { color-scheme: dark }
  :root { --ui-card-pad-inline: 0px; }
  .ui-card {
    --hw-bg: transparent;
    background-color: var(--hw-bg);
    border: 0;
    border-block: 1px solid var(--ui-border);
    border-radius: 0;
    box-shadow: none;
  }
  [data-palette="vault"] {
    --ui-surface: light-dark(#ede8de, #211d19);
    --ui-surface-subtle: light-dark(#e5dfd2, #2a2520);
    --ui-border: light-dark(#cfc6b5, #3d352d);
    --ui-border-strong: light-dark(#8c2424, #e07668);
  }
}
@layer hw.components {
  .ui-card, .ui-btn {
    --hw-bg: transparent;
    --hw-fg: initial;
  }
  .ui-card {
    padding-block: var(--ui-card-pad);
    padding-inline: var(--ui-card-pad-inline);
  }
}
@layer hw.caller { .hw-edge-none { border: 0 } }
@layer hw.app { .invoice .ui-card { border-block-width: 2px } }
```

Vault changes no selector for Card. The ruled recipe stays transparent. Boxed Card reads the active scope's surface role; both treatments read the active scope's border. Resolve inherited colour pairs at the consuming element so a nested mode switch still works. Keep `light-dark()` (already used by Hyper) and preserve existing `prefers-color-scheme`/`data-theme` fallback behavior for supported older browsers. Use existing theme mode hooks and preserve existing CSS token identities. Verify actual supported browser journeys, including nested mode changes and CSS loaded with no JavaScript.

**Button.css** remains ordinary authored CSS. Representative rules follow.

```css
@layer hw.variants {
  .ui-btn[data-variant="danger"] {
    --hw-bg: var(--ui-danger);
    --hw-fg: var(--ui-on-danger); /* explicit paired role if needed */
    background-color: var(--hw-bg, transparent);
    color: var(--hw-fg, inherit);
  }
  .ui-btn[data-variant="ghost"], .ui-btn[data-variant="outline"] {
    --hw-bg: transparent;
    background-color: var(--hw-bg, transparent);
  }
}
@layer hw.states {
  .ui-btn:enabled:hover {
    background-color: color-mix(in oklab, var(--hw-bg, transparent) 90%, currentColor);
  }
  .ui-btn:enabled:active {
    background-color: color-mix(in oklab, var(--hw-bg, transparent) 82%, currentColor);
  }
  .ui-btn:disabled { opacity: .6 }
  .ui-btn:focus-visible { outline: 2px solid currentColor; outline-offset: 3px }
}
@layer hw.app {
  .invoice .ui-btn:enabled:hover { background-color: var(--invoice-hover); }
  .invoice .ui-btn:focus-visible { outline-color: var(--invoice-focus); }
}
@layer hw.accessibility {
  @media (forced-colors: active) {
    .ui-btn { border: 1px solid ButtonText; background-color: ButtonFace; color: ButtonText; }
    .ui-btn:disabled { color: GrayText; opacity: 1 }
    .ui-btn:focus-visible { outline-color: Highlight }
  }
  @media (prefers-reduced-motion: reduce) {
    .ui-btn { transition: none; animation: none }
  }
}
```

Keep the matching foreground/background pair together when overriding a variant. The background-only treatment above illustrates the contract, not a final hover palette; test dark, light, ghost and outline variants for discernible states and contrast without modifying text or icon brightness. A caller Fill/Ink choice must update the same shared appearance variables used by state rules. Verify contrast and focus visibility on real surfaces. Layer order cannot guarantee either. Unlayered author rules, inline declarations and important rules bypass this normal ordering. Hyper should emit none for these finite appearance choices. Applications should use hw.app and documented hooks, avoiding internal structure and generated utility names.

## 5. Adjacent CSS and delivery

Place Button.css beside Button.cs. At build time collect opted-in adjacent CSS into one manifest per assembly, sorted by ordinal project-relative path. Embed the bundle and expose a statically referenced registration entry point. Associate the manifest with its package's StyleContract through a statically referenced entry point. Including a contract in ThemeData automatically registers its manifest at host startup, including dependencies. No second `AddStyles(Kit)` list is needed. A consumer's own adjacent stylesheet bundle without theme entries uses a single explicit application-asset registration, or its included app contract's manifest, but never both as a requirement. Order dependencies first, then independent packages by namespace, then the app. Deduplicate by identity per host and reject conflicting asset contents. Emit the layer prelude first and use deterministic content-versioned URLs.

Development contract: support `dotnet watch` as the first, predictable workflow. In development, adjacent CSS files are explicit watch inputs; a CSS edit triggers the bundle rebuild and browser refresh, without requiring manual project/resource edits. The proof measures the edit-to-visible loop. Do not promise live injection or unrestricted source-file serving. A later optional development-only source provider can be considered only if the watch loop is measurably too slow; release and Native AOT use bundled assets exclusively. No runtime assembly scan, per-component resource strings, selector rewriting or automatic isolation. Authors namespace their selectors. Publish stable roots, supported parts, variants and state attributes. Treat changes to these hooks as API changes. A standalone patch or template emits exactly the document's hooks and classes. The host already serves all registered styles. Inserted content inherits its destination's palette and mode without a stylesheet patch.

## 6. Proof and approval gates

### Stage A: Contract proof

- **Composition:** render Core alone, Paper with Kit, and Charts with each. Demonstrate missing-role, kind, namespace and alias failures. Register two independent hosts with different themes in one process and assert that values, recipes and registrations remain isolated.
- **Card:** compare actual C#, HTML and CSS. Preserve existing root and variant hooks. Assert boxed/ruled parity, including transparent fill, both block rules, no inline rules, square corners and zero inline padding in the ruled treatment. Check explicit fill/ink clearing and block-start/block-end rules.
- **Button:** compare actual C#, HTML and CSS. Exercise default, danger, ghost/outline, disabled, focus, hover, active, forced colours and reduced motion on light and dark surfaces. Hover ghost and outline buttons inside an accent-filled Container and a boxed Card: their local fill starts transparent, local foreground must not inherit the parent's backing variable, and the parent remains unaffected. Test explicit root/variant resets with `@property` registration omitted as well. Verify native semantics, focus visibility, and compile Fill/Ink named arguments with typical static imports.
- **Cascade:** verify conflicting declarations at each layer, particularly app hover and focus overrides before accessibility guardrails, and class-order independence.
- **Scopes and patches:** register named Vault and a value-only scope that overrides length, font, text role and duration. Verify `data-palette` directly on Card's existing root, unchanged DOM structure, same-scope idempotence, and diagnostics for distinct scope collision or fragment without an explicitly supplied owning element. Render light inside dark inside Vault, patch the scoped root and a descendant independently, and instantiate a template there. Check computed styles, no network on brightness toggle, unchanged stylesheet count and exact `--hw-*`/`--ui-*` mappings plus third-party encoding, including a live existing app CSS reference.
- **Assets:** demonstrate deterministic automatic contract asset registration, packed Native AOT output, and the adjacent-CSS edit loop under `dotnet watch`.
- **Ergonomics:** compare the five-field Style against existing Container and TextStyle usage. Stop if it offers no demonstrated ergonomic or implementation benefit.

### Stage B: Consumer migration

Migrate Platform's globally ruled panels and four-colour Vault. Its InviteForm uses a custom VaultBox, so retain that markup and prove it consumes inherited variables independently of Kit Card. Port one Drop House control with real interaction states. Compare call-site length, CSS volume, generated rule count and authoring friction against the current implementation.

### Stage C: API consolidation

Map each used BoxStyle and StyleClass feature to layout, a proven Style field or adjacent CSS. Reconcile Style with `Container(color:, border:, radius:)`, `TextStyle(Color:)`, BoxDecoration and existing decoration paths. Do not freeze competing public APIs that express the same semantic operation. Choose one public route per purpose based on actual migration, share the lowering, and remove duplicate paths only after consumer and template/patch parity. Keep unmatched useful behaviour pending evidence. Publish migration examples and review package compatibility before removing APIs. Leave Units.cs and browser-native layout semantics alone.

### Decision gate

The five-field vocabulary remains a proof hypothesis, not a freeze decision. If Button requires a generic state DSL, package authors must duplicate their palette declarations, or the adjacent CSS workflow is impractical, revise the design before expanding it.

**Stage A is authorised.** Review the resulting consumer code and emitted assets before authorising Stage B or Stage C.

### Evidence

[Current theming contract](https://github.com/ReubeyWynne/hyperwidgets/blob/66ec6167f42b9c3c2288a41a2649562c8d3196f5/docs/theming.md) · [Kit Card CSS](https://github.com/ReubeyWynne/hyperwidgets/blob/66ec6167f42b9c3c2288a41a2649562c8d3196f5/Hyper.UI/Styles/kit.css#L623-L637) · [Platform theme and Vault](https://github.com/ReubeyWynne/deydotci-platform/blob/c26452e2be499303bf80118396e2e96ac68d2f0f/src/Deydotci.Theme/DeydotciTheme.cs#L60-L88)
