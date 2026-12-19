# Choices have stable IDs and share one query contract.

Status: accepted in [PR #198](https://github.com/ReubeyWynne/hyperwidgets/pull/198) ([#160](https://github.com/ReubeyWynne/hyperwidgets/issues/160)). Implementation follows in #172 to #174.

## Decision

A choice is an ID plus a label, and only the ID is submitted. Local and remote choices answer the same query. A local list is always a native `select`. A separate searchable widget exists for long lists and remote lookup.

## Proposed signatures

```csharp
public sealed record Choice<TId>(TId Id, string Label) where TId : notnull
{
    public string? Description { get; init; }
    public bool Disabled { get; init; }
}

public sealed record ChoiceQuery(string Text, int Limit = 20, string? Cursor = null);

public sealed record ChoicePage<TId>(IReadOnlyList<Choice<TId>> Items, string? NextCursor = null) where TId : notnull;

// Native control: select or select multiple, styled with appearance: base-select.
public static Widget ChoiceSelect<TId>(Signal<TId> bind, IReadOnlyList<Choice<TId>> choices, string name,
    string? label = null, bool required = false, Key? key = null) where TId : notnull;

public static Widget ChoiceSelectMany<TId>(Signal<TId[]> bind, IReadOnlyList<Choice<TId>> choices, string name,
    int? max = null, Key? key = null) where TId : notnull;

// Searchable control: an input with a popover listbox. It needs browser code.
public static Widget SearchChoice<TId>(Signal<TId> bind, Choice<TId>? selected, string name,
    Func<ChoiceQuery, Route> lookup, Key? key = null) where TId : notnull;

public static Widget SearchChoiceMany<TId>(Signal<TId[]> bind, IReadOnlyList<Choice<TId>> selected, string name,
    Func<ChoiceQuery, Route> lookup, int? max = null, Key? key = null) where TId : notnull;
```

`TId` is limited to the route scalar types: string, integer types, `Guid` and enums. IDs travel in query strings and form bodies.

## Rules

1. Duplicate labels are legal. Option elements are keyed by ID, so a patch never confuses two entries with the same label.
2. The native `select` carries description text inside its options and falls back to the operating system dropdown in browsers without `base-select`. It needs no script and meets the zero-JavaScript requirement for forms.
3. The searchable widget follows the ARIA combobox pattern. Arrows move the active option, Enter selects, Escape closes and then clears, and focus returns to the input.
4. Each mounted control increments a request number before starting a lookup, including a cursor request. Capture that number and the control instance in the response callback. Abort the previous request and check both values before applying results, errors or loading changes. Invalidate pending callbacks on input changes before debounce, clear, close and disposal. The response echoes the query text for comparison. Identical text alone cannot establish freshness.
5. The form renders the selected label next to the ID, so a selected value stays displayable when it is absent from the current results.
6. In multiple mode, each chip has a named remove button, and Backspace on an empty input removes the last chip. An optional `max` is enforced by the control and rechecked by the handler.
7. The no-JavaScript fallback of the searchable widget is a plain field for the ID, or a GET search form that reloads the page with filtered options.

## Multiple selections use the same submission format.

A native multiple select posts one value per selected ID under the same name. The searchable control emits one hidden input per selected ID under that name. Keep the search text unnamed in the save form. Both controls use the [form presence marker](003-form-validation.md) so that removing the final selection clears the stored values on a successful save.

For example, selecting two reviewers named Smith posts `Lines[k3].ReviewerIds=17&Lines[k3].ReviewerIds=42`. After a validation error, render both labels from the selected choices even when the latest results contain neither reviewer. The handler validates each ID and the maximum count. A native multiple select cannot enforce a maximum without script.

Keep any GET search form outside the save form. For an unsaved order, use repeated ID fields with the same name so that a lookup cannot discard other edits.

## Open point

It is unconfirmed whether a filter input can live inside a `base-select` picker. The native select is therefore not assumed to cover remote lookup. Verify this in #172 before choosing the searchable widget's markup.

## Consumer examples

Single selection with two users named "Smith": both show, each keyed by ID, and the form submits the chosen ID. Multiple selection keeps its IDs across searches. A user searches for `A`, then `B`, then `A` again. If responses arrive in order 3, 1, 2, only response 3 may update the list.

## Alternatives rejected

- **Swapping the native select for a script-built combobox.** It doubles the implementation and breaks without JavaScript.
- **One widget that switches element when given a query route.** The two controls have different keyboard behaviour and fallbacks.
- **Submitting labels.** Labels are not unique or stable.

## Native AOT

Choices are plain records and lookups are generated typed routes. The browser code is a Datastar plugin declared with attributes, so no reflection is involved.

## Review

Record the reviewing pull request here when this decision is accepted.
