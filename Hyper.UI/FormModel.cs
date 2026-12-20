using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>
/// Opts a model type into compile-time generation of typed <see cref="Field{TModel, TValue}"/> descriptors
/// for use with <see cref="FormDescriptor{TModel}"/> and <see cref="FormBinder"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class FormModelAttribute : Attribute;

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
    public string PresenceMarkerName => "__present:" + Value;

    /// <summary>Reserved form name carrying collection item keys in submission order.</summary>
    public string OrderFieldName => "__order:" + Value;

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

/// <summary>Pairs a relative <see cref="FieldPath"/> with a typed getter for <typeparamref name="TModel"/>.</summary>
public sealed record Field<TModel, TValue>(FieldPath Path, Func<TModel, TValue> Read);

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
        return false;
    }

    /// <summary>Attempts to read ordered, decoded item keys for a collection at <paramref name="collectionPath"/>.</summary>
    public bool TryGetOrder(FieldPath collectionPath, out IReadOnlyList<string> keys)
    {
        if (Values.TryGetValue(new FieldPath(collectionPath.OrderFieldName), out var encoded))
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

/// <summary>Adapter interface for validating a parsed model without coupling the kit to a validation library.</summary>
public interface IFormValidator<TModel>
{
    /// <summary>Validates <paramref name="model"/> and returns any field or cross-field errors.</summary>
    FormErrors Validate(TModel model);
}

/// <summary>Carries the server's current values and version token when a concurrent save conflicts.</summary>
public sealed record FormConflict<TModel>(TModel Current, string Version);

/// <summary>Declares the editable fields and nested keyed collections of <typeparamref name="TModel"/>.</summary>
public sealed class FormDescriptor<TModel>
{
    internal List<FormFieldEntry> Entries { get; } = [];

    /// <summary>Declares a scalar text field.</summary>
    public FormDescriptor<TModel> Text(Field<TModel, string?> field)
    {
        ArgumentNullException.ThrowIfNull(field);
        Entries.Add(FormFieldEntry.Scalar(field.Path));
        return this;
    }

    /// <summary>Declares a scalar numeric field whose raw text must survive parse failures.</summary>
    public FormDescriptor<TModel> Number<TNumber>(Field<TModel, TNumber> field)
    {
        ArgumentNullException.ThrowIfNull(field);
        Entries.Add(FormFieldEntry.Scalar(field.Path));
        return this;
    }

    /// <summary>Declares a multiple-value selection field paired with a hidden presence marker.</summary>
    public FormDescriptor<TModel> Many<TId>(Field<TModel, IReadOnlyList<TId>> field)
        where TId : notnull
    {
        ArgumentNullException.ThrowIfNull(field);
        Entries.Add(FormFieldEntry.Many(field.Path));
        return this;
    }

    /// <summary>Declares a keyed collection of nested items.</summary>
    public FormDescriptor<TModel> Collection<TItem>(
        Field<TModel, IReadOnlyList<TItem>> field,
        Func<TItem, string> itemKey,
        Action<FormDescriptor<TItem>> item)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(itemKey);
        ArgumentNullException.ThrowIfNull(item);
        var child = new FormDescriptor<TItem>();
        item(child);
        Entries.Add(FormFieldEntry.Collection(field.Path, child.Entries));
        return this;
    }
}

internal enum FormFieldKind
{
    Scalar,
    Many,
    Collection,
}

internal sealed record FormFieldEntry(FieldPath Path, FormFieldKind Kind, IReadOnlyList<FormFieldEntry>? Children)
{
    public static FormFieldEntry Scalar(FieldPath path) => new(path, FormFieldKind.Scalar, null);
    public static FormFieldEntry Many(FieldPath path) => new(path, FormFieldKind.Many, null);
    public static FormFieldEntry Collection(FieldPath path, IReadOnlyList<FormFieldEntry> children) =>
        new(path, FormFieldKind.Collection, children);
}

