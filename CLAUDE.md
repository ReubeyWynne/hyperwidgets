# hyperwidgets

A toy project: Flutter-style declarative widget trees in C#, rendered on the server to HTML, with Datastar for interaction. There is no Blazor and no official Datastar SDK. The owner dislikes the C# Datastar SDK, which wraps an F# core and has an MVC-style API.

Read `README.md` first. It shows the main ideas in code and links to the `docs` folder, which explains the layout model, patches and streams, browser code, theming, the kit, compiled templates and hosting. Keep the README and `docs` in step when a change alters a public API or a rule.

For UI and browser-platform work, read [AGENTS.md](AGENTS.md) along with the [UI guide](docs/development/ui-smells.md), [GoogleChrome/modern-web-guidance](https://github.com/GoogleChrome/modern-web-guidance), and [google-gemini/demolab](https://github.com/google-gemini/demolab).

## Projects

| Project | Purpose |
|---|---|
| `Hyper` | The unstyled core: widgets, layout constraints, tokens, rendering, templates, the immutable `Patch` API, streams, HTTP integration and the SSE writer |
| `Hyper.UI` | The styled kit: the token schema, the Drafting theme, buttons, fields, overlays, the app shell and the data list |
| `Hyper.Generators` | The source generators: templates for partial components, the translation of lambdas into Datastar expressions, typed routes (`RouteGenerator.cs`) and region lowering (`RegionLowering.cs`, `RegionDesignTimeGenerator.cs`) |
| `samples/Site` | Public docs and interactive workbench app (`https://localhost:5085` and Fly.io): embeds `docs/*.md` into semantic widgets beside live interactive Region demos, kit gallery, forms demo, streams playground and benchmarks |
| `samples/Demo` | A demo and browser-test fixture app: counter, todos region, shared releases region, nested settings layouts, a streaming import with cancel, a theme toggle, scoped themes on the About page, the kit's overlays and data list on `/kit`, `/portfolio`, and a page with a layout error, `/intersect-lab` for `OnIntersect`, `/lazy` for `LazyColumn`, and `/virtual` for `VirtualColumn` |
| `samples/Skirmish` | A multiplayer game on an isometric map, with its own War Table theme in `Ui/Look.cs` that sets every kit token and restyles the kit in `@layer hw.app`: every tab is a player, bots march and plan joint attacks, battles follow the game's own rules in `Game/Battle.cs`, and one live stream per tab patches only what changed |
| `samples/DropHouse` | A shared Rube Goldberg tower that Site serves at `/drophouse`: a 60 Hz marble physics world in `DropHouseWorld.cs`, with parts that visitors place, rotate and drag. Every mutation POST returns only local acknowledgements, and each viewer's single live stream carries all world changes |
| `samples/Clockwork` | The earlier Clockwork House sample that Site still serves at `/clockwork`. The owner dropped the concept and said that Drop House replaces it, but nobody has deleted it yet |
| `Benchmarks` | BenchmarkDotNet render benchmarks, the scenarios that they render, and a server for load tests |
| `*.test.cs` | Colocated xUnit tests: template output equality, snapshots of the generated template and route code, route and region generator and runtime tests, and theming |
| `tests/browser` | Playwright scripts that drive the demo and the game in Chrome |
| `tests/load` | A load generator for Skirmish: players on their own HTTP/2 connections, a live stream per tab, actions at a fixed rate, and probes that time how long one change takes to reach every stream |

## Decisions already made

These came out of a long design discussion. Don't reopen them without a reason.

- **Hypermedia and HATEOAS keep the state story simple.** The app keeps state wherever it already does. An action changes that state and returns the new representation. A control appears only when its action is allowed, and `onPressed: null` disables a button, as in Flutter. The server still checks every request.
- **No deciders, event sourcing, buses or persistence abstractions in Hyper.** The owner rejected these as over-complicated. Hyper must stay persistence agnostic.
- **No captured closures or stateful server components.** Long-lived resources, such as a running import and its cancellation source, live in singletons keyed by ID or session, and handlers look them up per request. The import in the demo shows the pattern.
- **Pass browser actions as `Expr` values when a view needs them.** Keep `Component` pure (data in, synchronous `Build()`, compiled templates), and keep C# handlers and service injection in page handlers or `[Region]` classes.
- **Pages, actions, regions and feeds use typed routes.** The prebuild emits `MapRoutes()` for `[Route]` records and lowered `[Region]` `[Load]`/`[Command]` routes so ASP.NET Core owns binding and can generate Native AOT request delegates. See [typed routes](docs/routes.md) and [regions](docs/regions.md).
- **C# 15 unions are for server-internal types only**, such as `Result`. Anything that crosses the wire uses closed hierarchies or plain types, because ASP.NET Core can't bind unions from routes, query strings, headers or forms.
- **The app chooses its patches.** `Patch.PageElements` re-renders the whole page inside its layouts and sends the keyed elements, for actions on pages that aren't live, and `Patch.WholePage` sends the whole app element. Returning a `Page` navigates, while `WholePage` refreshes in place. A patch of widgets (`Patch.Widgets`, `Append`, `Prepend`, `After`, `Remove`, `Signals`) renders each widget alone, so a widget's element must render the same alone as in the page: fill classes (`hw-fw`, `hw-fh`) don't depend on the parent's kind, and a Stack places its children with its own CSS. A live page is a `Patch.Stream` in which the app turns its own changes into patches for one viewer. Hyper keeps no copy of the page, no change feed and no state per stream. A stream that needs the viewer's session adds `[Authorize, SessionStream]`, and Hyper then ends it when the session's authorization lease ends (see `docs/patches-and-streams.md`). The owner rejected cached diffing of whole pages because it is too magic and doesn't scale out. `Hyper/SkirmishPatch.test.cs` applies every patch to a test DOM and compares the result with a fresh render.
- **Script is expected in the browser.** Behaviour without script is nice to have where it is cheap, and it never justifies slower or more complicated pages. `docs/patches-and-streams.md` lists what doesn't work without script.
- **The server renders all markup, and browser scripts only move it.** A script in `Hyper/Scripts` never builds elements or writes user-visible text. When the browser needs markup that it can't ask for, such as an alert after a failed request, the server sends it in a hidden element ahead of time and the script copies it. This keeps text, theming and language in C#. `OnClientError()` on a `Region` is the example.
- **Signals never carry confidential information, and a request sends only the signals it needs.** A password or token goes in a plain form field that `Submit(route)` sends by name. Files never go into signals either: a `FileField` posts as `multipart/form-data` from a `PostForm` and the handler reads `form.Files`. A `GET` `Call` sends no signals unless it names them with `SignalFilter.Only(...)`. Writes still send every non-local signal, so name them when a request needs only some. Region commands filter the same way: a command sends only the signals bound to its parameters, or the region's static signals when it takes `Signals`, and refreshes send none ([#261](https://github.com/ReubeyWynne/hyperwidgets/issues/261), fixed in #284).
- **Modern .NET only.** No .NET Framework or .NET Standard support.
- **Browser code is C# lambdas that the generator translates at compile time.** Server values go in as JSON literals, which blocks script injection. The translator supports a small subset on purpose. Complex behaviour belongs in a Datastar plugin that a `[DatastarAttribute]` or `[DatastarAction]` partial method declares. `docs/client-code.md` has the rules.
- **The core is unstyled, and Hyper.UI is the look.** The core names only a few tokens (`CoreTokens`) and has no buttons or fields with a look. The kit declares its own tokens and registers its CSS and script through `UseHyperUI`. Its default theme, Drafting, uses 0 to 2 px corners, hairline rules, plain labels and a teal accent. It replaced the earlier Material 3 roles.
- **The kit targets Baseline Newly Available features with light progressive-enhancement fallbacks.** It uses invoker commands, popover, anchor positioning (`@supports (position-area: block-end)`), `contrast-color()` (with CIE XYZ relative-colour and `light-dark()` fallbacks), `light-dark()` (with `@media (prefers-color-scheme: dark)` and `data-theme` fallbacks), container style queries, modal `overscroll-behavior`, `<meta name="text-scale">`, and view transitions. Gestures are native scrolls, and small script fallbacks handle Safari dialog `closedby` dismiss and `focusgroup` arrow-key menu navigation without external polyfills.
- **Live streams need HTTP/2.** The samples call `UseHttp2`, which serves HTTPS, because browsers use HTTP/2 only over TLS. A page opens its streams with `Listen(url)`, which closes each stream when its element leaves the page. `reopen: true` also opens a stream again after every end. `docs/hosting.md` has the details.
- **The browser resolves light and dark mode, not the server.** Widgets write theme tokens such as `var(--ui-accent)`, and each token holds both values through `light-dark()`. Don't add server-side branching on the mode: it would split templates by mode and make patches disagree with the page around them. `docs/theming.md` has the details.

## Performance

`claude/hyper-performance.md` in the claude.ai project "hy" has the full measurements. In short, on one core of a 2-core VM, the benchmark's todo page went from about 11,000 to 37,500–41,200 requests per second, against 54,000–66,000 for the same bytes without rendering. Compiled templates gave the largest gain.

Rules for measuring:

- Pin the server to one core and the load generator to another (`taskset`). The scripts in `Benchmarks/scripts` do this with `wrk`.
- Compare numbers only within one run. Absolute numbers on the VM changed by about 30% between sessions.
- Profile with `perf` and `DOTNET_PerfMapEnabled=1`. Add `DOTNET_EnableWriteXorExecute=0` so that perf can name JIT-compiled methods.

## Next steps

Every project targets `net11.0` and C# 15 through `Directory.Build.props`, and `global.json` pins the .NET 11 SDK. The generator uses the `Microsoft.CodeAnalysis.CSharp` package, and the benchmarks use BenchmarkDotNet. BenchmarkDotNet 0.15 can't recognise .NET 11, so the project uses `0.16.0-preview.2` until a stable 0.16 ships.

Open work:

1. Extend the layout tests in `tests/browser/layout-lab.mjs`. They compare element bounding boxes on the demo's `/layout-lab` page with Flutter's layout rules. One known gap is marked in the file: a loose `Flexible` beside a tight sibling doesn't claim its share of the free space. They don't yet cover right-to-left text.
2. Consider unions for internal types, for example the template segment kinds in `Hyper/Templates.cs`.
3. Move the remaining raw `Js("...")` strings to lambdas. The `HW0004` analyser (`Hyper.Generators/RawScriptAnalyzer.cs`) already warns when `Js(string)` or `Patch.Script(string)` receives a non-constant string.

Known gaps:

- A keyword token, such as the kit's `PanelStyle`, reaches its rules through a container style query, which reads the parent element. A `Theme` on a card therefore doesn't change that card's panel style. Put the theme on an element around it.

- The import demo keeps one global job. A real version keys jobs by user and checks ownership in the cancel handler.
- The progress stream returns nothing when the job is missing, for example after a server restart, so the page keeps showing a dead job. Every response must end with a current representation.
- `HyperOptions.AddJsonTypes` belongs to one host like every other setting. Each request enters its host's JSON metadata through an `AsyncLocal` (`HyperJson.Enter`), because generated code serialises captured values without a request in its hands. Code that runs outside any request sees only Hyper's own types.
- `ThemeData` has no way to derive a whole palette from one colour. Drafting derives the colours that sit on the accent with `contrast-color()` and `color-mix()`, but the other tokens are hand-picked.
- `Container.radius` and spacing take raw numbers or core tokens. Only the kit's own classes use its control and card sizes.
- Skirmish identifies a player by a token in the URL. Every panel, row and town marker is a compiled component, so `GamePage` holds only holes for them. Each town on the map is a `TownMarker` button that shows one shared SVG drawing through `<use>`.
- Translated lambdas read captured variables from the compiler's closure classes by field name. The names have been stable in Roslyn for years, but they aren't a documented contract. Under Native AOT, the generated code annotates the declaring type so that its closure classes keep their fields. The "Native AOT" section of `docs/hosting.md` has the details.
- Skirmish's 48 × 48 map holds 50 towns, so after the 34 bots only 16 players can join. The next join fails with a 500 ("The kingdom is full").
- Skirmish's live streams keep no copies of the page. Each stream renders the patches for its own viewer, so tabs of one player render the same parts separately. At 900 streams the server uses about 0.4 GB and 90% of one core, and fan-out stays under 230 ms at p95. The previous design, which kept the last sent HTML per stream, used about 1.1 GB and reached about 1.8 s.
- A Skirmish stream that resumes from a revision older than the world's 256 kept revisions gets the whole page again through `Patch.WholePage`.
- A list container fills its parent only while one of its children expands, so `GameView.Keyed` sends the whole list when the list becomes empty or stops being empty.
- Compiled components need a `Build` without loops, `switch` statements or locals inside `if` branches. Every component in the demo compiles.

## Running things

```sh
dotnet build HyperWidgets.slnx
dotnet inlay test  # templated output must equal normal output; generated code must match the snapshots
UPDATE_SNAPSHOTS=1 dotnet inlay test  # rewrites Hyper.Tests/Snapshots after an intended generator change
dotnet dev-certs https --trust                                       # once: the samples listen on HTTPS, so that browsers use HTTP/2
cd samples/Site && ASPNETCORE_ENVIRONMENT=Development dotnet run                     # https://localhost:5085; public docs and interactive workbench
cd samples/Site && dotnet publish -c Release -r linux-x64 -p:PublishAot=true       # Native AOT build for Fly.io
cd samples/Demo && ASPNETCORE_ENVIRONMENT=Development dotnet run                     # https://localhost:5080; verification compares templates with normal rendering
cd Benchmarks && dotnet run -c Release -- --filter '*'               # BenchmarkDotNet; pin with taskset for stable numbers
cd Benchmarks && dotnet run -c Release -- serve                      # the server for load tests with the scripts in Benchmarks/scripts
cd tests/browser && node layout-lab.mjs                              # bounding boxes on /layout-lab against Flutter's layout rules, at desktop and phone widths
cd tests/browser && npm install && npm test                          # needs Chrome; set CHROME_PATH if it isn't /usr/bin/google-chrome; includes kit.mjs for /kit and streams.mjs for HTTP/2
cd tests/browser && npm run test:site                                # checks samples/Site functional flows, light/dark contrast, overflow, and decoded images
cd tests/browser && npx playwright-core install chromium firefox webkit && npm run test:semantics
cd tests/browser && npm run test:portfolio                           # checks the hero fetchpriority, responsive crops, and document navigation
cd tests/browser && npm run test:grid                                # checks the data grids on the demo's /kit at desktop and phone widths: sort access, focus after patches, cursor paging, sticky columns and bulk selection
cd tests/browser && node --test viewer-identity.mjs               # patches the RailMap viewer on the Site's /hyperrail page; starts its own Site after dotnet build samples/Site -c Release, or run dotnet inlay test RailMap
cd tests/browser && node --test grid-history.mjs                 # Back, Forward, reload and new-tab checks on the demo's grids; starts its own Demo after dotnet build samples/Demo -c Release, or run dotnet inlay test KitPage
cd tests/browser && npm run test:intersect && npm run test:lazy && npm run test:virtual   # OnIntersect, LazyColumn and VirtualColumn on the demo's /intersect-lab, /lazy and /virtual pages
cd tests/browser && npm run test:contrast                            # checks rendered WCAG pixel contrast, overflow, and image decoding across desktop and phone widths
cd tests/browser && SHOTS=/some/folder node theme.mjs                # the theme checks alone, with screenshots in four modes
cd tests/browser && OUT=/some/folder node record-kit.mjs             # records /kit as a video for docs/images/kit.gif; the script's header has the ffmpeg step
cd tests/browser && OUT=/some/folder node record-responsive.mjs      # records /kit narrowing to phone width, for docs/images/responsive.gif
cd samples/Skirmish && dotnet run                                   # the game on https://localhost:5090; then, from the root, cd tests/browser && node skirmish.mjs
cd samples/Skirmish && dotnet publish -c Release -r linux-x64 -p:PublishAot=true   # a Native AOT build; it must publish without IL warnings
tests/load/load.sh tabs16 jit --players 14 --tabs 16 --duration 30                   # a fresh Skirmish on cores 0-1 and the load on cores 2-3; use aot for the published build
```

The browser tests expect freshly started sample apps, because the counters, todos and game rooms keep their state in memory. The `*.test.mjs` suites in `tests/browser` start a fresh app themselves, and `dotnet inlay test` runs them after a Release build; set `BASE_URL` to use a running app. Each sample serves a local `wwwroot/datastar.js` if one exists (git-ignored), and otherwise loads Datastar 1.0.2 from jsDelivr.

## Writing style

The owner wants UK English and plain, easily scanned writing, in docs and commit messages as well as answers. Lead with the concrete point, keep one idea per sentence, avoid em dashes, and use active voice.
