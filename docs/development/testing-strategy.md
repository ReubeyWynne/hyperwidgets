# Verify changes at the layer where users observe them.

Follow [the repository setup](../../CLAUDE.md) and [testing guide](../testing.md). Record commands and skipped checks in the PR.

| Change | Evidence |
| --- | --- |
| Core or generators | Run `dotnet build HyperWidgets.slnx -c Release` and `dotnet test --solution HyperWidgets.slnx -c Release --no-build`. Verify generated and runtime parity, diagnostics and AOT publication. |
| Kit | Check roles, accessible names, keyboard focus after patches, touch, phone widths and scoped themes. Include desktop and mobile captures. |
| Browser assets | Run the checks and tests in `tests/assets`. Exercise both enhanced behaviour and the fallback. |
| Regions and streams | Delay and reorder reads, interrupt writes and reconnect over HTTP/2. Check for lost input and duplicate mutations. |
| Packages | Install local packages in a clean consumer. Exercise generated routes and optional scripts. |

Run `npm test` in `tests/browser` against the documented hosts. Run the separate scripts with `npm run` for relevant journeys, including `test:semantics`, `test:contrast`, `test:site`, `test:virtual`, `test:lazy`, `test:portfolio` and `test:intersect`.

For RC evidence, record the browser and OS for Chromium, Firefox and WebKit. Use manual checks where automation lacks coverage. Include 200% and 400% zoom, RTL, reduced motion, forced colours and screen reader results.
