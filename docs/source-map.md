# Source files

This table covers the production source in `Hyper`, `Hyper.UI` and `Hyper.Generators` and points to selected companion checks.

## Hyper (Core)

| File | Contents |
|---|---|
| `Hyper/Widget.cs` | `Widget`, `Component`, `Page`, `RenderRequest` and `LayoutException` |
| `Hyper/Structure.cs` | Lists declared children without running component builders or loaders |
| `Hyper/Skeleton.cs` | Projects a sample layout into inert loading placeholders |
| `Hyper/Widgets.cs` | The factory methods for `using static Hyper.Widgets` |
| `Hyper/Widgets.source.test.cs` | Direct child order and wrapper behaviour |
| `Hyper/Units.cs` | Value types for CSS lengths (`Length`), spacing (`Space`), radii (`Radius`), semantic tags, input types and breakpoints |
| `Hyper/BoxDecoration.cs` | Typed decoration of an existing widget element |
| `Hyper/Viewer.cs`, `Hyper/Scripts/hyper-viewer.js` | Optional viewer controls and typed viewport events |
| `Hyper/CoordinateSpace.cs` | `Scene` and `Place` share coordinates between SVG drawings and keyed HTML widgets. |
| `Hyper/PathGeometry.cs` | Shared SVG and marker paths with distance and tangent sampling |
| `Hyper/Layout.cs`, `Hyper/Styles/*.css` | `LayoutContext`, the alignment types, `TextStyle` and the layered CSS rules |
| `Hyper/Scripts/hyper-client.js`, `Hyper/Scripts/hyper-csrf.js` | Streaming, navigation, theme selection and optional antiforgery support |
| `Hyper/Scripts/hyper-storage.js` | Browser-local signal persistence with an in-memory fallback |
| `Hyper/Scripts/hyper-clipboard.js` | Optional copy actions and accessibility feedback |
| `Hyper.UI/Scripts/search.js` | Keyboard navigation for search dialogs |
| `Hyper/Values.cs` | `Number` and `Duration`: a value from C# or from a theme token |
| `Hyper/Motion.cs` | `Motion.Frames`, the `Eases` and `Plays` verbs, motion roles, transforms and opacity |
| `Hyper/Anchoring.cs` | `.Anchor(...)` and `.AnchoredTo(...)`, which open a popover beside its control |
| `Hyper/BoxStyles.cs` | `BoxStyle`, `Paint` and `StyleClass` for hover, pressed, focus and narrow-screen styles |
| `Hyper/StyleContract.cs` | Package appearance contracts, typed role validation, appearance recipes, and value-only palettes |
| `Hyper/Theme.cs` | `Color`, the token types, `CoreTokens`, `ThemeData` and the stylesheet builder |
| `Hyper/Media.cs` | `ImageSource`, `PictureSource`, `ImageLoading` and `FetchPriority` |
| `Hyper/TextSpan.cs` | `TextSpan` inline prose base type and style writer for `RichText` |
| `Hyper/PageMetadata.cs` | `PageMetadata` for document descriptions, canonical URLs and Open Graph images |
| `Hyper/HyperOptions.cs` | `HyperOptions` and `AddHyper` |
| `Hyper/Testing/PatchMirror.cs`, `Hyper/Testing/TestDom.cs` | Applies patches to a test page and compares it with a fresh render |
| `Hyper/Csrf.cs` | `UseHyperCsrf`, `MapHyperCsrf`, `CsrfMode` and `[SkipCsrf]` |
| `Hyper/DatastarChallenge.cs` | `DatastarChallenge.TryRedirectAsync` sends challenged Datastar writes to the host's sign-in page |
| `Hyper/ScriptNonce.cs` | `UseScriptNonces` and `SetScriptNonce` |
| `Hyper/Hosting.cs` | `UseHttp2`, which serves the app over HTTPS so that browsers use HTTP/2 |
| `Hyper/Overlays.cs`, `Hyper/Nodes/Overlays.cs` | Invoker commands (`Command`), `RawDialog`, popover modes and custom properties on an element |
| `Hyper/Rendering.cs` | `RenderContext` and `El`, which turns constraints into CSS classes and styles |
| `Hyper/ScriptGuard.cs` | The check that refuses a widget needing script on a page with `Scripts` set to `PageScripts.None` |
| `Hyper/ScriptFree.test.cs` | Pages without script: no script element, the refusal of widgets that need script, and which attributes count |
| `Hyper/HtmlBuffer.cs` | The render output, encoded as UTF-8 while it is written |
| `Hyper/HtmlBuffer.source.test.cs` | UTF-8 byte offsets and replacement of unpaired surrogates |
| `Hyper/Nodes/Boxes.cs` | `Box` (`Container`, `SizedBox`, `Padding`), `Align`, `Center`, `Stack`, `Positioned` and `Scroll` |
| `Hyper/Nodes/Decorators.cs` | Wrapper attribute and theme nodes (`Attributes` and `Theme`) |
| `Hyper/Nodes/Flex.cs` | `Flex` (`Row`, `Column`), `Expanded` and `Flexible` |
| `Hyper/Nodes/Leaves.cs` | `Text`, `Heading` and `Link` leaf widgets |
| `Hyper/Nodes/Media.cs` | `Image` and `Picture` HTML media widgets |
| `Hyper/Nodes/Responsive.cs` | `ConstrainedBox`, `Wrap`, `AutoGrid` and `Split` |
| `Hyper/Nodes/Semantics.cs` | `RawButton`, `RawInput`, `RawFileInput`, `RawTextArea`, `RawSelect`, `RawRadio`, `RawCheckbox`, `RichText` and `TextSpan` implementations |
| `Hyper/Nodes/Svg.cs` | `Svg`, `SvgNode` shape builders and `SvgNode.Freeze` |
| `Hyper/Nodes/Table.cs` | `RawTable` native table primitive |
| `Hyper/Client.cs` | `Expr`, typed `Signal<T>` and the `Signals` request binder |
| `Hyper/SignalFilter.cs` | `SignalFilter`, which chooses the signals that a request sends |
| `Hyper/SignalFilter.test.cs` | The signals that `GET`, write and stream requests send |
| `Hyper/Motion.test.cs` | Frame CSS, the `Eases` and `Plays` verbs and placement sizes |
| `Hyper/BoxStyles.test.cs` | The CSS that typed styles write |
| `Hyper/PatchMirror.test.cs` | A patched page matches a fresh render, and a mismatch is reported |
| `Hyper/Modifiers.cs` | The chainable methods (`WidgetModifiers`) that add Datastar attributes and classes to a widget's element |
| `Hyper/GridLayout.cs` | Grid tracks, column spans and spacing rules for container breakpoints |
| `Hyper/ClientCode.cs` | `ClientSignals`, plugin declarations and the runtime half of translated lambdas |
| `Hyper/Dom.cs` | The typed browser objects and events for translated lambdas (`Events`, `DomEvent`, `CssStyle`) |
| `Hyper/Http.cs` | Layout metadata, `MapHyperAssets` and the endpoint glue |
| `Hyper/Patch.cs` | `Patch`: immutable steps, the factories, `+`, and writing a patch as SSE events |
| `Hyper/Patch.source.test.cs` | Operation order, identity, associativity and event IDs during composition |
| `Hyper/GuardedStreams.cs`, `Hyper/SessionStreams.cs`, `Hyper/StreamAuthorizationLease.cs` | Bounded protected streams and host-owned authorization leases |
| `Hyper/Streams.cs` | `Patch.Stream`, `StreamRequest` and `PatchStreamStats` |
| `Hyper/PageRenderer.cs` | Rendering a page as a document, as a navigation patch or inside a patch, with the layout-error screen |
| `Hyper/ErrorCorrelation.cs` | Per-request error correlation IDs for logs, `X-Correlation-Id` headers and error screens |
| `Hyper/ErrorCorrelation.test.cs` | Correlation ID matching across layout, deferred, region, patch and stream errors |
| `Hyper/PatchOrDocument.cs` | The result of `Patch.WithDocument` and `WithDocumentAt`: a patch for a Datastar request and a document for any other |
| `Hyper/PatchInspection.cs` | Public operation inspection (`Patch.Ops`, `PatchOp`) and internal rendering helpers for tests |
| `Hyper/Key.cs` | `Key`, the validated name of an element that patches and overlay commands target |
| `Hyper/Key.source.test.cs` | Key validation and suffix length limits |
| `Hyper/Json.cs` | Hyper's source-generated JSON context and the resolver that `AddJsonTypes` extends |
| `Hyper/Deferred.cs` | Deferred sections: loading, streaming and assembling them |
| `Hyper/SectionRetry.test.cs` | Retry controls, timeouts and write-safety checks for failed deferred sections and regions |
| `Hyper/Regions.cs` | `[Region]`, `[Load]`, `[Command]`, `RegionLoad` and the `Region` base widget |
| `Hyper/Scripts/hyper-regions.js` | Embedded Datastar plugin for `@hyperRegion` and `data-hyper-region` |
| `Hyper/Templates.cs` | The runtime half of compiled templates: recording, caching and writing |
| `Hyper/Templates.source.test.cs` | Sparse template storage and reuse across renders |
| `Hyper/Routes.cs` | `RouteAttribute` and `IRoute`, the contract that route records implement |

