# API migration after preview.6

| Previous call | Replacement |
| --- | --- |
| `AppShellFrame(header, items, body)` | `AppShell(header, items, body)` |
| `AppShell(title, nav, body, actions)` | `AppShell(title, [nav], body, drawer: true, actions: actions)` |
| `CompactDialog(key, title, body, actions)` | `Dialog(key, title, body, actions, compact: true)` |
| `RawButton(child, enabled: true)` | `RawButton(child)` |
| An actionless raw button intended to be disabled | `RawButton(child, disabled: true)` |
| `Patch.Maybe` | Catch the specific exception around the operation and build the return patch separately. |
| `Eased.All` | Select the properties that will transition. |
| `Style.Merge` | Construct the final appearance with the four properties the recipe should own. |
| `AddComponentCss` | Use `AddCss` for inline app CSS, `AddStylesheet` for external CSS, or adjacent stylesheet contracts for components. |
| `AddScript` | Register an embedded classic script through `AddAssets`, or use `AddModule` for a module. |
| `Hyper.Testing.PatchMirror` | Link the repository's `Hyper.Tests/PatchMirror.cs` into the repository verification project. |

A native raw button can be used with script disabled. Kit buttons still disable themselves when they have neither an action nor a command. Confirmation dialogs still give initial focus to Cancel.
