# Hyper 1.0 styling and theme architecture

**Stage A approved · [#314](https://github.com/ReubeyWynne/hyperwidgets/issues/314) · 29 December 2026**

## Decision

Proceed with a bounded proof of composition-first theming. Keep layout in Hyper widgets, test a four-field typed appearance value, and let component authors write CSS beside their C#. A root theme chooses treatments for named component slots. A nested scope can change values only.

The practical test is whether a designer can give every Card a ruled edge, change four colours inside Vault, and still write `Card(child)` everywhere. A second test is whether Button keeps its behaviour and accessibility across variants without a C# selector language.

All API signatures and generated CSS are illustrative; the Vault palette is drawn from Platform.

## 1. What a page author writes

```csharp
Column(children: [
    Card(summary),
    Card(details),
    Button("Refresh", onPressed: Call(refresh)),
    Button("Archive", variant: ButtonVariant.Danger,
           disabled: locked, onPressed: Call(archive))
])
```

Keep layout in Row, Column, Expanded and the existing sizing, padding and alignment APIs. Page authors use component variants, Container, TextStyle and authored CSS for local styling. `Style` belongs to a named root recipe selected by the host.

**Cap the recipe at four optional fields** on one immutable `Style` value. Use named arguments and the qualified `StyleFill.None` and `StyleInk.Inherit` choices.

| Field | Accepted choice | Effect on the owning element |
|---|---|---|
| Fill | Colour role or `StyleFill.None` | Background colour, or explicitly transparent |
| Ink | Colour role or `StyleInk.Inherit` | Foreground colour, or explicitly inherited foreground |
| Edge | None, Hairline, RuleBlock, RuleStart, RuleEnd | No border, one-pixel solid border, or hairline on both block edges, block-start, or block-end, using the border role |
| Corners | Square, Soft, Pill | Zero, standard radius, or fully rounded |

Each field owns its entire effect. Every rule-only Edge clears all other border edges before setting its named logical edges. An omitted field contributes nothing; `StyleFill.None` means transparent (not missing), `StyleInk.Inherit` means inherited foreground (not transparent), and `Edge.None` and `Corners.Square` expressly clear earlier treatments. These are finite typed alternatives, not synthetic palette roles. `a.Merge(b)` takes each supplied field from b and retains the rest from a. Resolve to one choice per field per layer before emission. The host emits one recipe rule on the root hook. A complete replacement recipe does not inherit omitted declarations from a previous recipe; structural component CSS still applies.

At startup the stylesheet lowers each recipe to declarations on its component root. Page, patch and template rendering carry the existing component hooks. Per-record changes use existing widget arguments, variants or authored CSS. Padding and other layout concerns use the existing layout vocabulary. Specialised typography, gradients, media queries, shadows and transitions can use adjacent CSS.

## 2. One declaration per role, one contract per package

`ThemeData` is immutable. Its **values** map contains typed constants: colour roles (including light/dark colour pairs), length roles (spacing, padding, size, radius and density), font roles, text roles (at least size and weight; preserve existing supported typography attributes), duration/motion roles and existing typed theme values needed by consumers. Its **recipes** map binds stable slots to complete Style values. A recipe is simply a named Style. It cannot render children, select descendants or run during rendering. A slot names an element's default appearance. Behaviour, structure and variant selectors stay with the component. Values and recipes are separate maps even when a pure C# theme preset sets entries in both. No nullable mirror of each palette or scale is necessary.

Each package publishes typed handles alongside its immutable contract. Consumers compose those contracts and override the same handles.

```csharp
var plain = ThemeData.Default.Include(HyperStyles.Contract)
    .With(CoreTokens.Ink, "#24211c", "#eee8dc");

var paper = plain.Include(KitStyles.Contract)
    .UseRuledCards()
    .With(Colors.Border, "#cfc6b5", "#3d352d");

var dashboard = paper.Include(ChartsStyles.Contract);

var vault = ThemeValues.Named("vault")
    .With(Colors.Surface, "#ede8de", "#211d19")
    .With(Colors.SurfaceSubtle, "#e5dfd2", "#2a2520")
    .With(Colors.Border, "#cfc6b5", "#3d352d")
    .With(Colors.BorderStrong, "#8c2424", "#e07668");

var compact = ThemeValues.Named("compact")
    .With(Tokens.CardPadding, 12)
    .With(CoreTokens.FontFamily, "system-ui, sans-serif")
    .With(CoreTokens.Body, Length.Rem(.875), FontWeight.W400)
    .With(HyperStyles.MotionDuration, TimeSpan.FromMilliseconds(120));

ThemeScope(vault, Card(summary));
```

Core owns the shared values needed by core widgets: canvas, ink, focus, spacing/radii, body font and typography, and shared motion/shadow values where justified. Kit owns component slots, its existing surface/border and expanded palette, additional text roles, control/touch sizes and component density values. Preserve existing role ownership and published CSS variable identities. Core-only edges may use a Core border default where needed; Kit components bind their existing border role as the local edge colour. Do not move Kit's surface/border roles to Core or duplicate values gratuitously. Charts can depend on Core alone. A theme author may use base classes privately to construct data. Hyper consumes only the resulting data. The proof must show the non-colour roles explicitly; a core-only consumer does not reference or include Kit.

### Extension and validation

An independent package declares typed keys alongside the values and slots that use them. The adjacent asset factory selects the bundle associated with the package's assembly.

```csharp
public static class ChartsStyles
{
    private const string Package = "com.acme.charts";
    public static ColorToken Grid { get; } = new(StyleContract.TokenName(Package, "grid"));
    public static StyleContract Contract { get; } = StyleContract.Adjacent(
        Package, new ThemeData().With(Grid, "#ddddee", "#454555"),
        typeof(ChartsStyles), [HyperStyles.Contract]);
}
```

A role may refer to another compatible role, such as a component padding default referencing a common padding constant. Missing references and alias cycles are diagnosed at startup.

- **Composition.** Include declared dependencies first, reject cycles, then fill missing values and slots from package defaults. Existing overrides survive. Explicit With replaces a named entry, with the last explicit binding winning. Replacing a slot replaces its whole Style. Component base CSS still applies. A single colour supplies both modes. A pair supplies each explicitly.
- **Compatibility.** The package declarations define its required set. The theme's included contracts are the authoritative package list; register their manifests automatically at host startup and validate the final theme once. Require every role and slot declared by those contracts, valid typed values including non-colour values, both colour modes, resolved defaults/aliases and recipe references. Report missing package and key together. No silent fallback to a different theme. Defaults provide fallback during composition. A Kit host configured explicitly with a core-only theme must either explicitly include Kit (or use the default Kit configuration) or fail validation. A package adding a role ships its default. A package may depend only on Core; including Kit is a deliberate consumer choice, not a universal requirement.
- **Scopes.** Register named partial value sets with the host (e.g. `ThemeValues.Named("vault")`), validate names/keys against the root and emit only explicitly supplied properties. Duplicate scope names within a host must be diagnosed. Omitted values inherit from the nearest ancestor. Scope APIs cannot accept slots. Use existing widget arguments, variants or authored CSS for local exceptions. No nested recipe switching or selector boundaries. `ThemeScope(scope, child)` decorates the child's single owning element with `data-palette="{name}"`, preserving its class, key, attributes and legacy theme hook where applicable; no wrapper or sibling. A fragment, text-only result or widget without exactly one owning element is diagnosed and requires an explicit container or separate scopes on individual roots. The same palette identity on that root is idempotent; a different identity is an error, never silent overwrite. Compose the values into one named scope or explicitly nest elements instead. A keyed replacement of the scoped root must render the same scoped widget/attributes as a fresh render; descendants patched separately inherit from the surviving scoped root.

## 3. Card's appearance and structural padding

The current Kit ruled Card retains both block edges, removes inline borders and inline padding, has square corners and a transparent background. Platform also has section rules using block-end only, so do not overload one ambiguous Ruled edge name. Use `Edge.RuleBlock` for Card and `Edge.RuleEnd` for a bottom rule. Keep these independently useful finite choices, not arbitrary per-side border declarations.

Padding is already a layout concern; do not grow Style into a second layout API just to accommodate Card. Give Kit a typed `CardPaddingInline` length role whose default references the existing `CardPadding` role. Card's block padding keeps the existing `CardPadding` constant; its inline padding reads `CardPaddingInline`. A named built-in root preset configures both the appearance slot and the appropriate structural constant as two ordinary immutable With operations, not a new recipe DSL or a keyword selector:

```csharp
// Within Kit: a reusable Style plus a fluent extension
// for the accompanying component density setting.
public static readonly Style RuledRecipe = new(
    Fill: StyleFill.None, Edge: Edge.RuleBlock,
    Corners: Corners.Square);

public static ThemeData UseRuledCards(this ThemeData theme) => theme
    .With(Kit.Card, RuledRecipe)
    .With(Kit.CardPaddingInline, Length.Zero);
```

Boxed uses the surface fill, hairline border and soft radius, and resets the inline-padding role to its declared `CardPadding` reference. The preset is a pure, fluent extension on immutable ThemeData, evaluated when constructing the root theme. `UseBoxedCards()` is the corresponding boxed preset; both chain with package inclusion and explicit `.With(...)` overrides. Consumers may independently set either binding. `Card(child)` stays unchanged. For one Card with different insets, use a value-only scope for the spacing role or authored CSS on an explicit class. Stage A must show actual boxed/ruled parity for fill, both border edges, radius, block and inline padding, including explicit Fill and Ink clearing.

## 4. Rendering and the cascade

Preserve current Kit hooks: `.ui-card`, `.ui-btn`, `data-hw="card"`, `data-hw="button"` and existing supported variant/state hooks. Document any new stable variant attribute alongside existing selectors; do not rename existing roots as a side effect of styling changes (#151). Card never asks which theme is active. At host startup lower the selected Card recipe to declarations targeting its existing hook. Button remains a native button, with its current semantics, type, disabled state, accessible name and keyboard activation.

Declare this order before any rules, weakest to strongest for normal author declarations.

```css
@layer hw.base, hw.components, hw.theme, hw.variants,
       hw.states, hw.app, hw.accessibility;
```

Base includes shared defaults. Components provide structural CSS. Theme supplies root recipes and scoped values. Variants refine recipes. Component state rules follow variants. The app layer follows normal state rules, so applications can directly customise hover, active, disabled and focus-visible through documented hooks without unlayered CSS or `!important`. Only accessibility guardrails such as forced-colours and reduced motion are last. Keep focus and disabled rules out of replaceable recipes.

**Local appearance variables must not inherit.** Unlike palette constants, `--hw-bg` and `--hw-fg` are element-local backing variables. Register both once via `@property` with universal syntax and `inherits: false`. Reset them on every appearance-owning component root in its base/component layer before theme and variant declarations: `--hw-bg: transparent; --hw-fg: initial;`, with `color: var(--hw-fg, inherit)` where applicable. `initial` resets the local value; `--hw-fg: inherit` would explicitly inherit from the parent and is not a reset. Core and Kit roots establish their local edge-colour binding to the appropriate role as well. Explicitly reset ghost and outline fills to transparent as a fallback without `@property`. Fill/Ink clearing writes the same local defaults. Inherited theme constants and ordinary inherited text colour remain intact. Audit existing uses of these backing variables before applying global registration; verify no legacy regression.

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
    padding-inline: var(--ui-card-pad-inline);
  }
}
@layer hw.app { .invoice .ui-card { border-block-width: 2px } }
```

Vault changes no selector for Card. The ruled recipe stays transparent. Boxed Card reads the active scope's surface role; both treatments read the active scope's border. Resolve inherited colour pairs at the consuming element so a nested mode switch still works. Keep `light-dark()` (already used by Hyper) and preserve existing `prefers-color-scheme`/`data-theme` fallback behavior for supported older browsers. Use existing theme mode hooks and preserve existing CSS token identities. Verify actual supported browser journeys, including nested mode changes and CSS loaded with no JavaScript.

**Button.hyper.css** remains ordinary authored CSS. Representative rules follow.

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

Keep the matching foreground/background pair together when overriding a variant. The background-only treatment above illustrates the contract, not a final hover palette; test dark, light, ghost and outline variants for discernible states and contrast without modifying text or icon brightness. Verify contrast and focus visibility on real surfaces. Layer order cannot guarantee either. Unlayered author rules, inline declarations and important rules bypass this normal ordering. Hyper should emit none for these finite appearance choices. Applications should use hw.app and documented hooks, using supported component hooks.

## 5. Adjacent CSS and delivery

Keep Button.hyper.css and Card.hyper.css alongside the Kit source. At build time discover `*.hyper.css` recursively using the SDK item excludes. The suffix opts a stylesheet in by itself. For other `.css` files, add a `HyperAdjacentCss` item. The build combines both sources in one manifest per assembly, sorted by ordinal project-relative path. Embed the bundle and expose a statically referenced registration entry point. Associate the manifest with its package's StyleContract through a statically referenced entry point. Including a contract in ThemeData automatically registers its manifest at host startup, including dependencies. No second `AddStyles(Kit)` list is needed. A consumer's own adjacent stylesheet bundle without theme entries uses a single explicit application-asset registration, or its included app contract's manifest, but never both as a requirement. Order dependencies first, then independent packages by namespace, then the app. Deduplicate by identity per host and reject conflicting asset contents. Emit the layer prelude first and use deterministic content-versioned URLs.

A Debug build also embeds the sorted source list for opted-in CSS. A Development host reads those source files when serving the stylesheet. Reload the page to see changes in the same running process. The stylesheet uses a stable unversioned URL and content ETags with revalidation. If the checkout is unavailable, the host can use the embedded bundle. Release and packed Native AOT use embedded CSS and content-versioned URLs. No directory scanning or request-selected source paths. Authors namespace selectors and publish stable roots, parts and variants. Patches and templates emit the same hooks as full renders.

## 6. Proof and approval gates

### Stage A: Contract proof

- **Composition:** render Core alone, Paper with Kit, and Charts with each. Demonstrate missing-role, kind, namespace and alias failures. Register two independent hosts with different themes in one process and assert that values, recipes and registrations remain isolated.
- **Card:** compare actual C#, HTML and CSS. Preserve existing root and variant hooks. Assert boxed/ruled parity, including transparent fill, both block rules, no inline rules, square corners and zero inline padding in the ruled treatment. Check explicit fill/ink clearing and block-start/block-end rules.
- **Button:** compare actual C#, HTML and CSS. Exercise default, danger, ghost/outline, disabled, focus, hover, active, forced colours and reduced motion on light and dark surfaces. Hover ghost and outline buttons inside an accent-filled Container and a boxed Card: their local fill starts transparent, local foreground must not inherit the parent's backing variable, and the parent remains unaffected. Test explicit root/variant resets with `@property` registration omitted as well. Verify native semantics, focus visibility, and compile Fill/Ink named arguments with typical static imports.
- **Cascade:** verify conflicting declarations at each layer, particularly app hover and focus overrides before accessibility guardrails, and class-order independence.
- **Scopes and patches:** register named Vault and a value-only scope that overrides length, font, text role and duration. Verify `data-palette` directly on Card's existing root, unchanged DOM structure, same-scope idempotence, and diagnostics for distinct scope collision or fragment without an explicitly supplied owning element. Render light inside dark inside Vault, patch the scoped root and a descendant independently, and instantiate a template there. Check computed styles, no network on brightness toggle, unchanged stylesheet count and exact `--hw-*`/`--ui-*` mappings plus third-party encoding, including a live existing app CSS reference.
- **Assets:** demonstrate deterministic automatic contract asset registration, packed Native AOT output, and the adjacent-CSS edit loop without recompiling or restarting the Development host.
- **Ergonomics:** compare root recipes against repeating local Container and TextStyle treatments. Stop if it offers no demonstrated ergonomic or implementation benefit.

### Stage B: Consumer migration

Migrate Platform's globally ruled panels and four-colour Vault. Its InviteForm uses a custom VaultBox, so retain that markup and prove it consumes inherited variables independently of Kit Card. Port one Drop House control with real interaction states. Compare call-site length, CSS volume, generated rule count and authoring friction against the current implementation.

### Stage C: API consolidation

The migration maps the former BoxStyle and StyleClass rules to typed layout, semantic recipe fields or adjacent CSS. Reconcile Style with `Container(color:, border:, radius:)`, `TextStyle(Color:)`, BoxDecoration and existing decoration paths. Do not freeze competing public APIs that express the same semantic operation. Choose one public route per purpose based on actual migration, share the lowering, and remove duplicate paths only after consumer and template/patch parity. Keep unmatched useful behaviour pending evidence. Publish migration examples and review package compatibility before removing APIs. Leave Units.cs and browser-native layout semantics alone.

### Decision gate

The four-field vocabulary remains a proof hypothesis, not a freeze decision. If Button requires a generic state DSL, package authors must duplicate their palette declarations, or the adjacent CSS workflow is impractical, revise the design before expanding it.

**Stage A is authorised.** Review the resulting consumer code and emitted assets before authorising Stage B or Stage C.

### Evidence

[Current theming contract](https://github.com/ReubeyWynne/hyperwidgets/blob/66ec6167f42b9c3c2288a41a2649562c8d3196f5/docs/theming.md) · [Kit Card CSS](https://github.com/ReubeyWynne/hyperwidgets/blob/66ec6167f42b9c3c2288a41a2649562c8d3196f5/Hyper.UI/Styles/kit.css#L623-L637) · [Platform theme and Vault](https://github.com/ReubeyWynne/deydotci-platform/blob/c26452e2be499303bf80118396e2e96ac68d2f0f/src/Deydotci.Theme/DeydotciTheme.cs#L60-L88)