## Hyper.UI (Kit)

| File | Contents |
|---|---|
| `Hyper.UI/MotionStyles.cs` | Profiles for control feedback, overlays and themed transitions |
| `Hyper.UI/Tokens.cs`, `Hyper.UI/Drafting.cs` | The kit's token schema (`Colors`, `TextRoles`, `Tokens`, `TextStyles`) and the Drafting theme, with `UseHyperUI` to register both |
| `Hyper.UI/StageAStyles.cs`, `Hyper.UI/StageAStyles.css`, `Hyper.UI/StageAButton.css`, `Hyper.AdjacentCss.targets` | Stage A Card and Button treatments and the deterministic embedded adjacent CSS bundle |
| `Hyper.UI/Kit.cs`, `Hyper.UI/Styles/kit.css`, `Hyper.UI/Scripts/kit.js` | The kit's widget factories, its CSS in `@layer hw.components` and its client script |
| `Hyper.UI/FieldAffix.cs` | Prefixes and suffixes for form controls |
| `Hyper.UI/Prose.cs` | Prose and code blocks with optional copying |
| `Hyper.UI/Icons.cs`, `Hyper.UI/SvgIcon.cs` | The `IconName` enum with its SVG shapes, and `SvgIcon`, which draws a built-in icon or parses an SVG string for `Kit.Icon` |
| `Hyper.UI/DataColumns.cs` | `DataColumn<T>` and `ColumnWidth` for `DataList` |
| `Hyper.UI/DataGrid.cs` | `Kit.DataGrid`, `GridQuery<TColumn>`, `GridColumn<T, TColumn>`, `GridPaging` and `GridLocal` |
| `Hyper.UI/Pager.cs` | `Kit.Pager` for numbered, unknown-total and opaque cursor pagination |
| `Hyper.UI/Choices.cs`, `Hyper.UI/Scripts/combobox.js` | `Choice<TId>`, `Kit.ChoiceSelect`, `Kit.ChoiceSelectMany`, local and remote `Kit.SearchChoice` / `Kit.SearchChoiceMany`, `Kit.SearchChoiceOptions`, removable chips, stale-response isolation and keyboard navigation |
| `Hyper.UI/FormModel.cs`, `Hyper.Generators/FormFieldsGenerator.cs` | `[FormModel]`, generated typed `Field<TModel, TValue>` descriptors, `FormDescriptor<TModel>`, `FormBinder` and plain POST form helpers |
| `Hyper.UI/LazyColumn.cs` | `LazyColumn<T>` and `LazyBatch<T>`: an append-only list that loads batches on press or intersection |
| `Hyper.UI/VirtualColumn.cs` | `VirtualColumn<T>`: a fixed or variable-height list that sends only the rows that the browser lacks |
| `Hyper.UI/Scripts/virtual-columns.js` | The kit script that keeps a virtual column's scroll geometry, spacers and range requests |
| `Hyper.UI/Nodes/AppShell.cs` | `AppShell` responsive frame with container-queried drawer |
| `Hyper.UI/Nodes/DataList.cs` | `DataList<T>` native table with subgrid rows, sticky header/columns and narrow card fallback |
| `Hyper.UI/Nodes/Site.cs` | `SiteHeader`, `SiteBand` (`SiteSection`, `SiteFooter`), `SiteHero` and `SiteGallery` public-site widgets |

