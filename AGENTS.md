# Hyperwidgets agent instructions

Read [CLAUDE.md](CLAUDE.md) for project conventions and verification commands.

## UI composition

Keep data access in page route handlers. Use a named load for independently loaded content and keep reusable component data explicit. Keep collection containers keyed and send the smallest patch for a mutation. The [page lifecycle guide](docs/pages.md) and the Todos demo show this pattern.

## UI changes

Read [LLM UI Smells & How to Avoid Them](https://gist.github.com/birep/bb865b2799d3f86d55fde62d7911afbb) before changing UI in Kit or the samples. Use the guide to review the rendered screens at phone and desktop widths.

Give each screen one clear primary task. Use headings, spacing and divider rules to group related content. Keep copy focused on the task, and put explanations of the implementation in the documentation. Use status indicators for meaningful state and animate only when motion communicates a change. Use icons when they identify an action or help distinguish information.
