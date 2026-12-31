# Theming

Widgets refer to named design tokens instead of fixed colours, and the browser picks the light or dark value of each token. The server never works out which mode is active. A page or a patch therefore has the same HTML in both modes, and compiled templates keep every colour in their static parts.

## Widgets write tokens, and the stylesheet writes each token once

A `ColorToken` such as `Colors.Accent` renders as `var(--ui-accent)`, and it converts to a `Color`:

```csharp
Container(color: Colors.AccentSoft, border: new BorderSide(Colors.Accent), radius: Radius.Lg, child: Label("Inbox"))
```

`ThemeData` holds the values. `With` sets one token, with a light and a dark value for a colour, and the stylesheet writes each token as one custom property:

```csharp
var theme = Drafting.Theme.With(Colors.Accent, "#c2410c", "#fb923c");
```

```css
:root { color-scheme: light dark; --ui-accent: light-dark(#c2410c, #fb923c); /* one line per token */ }
```

A colour token can name the token for the text on top of it, so that a `Container` with that colour also sets the text colour. `ImageToken` holds a `url()` or a gradient, and `With(token, light, dark)` joins two images with `light-dark()`, so a texture can change with the mode without server-side branching. `LengthToken`, `FontToken`, `KeywordToken` and `TextRole` work in the same way for sizes, font stacks, keywords and text sizes.

## The core names only a few tokens, and a kit or an app declares the rest

`CoreTokens` holds the canvas and ink colours, the focus ring, the font family, the body text role, five spacing steps and three radii. `Hyper.UI` declares its own schema in `Colors`, `TextRoles` and `Tokens`. An app can declare more, such as `new ColorToken("app-success")`, which renders as `var(--app-success)`.

## A colour value can be any CSS colour

`Color.WithAlpha` writes the CSS `alpha()` function, so the result keeps the colour space of the colour it starts from.

An app that restyles a kit control in `@layer hw.app` can undo a property with `revert-layer`, which falls back to the value that the kit's own layer gives. Skirmish's `.find-row` does this for the four properties that its `.ui-btn` rule sets. `revert-rule` does not fit that job, because it only ignores the rule that contains it, so the other rule in the same layer would still apply.

A token's value can use `contrast-color()`, `color-mix()` and relative colours, so a theme can derive colours in the browser instead of listing both modes. Drafting derives the colours that sit on the accent this way.

A fixed colour in widget code goes through `Color.Hex("#4f46e5")`, which checks the value. `Color.Mix`, `Color.WithAlpha` and `Color.ContrastWith` derive a colour in the browser, so they work on tokens too:

```csharp
Text("3", style: new TextStyle(Weight: FontWeight.Bold, Color: Color.ContrastWith(Colors.Danger)))
```

## The `Theme` widget changes the tokens for one subtree

CSS inheritance carries the change to every descendant. `Theme(Brightness.Dark, child)` renders the subtree in dark mode whatever mode the page is in. `Theme(promo, child)` applies a scoped theme, which the app registers with `options.AddTheme`, so that every page's stylesheet has its class:

```csharp
public static ThemeData Promo { get; } = Drafting.Theme.Named("promo")
    .With(Colors.Accent, "#c2410c", "#fb923c")
    .With(Tokens.LabelStyle, "plain");

builder.Services.AddHyper(options =>
{
    options.UseHyperUI(Drafting.Theme);
    options.AddTheme(Promo);
});
```

Each scope also sets `color` again, because the text colour that a subtree inherits was resolved further up the tree.

Choose ruled Cards for the host with `options.UseHyperUI(Drafting.Theme.UseRuledCards())`. Use application CSS on a scoped class when one section needs a different Card treatment. The `LabelStyle` keyword still reaches descendants through a container style query.

## The browser follows the system mode until the user picks one

The kit's `ThemeToggle` cycles between system, light and dark in the browser alone. It sets `data-theme` on the `<html>` element and stores the choice in the `hw-theme` cookie. Patches never replace the `<html>` element, so the mode survives link navigation. On the next full page load, the shell reads the cookie and writes the attribute into the first response, so the page never shows the wrong mode first. `ThemeToggle(iconOnly: true)` is a square button that shows a screen, a sun or a moon, and keeps the label for assistive technology.

A request handler that needs the user’s theme can pass the mode as an explicit input. Renderers can read the request mode through `RenderContext.Build.ThemeMode`. Don't branch on the mode for anything that a patch sends, because the patch would then disagree with the page around it.