## Hyper.Generators (Roslyn Generators and Analysers)

| File | Contents |
|---|---|
| `Hyper.Generators/TemplateGenerator.cs` | Compiles `partial` components into static UTF-8 templates (`HW0001`) |
| `Hyper.Generators/MethodTemplateGenerator.cs` | Compiles the widget methods of a region and methods that carry `[Template]`, and intercepts their calls (`HW0001`) |
| `Hyper.Generators/ClientGenerator.cs`, `Hyper.Generators/ClientTranslator.cs` | Translates browser lambdas into Datastar expressions, interceptors and plugin methods (`HW0002`, `HW0003`) |
| `Hyper.Generators/DeclarationGenerator.cs` | Writes `AddDeclaredStyles`, which registers static styles and animations |
| `Hyper.Generators/RawScriptAnalyzer.cs` | Warns on non-constant strings passed to `Js(string)` or `Patch.Script(string)` (`HW0004`) |
| `Hyper.Generators/RouteGenerator.cs` | Route validation, `IRoute` generation and endpoint registrations (`HWR100` to `HWR111`) |
| `Hyper.Generators/RoutePrebuild.cs` | MSBuild prebuild entry point emitting `MapRoutes()` for Native AOT (`HWRBUILD`) |
| `Hyper.Generators/RegionLowering.cs`, `Hyper.Generators/RegionDesignTimeGenerator.cs` | Validates and lowers `[Region]` declarations into `Region` plumbing and typed routes (`HWP100`) |
| `Hyper.Generators/buildTransitive/Hyper.Generators.targets` | The pre-build target that writes route registrations into the app's compiler inputs |

