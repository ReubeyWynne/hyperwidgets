# hyperwidgets

A toy project: Flutter-style declarative widget trees in C#, rendered on the server to HTML, with Datastar for interaction. There is no Blazor and no official Datastar SDK. The owner dislikes the C# Datastar SDK, which wraps an F# core and has an MVC-style API.

Read `README.md` first. It explains the layout model, the design rules and compiled templates.

## Projects

| Project | Purpose |
|---|---|
| `Hyper` | The library: widgets, layout constraints, rendering, templates, HTTP integration and the SSE writer |
| `Hyper.Generators` | The source generator that compiles partial components into templates |
| `Demo` | A demo app: counter, todos, nested settings layouts, a streaming import with cancel, and a page with a layout error |
| `Benchmarks` | Render micro-benchmarks, an output equality check, and a server for load tests |
| `tests/browser` | Playwright scripts that drive the demo in Chrome |

## Decisions already made

These came out of a long design discussion. Don't reopen them without a reason.

- **Hypermedia and HATEOAS keep the state story simple.** The app keeps state wherever it already does. An action changes that state and returns the new representation. A control appears only when its action is allowed, and `onPressed: null` disables a button, as in Flutter. The server still checks every request.
- **No deciders, event sourcing, buses or persistence abstractions in Hyper.** The owner rejected these as over-complicated. Hyper must stay persistence agnostic.
- **No captured closures or stateful server components.** Long-lived resources, such as a running import and its cancellation source, live in singletons keyed by ID or session, and handlers look them up per request. The import in the demo shows the pattern.
- **No callbacks passed down to child components.** Children send actions directly.
- **Actions are records with one route each**, such as `[Action("POST /todos/{Id}/toggle")] record ToggleTodo(int Id)`. The planned generator maps each action to a minimal API endpoint, binds handler parameters from the route, body and DI, and makes `Send(new ToggleTodo(5))` render the matching Datastar request. This isn't built yet: the demo still uses `MapPost` and `Post("/url")`.
- **C# 15 unions are for server-internal types only**, such as `Result`. Anything that crosses the wire uses closed hierarchies or plain types, because ASP.NET Core can't bind unions from routes, query strings, headers or forms.
- **Patches re-render the whole page inside its layouts** and send only the keyed elements, so every element gets the same layout context and CSS as in the full page.
- **Modern .NET only.** No .NET Framework or .NET Standard support.

## Performance

`claude/hyper-performance.md` in the claude.ai project "hy" has the full measurements. In short, on one core of a 2-core VM, the benchmark's todo page went from about 11,000 to 37,500–41,200 requests per second, against 54,000–66,000 for the same bytes without rendering. Compiled templates gave the largest gain.

Rules for measuring:

- Pin the server to one core and the load generator to another (`taskset`). The scripts in `Benchmarks/scripts` do this with `wrk`.
- Compare numbers only within one run. Absolute numbers on the VM changed by about 30% between sessions.
- Profile with `perf` and `DOTNET_PerfMapEnabled=1`. Add `DOTNET_EnableWriteXorExecute=0` so that perf can name JIT-compiled methods.

## Next steps (the reason for this handover)

This branch was built in a cloud VM with the .NET 10 SDK and no NuGet. On a machine with the .NET 11 SDK and NuGet:

1. Move every project to `net11.0` and C# 15.
2. In `Hyper.Generators`, replace the `Reference` items that point into the SDK's `Roslyn/bincore` folder with the `Microsoft.CodeAnalysis.CSharp` package (`PrivateAssets="all"`).
3. Replace the Stopwatch harness in `Benchmarks/Program.cs` (`render` and `phases` modes) with BenchmarkDotNet.
4. Add a test project:
   - snapshot tests of the generated template code;
   - the equality checks from `Benchmarks check` (templated output must be byte-identical to normal rendering);
   - layout tests that compare element bounding boxes against Flutter's layout rules.
5. Consider unions for internal types, for example the template segment kinds in `Hyper/Templates.cs`.
6. Build the action generator described under "Decisions already made".

Known gaps:

- The import demo keeps one global job. A real version keys jobs by user and checks ownership in the cancel handler.
- The progress stream returns nothing when the job is missing, for example after a server restart, so the page keeps showing a dead job. Every response must end with a current representation.
- Browsers allow six HTTP/1.1 connections per host, so a seventh tab with a live stream can't load. Serve over HTTP/2 and share one stream per page.
- Compiled components need a single-expression `Build`. `NavLink`, `TodoItem` and `TodoSummary` in the demo still render the normal way.

## Running things

```sh
dotnet build HyperWidgets.slnx
cd Demo && HYPER_VERIFY=1 dotnet run --urls http://localhost:5080   # verification compares templates with normal rendering
cd Benchmarks && dotnet run -c Release -- check                      # templated output must equal normal output
cd tests/browser && npm install && npm test                          # needs Chrome; set CHROME_PATH if it isn't /usr/bin/google-chrome
```

The browser tests expect a freshly started demo, because the counter and the todo list keep their state in memory. The demo serves a local `Demo/wwwroot/datastar.js` if one exists (it's git-ignored), and otherwise loads Datastar 1.0.2 from jsDelivr.

## Writing style

The owner wants UK English and plain, easily scanned writing, in docs and commit messages as well as answers. Lead with the concrete point, keep one idea per sentence, avoid em dashes, and use active voice.
