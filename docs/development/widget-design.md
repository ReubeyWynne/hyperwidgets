# Kit widgets should work with ordinary application data.

Start with the smallest useful call and a second example using typed routes. Preserve simple primitives and keep optional features opt-in. Check [Kit](../kit.md) before adding a new control.

| State | Owner | Example |
| --- | --- | --- |
| Authoritative records and permissions | Application | Revalidate selected IDs on submission |
| Shareable queries | Typed route | Restore sorting and filters on reload |
| Transient interaction | Browser | Keep focus and popup position local |

Prefer semantic elements, CSS container queries and scoped tokens. Document stable parts and states. Test nested themes and overlays without targeting private wrappers.

Use translated C# expressions for consumer behaviour. Isolate necessary plugins in standalone assets. Avoid adding script costs to pages without the widget.

Propose public contracts with counterexamples, failure behaviour and Native AOT implications. Record acceptance and the reviewing PR before implementing dependent tasks.
