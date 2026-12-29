# Stage A styling proof

See the [approved architecture](hyper-1.0-styling-architecture.md). The proof is opt-in. Run Demo with `HYPER_STYLE_PROOF=boxed` or `HYPER_STYLE_PROOF=ruled` and open `/styling-proof`. For the browser check, run `BASE_URL=https://localhost:5080 HYPER_STYLE_PROOF=ruled node tests/browser/styling-proof.mjs` against a running ruled host, or substitute `boxed` against a boxed host.

The application picks the treatment on the host. Neither Card nor its child needs to read the theme.

```csharp
var theme = Ui.AppTheme.Include(StageAStyles.Contract).Include(StylingProofPage.Charts);
theme = theme.UseRuledCards();
options.AddThemeValues(StylingProofPage.Vault);
options.UseHyperUI(theme);
```

The proof page uses a value-only scope and can still clear specific fields at a call site.

```csharp
ThemeScope(Vault, Card(content, key: "proof-vault"));
Card(Text("Caller clearing"),
    new Style(Fill: StyleFill.None, Ink: StyleInk.Inherit, Edge: Edge.None),
    key: "proof-clear");
```

`StyleInk` and `StyleFill` avoid ambiguous references with the existing consumer palette members. The wider solution build caught the `Ink` collision in Clockwork, Drop House and Rail.

The rendered Vault Card and nested Ghost button start with these tags.

```html
<div id="proof-vault" class="w hw-fw hw-t-vault ui-card" data-palette="vault" data-hw="card">
<button id="proof-ghost" class="w ui-btn ui-ghost" data-hw="button" data-hw-variant="ghost" type="button" data-on:click="void 0">
```

The ruled stylesheet emits these rules. The existing named-theme class remains the selector for Vault's values, while `data-palette` records the palette on the owning element.

```css
.hw-t-vault{--ui-border:light-dark(#cfc6b5,#3d352d);--ui-border-strong:light-dark(#8c2424,#e07668);--ui-surface:light-dark(#ede8de,#211d19);--ui-surface-subtle:light-dark(#e5dfd2,#2a2520);color:var(--hw-ink);font-family:var(--hw-font-family)}
@layer hw.theme{
.ui-card{--hw-bg:transparent;background-color:var(--hw-bg);border:0;border-block:1px solid var(--hw-edge-color,currentColor);border-radius:0;box-shadow:none;}
}
```

One root recipe is clearer than requiring a caller to combine several Container arguments at every Card call site. The value-only scope also preserves the Card's markup and includes its descendants without restating the recipe. The case for caller Style is less clear where a widget already owns a colour, radius or border argument. This proof keeps both paths available for comparison.

The prototype retains the existing reset, token and layout layers before component styling. Kit CSS is registered when its proof contract is included, and the proof opts into two adjacent files with `HyperAdjacentCss`. The build target sorts project-relative paths ordinally and embeds a single manifest. The packed application uses the same build target to opt into its own stylesheet. Each contract references its known resource directly. The scoped owning element uses runtime rendering so it can verify there is exactly one owner. A descendant component can still compile and render through the existing template machinery.

To test an adjacent CSS edit, use restart mode:

```sh
HYPER_STYLE_PROOF=boxed dotnet watch --project samples/Demo --no-hot-reload run
```

In the local measurement, the normal Hot Reload run noticed the file change but kept serving the original asset. Restart mode served the changed CSS and a new versioned stylesheet URL 34 seconds after the edit. That measurement covers the server rebuild and delivery. It does not measure a browser auto-refresh.

The scratch packages also ran in a separate app restored from a local NuGet feed. Its scoped Card rendered on the declared root, and the stylesheet served both the ruled recipe and the embedded Kit variants. The existing package smoke workflow now checks the scoped Card and the Kit and consumer bundles after a Native AOT publish. Local verification uses the managed path because the workspace lacks the Linux Native AOT compiler toolchain.


In the Chromium proof, an explicit light Card inside a dark Vault Card uses Vault's light surface while its parent uses Vault's dark surface. The default primary and danger buttons meet a 4.5:1 text contrast check in both modes, including when the backing custom property registrations are removed. This check does not cover contrast for every interaction state or browser.
