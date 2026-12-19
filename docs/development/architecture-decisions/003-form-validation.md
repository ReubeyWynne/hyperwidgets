# Applications validate submitted models.

Status: accepted in [PR #198](https://github.com/ReubeyWynne/hyperwidgets/pull/198) ([#159](https://github.com/ReubeyWynne/hyperwidgets/issues/159)). Implementation follows in #169 to #171.

## Decision

A form declares its fields once. Each field has a stable path, and the kit stores the attempted text by path, separately from the parsed model. Errors map back to paths. Every form works with no JavaScript, and Datastar only enhances it.

## Proposed signatures

```csharp
public readonly record struct FieldPath(string Value);   // "Name", "Lines[k3].Quantity"

public sealed record Field<TModel, TValue>(FieldPath Path, Func<TModel, TValue> Read);

public sealed class FormDescriptor<TModel>
{
    public FormDescriptor<TModel> Text(Field<TModel, string?> field);
    public FormDescriptor<TModel> Number<TNumber>(Field<TModel, TNumber> field);
    public FormDescriptor<TModel> Many<TId>(Field<TModel, IReadOnlyList<TId>> field) where TId : notnull;
    public FormDescriptor<TModel> Collection<TItem>(Field<TModel, IReadOnlyList<TItem>> field,
        Func<TItem, string> itemKey, Action<FormDescriptor<TItem>> item);
}

public sealed record FormError(IReadOnlyList<FieldPath> Paths, string Message);

public sealed record FormErrors(IReadOnlyList<FormError> Items);

public sealed record FormAttempt(IReadOnlyDictionary<FieldPath, IReadOnlyList<string>> Values);   // raw submitted text

public enum FormState { Clean, Dirty, Pending, Conflict }

public interface IFormValidator<TModel>        // the adapter point; no adapter ships in 1.0
{
    FormErrors Validate(TModel model);
}

public sealed record FormConflict<TModel>(TModel Current, string Version);   // the server's values
```

The generator emits typed fields for opted-in models. For example, `f.Text(OrderFields.Name)` passes a static field that pairs the relative path `Name` with a getter. A handwritten equivalent is `new Field<Order, string?>(new(nameof(Order.Name)), static o => o.Name)`.

Keep lambda declarations such as `f.Text(o => o.Name)` as optional syntax for the prebuild to lower to the same call. An ordinary source generator cannot rewrite that call. The runtime API takes descriptors directly, so neither path needs expression trees or reflection.

## Rules

1. The form binder reads the post body into a `FormAttempt` itself, then parses the model. Parse failures return field errors with the attempt. Only a successfully parsed model reaches model validation, and only a valid model reaches the save handler. Route records bind only scalar route and query values.
2. A field shows its attempted text when one exists, and otherwise the model value, so `12x` survives a failed save.
3. Each control receives its errors through `aria-describedby`. A summary at the top lists every error with a plain `#field-id` anchor. A cross-field error lists several paths and links to each control.
4. Collection items carry a key in the path, never an index. Add, remove and reorder round-trip, and errors stay on the right row.
5. A conflict check uses a hidden version field. On conflict, the form shows the server values beside the attempt and keeps the attempt. The kit does not merge.
6. A failed submission returns status 422 and re-renders the page with the attempt and the summary. A request without Datastar gets the document, and a Datastar request gets the equivalent patch from the same handler. Success uses `Patch.Redirect`, which answers a request without Datastar with `303 See Other`.
7. Every form renders as `form method="post"` with `name` attributes derived from field paths and applicable native constraints. Use `type="text"` with `inputmode="numeric"` for integer fields that must preserve malformed text. A native number input clears `12x`. Apply range checks on the server in either case.
8. A `FormToken` hole renders the antiforgery token inside the form and marks only that response as not cacheable, because pages otherwise never embed the token ([hosting](../../hosting.md)).
9. Validation libraries stay optional. No DataAnnotations adapter ships in 1.0, and a separate package can supply one later.

## A failed save preserves repeated values and deliberate clears.

The binder groups repeated names in submission order and rejects duplicate values for scalar fields. Each editable multiple selection includes a hidden presence marker under a separate reserved name. If only the marker arrives, record an empty list. If neither arrives, leave the path absent so that rendering falls back to the model. Disabled controls omit both. The handler checks editable paths and allowed IDs independently of the marker.

Use distinct stable keys within each collection. Encode key segments reversibly so that brackets and dots cannot change the path structure. Carry item order separately from identity and reject duplicate keys.

## Consumer example

An order form with a `Lines` collection keyed by line ID. Submitting `Lines[k3].Quantity = "12x"` shows `12x` in the input with an error linked to it, and the summary anchor moves focus to that field. The same submission includes two values for `Lines[k3].ReviewerIds` from [a multiple selection](004-searchable-selection.md). Both remain selected after a reorder. Clearing both and resubmitting with another error leaves the selection empty. A second user saves first, so the next save returns a conflict with the current server values beside the attempt.

## Alternatives rejected

- **Reflection over model properties.** It is simple, but it breaks under trimming and Native AOT.
- **String field names.** They are easy to mistype and do not survive a rename.
- **A built-in DataAnnotations adapter.** It would pull reflection into the core path.
- **Automatic merge on conflict.** It hides data loss and needs rules that differ for every application.
- **A script-only form.** It fails the zero-JavaScript requirement.

## Native AOT

The generator emits static descriptors and typed getters. The binder composes keyed paths at runtime and uses typed parsers. An AOT consumer must round-trip an added, removed and reordered item.

## Review

Record the reviewing pull request here when this decision is accepted.