Browsers before April 2026 lack `contrast-color()`, so the stylesheet emits a `light-dark(#fff,#000)` fallback followed by a CIE XYZ relative-colour luminance calculation where `color(from ... xyz ...)` and `sign()` are supported. Browsers before May 2024 lack `light-dark()`, so the stylesheet emits explicit light values along with dark-mode rules for `prefers-color-scheme: dark`, `html[data-theme=dark]`, `.hw-dark`, and `.hw-light`.

## Token reference

### Core tokens (`Hyper.CoreTokens`)

| Token | CSS property | Default (`ThemeData.Default`) |
|---|---|---|
| `Canvas` | `--hw-canvas` | `Canvas` |
| `Ink` | `--hw-ink` | `CanvasText` |
| `Focus` | `--hw-focus` | `#2563eb` / `#93c5fd` |
| `FontFamily` | `--hw-font-family` | `system-ui, sans-serif` |
| `Body` | `--hw-body-size`, `--hw-body-weight` | `0.9375rem`, `400` |
| `SpaceXs` to `SpaceXl` | `--hw-space-xs` to `--hw-space-xl` | `4px`, `8px`, `16px`, `24px`, `32px` |
| `RadiusSm` to `RadiusLg` | `--hw-radius-sm` to `--hw-radius-lg` | `4px`, `8px`, `12px` |

### Kit colours (`Hyper.UI.Colors` in `Drafting.Theme`)

| Token | CSS property | Light / Dark (`Drafting.Theme`) | Paired `On` token |
|---|---|---|---|
| `Canvas` | `--hw-canvas` | `#f7f7f5` / `#0e0f10` | |
| `Ink` | `--hw-ink` | `#111213` / `#f1f2f0` | |
| `Focus` | `--hw-focus` | `var(--ui-accent)` | |
| `Surface` | `--ui-surface` | `#ffffff` / `#141618` | `Ink` |
| `SurfaceSubtle` | `--ui-surface-subtle` | `#f0f0ec` / `#1b1e21` | `Ink` |
| `SurfaceRaised` | `--ui-surface-raised` | `#ffffff` / `#1d2024` | `Ink` |
| `InkMuted` | `--ui-ink-muted` | `#55585c` / `#92979e` | |
| `InkSubtle` | `--ui-ink-subtle` | `#7a7e84` / `#6f747b` | |
| `Border` | `--ui-border` | `#dcdcd6` / `#282b30` | |
| `BorderStrong` | `--ui-border-strong` | `#111213` / `#5c626b` | |
| `Primary` | `--ui-primary` | `#111213` / `#f1f2f0` | `OnPrimary` |
| `OnPrimary` | `--ui-on-primary` | `#ffffff` / `#0e0f10` | |
| `Accent` | `--ui-accent` | `#0f766e` / `#2dd4bf` | `OnAccent` |
| `OnAccent` | `--ui-on-accent` | `contrast-color(var(--ui-accent))` | |
| `AccentSoft` | `--ui-accent-soft` | `color-mix(in oklab,var(--ui-accent) 10%,var(--ui-surface))` | `Ink` |
| `Success` | `--ui-success` | `#15803d` / `#4ade80` | |
| `Warning` | `--ui-warning` | `#a16207` / `#facc15` | |
| `Danger` | `--ui-danger` | `#dc2626` / `#f87171` | |

### Text roles (`Hyper.UI.TextRoles` and `TextStyle.*`)

| Role / Preset | CSS properties | Drafting size and weight |
|---|---|---|
| `Display` (`TextStyle.Display`) | `--ui-display-size`, `--ui-display-weight` | `clamp(1.75rem, 1.3rem + 2vi, 2.5rem)`, `700` |
| `Headline` (`TextStyle.Headline`) | `--ui-headline-size`, `--ui-headline-weight` | `clamp(1.375rem, 1.1rem + 1.2vi, 1.875rem)`, `700` |
| `Title` (`TextStyle.Title`) | `--ui-title-size`, `--ui-title-weight` | `1rem`, `600` |
| `Body` (`TextStyle.Body`) | `--hw-body-size`, `--hw-body-weight` | `0.875rem`, `400` |
| `Small` (`TextStyle.Small`) | `--ui-small-size`, `--ui-small-weight` | `0.8125rem`, `400` |

`TextStyle.Muted` sets `Color: Colors.InkMuted` on the body role.

