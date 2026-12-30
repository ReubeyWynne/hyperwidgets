![HyperWidgets.UI icon](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/assets/icon.png)

# HyperWidgets.UI

The styled component kit and `Drafting` design system for [HyperWidgets](https://github.com/ReubeyWynne/hyperwidgets). It provides accessible HTML5 controls, typed form inputs, native invoker overlays, an adaptive application shell, public-site components, and a `<table>`-backed `DataList`.

> **Preview release (`0.1.0-preview.5`, `net11.0`)**
>
> Explore every component live on [hyperwidgets.fly.dev/kit](https://hyperwidgets.fly.dev/kit) and [hyperwidgets.fly.dev/forms](https://hyperwidgets.fly.dev/forms).

## Install

```sh
dotnet add package HyperWidgets.UI --version 0.1.0-preview.5
```

`HyperWidgets.UI` depends on `HyperWidgets` and brings in `HyperWidgets.Generators` transitively.

## Setup

Register the UI kit and theme inside `AddHyper`:

```csharp
using Hyper;
using Hyper.UI;
using static Hyper.Widgets;
using static Hyper.UI.Kit;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHyper(options =>
    options.UseHyperUI(Drafting.Theme));
```

Customise palette tokens globally with `With`, or define secondary scoped themes (`options.AddTheme(...)`) applied to subtrees without server branching:

```csharp
var warmAccent = Drafting.Theme.Named("warm").With(Colors.Accent, "#c2410c", "#fb923c");
```

The browser picks light or dark values using CSS `light-dark()`, deriving foreground contrast pairs automatically.

## Included widgets

- **Shells and surfaces:** `AppShell`, `AppShellFrame`, `NavItem`, `Icon`, `IconButton`, `Card`, `Panel`, `Rule`, `StatusDot`, `ThemeToggle`, `WithDensity`
- **Public site helpers:** `SiteHeader`, `SiteSection`, `SiteHero`, `SiteHeroLayout`, `SiteGallery`, `SiteFooter`
- **Forms and inputs:** `Form`, `Field`, `TextField`, `InputField`, `FileField`, `TextArea`, `Select`, `RadioGroup`, `Checkbox`, `Button`, `SubmitButton`
- **Native HTML overlays:** `Dialog`, `Sheet`, `Menu`, `MenuItem`, `Popover`, driven declaratively by `Command.ShowModal(...)` and `Command.Close(...)`
- **Tabular data:** `DataList` with `DataColumn<T>`, `ColumnWidth`, `Sticky` columns, and responsive subgrid card fallback

![Hyper.UI kit gallery in desktop light mode](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/docs/images/site-kit-desktop.png)

## Adaptive layout with zero viewport guessing

The server sends the same HTML for phones, laptops, and desktops. All CSS lives in `@layer hw.components` using container queries:

- Narrow shells collapse navigation into a toggleable drawer.
- `DataList` renders a native `<table>` on desktop and switches to stacked labelled rows inside narrow containers.
- `Sheet` docks to the bottom edge on phones with swipe-to-dismiss gestures.
- Coarse pointers expand interactive controls to 44 px hit targets.

## Example

```csharp
DataList(Releases, [
    new DataColumn<Release>("Version", r => Mono(r.Version)) { Width = ColumnWidth.Auto, Sticky = true },
    new DataColumn<Release>("Summary", r => Text(r.Summary)) { Width = ColumnWidth.Flex() },
    new DataColumn<Release>("Status", r => StatusDot(r.Status, r.StatusText)),
], rowKey: r => "release-" + r.Version.Replace('.', '-'))
```

## Documentation

- [The kit guide](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/kit.md) ([live docs](https://hyperwidgets.fly.dev/docs/kit))
- [Theming and tokens](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/theming.md) ([live docs](https://hyperwidgets.fly.dev/docs/theming))
- [Hyper.UI API baseline](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/hyper-ui-api.md) ([live docs](https://hyperwidgets.fly.dev/docs/hyper-ui-api))

MIT licence. See [LICENSE](https://github.com/ReubeyWynne/hyperwidgets/blob/main/LICENSE).
