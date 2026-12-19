# Hyper aims to support a complete application before RC1.

Browse the [release milestones](https://github.com/ReubeyWynne/hyperwidgets/milestones) for scope and progress. Contributors with project access can use the [Hyper 1.0 board](https://github.com/users/ReubeyWynne/projects/1) to coordinate assignments.

Start with [unassigned work](https://github.com/ReubeyWynne/hyperwidgets/issues?q=is%3Aissue+is%3Aopen+label%3Aready%20no%3Aassignee) or [independent tasks](https://github.com/ReubeyWynne/hyperwidgets/issues?q=is%3Aissue+is%3Aopen+label%3Aparallel-safe%20label%3Aready%20no%3Aassignee). Check [contract reviews](https://github.com/ReubeyWynne/hyperwidgets/issues?q=is%3Aissue+is%3Aopen+label%3Aapi-review) and [release blockers](https://github.com/ReubeyWynne/hyperwidgets/issues?q=is%3Aissue+is%3Aopen+label%3Arc-blocker) before changing shared APIs.

Use the issues for ownership, progress and dependencies. Each tracker links to its tasks. Split later releases into tasks as the consumer application exposes concrete requirements.

| Release | Exit condition | Trackers |
| --- | --- | --- |
| [Preview 3](https://github.com/ReubeyWynne/hyperwidgets/issues?q=is%3Aissue+is%3Aopen+label%3Apreview-3) | Build a register and edit records with reusable Kit controls. | [#136](https://github.com/ReubeyWynne/hyperwidgets/issues/136) [#137](https://github.com/ReubeyWynne/hyperwidgets/issues/137) [#138](https://github.com/ReubeyWynne/hyperwidgets/issues/138) [#139](https://github.com/ReubeyWynne/hyperwidgets/issues/139) [#140](https://github.com/ReubeyWynne/hyperwidgets/issues/140) [#141](https://github.com/ReubeyWynne/hyperwidgets/issues/141) [#142](https://github.com/ReubeyWynne/hyperwidgets/issues/142) [#143](https://github.com/ReubeyWynne/hyperwidgets/issues/143) |
| [Preview 4](https://github.com/ReubeyWynne/hyperwidgets/issues?q=is%3Aissue+is%3Aopen+label%3Apreview-4) | Verify a multi-user dispatch application against packaged Hyper. | [#144](https://github.com/ReubeyWynne/hyperwidgets/issues/144) [#145](https://github.com/ReubeyWynne/hyperwidgets/issues/145) [#146](https://github.com/ReubeyWynne/hyperwidgets/issues/146) [#147](https://github.com/ReubeyWynne/hyperwidgets/issues/147) [#148](https://github.com/ReubeyWynne/hyperwidgets/issues/148) |
| [Preview 5](https://github.com/ReubeyWynne/hyperwidgets/issues?q=is%3Aissue+is%3Aopen+label%3Apreview-5) | Inspect readable HTML and build a themed app from a template. | [#149](https://github.com/ReubeyWynne/hyperwidgets/issues/149) [#150](https://github.com/ReubeyWynne/hyperwidgets/issues/150) [#151](https://github.com/ReubeyWynne/hyperwidgets/issues/151) [#152](https://github.com/ReubeyWynne/hyperwidgets/issues/152) [#153](https://github.com/ReubeyWynne/hyperwidgets/issues/153) |
| [RC1](https://github.com/ReubeyWynne/hyperwidgets/issues?q=is%3Aissue+is%3Aopen+label%3Arc1) | Freeze contracts and rehearse a clean release. | [#154](https://github.com/ReubeyWynne/hyperwidgets/issues/154) [#155](https://github.com/ReubeyWynne/hyperwidgets/issues/155) [#156](https://github.com/ReubeyWynne/hyperwidgets/issues/156) [#157](https://github.com/ReubeyWynne/hyperwidgets/issues/157) |

## Preview 3 contracts are accepted and the audit is complete.

The grid [#158](https://github.com/ReubeyWynne/hyperwidgets/issues/158), form [#159](https://github.com/ReubeyWynne/hyperwidgets/issues/159) and selection [#160](https://github.com/ReubeyWynne/hyperwidgets/issues/160) decisions were accepted in [PR #198](https://github.com/ReubeyWynne/hyperwidgets/pull/198). The Kit control inventory in [#161](https://github.com/ReubeyWynne/hyperwidgets/issues/161) is complete in [kit-inventory.md](docs/development/kit-inventory.md).

Read the [widget guide](docs/development/widget-design.md), [test matrix](docs/development/testing-strategy.md) and [release criteria](docs/development/release-criteria.md). Accepted decisions cover [grid state](docs/development/architecture-decisions/001-grid-state-ownership.md), [form validation](docs/development/architecture-decisions/003-form-validation.md) and [searchable selection](docs/development/architecture-decisions/004-searchable-selection.md). The proposed decision covers [HTML formatting](docs/development/architecture-decisions/002-html-formatting.md).

## Later releases can expand the scope.

Defer spreadsheet editing, advanced virtualisation in grids, split panes, property grids, calendars, rich text and charts. Revisit native renderers, text measurement, offline synchronisation and visual tooling after the web contracts stabilise.