### Kit layout, typography and style-query tokens (`Hyper.UI.Tokens`)

| Token | CSS property | Drafting value (and alternatives) |
|---|---|---|
| `Sans` | `--hw-font-family` | `ui-sans-serif, system-ui, -apple-system, sans-serif` |
| `Mono` | `--ui-font-mono` | `ui-monospace, 'SFMono-Regular', Menlo, monospace` |
| `Heading` | `--ui-font-heading` | `var(--hw-font-family)` |
| `ControlHeight` | `--ui-control-h` | `32px` (`ui-compact` `28px`, `ui-comfortable` `40px`) |
| `TouchTarget` | `--ui-touch-target` | `44px` |
| `ControlPadding` | `--ui-control-px` | `12px` |
| `CardPadding` | `--ui-card-pad` | `14px` |
| `SiteMeasure` | `--ui-site-measure` | `72rem` |
| `SiteGutter` | `--ui-site-gutter` | `clamp(1rem, 4vi, 3rem)` |
| `SiteSectionPadding` | `--ui-site-section-pad` | `clamp(2rem, 5vi, 5rem)` |
| `SiteGap` | `--ui-site-gap` | `clamp(1rem, 3vi, 2rem)` |
| `SiteGalleryMinimum` | `--ui-site-gallery-min` | `15rem` |
| `SiteHeroRatio` | `--ui-site-hero-ratio` | `4 / 3` |
| `SiteOverlayRatio` | `--ui-site-overlay-ratio` | `21 / 9` |
| `SiteGalleryRatio` | `--ui-site-gallery-ratio` | `4 / 3` |
| `LabelStyle` | `--ui-label` | `plain` (`mono` for uppercase monospace micro-labels) |
| `IndicatorStyle` | `--ui-indicator` | `rule` (`fill` for background-only active nav items) |
| `CornerShape` | `--ui-corner-shape` | `round` (`squircle`, `bevel`, `scoop`, `notch` or `square` in browsers that support CSS `corner-shape`, and round corners elsewhere) |


## Motion profiles control how widgets respond.

Apply a profile to a theme or a subtree. The profile changes only motion tokens, so you can pair any colour scheme with any profile.

```csharp
var soft = Drafting.Theme.Named("soft").With(MotionStyles.Fluid);
var terminal = Drafting.Theme.Named("terminal").With(MotionStyles.Instant);
```

Drafting uses `Precise`. Choose `Fluid` for elastic presses and releases, `Gentle` for gradual fades, `Relaxed` for a small rebound or `Mechanical` for short linear transitions. `Instant` removes the transitions and press displacement.

Buttons, fields, navigation and overlays use the nearest profile. To animate your own widgets, pass a role to `Eases`.

```csharp
var marker = Text("Selected").Eases(Eased.Position, MotionRole.Reposition);
var train = Text("Express").Eases(Eased.Position, 500.Ms());
```

The marker follows the profile. The train always takes 500 ms to move when motion is enabled. Both respect the browser’s reduced motion setting.

Each role exposes a timing token. For example, `soft.With(MotionRole.Hover.Timing, "140ms ease-out")` changes the hover timing. The other roles are `Press`, `Release`, `Enter`, `Exit` and `Reposition`. Use `MotionStyles.PressScale`, `PressOffset` and `EntryScale` to adjust the shape and displacement. `EntryScale` is a number, such as `0.94`.

Open Settings and select Motion to try a profile with the current theme. Reset the profile to restore the preset’s timing.

## The docs site's settings dialog

The docs site (`samples/Site`) shows how far tokens alone go. Its Settings dialog swaps the whole page between Drafting, Soft, Terminal, Editorial, Warm and Blueprint. Each theme is a `ThemeData` with a name, registered with `options.AddTheme`, so the dialog only puts its `hw-t-<name>` class on the `<html>` element. A token editor in the same dialog sets single tokens, such as the accent, the corner radius and the panel style, as inline custom properties on `<html>`, and prints the matching C# for the `With` calls. The choice lives in `localStorage` and applies before the first paint, so the server renders the same HTML for every visitor.

### Switch a named theme in the browser

Register each named `ThemeData` with `options.AddTheme(theme)`, then use the theme itself with `ThemeWhen`, for example `panel.ThemeWhen(blueprint, () => Selected.Value == "blueprint")`. The server verifies registration; the generated CSS class remains an implementation detail. Keep a usable default theme for a page without JavaScript.