/// <summary>The outcome of binding and optionally validating a submitted form.</summary>
public sealed record FormBindResult<TModel>(FormAttempt Attempt, TModel? Model, FormErrors Errors)
{
    /// <summary>Whether binding and validation completed without errors.</summary>
    public bool Succeeded => Errors.IsEmpty && Model is not null;
}

/// <summary>Typed reader scoped to a prefix within a <see cref="FormAttempt"/>, collecting parse errors by path.</summary>
public sealed class FormFieldReader
{
    private readonly FormAttempt attempt;
    private readonly List<FormError> errors;

    internal FormFieldReader(FormAttempt attempt, List<FormError> errors, FieldPath prefix)
    {
        this.attempt = attempt;
        this.errors = errors;
        Prefix = prefix;
    }

    /// <summary>The current scope prefix (empty at the form root).</summary>
    public FieldPath Prefix { get; }

    /// <summary>Resolves a relative field path against <see cref="Prefix"/>.</summary>
    public FieldPath Resolve(FieldPath relative) =>
        string.IsNullOrEmpty(Prefix.Value) ? relative : Prefix.Child(relative.Value);

    /// <summary>Reads a text field and records an error if <paramref name="required"/> and blank.</summary>
    public string Text(FieldPath path, bool required = false)
    {
        var full = Resolve(path);
        var value = attempt.TryGetScalar(full, out var raw) ? (raw ?? "") : "";
        if (required && string.IsNullOrWhiteSpace(value))
            errors.Add(new FormError([full], "This field is required."));
        return value;
    }

    /// <summary>Reads an optional text field, returning <see langword="null"/> when absent or blank.</summary>
    public string? OptionalText(FieldPath path)
    {
        var full = Resolve(path);
        if (!attempt.TryGetScalar(full, out var raw) || string.IsNullOrWhiteSpace(raw))
            return null;
        return raw;
    }

    /// <summary>Reads an invariant integer field while keeping malformed text in the attempt.</summary>
    public int Int(FieldPath path, bool required = true)
    {
        var full = Resolve(path);
        if (!attempt.TryGetScalar(full, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            if (required) errors.Add(new FormError([full], "Enter a whole number."));
            return 0;
        }
        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            errors.Add(new FormError([full], "Enter a whole number."));
            return 0;
        }
        return parsed;
    }

    /// <summary>Reads an invariant 64-bit integer field while keeping malformed text in the attempt.</summary>
    public long Long(FieldPath path, bool required = true)
    {
        var full = Resolve(path);
        if (!attempt.TryGetScalar(full, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            if (required) errors.Add(new FormError([full], "Enter a whole number."));
            return 0;
        }
        if (!long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            errors.Add(new FormError([full], "Enter a whole number."));
            return 0;
        }
        return parsed;
    }

    /// <summary>Reads an invariant decimal field while keeping malformed text in the attempt.</summary>
    public decimal Decimal(FieldPath path, bool required = true)
    {
        var full = Resolve(path);
        if (!attempt.TryGetScalar(full, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            if (required) errors.Add(new FormError([full], "Enter a number."));
            return 0m;
        }
        if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            errors.Add(new FormError([full], "Enter a number."));
            return 0m;
        }
        return parsed;
    }

    /// <summary>Reads an invariant floating-point number while keeping malformed text in the attempt.</summary>
    public double Double(FieldPath path, bool required = true)
    {
        var full = Resolve(path);
        if (!attempt.TryGetScalar(full, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            if (required) errors.Add(new FormError([full], "Enter a number."));
            return 0d;
        }
        if (!double.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsed))
        {
            errors.Add(new FormError([full], "Enter a number."));
            return 0d;
        }
        return parsed;
    }

    /// <summary>Reads submitted string values for a multiple-value field in submission order.</summary>
    public IReadOnlyList<string> ManyStrings(FieldPath path)
    {
        var full = Resolve(path);
        return attempt.TryGetMany(full, out var values) ? values : [];
    }

    /// <summary>Reads and parses each submitted value of a multiple-value field.</summary>
    public IReadOnlyList<TId> Many<TId>(FieldPath path, Func<string, (bool Ok, TId Value)> parser)
        where TId : notnull
    {
        ArgumentNullException.ThrowIfNull(parser);
        var full = Resolve(path);
        if (!attempt.TryGetMany(full, out var rawValues))
            return [];

        var result = new List<TId>(rawValues.Count);
        foreach (var raw in rawValues)
        {
            var (ok, value) = parser(raw);
            if (!ok)
                errors.Add(new FormError([full], $"Value '{raw}' is not valid."));
            else
                result.Add(value);
        }
        return result;
    }

    /// <summary>Reads a keyed collection in submission order using a scoped child reader per item.</summary>
    public IReadOnlyList<TItem> Collection<TItem>(FieldPath collectionPath, Func<string, FormFieldReader, TItem> readItem)
    {
        ArgumentNullException.ThrowIfNull(readItem);
        var full = Resolve(collectionPath);
        if (!attempt.TryGetOrder(full, out var keys))
            return [];

        var items = new List<TItem>(keys.Count);
        foreach (var key in keys)
        {
            var childReader = new FormFieldReader(attempt, errors, full.Item(key));
            items.Add(readItem(key, childReader));
        }
        return items;
    }
}

/// <summary>Reads raw submitted values into a <see cref="FormAttempt"/> and binds typed models with validation.</summary>
public static class FormBinder
{
    /// <summary>The reserved form name that carries the version of the record that the form was rendered from.</summary>
    public const string VersionFieldName = "__version";

