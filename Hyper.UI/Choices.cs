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

    private sealed record ChoiceSelectWidget(
        string BindSuffix,
        IReadOnlyList<(string Id, string Label, string? Description, bool Disabled)> Options,
        string Name,
        string? Label,
        bool Required,
        bool Invalid) : Widget
    {
        protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected override void RenderCore(RenderContext ctx)
        {
            var el = ctx.Element("select", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-field ui-select ui-choice-select")
                .Attr("data-hw", "choice-select")
                .Attr("name", Name)
                .Attr($"data-bind:{BindSuffix}");
            if (Label is not null) el.Attr("aria-label", Label);
            if (Required) el.Attr("required");
            if (Invalid) el.Attr("aria-invalid", "true");
            el.Open();

            var optCtx = ctx.Child(new LayoutContext { BoundedWidth = false, BoundedHeight = false });
            foreach (var (id, text, description, disabled) in Options)
            {
                var option = optCtx.Element("option", null, (false, false)).Attr("value", id);
                if (disabled) option.Attr("disabled");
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
        bool Invalid) : Widget
    {
        protected override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected override void RenderCore(RenderContext ctx)
        {
            var listId = RootId + "-list";
            var inputId = RootId + "-input";
            var root = ctx.Element("div", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class("ui-combobox")
                .Attr("data-hw", "combobox")
                .Attr("data-combobox")
                .Attr("data-selected-value", SelectedId)
                .Attr("data-selected-label", SelectedLabel);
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
                var search = string.IsNullOrEmpty(description) ? text : $"{text} {description}";
                var opt = innerCtx.Element("div", ChoiceFormat.SafeOptionId(RootId, id), (true, false))
                    .Class("ui-combobox-option")
                    .Attr("data-hw-part", "combobox-option")
                    .Attr("role", "option")
                    .Attr("data-choice-value", id)
                    .Attr("data-choice-label", text)
                    .Attr("data-choice-search", search)
                    .Attr("aria-selected", isSelected ? "true" : "false");
                if (disabled) opt.Attr("aria-disabled", "true");
                opt.Open();
                RenderChild(Text(text).Class("ui-combobox-option-label"), optContentCtx);
                if (!string.IsNullOrEmpty(description))
                    RenderChild(Text(description).Class("ui-combobox-option-desc"), optContentCtx);
                opt.Close();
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
