# Source files

This table lists which file in `Hyper`, `Hyper.UI` and `Hyper.Generators` holds which types:

| File | Contents |
|---|---|
| `Hyper/Widget.cs` | `Widget`, `Component`, `Page`, `RenderRequest` and `LayoutException` |
| `Hyper/Units.cs` | Value types for CSS lengths (`Length`), spacing (`Space`), radii (`Radius`), semantic tags, input types and breakpoints |
| `Hyper/Layout.cs` | `LayoutContext`, the alignment types, `TextStyle` and the layered CSS rules |
| `Hyper/Theme.cs` | `Color`, the token types, `CoreTokens`, `ThemeData` and the stylesheet builder |
| `Hyper/HyperOptions.cs` | `HyperOptions` and `AddHyper` |
| `Hyper/Csrf.cs` | `UseHyperCsrf`, `MapHyperCsrf`, `CsrfMode` and `[SkipCsrf]` |
| `Hyper/ScriptNonce.cs` | `UseScriptNonces` and `SetScriptNonce` |
| `Hyper/Hosting.cs` | `UseHttp2`, which serves the app over HTTPS so that browsers use HTTP/2 |
| `Hyper/Overlays.cs`, `Hyper/Nodes/Overlays.cs` | Invoker commands (`Command`), `RawDialog`, popover modes and custom properties on an element |
| `Hyper/Rendering.cs` | `RenderContext` and `El`, which turns constraints into CSS classes and styles |
| `Hyper/HtmlBuffer.cs` | The render output, encoded as UTF-8 while it is written |
| `Hyper/Nodes/*.cs` | The built-in layout, responsive, semantic and interactive widgets, as records |
| `Hyper/Widgets.cs` | The factory methods for `using static Hyper.Widgets` |
| `Hyper/Client.cs` | `Expr`, typed `Signal<T>` and the `Signals` request binder |
| `Hyper/Modifiers.cs` | The chainable methods that add Datastar attributes and classes to a widget's element |
| `Hyper/ClientCode.cs` | `ClientSignals`, plugin declarations and the runtime half of translated lambdas |
| `Hyper/Dom.cs` | The typed browser objects and events for translated lambdas |
| `Hyper/Http.cs` | Layout metadata, `MapHyperAssets` and the endpoint glue |
| `Hyper/Patch.cs` | `Patch`: immutable steps, the factories, `+`, and writing a patch as SSE events |
| `Hyper/Streams.cs` | `Patch.Stream`, `StreamRequest` and stream statistics |
| `Hyper/PageRenderer.cs` | Rendering a page as a document, as a navigation patch or inside a patch, with the layout-error screen |
| `Hyper/PatchInspection.cs` | Public operation inspection and internal rendering helpers for tests |
| `Hyper/Json.cs` | Hyper's source-generated JSON context and the resolver that `AddJsonTypes` extends |
| `Hyper/Deferred.cs` | Deferred sections: loading, streaming and assembling them |
| `Hyper/Regions.cs` | `[Region]`, `[Load]`, `[Command]`, `RegionLoad` and the `Region` base widget |
| `Hyper/Scripts/hyper-regions.js` | Embedded Datastar plugin for `@hyperRegion`, `data-hyper-region` and `data-hyper-load` |
| `Hyper/Templates.cs` | The runtime half of compiled templates: recording, caching and writing |
| `Hyper/Routes.cs` | `RouteAttribute` and `IRoute`, the contract that route records implement |
| `Hyper.Generators/TemplateGenerator.cs` | The source generator that compiles components into templates |
| `Hyper.Generators/ClientTranslator.cs`, `ClientGenerator.cs` | The translation of lambdas into Datastar expressions, the interceptors and the plugin methods |
| `Hyper.Generators/RouteGenerator.cs` | Route validation, `IRoute` generation and endpoint registrations that use ASP.NET Core binding |
| `Hyper.Generators/RegionLowering.cs`, `RegionDesignTimeGenerator.cs` | Validation and lowering of `[Region]` declarations into `Region` plumbing and typed routes |
| `Hyper.Generators/buildTransitive/Hyper.Generators.targets` | The pre-build target that writes registrations into the app's compiler inputs |
| `Hyper.UI/Tokens.cs`, `Drafting.cs` | The kit's token schema and the Drafting theme, with `UseHyperUI` to register both |
| `Hyper.UI/Kit.cs`, `KitCss.cs` | The kit's widgets, its CSS in `@layer hw.components` and its client script |
| `Hyper.UI/DataColumns.cs` | `DataColumn<T>` and the column widths for `DataList` |
| `Hyper.UI/Nodes/*.cs` | `AppShell` and `DataList`, which need their own render code |
