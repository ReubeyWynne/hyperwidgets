using System.Globalization;
using System.Text;
using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>An option with a stable identifier, display label and optional description.</summary>
/// <typeparam name="TId">A route scalar identifier type such as <see cref="string"/>, an integer, <see cref="Guid"/> or an enum.</typeparam>
public sealed record Choice<TId>(TId Id, string Label)
    where TId : notnull
{
    /// <summary>Optional secondary text shown beside the label and included in local search matching.</summary>
    public string? Description { get; init; }

    /// <summary>Marks the option as unavailable for selection.</summary>
    public bool Disabled { get; init; }
}

/// <summary>Query parameters shared by local and remote choice lookups.</summary>
public sealed record ChoiceQuery(string Text, int Limit = 20, string? Cursor = null);

/// <summary>A page of choices returned by a lookup along with an optional opaque cursor.</summary>
/// <typeparam name="TId">A route scalar identifier type.</typeparam>
public sealed record ChoicePage<TId>(IReadOnlyList<Choice<TId>> Items, string? NextCursor = null)
    where TId : notnull;

internal static class ChoiceFormat
{
    internal const string TextToken = "__hw_choice_text__";
    internal const string CursorToken = "__hw_choice_cursor__";

    public static void ValidateIdType<TId>() where TId : notnull
    {
        var type = typeof(TId);
        if (type == typeof(string)
            || type == typeof(byte)
            || type == typeof(sbyte)
            || type == typeof(short)
            || type == typeof(ushort)
            || type == typeof(int)
            || type == typeof(uint)
            || type == typeof(long)
            || type == typeof(ulong)
            || type == typeof(Guid)
            || type.IsEnum)
            return;

        throw new NotSupportedException($"Choice ID type '{type.Name}' is not supported. Use string, an integer type, Guid or an enum.");
    }

    public static string FormatId<TId>(TId id) where TId : notnull => id switch
    {
        string s => s,
        Guid g => g.ToString("D"),
        Enum e => Enum.GetName(e.GetType(), e) ?? e.ToString(),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => id.ToString() ?? "",
    };

