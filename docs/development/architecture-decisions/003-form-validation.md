# Applications validate submitted models

Originally accepted in [PR #198](https://github.com/ReubeyWynne/hyperwidgets/pull/198). The binding design is revised under [#315](https://github.com/ReubeyWynne/hyperwidgets/issues/315), alongside the named-field contract in [#316](https://github.com/ReubeyWynne/hyperwidgets/issues/316).

## Decision

ASP.NET Core reads the form data. Use `[FromForm]` for parameters supported by the request delegate generator when its HTTP 400 response is sufficient. The application explicitly parses inputs that need to retain malformed text, use keyed collection edits or show field-specific errors. It applies domain validation after parsing succeeds.

The Kit captures attempted text by field path and renders validation errors independently of the parser. The order demo uses `nameof` for property names and parses a single draft for edits and saves.

The previous demo registered its model separately with the generator and the descriptor, then supplied its own parser:

```csharp
[FormModel]
public sealed record LineOrderDraft(string Customer, IReadOnlyList<LineItemDraft> Lines);

var descriptor = new FormDescriptor<LineOrderDraft>()
    .Text(LineOrderDraftFields.Customer)
    .Collection(LineOrderDraftFields.Lines, item => item.Key, item => item
        .Text(LineItemDraftFields.Label)
        .Number(LineItemDraftFields.Quantity)
        .Many(LineItemDraftFields.Tags));
```

It then reconstructed rows when parsing or validation failed. The current handler reads the submission and retains the draft throughout the request:

```csharp
var form = await http.ReadFormAsync();
var op = form["op"].ToString();
var version = form["__version"].FirstOrDefault();
var attempt = FormAttempt.Read(form);
var (draft, errors) = ReadDraft(attempt, OrderStore.Read().Draft);
```

## Rendering and submission

- Render editable fields as named controls in a POST form. A failed save shows the attempted text, with an error summary and `aria-describedby` on each affected control. Cross-field errors link to each input. A text control with numeric input mode retains text such as `12x`.
- Use encoded stable keys in names such as `Lines[k3].Quantity`. Repeated `Lines.index` fields carry order and identify the rows that belong to the submission. Reject empty or duplicate keys. A multiple selection's `.__present` marker distinguishes a clear from an absent field.
- Send a version token in the form and check it before saving. On conflict, show the current server values beside the attempt and send the current version for the next save.
- A plain failed save returns a document with HTTP 422. A Datastar request receives the equivalent page patch. A successful save redirects with `Patch.Redirect`, using HTTP 303 for a plain POST.
- Builders such as `PostForm` render the Hyper antiforgery token when configured for token mode. ASP.NET Core endpoints that bind `[FromForm]` also require the ASP.NET Core antiforgery middleware.

## Native AOT reproduction

From the repository root with SDK 11.0.101, run `bash tests/package-smoke/run.sh` to pack locally and exercise a published consumer through Hyper-generated routes. The probe posts a valid scalar, an empty or absent optional string, malformed and missing integers, and a raw keyed form collection.

Run `FormComplexProbe=true bash tests/package-smoke/run.sh` to compile the complex and collection probes. The generated POST delegates for `[FromForm] FormInput input` and `[FromForm] List<FormLine> lines` report `RDG003`. The build treats this diagnostic as an error because it means ASP.NET Core would generate those delegates at runtime. The packaged application uses ASP.NET Core's form reader and keeps keyed draft parsing explicit.
