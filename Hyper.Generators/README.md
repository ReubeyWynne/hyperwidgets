![HyperWidgets.Generators icon](https://raw.githubusercontent.com/ReubeyWynne/hyperwidgets/main/assets/icon.png)

# HyperWidgets.Generators

Compile-time Roslyn source generators, analyzers, and the prebuild route tool for [HyperWidgets](https://github.com/ReubeyWynne/hyperwidgets).

Most applications do not reference this package directly. Installing `HyperWidgets` (or `HyperWidgets.UI`) pulls `HyperWidgets.Generators` in automatically with the required build targets and analyzers.

> **Requirements (`0.1.0-preview.2`)**
>
> Targets `.NET 11` (`net11.0`) and Roslyn `5.12.0`. Requires the `.NET 11` SDK to compile projects and run the route prebuild tool.

## What it generates

1. **Compiled UTF-8 templates (`TemplateGenerator`, `HW0001`)**
   Compiles eligible `partial record` `Component` and `Page` types into baked static UTF-8 byte spans while leaving dynamic value holes evaluated per request. Enable `options.VerifyTemplates = true` in development to assert exact byte parity against uncompiled rendering. `MethodTemplateGenerator` does the same for the widget methods of a `Region` and for methods that carry `[Template]`, and intercepts their calls.

2. **Browser lambda translator (`ClientGenerator`, `HW0002`, `HW0003`, `RawScriptAnalyzer`, `HW0004`)**
   Translates strongly typed C# lambdas over `ClientSignals` and `Signal<T>` inside `.On(...)`, `.Show(...)`, `Text(() => ...)`, and `Js(...)` into safe Datastar expressions, serialising captured server values as JSON literals. Unsupported expressions fail compilation (`HW0002` / `HW0003`) rather than emitting invalid JavaScript.

3. **Typed routes and prebuild endpoints (`RouteGenerator`, `HWR100` to `HWR111`)**
   Turns `partial record` definitions annotated with `[Route("VERB /template")]` and `Handle(...)` into strongly typed URL builders, request parameter binders, and `site.MapRoutes()` ASP.NET Core registrations.

4. **Reusable interactive regions (`RegionLowering`, `HWP100`)**
   Lowers `[Region("/regions/...")]` partial components with `[Load]` queries and `[Command]` handlers into isolated hypermedia endpoints and generated `Actions.*` helpers.

## Documentation

- [Compiled templates](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/templates.md) ([live docs](https://hyperwidgets.fly.dev/docs/templates))
- [Browser code in C#](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/client-code.md) ([live docs](https://hyperwidgets.fly.dev/docs/client-code))
- [Routes](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/routes.md) ([live docs](https://hyperwidgets.fly.dev/docs/routes))
- [Regions](https://github.com/ReubeyWynne/hyperwidgets/blob/main/docs/regions.md) ([live docs](https://hyperwidgets.fly.dev/docs/regions))

MIT licence. See [LICENSE](https://github.com/ReubeyWynne/hyperwidgets/blob/main/LICENSE).
