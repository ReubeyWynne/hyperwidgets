# Applications validate submitted models.

Status: proposed, awaiting review in [#159](https://github.com/ReubeyWynne/hyperwidgets/issues/159). Implementation follows in #169 to #171.

## Decision

A form declares its fields once. Each field has a stable path, and the kit stores the attempted text by path, separately from the parsed model. Errors map back to paths. Every form works with no JavaScript, and Datastar only enhances it.

## Public signatures

```csharp
public readonly record struct FieldPath(string Value);   // "Name", "Lines[k3].Quantity"

public sealed class FormDescriptor<TModel>
{
    public FormDescriptor<TModel> Text(Expression<Func<TModel, string?>> field);       // lambdas are read by the generator
    public FormDescriptor<TModel> Number<TNumber>(Expression<Func<TModel, TNumber>> field);
    public FormDescriptor<TModel> Collection<TItem>(Expression<Func<TModel, IReadOnlyList<TItem>>> field,
        Func<TItem, string> itemKey, Action<FormDescriptor<TItem>> item);
    public FieldPath Path<T>(Expression<Func<TModel, T>> field);
}

public sealed record FormError(IReadOnlyList<FieldPath> Paths, string Message);

public sealed record FormErrors(IReadOnlyList<FormError> Items);

public sealed record FormAttempt(IReadOnlyDictionary<FieldPath, string> Values);   // raw submitted text

public enum FormState { Clean, Dirty, Pending, Conflict }

public interface IFormValidator<TModel>        // the adapter point; no adapter ships in 1.0
{
    FormErrors Validate(TModel model);
}

public sealed record FormConflict<TModel>(TModel Current, string Version);   // the server's values
```

A source generator turns each lambda into a `FieldPath` constant. A hand-written descriptor builds the same object and stays as the fallback. No reflection or runtime expression walking happens in a consumer.

## Rules

1. The form binder reads the post body into a `FormAttempt` itself, then parses the model and calls the handler. Route records bind only scalar route and query values.
2. A field shows its attempted text when one exists, and otherwise the model value, so `12x` survives a failed save.
3. Each control receives its errors through `aria-describedby`. A summary at the top lists every error with a plain `#field-id` anchor. A cross-field error lists several paths and links to each control.
4. Collection items carry a key in the path, never an index. Add, remove and reorder round-trip, and errors stay on the right row.
5. A conflict check uses a hidden version field. On conflict, the form shows the server values beside the attempt and keeps the attempt. The kit does not merge.
6. A failed submission returns status 422 and re-renders the page with the attempt and the summary. A request without Datastar gets the document, and a Datastar request gets the equivalent patch from the same handler. Success uses `Patch.Redirect`, which answers a request without Datastar with `303 See Other`.
7. Every form renders as `form method="post"` with `name` attributes derived from field paths and the native `required`, `min`, `max` and `type` attributes.
8. A `FormToken` hole renders the antiforgery token inside the form and marks only that response as not cacheable, because pages otherwise never embed the token ([hosting](../../hosting.md)).
9. Validation libraries stay optional. No DataAnnotations adapter ships in 1.0, and a separate package can supply one later.

## Consumer example

An order form with a `Lines` collection keyed by line ID. Submitting `Lines[k3].Quantity = "12x"` shows `12x` in the input with an error linked to it, and the summary anchor moves focus to that field. A second user saves first, so the next save returns a conflict with the current server values beside the attempt.

## Alternatives rejected

- **Reflection over model properties.** It is simple, but it breaks under trimming and Native AOT.
- **String field names.** They are easy to mistype and do not survive a rename.
- **A built-in DataAnnotations adapter.** It would pull reflection into the core path.
- **Automatic merge on conflict.** It hides data loss and needs rules that differ for every application.
- **A script-only form.** It fails the zero-JavaScript requirement.

## Native AOT

The generator emits descriptors as constants and delegates. The only runtime work is dictionary lookups by `FieldPath`. An AOT consumer must round-trip an added, removed and reordered item.

## Review

Record the reviewing pull request here when this decision is accepted.
