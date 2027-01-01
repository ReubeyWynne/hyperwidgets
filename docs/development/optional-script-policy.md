# Optional Kit script dependency policy (proposal)

Issue #318, item 8. This is a design proposal, not an implemented contract.

`UseHyperUI` registers the base kit script. `UseToasts`, `UseTree`, `UseCommandPalette`, `UseCombobox` and `UseVirtualColumns` append their own classic scripts to the host's `hyper.js` at configuration time. `AddAssets` currently appends again on repeated calls; it does not record a semantic dependency. Site also registers `Scripts.search.js` directly. Hyper freezes host options and serves a content-addressed asset. The bundled Datastar from #321 is a separate same-origin, integrity-checked asset. The package smoke coverage in #154 requires optional assets to stay optional and script-free pages to emit no scripts even when modules are registered.

A small startup-only check cannot know which widgets a request, patch, deferred section or compiled template will render. Automatically discovering them would either require reflection, change the asset after options are frozen, or ship every optional script. A development-only render check is the better candidate, but must account for template replay and standalone patches before it can be trusted.

## Proposed contract

- Have each existing `Use...` registration set an internal, host-owned flag for its own feature while registering its asset once, preserving the existing registration order. Do not discover widgets by reflection or inject assets per request.
- Mark the actual rendering nodes that require a feature with a static internal feature identifier. At live render, in Development and only on script-enabled pages, check the owning host's flags and throw a diagnostic naming the widget and exact missing `options.Use...()` call. Avoid a public feature registry until a real external package needs one.
- Carry these identifiers in compiled-template metadata and recheck them against the current host at replay. Check standalone patches and deferred renders too. A template recorded under one host must not make another host appear configured. Ensure a missing optional script is reported before a response is committed where possible; document the limitation for deferred or streamed work.
- Preserve native fallback intentionally: do not require a script merely because a control can optionally use it. Identify which widget modes actually require each script, and let `PageScripts.None` retain its existing rules rather than turning harmless native markup into an error. Do not weaken its existing rejection of script-dependent expressions.
- Replace Site's private search resource registration with `UseCommandPalette()` once idempotence and ordering are established.

## Acceptance checks before implementation

Test each feature with and without registration in Development and production, two hosts in one process, repeated registration and ordering, compiled and uncompiled rendering, template replay across hosts, standalone patches and deferred sections. Test native and script-dependent widget variants on script-free pages. Exercise keyboard behaviour under the normal nonce CSP. Run the packed Native AOT smoke with optional assets absent and present, and a script-free page with assets registered. Verify no reflection discovery and no per-request changes to asset bytes or URLs.

The cross-host template metadata, streamed error timing and per-widget fallback audit make this more than a small safe registration change. Defer implementation until those contracts are agreed and tested.
