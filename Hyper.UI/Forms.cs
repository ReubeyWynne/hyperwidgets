using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>A stable, reflection-free path to a field within a submitted form model.</summary>
public readonly record struct FieldPath(string Value)
{
    /// <summary>Appends a nested property segment to this path.</summary>
    public FieldPath Child(string segment)
    {
        ArgumentException.ThrowIfNullOrEmpty(segment);
        return string.IsNullOrEmpty(Value) ? new(segment) : new($"{Value}.{segment}");
    }

    /// <summary>Appends a keyed collection item segment to this path, escaping reserved path characters.</summary>
    public FieldPath Item(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Collection item key cannot be empty or whitespace.", nameof(key));
        return new($"{Value}[{EncodeKey(key)}]");
    }

    /// <summary>Reserved form name emitted alongside editable multiple selections so deliberate clears bind as empty.</summary>
    public string PresenceMarkerName => Value + ".__present";

    /// <summary>Reserved form name carrying collection item keys in submission order.</summary>
    public string OrderFieldName => Value + ".index";

    /// <summary>HTML element identifier derived deterministically from this path.</summary>
    public string ElementId => "field-" + Css.Ident(Value);

    /// <summary>Reversibly encodes characters that would otherwise alter path structure.</summary>
    public static string EncodeKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return key
            .Replace("%", "%25", StringComparison.Ordinal)
            .Replace("[", "%5B", StringComparison.Ordinal)
            .Replace("]", "%5D", StringComparison.Ordinal)
            .Replace(".", "%2E", StringComparison.Ordinal);
    }

    /// <summary>Decodes a key segment previously produced by <see cref="EncodeKey"/>.</summary>
    public static string DecodeKey(string encoded)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        return encoded
            .Replace("%2E", ".", StringComparison.OrdinalIgnoreCase)
            .Replace("%5D", "]", StringComparison.OrdinalIgnoreCase)
            .Replace("%5B", "[", StringComparison.OrdinalIgnoreCase)
            .Replace("%25", "%", StringComparison.OrdinalIgnoreCase);
    }

    public override string ToString() => Value ?? "";
}

/// <summary>A validation or parsing error linked to one or more field paths.</summary>
public sealed record FormError(IReadOnlyList<FieldPath> Paths, string Message);

/// <summary>The ordered collection of errors returned when binding or validating a form submission.</summary>
public sealed record FormErrors(IReadOnlyList<FormError> Items)
{
    /// <summary>An empty error collection.</summary>
    public static FormErrors Empty { get; } = new([]);

    /// <summary>Whether no errors are present.</summary>
    public bool IsEmpty => Items.Count == 0;

    /// <summary>Returns all error messages associated with <paramref name="path"/>.</summary>
    public IReadOnlyList<string> ForPath(FieldPath path)
    {
        List<string>? matches = null;
        foreach (var item in Items)
        {
            foreach (var p in item.Paths)
            {
                if (string.Equals(p.Value, path.Value, StringComparison.Ordinal))
                {
                    matches ??= [];
                    matches.Add(item.Message);
                    break;
                }
            }
        }
        return matches ?? (IReadOnlyList<string>)[];
    }
}

/// <summary>Raw submitted text preserved by field path separately from the parsed model.</summary>
public sealed record FormAttempt(IReadOnlyDictionary<FieldPath, IReadOnlyList<string>> Values)
{
    /// <summary>An empty attempt containing no submitted values.</summary>
    public static FormAttempt Empty { get; } = new(new Dictionary<FieldPath, IReadOnlyList<string>>());

    /// <summary>Captures submitted text and repeated values without parsing a model.</summary>
    public static FormAttempt Read(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return new FormAttempt(form.ToDictionary(
            field => new FieldPath(field.Key),
            field => (IReadOnlyList<string>)field.Value.Select(value => value ?? "").ToArray()));
    }

    /// <summary>Attempts to read a single submitted value for <paramref name="path"/>.</summary>
    public bool TryGetScalar(FieldPath path, out string? value)
    {
        if (Values.TryGetValue(path, out var list))
        {
            value = list.Count > 0 ? list[0] : "";
            return true;
        }
        value = null;
        return false;
    }

    /// <summary>Attempts to read all submitted values for a multiple-value field at <paramref name="path"/>.</summary>
    public bool TryGetMany(FieldPath path, out IReadOnlyList<string> values)
    {
        if (Values.TryGetValue(path, out var list))
        {
            values = list;
            return true;
        }
        values = [];
        return Values.ContainsKey(new FieldPath(path.PresenceMarkerName))
            || Values.ContainsKey(new FieldPath("__present:" + path.Value));
    }

