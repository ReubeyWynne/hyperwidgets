# Hyperwidgets agent instructions

Read [CLAUDE.md](CLAUDE.md) for project conventions and verification commands.

## Run the generated verification solution.

Restore tools with `dotnet tool restore`. Run `dotnet inlay inspect Patch` to find related examples and `dotnet inlay test` to run the full suite. The production solution omits generated tests. See [testing](docs/testing.md) for companion file conventions.

After each run, act on the findings that `dotnet inlay test` prints for the tests that you wrote or changed, and on its advice for slow browser files. See [review feedback](docs/testing.md#act-on-the-feedback-after-a-run).

## Reference skills

Consult these external skill repositories when changing HTML, CSS, browser scripts, or UI in `Hyper`, `Hyper.UI`, or the samples:

- [GoogleChrome/modern-web-guidance](https://github.com/GoogleChrome/modern-web-guidance): Baseline Newly Available platform features, progressive enhancement (`@supports`, `light-dark()`, `contrast-color()`, anchor positioning, `popover`, `closedby`, `focusgroup`, `fetchpriority`, `text-box`, `<meta name="text-scale">`), and small dependency-free fallbacks.
- [google-gemini/demolab](https://github.com/google-gemini/demolab): UI craft review, typography and colour hierarchy, and automated Playwright checks for rendered WCAG pixel contrast, overflow, decoded images, and reduced motion.

## Browser assets

Keep stylesheets and browser scripts in `.css` and `.js` files. Embed them as resources when a package ships them. Keep asset registration and dynamic token generation in C#. Preserve the cascade layer and script registration order when moving assets. A browser script never builds markup or user-visible text. Have the server render it, in a hidden element if the script needs it later.

## UI composition

Keep data access in page route handlers. Use `Deferred` for independently loaded content and keep reusable component data explicit. Keep collection containers keyed and send the smallest patch for a mutation. See [Patches and streams](docs/patches-and-streams.md) and the Todos demo.

## UI changes

Read [LLM UI Smells & How to Avoid Them](docs/development/ui-smells.md) before changing UI in Kit or the samples. Use the guide to review the rendered screens at phone and desktop widths.

Give each screen one clear primary task. Use headings, spacing and divider rules to group related content. Keep copy focused on the task, and put explanations of the implementation in the documentation. Use status indicators for meaningful state and animate only when motion communicates a change. Use icons when they identify an action or help distinguish information.

### Pre-delivery UI checklist

- Open directly into live content or workspace on apps, dashboards, and docs rather than hiding controls behind a marketing banner.
- Keep body text across paragraphs and lists to a consistent scale with at most three body sizes below the page heading, and keep UI text at `0.8125rem` (13 px) or larger.
- Use sentence case for UI labels, navigation items, and table headers, and reserve monospace fonts for code or semantic versions while using `Tabular` (`tabular-nums`) for aligned numbers.
- Start sections directly with headings, omit decorative eyebrow labels, category chips, or numbering, and group content with whitespace and hairline rules rather than nested bordered boxes.
- Name explicit CSS properties in transitions (never `transition: all`) and honour `prefers-reduced-motion: reduce`.
- Verify rendered screens at desktop (`1440×900` and `1366×768`) and phone (`390×844`) widths with zero horizontal overflow, decoded images, and WCAG pixel contrast (`npm run test:contrast`).

## Browser support

Target Baseline Newly Available features and treat newer platform additions as progressive enhancements. Prefer CSS progressive enhancement (`@supports`, `light-dark()`, `:user-invalid`, `overscroll-behavior: contain`) over external polyfills. Add small, dependency-free JavaScript fallbacks (around 20 lines or fewer per feature) only when a core interaction would otherwise fail, such as Safari dialog backdrop dismiss (`closedBy`) or arrow-key menu navigation (`focusgroup`).

## Coordinate roadmap changes through GitHub issues.

Read the [roadmap](ROADMAP.md), the parent tracker and the linked decisions. Check assignments, dependencies and open PRs before claiming one ready issue. Coordinate edits to shared files even when tasks carry `parallel-safe`.

Use design issues to agree public signatures first. Keep proposals provisional until their decision record is accepted. When prerequisites merge, check remaining dependencies before replacing `blocked` with `ready`.

Follow the [widget conventions](docs/development/widget-design.md) and [verification matrix](docs/development/testing-strategy.md). Keep CSS and JavaScript in standalone files. Update examples and API baselines with public changes. Include visual evidence for UI work.

Link the PR to its task with `Closes #N`. Reference the parent without closing it. File unrelated findings separately. Close the tracker after verifying the integrated behaviour.