## Companion files check production assemblies.

| File | Subject |
| --- | --- |
| `Hyper.Generators/ClientTranslatorSemantics.test.cs` | Client Translator Semantics |
| `Hyper.Generators/GeneratorSnapshot.test.cs` | Generator Snapshot |
| `Hyper.Generators/RawScriptAnalyzer.test.cs` | Raw Script Analyzer |
| `Hyper.Generators/RegionGenerator.test.cs` | Region Generator |
| `Hyper.Generators/RouteGenerator.test.cs` | Route Generator |
| `Hyper.UI/FormControl.test.cs` | Form Control |
| `Hyper.UI/KeyedList.test.cs` | Keyed List |
| `Hyper.UI/LazyColumn.test.cs` | Lazy Column |
| `Hyper.UI/Motion.test.cs` | Motion |
| `Hyper.UI/OverlayAndKit.test.cs` | Overlay And Kit |
| `Hyper.UI/PathGeometry.test.cs` | Path Geometry |
| `Hyper.UI/Viewer.test.cs` | Viewer |
| `Hyper.UI/VirtualColumn.test.cs` | Virtual Column |
| `Hyper/BrowserAsset.test.cs` | Browser Asset |
| `Hyper/ClientJson.test.cs` | Client Json |
| `Hyper/ClientLambda.test.cs` | Client Lambda |
| `Hyper/ClientSignalInstance.test.cs` | Client Signal Instance |
| `Hyper/Csrf.test.cs` | Csrf |
| `Hyper/CssContract.test.cs` | Css Contract |
| `Hyper/CssLayer.test.cs` | Css Layer |
| `Hyper/DatastarAsset.test.cs` | Datastar Asset |
| `Hyper/DatastarChallenge.test.cs` | Expired Datastar commands, safe return URLs and native authorization fallback |
| `Hyper/Deferred.test.cs` | Deferred |
| `Hyper/FailureIsolation.test.cs` | Failure Isolation |
| `Hyper/GridLayout.test.cs` | Grid Layout |
| `Hyper/HyperOptions.test.cs` | Hyper Options |
| `Hyper/Intersect.test.cs` | Intersect |
| `Hyper/Key.test.cs` | Key |
| `Hyper/Media.test.cs` | Media |
| `Hyper/Navigation.test.cs` | Navigation |
| `Hyper/PageMetadata.test.cs` | Page Metadata |
| `Hyper/PatchApi.test.cs` | Patch Api |
| `Hyper/PatchInspection.test.cs` | Patch Inspection |
| `Hyper/PatchOrDocument.test.cs` | Patch Or Document |
| `Hyper/PatchStream.test.cs` | Patch Stream |
| `Hyper/PublicApi.test.cs` | Public Api |
| `Hyper/RegionRuntime.test.cs` | Region Runtime |
| `Hyper/RegionTemplate.test.cs` | Region Template |
| `Hyper/Responsive.test.cs` | Responsive |
| `Hyper/RouteClient.test.cs` | Route Client |
| `Hyper/ScriptNonce.test.cs` | Script Nonce |
| `Hyper/Semantics.test.cs` | Semantics |
| `Hyper/Skeleton.test.cs` | Skeleton |
| `Hyper/SkirmishPatch.test.cs` | Skirmish Patch |
| `Hyper/StatusAndRedirect.test.cs` | Status And Redirect |
| `Hyper/TemplateEquality.test.cs` | Template Equality |
| `Hyper/TemplateHole.test.cs` | Template Hole |
| `Hyper/Theme.test.cs` | Theme |
| `samples/Site/HyperRail.test.cs` | Hyper Rail |
| `samples/Site/SiteDocs.test.cs` | Site Docs |
| `samples/Site/SourceExample.test.cs` | Source Example |
| `samples/Site/Workbench.test.cs` | Workbench |
| `Hyper/Consumer.source.test.cs` | Rejected calls and production isolation |
| `Hyper/Patch.contract.cs` | HTTP result conversion |
| `Hyper/Widgets.contract.cs` | External overload resolution and type inference |
| `Hyper.UI/Choices.test.cs` | Choice identifiers and accessible selection |
| `Hyper.UI/DataGrid.test.cs` | Keyed grid rows, ordering and paging |
| `Hyper.UI/Pager.test.cs` | Numbered and cursor navigation |
| `Hyper.UI/FormBinding.test.cs` | Generated field paths and keyed collection binding |