    /// <summary>Attempts to read ordered, decoded item keys for a collection at <paramref name="collectionPath"/>.</summary>
    public bool TryGetOrder(FieldPath collectionPath, out IReadOnlyList<string> keys)
    {
        // Accept a form that was already open when the marker names changed.
        if (Values.TryGetValue(new FieldPath(collectionPath.OrderFieldName), out var encoded)
            || Values.TryGetValue(new FieldPath("__order:" + collectionPath.Value), out encoded))
        {
            var decoded = new string[encoded.Count];
            for (var i = 0; i < encoded.Count; i++)
                decoded[i] = FieldPath.DecodeKey(encoded[i]);
            keys = decoded;
            return true;
        }
        keys = [];
        return false;
    }

    /// <summary>Returns the attempted text for <paramref name="path"/> when present, otherwise <paramref name="fallback"/>.</summary>
    public string? DisplayValue(FieldPath path, string? fallback) =>
        TryGetScalar(path, out var attempted) ? attempted : fallback;
}

/// <summary>Represents the editing and submission lifecycle state of a form.</summary>
public enum FormState
{
    Clean,
    Dirty,
    Pending,
    Conflict,
}

/// <summary>Carries the server's current values and version token when a concurrent save conflicts.</summary>
public sealed record FormConflict<TModel>(TModel Current, string Version);

public static partial class Kit
{
    /// <summary>
    /// Renders a plain <c>&lt;form method="post"&gt;</c> targeting <paramref name="action"/> that works with no JavaScript.
    /// The form carries its <see cref="FormState"/> in <c>data-state</c>. Render <see cref="FormState.Conflict"/> after a
    /// conflicting save. In <see cref="CsrfMode.Token"/> mode the form carries the antiforgery token in a hidden field,
    /// so its post passes without script, and its page is sent with <c>Cache-Control: no-store</c>. With script, the kit moves the attribute to <c>dirty</c> on the first edit and to <c>pending</c>
    /// while a submission is in flight, and it ignores a second submission during that time. Pass <c>multipart: true</c> when
    /// the form holds a <see cref="FileField"/>, so that it posts as <c>multipart/form-data</c> and the endpoint reads
    /// the files from <c>form.Files</c>.
    /// </summary>
    public static Widget PostForm(IRoute action, IReadOnlyList<Widget?> children, Space spacing = default, Key? key = null,
        FormState state = FormState.Clean, bool multipart = false)
    {
        ArgumentNullException.ThrowIfNull(action);
        // The token field lets a native post pass CsrfMode.Token. It renders nothing in the other modes.
        var form = Column([.. children, CsrfToken()], crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min,
            spacing: spacing.IsZero ? Space.Md : spacing, tag: SemanticTag.Form, key: key)
            .Attr("method", "post")
            .Attr("action", action.Url);
        // A form with a file field posts as multipart, which is the only encoding that carries files.
        if (multipart) form = form.Attr("enctype", "multipart/form-data");
        return form
            .Attr("data-ui-form")
            .Attr("data-state", state.ToString().ToLowerInvariant());
    }

    /// <summary>Renders the hidden <c>__version</c> field for the handler to compare on submission.</summary>
    public static Widget FormVersion(string version)
    {
        ArgumentException.ThrowIfNullOrEmpty(version);
        return HiddenInput("__version", version);
    }

    /// <summary>
    /// Renders an alert that tells the viewer that another save changed the record, with the server's current values
    /// from <paramref name="current"/> so that they can compare them with the attempt that the form keeps.
    /// Render the form with <see cref="FormState.Conflict"/> and the conflict's <see cref="FormConflict{TModel}.Version"/>,
    /// so that saving again replaces the server's values on purpose.
    /// </summary>
    public static Widget FormConflictNotice<TModel>(
        FormConflict<TModel> conflict,
        Func<TModel, Widget> current,
        string title = "Someone else saved this record first",
        string description = "Your entries are still in the form. Compare them with the saved values below, change what you need, then save again to replace them.",
        Key? key = null)
    {
        ArgumentNullException.ThrowIfNull(conflict);
        ArgumentNullException.ThrowIfNull(current);
        return Column(
            [
                Text(title).Class("ui-form-conflict-title"),
                Text(description),
                Container(child: current(conflict.Current)).Class("ui-form-conflict-current"),
            ],
            crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min, spacing: Space.Sm, key: key)
            .Class("ui-form-conflict")
            .Attr("data-hw", "form-conflict")
            .Attr("role", "alert");
    }

    /// <summary>Renders a text input named by <paramref name="path"/> so malformed submissions survive round-trips.</summary>
    public static Widget FormTextInput(
        FieldPath path,
        string? value = null,
        string? placeholder = null,
        string? inputMode = null,
        bool required = false,
        bool invalid = false,
        string? describedBy = null,
        Key? key = null) =>
        FormTextInputElement(path, value, placeholder, inputMode, required, invalid, describedBy, key);