    public static string SafeOptionId(string rootId, string rawId)
    {
        var bytes = Encoding.UTF8.GetBytes(rawId);
        var sb = new StringBuilder(rootId.Length + 5 + (bytes.Length * 2));
        sb.Append(rootId).Append("-opt-");
        foreach (var b in bytes)
            sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    public static string SignalAttrSuffix(string name)
    {
        var sb = new StringBuilder(name.Length + 4);
        foreach (var c in name)
        {
            if (char.IsUpper(c)) sb.Append('-').Append(char.ToLowerInvariant(c));
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public static List<(string Id, string Label, string? Description, bool Disabled)> ValidateChoices<TId>(IReadOnlyList<Choice<TId>> choices)
        where TId : notnull
    {
        ArgumentNullException.ThrowIfNull(choices);
        var list = new List<(string, string, string?, bool)>(choices.Count);
        var seen = new HashSet<string>(choices.Count, StringComparer.Ordinal);
        foreach (var choice in choices)
        {
            var id = FormatId(choice.Id);
            if (!seen.Add(id))
                throw new ArgumentException($"Duplicate choice ID '{id}'.", nameof(choices));
            list.Add((id, choice.Label, choice.Description, choice.Disabled));
        }
        return list;
    }

    public static void RenderOption(
        RenderContext ctx,
        RenderContext contentCtx,
        Action<Widget, RenderContext> renderChild,
        string rootId,
        string id,
        string text,
        string? description,
        bool disabled,
        bool selected)
    {
        var search = string.IsNullOrEmpty(description) ? text : $"{text} {description}";
        var opt = ctx.Element("div", SafeOptionId(rootId, id), (true, false))
            .Class("ui-combobox-option")
            .Attr("data-hw-part", "combobox-option")
            .Attr("role", "option")
            .Attr("data-choice-value", id)
            .Attr("data-choice-label", text)
            .Attr("data-choice-search", search)
            .Attr("aria-selected", selected ? "true" : "false");
        if (!string.IsNullOrEmpty(description)) opt.Attr("data-choice-description", description);
        if (disabled) opt.Attr("aria-disabled", "true");
        opt.Open();
        renderChild(Text(text).Class("ui-combobox-option-label"), contentCtx);
        if (!string.IsNullOrEmpty(description))
            renderChild(Text(description).Class("ui-combobox-option-desc"), contentCtx);
        opt.Close();
    }
}

public static partial class Kit
{
    /// <summary>
    /// Renders a native <c>&lt;select&gt;</c> bound to <paramref name="bind"/> using <see cref="Choice{TId}"/> options.
    /// Duplicate labels are allowed because each option submits its unique formatted ID.
    /// </summary>
    /// <typeparam name="TId">A route scalar identifier type.</typeparam>
    public static Widget ChoiceSelect<TId>(
        Signal<TId> bind,
        IReadOnlyList<Choice<TId>> choices,
        string name,
        string? label = null,
        bool required = false,
        bool invalid = false,
        Key? key = null)
        where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentNullException.ThrowIfNull(bind);
        ArgumentException.ThrowIfNullOrEmpty(name);
        var items = ChoiceFormat.ValidateChoices(choices);
        return new ChoiceSelectWidget(ChoiceFormat.SignalAttrSuffix(bind.Name), items, name, label, required, invalid) { Key = key };
    }

    /// <summary>
    /// Renders a keyboard-accessible local combobox bound to <paramref name="bind"/> through a hidden value input.
    /// Requires <see cref="HyperUIOptions.UseCombobox"/> for client-side filtering and keyboard navigation.
    /// </summary>
    /// <typeparam name="TId">A route scalar identifier type.</typeparam>
    public static Widget SearchChoice<TId>(
        Signal<TId> bind,
        Choice<TId>? selected,
        string name,
        IReadOnlyList<Choice<TId>> choices,
        string? label = null,
        string? placeholder = null,
        string emptyText = "No matching options.",
        bool required = false,
        bool invalid = false,
        Key? key = null)
        where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentNullException.ThrowIfNull(bind);
        ArgumentException.ThrowIfNullOrEmpty(name);
        var items = ChoiceFormat.ValidateChoices(choices);
        var rootKey = key ?? new Key("ui-choice-" + Css.Ident(name));
        var selectedId = selected is null ? "" : ChoiceFormat.FormatId(selected.Id);
        var selectedLabel = selected?.Label ?? "";
        return new SearchChoiceWidget(
            rootKey.Value,
            ChoiceFormat.SignalAttrSuffix(bind.Name),
            selectedId,
            selectedLabel,
            name,
            items,
            label,
            placeholder,
            emptyText,
            required,
            invalid)
        {
            Key = rootKey,
        };
    }

    /// <summary>
    /// Renders a keyboard-accessible remote combobox bound to <paramref name="bind"/> through a hidden value input.
    /// The lookup delegate must return a typed GET route carrying <see cref="ChoiceQuery"/> parameters.
    /// Requires <see cref="HyperUIOptions.UseCombobox"/> for client-side fetching, freshness isolation and keyboard navigation.
    /// </summary>
    /// <typeparam name="TId">A route scalar identifier type.</typeparam>
    public static Widget SearchChoice<TId>(
        Signal<TId> bind,
        Choice<TId>? selected,
        string name,
        Func<ChoiceQuery, IRoute> lookup,
        string? label = null,
        string? placeholder = null,
        string emptyText = "No matching options.",
        int limit = 20,
        int debounceMs = 150,
        bool required = false,
        bool invalid = false,
        Key? key = null)
        where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentNullException.ThrowIfNull(bind);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        ArgumentOutOfRangeException.ThrowIfNegative(debounceMs);

        var initialRoute = lookup(new ChoiceQuery(ChoiceFormat.TextToken, limit, null))
            ?? throw new InvalidOperationException("Choice lookup route cannot be null.");
        if (!string.Equals(initialRoute.Method, "GET", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Remote choice lookup must use a GET route, got '{initialRoute.Method}'.", nameof(lookup));

        var cursorRoute = lookup(new ChoiceQuery(ChoiceFormat.TextToken, limit, ChoiceFormat.CursorToken));
        var cursorUrl = cursorRoute is not null && cursorRoute.Url.Contains(ChoiceFormat.CursorToken, StringComparison.Ordinal)
            ? cursorRoute.Url
            : null;

        var rootKey = key ?? new Key("ui-choice-" + Css.Ident(name));
        var selectedId = selected is null ? "" : ChoiceFormat.FormatId(selected.Id);
        var selectedLabel = selected?.Label ?? "";
        return new SearchChoiceWidget(
            rootKey.Value,
            ChoiceFormat.SignalAttrSuffix(bind.Name),
            selectedId,
            selectedLabel,
            name,
            [],
            label,
            placeholder,
            emptyText,
            required,
            invalid,
            initialRoute.Url,
            "GET",
            cursorUrl,
            debounceMs)
        {
            Key = rootKey,
        };
    }

    /// <summary>
    /// Renders a page of remote combobox options echoing <paramref name="queryText"/> and any opaque next cursor.
    /// Return this widget through <c>Patch.Widgets</c> from a typed GET route used with remote <see cref="SearchChoice{TId}(Signal{TId}, Choice{TId}?, string, Func{ChoiceQuery, IRoute}, string?, string?, string, int, int, bool, bool, Key?)"/>.
    /// </summary>
    /// <typeparam name="TId">A route scalar identifier type.</typeparam>
    public static Widget SearchChoiceOptions<TId>(
        Key key,
        ChoicePage<TId> page,
        string? queryText = null,
        string? selectedId = null,
        string emptyText = "No matching options.")
        where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentNullException.ThrowIfNull(page);
        var items = ChoiceFormat.ValidateChoices(page.Items);
        return new SearchChoiceOptionsWidget(key.Value, items, queryText ?? "", selectedId ?? "", page.NextCursor, emptyText)
        {
            Key = new Key(key.Value + "-results"),
        };
    }

    /// <summary>A named native select. A missing selection posts the empty option.</summary>
    public static Widget ChoiceSelect<TId>(string name, IReadOnlyList<Choice<TId>> choices,
        Choice<TId>? selected = null, string? label = null, bool required = false, bool invalid = false,
        bool disabled = false, Key? key = null) where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new ChoiceSelectWidget(null, ChoiceFormat.ValidateChoices(choices), name, label, required, invalid,
            selected is null ? "" : ChoiceFormat.FormatId(selected.Id), disabled) { Key = key };
    }

