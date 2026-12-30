# Stage A styling proof

See the [approved architecture](hyper-1.0-styling-architecture.md). The comparison page is opt-in. All Kit hosts use these Card and Button styles. Run Demo with `HYPER_STYLE_PROOF=boxed` or `HYPER_STYLE_PROOF=ruled` and open `/styling-proof`. For the browser check, run `BASE_URL=https://localhost:5080 HYPER_STYLE_PROOF=ruled node tests/browser/styling-proof.mjs` against a running ruled host, or substitute `boxed` against a boxed host.

The application picks the treatment on the host. Neither Card nor its child needs to read the theme.

```csharp
var theme = Ui.AppTheme.Include(KitStyles.Contract).Include(StylingProofPage.Charts);
theme = theme.UseRuledCards();
options.AddThemeValues(StylingProofPage.Vault);
options.UseHyperUI(theme);
```

The proof page uses a value-only scope. Kit owns the Card recipe, and a page can still use ordinary widget arguments for local text treatment.

```csharp
ThemeScope(Vault, Card(content, key: "proof-vault"));
Text("Chart role", style: new TextStyle(Color: Grid));
```

The rendered Vault Card and nested Ghost button start with these tags.

```html
<div id="proof-vault" class="w hw-fw hw-t-vault ui-card" data-palette="vault" data-hw="card">
<button id="proof-ghost" class="w ui-btn ui-ghost" data-hw="button" data-hw-variant="ghost" type="button" data-on:click="void 0">
```

The ruled stylesheet emits these rules. The existing named-theme class remains the selector for Vault's values, while `data-palette` records the palette on the owning element.

```css
.hw-t-vault{--ui-border:light-dark(#cfc6b5,#3d352d);--ui-border-strong:light-dark(#8c2424,#e07668);--ui-surface:light-dark(#ede8de,#211d19);--ui-surface-subtle:light-dark(#e5dfd2,#2a2520);}
@layer hw.theme{
.ui-card{--hw-bg:transparent;background-color:var(--hw-bg);border:0;border-block:1px solid var(--hw-edge-color,currentColor);border-radius:0;}
}
```

The preset changes the host's Card recipe and inline padding role together. Boxed and ruled Cards have the same hooks. The scope preserves inherited foreground and font when it sets only the four Vault colour roles. Compiled templates replay the scoped root's UTF-8 markup, validating host registration and the recorded root owner. Tests compare both keyed root and standalone descendant patches with fresh renders.

Kit includes `Button.hyper.css` and `Card.hyper.css` through its contract. Card’s component CSS clears its shadow. Core declares the existing six `MotionRole` timing keys, which the Kit profiles can override. The independent packed app uses the same authoring API with its own assembly:

```csharp
StyleContract.Adjacent("smoke.app", new ThemeData(),
    typeof(CountCard), [KitStyles.Contract]);
```

Save a component stylesheet as `*.hyper.css` to include it automatically. Use an explicit `HyperAdjacentCss` item for ordinary `.css` files. The build sorts both sets together by project-relative path and embeds the bundle. A Debug build also embeds the source list. To edit CSS without rebuilding, start Demo in Development from a Debug build and reload the page after saving an adjacent CSS file:

```sh
HYPER_STYLE_PROOF=boxed ASPNETCORE_ENVIRONMENT=Development \
    dotnet run --project samples/Demo -c Debug --no-launch-profile
```

Development uses an unversioned stylesheet URL with `Cache-Control: no-cache` and a content ETag. The served bytes are revalidated on refresh. The stylesheet link has no subresource integrity attribute. In the Demo proof, saving a CSS rule changed the next response and its ETag with the same server PID. A conditional request returned 304 before the edit and 200 after it. The source provider does not trigger a browser refresh or inject CSS into open pages. Release builds use the embedded bundle and content-versioned URL.

The scratch packages also ran in a separate app restored from a local NuGet feed. Its scoped Card rendered on the declared root, and the stylesheet served both the ruled recipe and the embedded Kit variants. The package smoke workflow checks the scoped Card and the Kit and consumer bundles after a Native AOT publish. Local verification uses the managed path because the workspace lacks the Linux Native AOT compiler toolchain.


In the Chromium proof, an explicit light Card inside a dark Vault Card uses Vault's light surface while its parent uses Vault's dark surface. The default primary and danger buttons meet a 4.5:1 text contrast check in both modes, including when the backing custom property registrations are removed. This check does not cover contrast for every interaction state or browser.

The [migration checkpoint](styling-migration.md) records the default Kit cutover, sample changes, and remaining API overlap.
