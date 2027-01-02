# Theme scopes and component styling

A host installs a complete theme through `HyperOptions.Theme` or `UseHyperUI`. Register additional themes with `AddTheme`. A named copy of Drafting supplies a complete palette. A new named `ThemeData` supplies only its declared roles.

```csharp
var warm = Drafting.Theme.Named("warm").UseRuledCards();
var vault = new ThemeData().Named("vault")
    .With(Colors.Surface, "#ede8de", "#211d19");

options.UseHyperUI().AddTheme(warm).AddTheme(vault);
var summary = Theme(vault, Card(Text("Résumé"), key: "summary"));
```

The Card owns the element `<div id="summary" data-palette="vault" ...>`. Its class includes `hw-t-vault`. The stylesheet declares `.hw-t-vault{--ui-surface:light-dark(#ede8de,#211d19);}`, and the Card uses that surface through its component rule. Colour and font are inherited when the scope omits the Core ink and font-family roles. A scope that supplies either role reapplies the matching CSS property on its owning element.

A named scope requires one owning element. Wrap fragments in an explicit container or apply themes individually. The same theme applied twice to a root is idempotent. Distinct themes cannot share a root. Registered themes also work with `ThemeWhen` for client switching.

A compositional `StyleContract` retains role ownership, dependencies and adjacent CSS. Card presets set Kit CSS values for fill, inline border, radius and padding. Block rules and accessibility styling live in the Card stylesheet. App overrides belong in `hw.app`.

| Before | Migration |
| --- | --- |
| `ThemeValues.Named("vault")` | `new ThemeData().Named("vault")` |
| `AddThemeValues(vault)` | `AddTheme(vault)` |
| `ThemeScope(vault, child)` | `Theme(vault, child)` |
| A root Card recipe using `Style` and `StyleSlot` | Use `UseRuledCards()` or `UseBoxedCards()`. For custom appearance, target the Card's public hook in authored app CSS. |
| `LabelStyle` with `"plain"` or `"mono"` | Use `UseMonoLabels(false)` for plain or `UseMonoLabels()` for mono. |
| `IndicatorStyle` with `"rule"` or `"fill"` | Use `UseRuleIndicators()` for rule or `UseRuleIndicators(false)` for fill. |

The two preset tokens select CSS variable fallbacks on the element that uses them. A space supplies the normal declarations. The CSS-wide value `initial` activates the fallback. Both forms inherit into descendant controls and work when the control owns the scope.