    /// <summary>
    /// Reads the version token that <see cref="Kit.FormVersion"/> rendered, or <see langword="null"/> when the post has none.
    /// The handler compares it with the record's current version to detect a concurrent edit.
    /// </summary>
    public static string? ReadVersion(IEnumerable<KeyValuePair<string, StringValues>> form)
    {
        ArgumentNullException.ThrowIfNull(form);
        foreach (var (name, values) in form)
            if (name == VersionFieldName && values.Count > 0)
                return values[0];
        return null;
    }

    /// <summary>Reads a form collection into a <see cref="FormAttempt"/> according to <paramref name="descriptor"/>.</summary>
    public static FormAttempt ReadAttempt<TModel>(
        FormDescriptor<TModel> descriptor,
        IEnumerable<KeyValuePair<string, StringValues>> form,
        out FormErrors errors)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(form);

        var grouped = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (name, values) in form)
        {
            if (!grouped.TryGetValue(name, out var list))
            {
                list = [];
                grouped[name] = list;
            }
            for (var i = 0; i < values.Count; i++)
                list.Add(values[i] ?? "");
        }

        return BuildAttempt(descriptor.Entries, grouped, out errors);
    }

    /// <summary>Reads name/value form pairs into a <see cref="FormAttempt"/> according to <paramref name="descriptor"/>.</summary>
    public static FormAttempt ReadAttempt<TModel>(
        FormDescriptor<TModel> descriptor,
        IEnumerable<KeyValuePair<string, string>> form,
        out FormErrors errors)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(form);

        var grouped = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (name, value) in form)
        {
            if (!grouped.TryGetValue(name, out var list))
            {
                list = [];
                grouped[name] = list;
            }
            list.Add(value ?? "");
        }

        return BuildAttempt(descriptor.Entries, grouped, out errors);
    }

    /// <summary>Reads, parses and optionally validates a submitted form collection.</summary>
    public static FormBindResult<TModel> Bind<TModel>(
        FormDescriptor<TModel> descriptor,
        IEnumerable<KeyValuePair<string, StringValues>> form,
        Func<FormFieldReader, TModel> parse,
        IFormValidator<TModel>? validator = null)
    {
        ArgumentNullException.ThrowIfNull(parse);
        var attempt = ReadAttempt(descriptor, form, out var attemptErrors);
        return BindAttempt(attempt, attemptErrors, parse, validator);
    }

    /// <summary>Reads, parses and optionally validates submitted name/value form pairs.</summary>
    public static FormBindResult<TModel> Bind<TModel>(
        FormDescriptor<TModel> descriptor,
        IEnumerable<KeyValuePair<string, string>> form,
        Func<FormFieldReader, TModel> parse,
        IFormValidator<TModel>? validator = null)
    {
        ArgumentNullException.ThrowIfNull(parse);
        var attempt = ReadAttempt(descriptor, form, out var attemptErrors);
        return BindAttempt(attempt, attemptErrors, parse, validator);
    }

    private static FormBindResult<TModel> BindAttempt<TModel>(
        FormAttempt attempt,
        FormErrors attemptErrors,
        Func<FormFieldReader, TModel> parse,
        IFormValidator<TModel>? validator)
    {
        var parseErrors = new List<FormError>(attemptErrors.Items);
        var reader = new FormFieldReader(attempt, parseErrors, new FieldPath(""));
        var model = parse(reader);
        if (parseErrors.Count > 0)
            return new FormBindResult<TModel>(attempt, default, new FormErrors(parseErrors));

        if (validator is not null)
        {
            var validationErrors = validator.Validate(model);
            if (!validationErrors.IsEmpty)
                return new FormBindResult<TModel>(attempt, default, validationErrors);
        }

        return new FormBindResult<TModel>(attempt, model, FormErrors.Empty);
    }

    private static FormAttempt BuildAttempt(
        IReadOnlyList<FormFieldEntry> entries,
        Dictionary<string, List<string>> grouped,
        out FormErrors errors)
    {
        var values = new Dictionary<FieldPath, IReadOnlyList<string>>();
        var errorList = new List<FormError>();
        CollectEntries(entries, new FieldPath(""), grouped, values, errorList);
        errors = errorList.Count == 0 ? FormErrors.Empty : new FormErrors(errorList);
        return new FormAttempt(values);
    }

    private static void CollectEntries(
        IReadOnlyList<FormFieldEntry> entries,
        FieldPath prefix,
        Dictionary<string, List<string>> grouped,
        Dictionary<FieldPath, IReadOnlyList<string>> values,
        List<FormError> errors)
    {
        foreach (var entry in entries)
        {
            var full = string.IsNullOrEmpty(prefix.Value) ? entry.Path : prefix.Child(entry.Path.Value);
            switch (entry.Kind)
            {
                case FormFieldKind.Scalar:
                    if (grouped.TryGetValue(full.Value, out var scalarValues) && scalarValues.Count > 0)
                    {
                        if (scalarValues.Count > 1)
                            errors.Add(new FormError([full], "Only one value is allowed."));
                        values[full] = [scalarValues[0]];
                    }
                    break;

                case FormFieldKind.Many:
                    if (grouped.TryGetValue(full.Value, out var manyValues))
                        values[full] = [.. manyValues];
                    else if (grouped.ContainsKey(full.PresenceMarkerName))
                        values[full] = [];
                    break;

                case FormFieldKind.Collection:
                    var orderedEncoded = new List<string>();
                    var seenKeys = new HashSet<string>(StringComparer.Ordinal);
                    if (grouped.TryGetValue(full.OrderFieldName, out var submittedOrder) && submittedOrder.Count > 0)
                    {
                        foreach (var encoded in submittedOrder)
                        {
                            var decoded = FieldPath.DecodeKey(encoded);
                            if (string.IsNullOrWhiteSpace(decoded))
                            {
                                errors.Add(new FormError([full], "Collection item key cannot be empty."));
                                continue;
                            }
                            if (!seenKeys.Add(decoded))
                            {
                                errors.Add(new FormError([full], $"Duplicate item key '{decoded}'."));
                                continue;
                            }
                            orderedEncoded.Add(encoded);
                        }
                    }
                    else
                    {
                        var marker = full.Value + "[";
                        foreach (var name in grouped.Keys)
                        {
                            if (!name.StartsWith(marker, StringComparison.Ordinal))
                                continue;
                            var close = name.IndexOf(']', marker.Length);
                            if (close < marker.Length)
                                continue;
                            var encoded = name[marker.Length..close];
                            var decoded = FieldPath.DecodeKey(encoded);
                            if (string.IsNullOrWhiteSpace(decoded))
                            {
                                errors.Add(new FormError([full], "Collection item key cannot be empty."));
                                continue;
                            }
                            if (seenKeys.Add(decoded))
                                orderedEncoded.Add(encoded);
                        }
                    }

                    values[new FieldPath(full.OrderFieldName)] = orderedEncoded;
                    if (entry.Children is { Count: > 0 } children)
                    {
                        foreach (var encoded in orderedEncoded)
                        {
                            var itemPrefix = new FieldPath($"{full.Value}[{encoded}]");
                            CollectEntries(children, itemPrefix, grouped, values, errors);
                        }
                    }
                    break;
            }
        }
    }
}