    private static Widget FormTextInputElement(FieldPath path, string? value, string? placeholder, string? inputMode,
        bool required, bool invalid, string? describedBy, Key? key)
    {
        var input = TextField(path.Value, value: value, placeholder: placeholder, required: required, invalid: invalid,
            key: key ?? new Key(path.ElementId));
        if (inputMode is not null) input = input.Attr("inputmode", inputMode);
        return describedBy is null ? input : input.Attr("aria-describedby", describedBy);
    }

    /// <summary>Renders a hidden presence marker so clearing all values of a multiple selection submits an empty list.</summary>
    public static Widget FormPresenceMarker(FieldPath path) =>
        HiddenInput(path.PresenceMarkerName, "1");

    /// <summary>Renders a hidden order marker carrying a reversibly encoded collection item key in DOM order.</summary>
    public static Widget FormOrderMarker(FieldPath collectionPath, string itemKey) =>
        HiddenInput(collectionPath.OrderFieldName, FieldPath.EncodeKey(itemKey));

    /// <summary>
    /// Renders a labelled text input bound to <paramref name="path"/> that preserves attempted text after failed
    /// submissions and associates single-field or cross-field errors through <c>aria-describedby</c> and <c>aria-invalid</c>.
    /// </summary>
    public static Widget FormField(
        string label,
        FieldPath path,
        FormAttempt attempt,
        FormErrors errors,
        string? modelValue = null,
        string? hint = null,
        string? placeholder = null,
        string? inputMode = null,
        bool required = false,
        Key? key = null)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(errors);
        var displayValue = attempt.DisplayValue(path, modelValue);
        var fieldErrors = errors.ForPath(path);
        var errorText = fieldErrors.Count > 0 ? string.Join(" ", fieldErrors) : null;
        return Field(
            label,
            FormTextInput(path, value: displayValue, placeholder: placeholder, inputMode: inputMode, required: required, invalid: false),
            hint: hint,
            error: errorText,
            key: key,
            controlId: path.ElementId);
    }

    /// <summary>
    /// Renders a validation error summary with plain <c>#field-id</c> anchors to every invalid control,
    /// including multiple anchors for cross-field errors. Renders an empty placeholder when there are no errors.
    /// </summary>
    public static Widget FormSummary(
        FormErrors errors,
        Func<FieldPath, string>? labelFor = null,
        string title = "Fix the following errors",
        Key? key = null)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.IsEmpty)
            return key is null ? SizedBox() : Container(key: key).Class("ui-form-summary-empty");

        return new FormSummaryWidget(errors, labelFor, title) { Key = key };
    }

    private sealed record FormSummaryWidget(
        FormErrors Errors,
        Func<FieldPath, string>? LabelFor,
        string Title) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var root = ctx.Element("div", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-form-summary")
                .Attr("data-hw", "form-summary")
                .Attr("role", "alert")
                .Attr("tabindex", "-1");
            root.Open();

            var innerCtx = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
            var heading = innerCtx.Element("div", null, (true, false))
                .Class("ui-form-summary-title")
                .Attr("data-hw-part", "form-summary-title");
            heading.Open();
            RenderChild(Text(Title), innerCtx);
            heading.Close();

            var list = innerCtx.Element("ul", null, (true, false))
                .Class("ui-form-summary-list")
                .Attr("data-hw-part", "form-summary-list");
            list.Open();
            var inlineCtx = innerCtx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
            foreach (var error in Errors.Items)
            {
                var li = innerCtx.Element("li", null, (false, false)).Class("ui-form-summary-item");
                li.Open();
                if (error.Paths.Count == 1)
                {
                    var path = error.Paths[0];
                    var linkText = LabelFor is null ? error.Message : $"{LabelFor(path)}: {error.Message}";
                    RenderAnchor(inlineCtx, path, linkText);
                }
                else if (error.Paths.Count > 1)
                {
                    var row = innerCtx.Element("div", null, (false, false)).Class("ui-form-summary-cross");
                    row.Open();
                    RenderChild(Text(error.Message), inlineCtx);
                    foreach (var path in error.Paths)
                    {
                        var label = LabelFor?.Invoke(path) ?? path.Value;
                        RenderAnchor(inlineCtx, path, label);
                    }
                    row.Close();
                }
                else
                {
                    RenderChild(Text(error.Message), inlineCtx);
                }
                li.Close();
            }
            list.Close();
            root.Close();
        }

        private static void RenderAnchor(RenderContext ctx, FieldPath path, string text)
        {
            var anchor = ctx.Element("a", null, (false, false))
                .Class("ui-form-summary-link")
                .Attr("data-hw-part", "form-summary-link")
                .Attr("href", "#" + path.ElementId);
            anchor.Open();
            RenderChild(Text(text), ctx);
            anchor.Close();
        }
    }


}