    /// <summary>A named multiple select that posts repeated values and a presence marker when enabled.</summary>
    public static Widget ChoiceSelectMany<TId>(string name, IReadOnlyList<Choice<TId>> choices,
        IReadOnlyList<TId>? selected = null, string? label = null, bool required = false, bool invalid = false,
        bool disabled = false, Key? key = null) where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var ids = selected?.Select(ChoiceFormat.FormatId).ToHashSet(StringComparer.Ordinal);
        return new ChoiceSelectManyWidget(null, ChoiceFormat.ValidateChoices(choices), name, null, label, required,
            invalid, ids, disabled) { Key = key };
    }

    /// <summary>A named native select with optional local filtering provided by <see cref="HyperUIOptions.UseCombobox"/>.</summary>
    public static Widget SearchChoice<TId>(string name, IReadOnlyList<Choice<TId>> choices,
        Choice<TId>? selected = null, string? label = null, bool required = false, bool invalid = false,
        bool disabled = false, Key? key = null) where TId : notnull =>
        SearchableChoices(ChoiceSelect(name, choices, selected, label ?? name, required, invalid, disabled), label ?? name, disabled, key);

    /// <summary>A named multiple select with optional local filtering provided by <see cref="HyperUIOptions.UseCombobox"/>.</summary>
    public static Widget SearchChoiceMany<TId>(string name, IReadOnlyList<Choice<TId>> choices,
        IReadOnlyList<TId>? selected = null, string? label = null, bool required = false, bool invalid = false,
        bool disabled = false, Key? key = null) where TId : notnull =>
        SearchableChoices(ChoiceSelectMany(name, choices, selected, label ?? name, required, invalid, disabled), label ?? name, disabled, key);

    private static Widget SearchableChoices(Widget select, string label, bool disabled, Key? key) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, key: key, children: [
            new ChoiceFilterWidget(label, disabled),
            select,
        ]).Attr("data-choice-filter-group", "");

    private sealed record ChoiceFilterWidget(string Label, bool Disabled) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var input = ctx.Element("input", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-field")
                .Attr("type", "search")
                .Attr("autocomplete", "off")
                .Attr("aria-label", $"Filter {Label}")
                .Attr("data-choice-filter");
            if (Disabled) input.Attr("disabled");
            input.OpenVoid();
        }
    }

    private sealed record ChoiceSelectWidget(
        string? BindSuffix,
        IReadOnlyList<(string Id, string Label, string? Description, bool Disabled)> Options,
        string Name,
        string? Label,
        bool Required,
        bool Invalid,
        string? SelectedId = null,
        bool Disabled = false) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var el = ctx.Element("select", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-field ui-select ui-choice-select")
                .Attr("data-hw", "choice-select")
                .Attr("name", Name);
            if (BindSuffix is not null) el.Attr($"data-bind:{BindSuffix}");
            if (Disabled) el.Attr("disabled");
            if (Label is not null) el.Attr("aria-label", Label);
            if (Required) el.Attr("required");
            if (Invalid) el.Attr("aria-invalid", "true");
            el.Open();

            var optCtx = ctx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
            var selected = SelectedId;
            if (selected is not null && !Options.Any(option => option.Id == selected && !option.Disabled))
                selected = "";
            var options = BindSuffix is null
                ? Options.Where(option => option.Id.Length != 0).Prepend(
                    Options.FirstOrDefault(option => option.Id.Length == 0 && !option.Disabled) is { Id: not null } empty
                        ? empty : ("", Required ? "Choose an option" : "None", null, false))
                : Options;
            foreach (var (id, text, description, disabled) in options)
            {
                var option = optCtx.Element("option", null, (false, false)).Attr("value", id);
                if (disabled) option.Attr("disabled");
                else if (id == selected) option.Attr("selected");
                option.Open();
                RenderChild(Text(text).Class("ui-choice-label"), optCtx);
                if (!string.IsNullOrEmpty(description))
                    RenderChild(Text(" \u00B7 " + description).Class("ui-choice-desc"), optCtx);
                option.Close();
            }
            el.Close();
        }
    }

    private sealed record SearchChoiceWidget(
        string RootId,
        string BindSuffix,
        string SelectedId,
        string SelectedLabel,
        string Name,
        IReadOnlyList<(string Id, string Label, string? Description, bool Disabled)> Options,
        string? Label,
        string? Placeholder,
        string EmptyText,
        bool Required,
        bool Invalid,
        string? LookupUrl = null,
        string? LookupMethod = null,
        string? CursorUrl = null,
        int DebounceMs = 150) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var listId = RootId + "-list";
            var inputId = RootId + "-input";
            var root = ctx.Element("div", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-combobox")
                .Attr("data-hw", "combobox")
                .Attr("data-combobox")
                .Attr("data-selected-value", SelectedId)
                .Attr("data-selected-label", SelectedLabel);
            if (LookupUrl is not null)
            {
                root.Attr("data-combobox-mode", "remote")
                    .Attr("data-combobox-url", LookupUrl)
                    .Attr("data-combobox-method", LookupMethod ?? "GET")
                    .Attr("data-combobox-debounce", DebounceMs.ToString(CultureInfo.InvariantCulture))
                    .Attr("data-combobox-empty-text", EmptyText);
                if (CursorUrl is not null)
                    root.Attr("data-combobox-cursor-url", CursorUrl);
            }
            root.Open();

            var innerCtx = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
            innerCtx.Element("input", null, (false, false))
                .Attr("type", "hidden")
                .Attr("name", Name)
                .Attr("value", SelectedId)
                .Attr($"data-bind:{BindSuffix}")
                .Attr("data-combobox-value")
                .OpenVoid();

            var control = innerCtx.Element("div", null, (true, false)).Class("ui-combobox-control");
            control.Open();
            var inputCtx = innerCtx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = true, BoundedHeight = false });
            var input = inputCtx.Element("input", inputId, (true, false))
                .Class("ui-field ui-combobox-input")
                .Attr("data-hw-part", "combobox-input")
                .Attr("data-combobox-input")
                .Attr("type", "text")
                .Attr("role", "combobox")
                .Attr("aria-autocomplete", "list")
                .Attr("aria-expanded", "false")
                .Attr("aria-controls", listId)
                .Attr("autocomplete", "off")
                .Attr("value", SelectedLabel);
            if (Placeholder is not null) input.Attr("placeholder", Placeholder);
            if (Label is not null) input.Attr("aria-label", Label);
            if (Required) input.Attr("required");
            if (Invalid) input.Attr("aria-invalid", "true");
            input.OpenVoid();

            var toggle = inputCtx.Element("button", null, (false, false))
                .Class("ui-combobox-toggle")
                .Attr("type", "button")
                .Attr("tabindex", "-1")
                .Attr("aria-label", "Show options")
                .Attr("data-combobox-toggle");
            toggle.Open();
            RenderChild(Icon(IconName.ChevronDown, 14), inputCtx);
            toggle.Close();
            control.Close();

            var status = innerCtx.Element("div", null, (false, false))
                .Class("ui-combobox-status")
                .Attr("aria-live", "polite")
                .Attr("data-combobox-status");
            status.Open();
            status.Close();

            var list = innerCtx.Element("div", listId, (true, false))
                .Class("ui-combobox-list")
                .Attr("data-hw-part", "combobox-list")
                .Attr("data-combobox-list")
                .Attr("role", "listbox")
                .Attr("aria-label", Label ?? Name)
                .Attr("hidden");
            list.Open();
            var optContentCtx = innerCtx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false });
            foreach (var (id, text, description, disabled) in Options)
            {
                var isSelected = string.Equals(id, SelectedId, StringComparison.Ordinal);
                ChoiceFormat.RenderOption(innerCtx, optContentCtx, RenderChild, RootId, id, text, description, disabled, isSelected);
            }
            var empty = innerCtx.Element("div", null, (false, false))
                .Class("ui-combobox-empty")
                .Attr("data-combobox-empty")
                .Attr("hidden");
            empty.Open();
            RenderChild(Text(EmptyText), innerCtx);
            empty.Close();
            list.Close();

            root.Close();
        }
    }

    private sealed record SearchChoiceOptionsWidget(
        string RootId,
        IReadOnlyList<(string Id, string Label, string? Description, bool Disabled)> Options,
        string QueryText,
        string SelectedId,
        string? NextCursor,
        string EmptyText) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var container = ctx.Element("div", Key, (true, false))
                .Class("ui-combobox-results")
                .Attr("data-combobox-results")
                .Attr("data-choice-query", QueryText);
            if (!string.IsNullOrEmpty(NextCursor))
                container.Attr("data-choice-next-cursor", NextCursor);
            container.Open();

            if (Options.Count == 0)
            {
                var empty = ctx.Element("div", null, (false, false))
                    .Class("ui-combobox-empty")
                    .Attr("data-combobox-empty");
                empty.Open();
                RenderChild(Text(EmptyText), ctx);
                empty.Close();
            }
            else
            {
                var optContentCtx = ctx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false });
                foreach (var (id, text, description, disabled) in Options)
                {
                    var isSelected = SelectedId.Length > 0 && string.Equals(id, SelectedId, StringComparison.Ordinal);
                    ChoiceFormat.RenderOption(ctx, optContentCtx, RenderChild, RootId, id, text, description, disabled, isSelected);
                }
            }

            container.Close();
        }
    }

    /// <summary>
    /// Renders a native <c>&lt;select multiple&gt;</c> bound to <paramref name="bind"/> with a form presence marker
    /// so clearing all selections submits an empty list. Duplicate labels are allowed because each option submits its ID.
    /// </summary>
    /// <typeparam name="TId">A route scalar identifier type.</typeparam>
    public static Widget ChoiceSelectMany<TId>(
        Signal<TId[]> bind,
        IReadOnlyList<Choice<TId>> choices,
        string name,
        int? max = null,
        string? label = null,
        bool required = false,
        bool invalid = false,
        Key? key = null)
        where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentNullException.ThrowIfNull(bind);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (max is <= 0) throw new ArgumentOutOfRangeException(nameof(max), max, "Maximum selections must be positive.");
        var items = ChoiceFormat.ValidateChoices(choices);
        return new ChoiceSelectManyWidget(ChoiceFormat.SignalAttrSuffix(bind.Name), items, name, max, label, required, invalid)
        {
            Key = key,
        };
    }

    /// <summary>
    /// Renders a keyboard-accessible local multi-select combobox with removable chips, Backspace removal,
    /// one hidden input per selected ID, and a form presence marker for clearing all selections.
    /// Requires <see cref="HyperUIOptions.UseCombobox"/>.
    /// </summary>
    /// <typeparam name="TId">A route scalar identifier type.</typeparam>
    public static Widget SearchChoiceMany<TId>(
        Signal<TId[]> bind,
        IReadOnlyList<Choice<TId>> selected,
        string name,
        IReadOnlyList<Choice<TId>> choices,
        int? max = null,
        string? label = null,
        string? placeholder = null,
        string emptyText = "No matching options.",
        bool required = false,
        bool invalid = false,
        Key? key = null)
        where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentNullException.ThrowIfNull(bind);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (max is <= 0) throw new ArgumentOutOfRangeException(nameof(max), max, "Maximum selections must be positive.");
        var selectedItems = ChoiceFormat.ValidateChoices(selected);
        var items = ChoiceFormat.ValidateChoices(choices);
        var rootKey = key ?? new Key("ui-choice-" + Css.Ident(name));
        return new SearchChoiceManyWidget(
            rootKey.Value,
            ChoiceFormat.SignalAttrSuffix(bind.Name),
            selectedItems,
            name,
            items,
            max,
            label,
            placeholder,
            emptyText,
            required,
            invalid)
        {
            Key = rootKey,
        };
    }

    /// <summary>
    /// Renders a keyboard-accessible remote multi-select combobox preserving selected IDs across searches,
    /// with removable chips, Backspace removal, one hidden input per selected ID, and a form presence marker.
    /// Requires <see cref="HyperUIOptions.UseCombobox"/>.
    /// </summary>
    /// <typeparam name="TId">A route scalar identifier type.</typeparam>
    public static Widget SearchChoiceMany<TId>(
        Signal<TId[]> bind,
        IReadOnlyList<Choice<TId>> selected,
        string name,
        Func<ChoiceQuery, IRoute> lookup,
        int? max = null,
        string? label = null,
        string? placeholder = null,
        string emptyText = "No matching options.",
        int limit = 20,
        int debounceMs = 150,
        bool required = false,
        bool invalid = false,
        Key? key = null)
        where TId : notnull
    {
        ChoiceFormat.ValidateIdType<TId>();
        ArgumentNullException.ThrowIfNull(bind);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(lookup);
        if (max is <= 0) throw new ArgumentOutOfRangeException(nameof(max), max, "Maximum selections must be positive.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        ArgumentOutOfRangeException.ThrowIfNegative(debounceMs);

        var initialRoute = lookup(new ChoiceQuery(ChoiceFormat.TextToken, limit, null))
            ?? throw new InvalidOperationException("Choice lookup route cannot be null.");
        if (!string.Equals(initialRoute.Method, "GET", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Remote choice lookup must use a GET route, got '{initialRoute.Method}'.", nameof(lookup));

        var cursorRoute = lookup(new ChoiceQuery(ChoiceFormat.TextToken, limit, ChoiceFormat.CursorToken));
        var cursorUrl = cursorRoute is not null && cursorRoute.Url.Contains(ChoiceFormat.CursorToken, StringComparison.Ordinal)
            ? cursorRoute.Url
            : null;

        var selectedItems = ChoiceFormat.ValidateChoices(selected);
        var rootKey = key ?? new Key("ui-choice-" + Css.Ident(name));
        return new SearchChoiceManyWidget(
            rootKey.Value,
            ChoiceFormat.SignalAttrSuffix(bind.Name),
            selectedItems,
            name,
            [],
            max,
            label,
            placeholder,
            emptyText,
            required,
            invalid,
            initialRoute.Url,
            "GET",
            cursorUrl,
            debounceMs)
        {
            Key = rootKey,
        };
    }

    private sealed record ChoiceSelectManyWidget(
        string? BindSuffix,
        IReadOnlyList<(string Id, string Label, string? Description, bool Disabled)> Options,
        string Name,
        int? Max,
        string? Label,
        bool Required,
        bool Invalid,
        IReadOnlySet<string>? Selected = null,
        bool Disabled = false) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var wrap = ctx.Element("div", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-choice-select-many")
                .Attr("data-hw", "choice-select-many");
            wrap.Open();

            var inner = ctx.Child(new LayoutContext { BoundedWidth = true, BoundedHeight = false });
            if (!Disabled) inner.Element("input", null, (false, false))
                .Class("ui-form-hidden")
                .Attr("type", "hidden")
                .Attr("name", new FieldPath(Name).PresenceMarkerName)
                .Attr("value", "1")
                .OpenVoid();

            var el = inner.Element("select", null, (true, false))
                .Class("ui-field ui-select ui-choice-select")
                .Attr("data-hw-part", "choice-select-many-select")
                .Attr("multiple")
                .Attr("name", Name);
            if (BindSuffix is not null) el.Attr($"data-bind:{BindSuffix}");
            if (Disabled) el.Attr("disabled");
            if (Max is { } m) el.Attr("data-choice-max", m.ToString(CultureInfo.InvariantCulture));
            if (Label is not null) el.Attr("aria-label", Label);
            if (Required) el.Attr("required");
            if (Invalid) el.Attr("aria-invalid", "true");
            el.Open();

            var optCtx = inner.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
            foreach (var (id, text, description, disabled) in Options)
            {
                var option = optCtx.Element("option", null, (false, false)).Attr("value", id);
                if (disabled) option.Attr("disabled");
                else if (Selected?.Contains(id) == true) option.Attr("selected");
                option.Open();
                RenderChild(Text(text).Class("ui-choice-label"), optCtx);
                if (!string.IsNullOrEmpty(description))
                    RenderChild(Text(" \u00B7 " + description).Class("ui-choice-desc"), optCtx);
                option.Close();
            }
            el.Close();
            wrap.Close();
        }
    }

    private sealed record SearchChoiceManyWidget(
        string RootId,
        string BindSuffix,
        IReadOnlyList<(string Id, string Label, string? Description, bool Disabled)> Selected,
        string Name,
        IReadOnlyList<(string Id, string Label, string? Description, bool Disabled)> Options,
        int? Max,
        string? Label,
        string? Placeholder,
        string EmptyText,
        bool Required,
        bool Invalid,
        string? LookupUrl = null,
        string? LookupMethod = null,
        string? CursorUrl = null,
        int DebounceMs = 150) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var listId = RootId + "-list";
            var inputId = RootId + "-input";
            var selectedIds = new HashSet<string>(Selected.Select(s => s.Id), StringComparer.Ordinal);

            var root = ctx.Element("div", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-combobox ui-combobox-many")
                .Attr("data-hw", "combobox")
                .Attr("data-combobox")
                .Attr("data-combobox-multiple", "true")
                .Attr("data-combobox-name", Name);
            if (Max is { } m) root.Attr("data-combobox-max", m.ToString(CultureInfo.InvariantCulture));
            if (LookupUrl is not null)
            {
                root.Attr("data-combobox-mode", "remote")
                    .Attr("data-combobox-url", LookupUrl)
                    .Attr("data-combobox-method", LookupMethod ?? "GET")
                    .Attr("data-combobox-debounce", DebounceMs.ToString(CultureInfo.InvariantCulture))
                    .Attr("data-combobox-empty-text", EmptyText);
                if (CursorUrl is not null)
                    root.Attr("data-combobox-cursor-url", CursorUrl);
            }
            root.Open();

            var innerCtx = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
            innerCtx.Element("input", null, (false, false))
                .Class("ui-form-hidden")
                .Attr("type", "hidden")
                .Attr("name", new FieldPath(Name).PresenceMarkerName)
                .Attr("value", "1")
                .OpenVoid();

            var valuesBox = innerCtx.Element("div", null, (false, false))
                .Class("ui-form-hidden")
                .Attr("data-combobox-values");
            valuesBox.Open();
            foreach (var (id, _, _, _) in Selected)
            {
                innerCtx.Element("input", null, (false, false))
                    .Class("ui-form-hidden")
                    .Attr("type", "hidden")
                    .Attr("name", Name)
                    .Attr("value", id)
                    .OpenVoid();
            }
            valuesBox.Close();

            var chipsBox = innerCtx.Element("div", null, (true, false))
                .Class("ui-combobox-chips")
                .Attr("data-hw-part", "combobox-chips")
                .Attr("data-combobox-chips");
            chipsBox.Open();
            var chipCtx = innerCtx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false });
            foreach (var (id, text, description, _) in Selected)
            {
                var chip = chipCtx.Element("span", null, (false, false))
                    .Class("ui-combobox-chip")
                    .Attr("data-hw-part", "combobox-chip")
                    .Attr("data-combobox-chip")
                    .Attr("data-choice-value", id)
                    .Attr("data-choice-label", text);
                chip.Open();
                RenderChild(Text(text).Class("ui-combobox-chip-label"), chipCtx);
                var removeName = string.IsNullOrEmpty(description) ? text : $"{text} ({description})";
                var remove = chipCtx.Element("button", null, (false, false))
                    .Class("ui-combobox-chip-remove")
                    .Attr("type", "button")
                    .Attr("data-hw-part", "combobox-chip-remove")
                    .Attr("data-combobox-chip-remove")
                    .Attr("aria-label", $"Remove {removeName}");
                remove.Open();
                RenderChild(Text("\u00D7"), chipCtx);
                remove.Close();
                chip.Close();
            }
            chipsBox.Close();

            var control = innerCtx.Element("div", null, (true, false)).Class("ui-combobox-control");
            control.Open();
            var inputCtx = innerCtx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = true, BoundedHeight = false });
            var input = inputCtx.Element("input", inputId, (true, false))
                .Class("ui-field ui-combobox-input")
                .Attr("data-hw-part", "combobox-input")
                .Attr("data-combobox-input")
                .Attr("type", "text")
                .Attr("role", "combobox")
                .Attr("aria-autocomplete", "list")
                .Attr("aria-expanded", "false")
                .Attr("aria-controls", listId)
                .Attr("autocomplete", "off");
            if (Placeholder is not null) input.Attr("placeholder", Placeholder);
            if (Label is not null) input.Attr("aria-label", Label);
            if (Required) input.Attr("required");
            if (Invalid) input.Attr("aria-invalid", "true");
            input.OpenVoid();

            var toggle = inputCtx.Element("button", null, (false, false))
                .Class("ui-combobox-toggle")
                .Attr("type", "button")
                .Attr("tabindex", "-1")
                .Attr("aria-label", "Show options")
                .Attr("data-combobox-toggle");
            toggle.Open();
            RenderChild(Icon(IconName.ChevronDown, 14), inputCtx);
            toggle.Close();
            control.Close();

            var status = innerCtx.Element("div", null, (false, false))
                .Class("ui-combobox-status")
                .Attr("aria-live", "polite")
                .Attr("data-combobox-status");
            status.Open();
            status.Close();

            var list = innerCtx.Element("div", listId, (true, false))
                .Class("ui-combobox-list")
                .Attr("data-hw-part", "combobox-list")
                .Attr("data-combobox-list")
                .Attr("role", "listbox")
                .Attr("aria-multiselectable", "true")
                .Attr("aria-label", Label ?? Name)
                .Attr("hidden");
            list.Open();
            var optContentCtx = innerCtx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false });
            foreach (var (id, text, description, disabled) in Options)
            {
                ChoiceFormat.RenderOption(innerCtx, optContentCtx, RenderChild, RootId, id, text, description, disabled, selectedIds.Contains(id));
            }
            var empty = innerCtx.Element("div", null, (false, false))
                .Class("ui-combobox-empty")
                .Attr("data-combobox-empty")
                .Attr("hidden");
            empty.Open();
            RenderChild(Text(EmptyText), innerCtx);
            empty.Close();
            list.Close();

            root.Close();
        }
    }
}