public static partial class Kit
{
    /// <summary>
    /// Renders a plain <c>&lt;form method="post"&gt;</c> targeting <paramref name="action"/> that works with no JavaScript.
    /// The form carries its <see cref="FormState"/> in <c>data-state</c>. Render <see cref="FormState.Conflict"/> after a
    /// conflicting save. With script, the kit moves the attribute to <c>dirty</c> on the first edit and to <c>pending</c>
    /// while a submission is in flight, and it ignores a second submission during that time.
    /// </summary>
    public static Widget PostForm(IRoute action, IReadOnlyList<Widget?> children, Space spacing = default, Key? key = null,
        FormState state = FormState.Clean)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Column(children, crossAxisAlignment: CrossAxisAlignment.Stretch, mainAxisSize: MainAxisSize.Min,
            spacing: spacing.IsZero ? Space.Md : spacing, tag: SemanticTag.Form, key: key)
            .Attr("method", "post")
            .Attr("action", action.Url)
            .Attr("data-ui-form")
            .Attr("data-state", state.ToString().ToLowerInvariant());
    }

    /// <summary>Renders the hidden version token that <see cref="FormBinder.ReadVersion"/> reads back on submission.</summary>
    public static Widget FormVersion(string version)
    {
        ArgumentException.ThrowIfNullOrEmpty(version);
        return new FormHiddenInputWidget(FormBinder.VersionFieldName, version);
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
        new FormTextInputWidget(path, value, placeholder, inputMode, required, invalid, describedBy)
        {
            Key = key ?? new Key(path.ElementId),
        };

    /// <summary>Renders a hidden presence marker so clearing all values of a multiple selection submits an empty list.</summary>
    public static Widget FormPresenceMarker(FieldPath path) =>
        new FormHiddenInputWidget(path.PresenceMarkerName, "1");

    /// <summary>Renders a hidden order marker carrying a reversibly encoded collection item key in DOM order.</summary>
    public static Widget FormOrderMarker(FieldPath collectionPath, string itemKey) =>
        new FormHiddenInputWidget(collectionPath.OrderFieldName, FieldPath.EncodeKey(itemKey));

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
        protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected override void RenderCore(RenderContext ctx)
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

    private sealed record FormTextInputWidget(
        FieldPath Path,
        string? Value,
        string? Placeholder,
        string? InputMode,
        bool Required,
        bool Invalid,
        string? DescribedBy) : Widget
    {
        protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected override void RenderCore(RenderContext ctx)
        {
            var input = ctx.Element("input", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-field")
                .Attr("data-hw", "field")
                .Attr("type", "text")
                .Attr("name", Path.Value);
            if (Value is not null) input.Attr("value", Value);
            if (Placeholder is not null) input.Attr("placeholder", Placeholder);
            if (InputMode is not null) input.Attr("inputmode", InputMode);
            if (Required) input.Attr("required");
            if (Invalid) input.Attr("aria-invalid", "true");
            if (DescribedBy is not null) input.Attr("aria-describedby", DescribedBy);
            input.OpenVoid();
        }
    }

    private sealed record FormHiddenInputWidget(string Name, string Value) : Widget
    {
        protected override void RenderCore(RenderContext ctx) =>
            ctx.Element("input", Key, (false, false))
                .Class("ui-form-hidden")
                .Attr("type", "hidden")
                .Attr("name", Name)
                .Attr("value", Value)
                .OpenVoid();
    }
}
