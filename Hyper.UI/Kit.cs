using Hyper.UI.Nodes;
using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>How much a button stands out, from Primary (the main action) to Ghost (the least).</summary>
public enum ButtonVariant { Primary, Accent, Outline, Ghost, Danger }

/// <summary>Where <see cref="Kit.Sheet"/> opens on a wide viewport. On a phone, every sheet comes up from the bottom.</summary>
public enum SheetPlacement
{
    /// <summary>In the middle of the window.</summary>
    Center,

    /// <summary>At the inline end of the window, over its full height.</summary>
    End,
}

/// <summary>The meaning of a status dot or a hint.</summary>
public enum Status { Neutral, Success, Warning, Danger }

/// <summary>The size of controls and the padding of cards in a part of the page.</summary>
public enum Density { Compact, Default, Comfortable }

/// <summary>Places hero content beside or over its media.</summary>
public enum SiteHeroLayout { Split, Overlay }

/// <summary>One step in <see cref="Kit.Breadcrumbs"/>: a label and, for a page that can be visited, its destination.</summary>
public sealed record Crumb(string Label, string? Href = null)
{
    /// <summary>A step that links to a typed route.</summary>
    public static Crumb To(string label, IRoute route) => new(label, route.Url);
}

/// <summary>One tab of <see cref="Kit.Tabs"/>. <paramref name="Value"/> identifies the tab in the signal and in element ids, so keep it short and unique.</summary>
public sealed record TabPanel(string Value, string Label, Widget Content);

/// <summary>One link of <see cref="Kit.RouteTabs"/>. <paramref name="Active"/> marks the tab for the current page.</summary>
public sealed record RouteTab(string Label, string Href, bool Active)
{
    /// <summary>A tab that links to a typed route.</summary>
    public static RouteTab To(string label, IRoute route, bool active) => new(label, route.Url, active);
}

/// <summary>A labelled document link in a site header.</summary>
public sealed record SiteLink(string Label, IRoute Route);

/// <summary>
/// Factory methods for the kit's widgets. With <c>using static Hyper.UI.Kit;</c> beside <c>using static Hyper.Widgets;</c>,
/// they read like built-in widgets. Each one is built from Hyper's unstyled primitives and a class from the kit's
/// stylesheet, so a template compiles it like any other widget.
/// </summary>
public static partial class Kit
{
    // Text

    /// <summary>A page or section heading in the kit's heading font. Level 1 uses the headline role, and the others the title role.</summary>
    public static Widget Headline(string text, HeadingLevel level = HeadingLevel.H1, Key? key = null) =>
        Heading(level, text, style: level == HeadingLevel.H1 ? TextStyle.Headline : TextStyle.Title, key: key).Class("ui-heading").Attr("data-hw", "heading");

    /// <summary>A micro-label: monospace capitals in Drafting, set by the <see cref="Tokens.LabelStyle"/> token.</summary>
    public static Widget Label(string text, Key? key = null) => Text(text, key: key).Class("ui-label").Attr("data-hw", "label");

    /// <summary>Numbers and codes in the monospace font, with digits of equal width.</summary>
    public static Widget Mono(string text, TextStyle? style = null, Key? key = null) => Text(text, style: style, key: key).Class("ui-mono");

    /// <summary>Numbers in the body font with digits of equal width, so columns and counters stay aligned without a monospace font.</summary>
    public static Widget Tabular(string text, TextStyle? style = null, Key? key = null) => Text(text, style: style, key: key).Class("ui-tabular");

    /// <summary>A hairline rule across the parent.</summary>
    public static Widget Rule() => SizedBox().Class("ui-rule");

    // Buttons

    /// <summary>A button with a text label. Pass <paramref name="onPressed"/> to run an action, or <paramref name="command"/> to open or close a popover or dialog.</summary>
    public static Widget Button(string label, Expr? onPressed = null, ButtonVariant variant = ButtonVariant.Primary,
        Command? command = null, Key? key = null) =>
        Button(Text(label), onPressed, variant, command, key);

    /// <summary>A button that runs a translated lambda.</summary>
    public static Widget Button(string label, [ClientLambda] Action onPressed, ButtonVariant variant = ButtonVariant.Primary,
        Command? command = null, Key? key = null) =>
        throw ClientCode.NotTranslated();

    /// <summary>A button with any widget as its label.</summary>
    public static Widget Button(Widget label, Expr? onPressed = null, ButtonVariant variant = ButtonVariant.Primary,
        Command? command = null, Key? key = null) =>
        RawButton(label, onPressed, command, key).Class(ButtonClass(variant)).Attr("data-hw", "button").Attr("data-hw-variant", VariantName(variant));

    /// <summary>A button that submits the <see cref="Form"/> around it, after the browser has checked the form's fields. Optional <paramref name="name"/> and <paramref name="value"/> are sent as the clicked submitter's successful form value.</summary>
    public static Widget SubmitButton(string label, ButtonVariant variant = ButtonVariant.Primary, Key? key = null,
        string? name = null, string? value = null) =>
        RawButton(Text(label), key: key, submit: true, name: name, value: value).Class(ButtonClass(variant)).Attr("data-hw", "button").Attr("data-hw-variant", VariantName(variant));

    private static string VariantName(ButtonVariant variant) => variant switch
    {
        ButtonVariant.Accent => "accent",
        ButtonVariant.Outline => "outline",
        ButtonVariant.Ghost => "ghost",
        ButtonVariant.Danger => "danger",
        _ => "primary",
    };

    private static string ButtonClass(ButtonVariant variant) => variant switch
    {
        ButtonVariant.Accent => "ui-btn ui-accent",
        ButtonVariant.Outline => "ui-btn ui-outline",
        ButtonVariant.Ghost => "ui-btn ui-ghost",
        ButtonVariant.Danger => "ui-btn ui-danger",
        _ => "ui-btn",
    };

    /// <summary>
    /// A button that cycles the page between the system mode, light and dark. It works in the browser alone:
    /// it changes an attribute on the html element and stores the choice in a cookie for the next page load.
    /// The label comes from CSS, so the HTML is the same for every user and every mode. With <paramref name="iconOnly"/> it
    /// is a square button that shows a screen, a sun or a moon, and the label is only for assistive technology.
    /// </summary>
    public static Widget ThemeToggle(ButtonVariant variant = ButtonVariant.Ghost, Key? key = null, bool iconOnly = false)
    {
        var button = Button(
            Row(mainAxisSize: MainAxisSize.Min, children: [
                ThemeMode("system", "Theme: System", iconOnly ? IconName.Monitor : null),
                ThemeMode("light", "Theme: Light", iconOnly ? IconName.Sun : null),
                ThemeMode("dark", "Theme: Dark", iconOnly ? IconName.Moon : null),
            ]),
            onPressed: Js("hyperTheme.cycle()"),
            variant: variant,
            key: key)
        .Attr("title", "Switch between the system, light and dark themes");
        return iconOnly ? button.Class("ui-icon-btn") : button;
    }

    private static Widget ThemeMode(string mode, string label, IconName? icon)
    {
        var shown = "hw-mode hw-mode-" + mode;
        return icon is not { } name ? Text(label).Class(shown)
            : Row(mainAxisSize: MainAxisSize.Min, children: [Icon(name), Text(label).Class("ui-visually-hidden")]).Class(shown);
    }

    // Icons

    /// <summary>
    /// A small drawing, either from the kit's icon set (an <see cref="IconName"/>) or your own (<see cref="SvgIcon.Parse"/>), painted in the current text colour. Pass <paramref name="label"/> when the icon
    /// carries meaning alone, and the icon gets <c>role="img"</c>. Without a label it is hidden from assistive technology,
    /// so put the meaning in the text beside it. <paramref name="size"/> is in CSS pixels.
    /// </summary>
    public static Widget Icon(SvgIcon icon, double size = 16, string? label = null, Key? key = null)
    {
        var drawing = Svg(size, size, icon.Shapes, icon.ViewBox, key).Class("ui-icon");
        return label is null
            ? drawing.Attr("aria-hidden", "true")
            : drawing.Attr("role", "img").Attr("aria-label", label);
    }

    /// <summary>A square button that shows only an icon. <paramref name="label"/> names it for assistive technology and for the hover title.</summary>
    public static Widget IconButton(SvgIcon icon, string label, Expr? onPressed = null, ButtonVariant variant = ButtonVariant.Ghost,
        Command? command = null, Key? key = null) =>
        Button(Icon(icon), onPressed, variant, command, key).Class("ui-icon-btn").Attr("aria-label", label).Attr("title", label);

    /// <summary>A button that shows its label on wide screens and its labelled icon on narrow screens.</summary>
    public static Widget AdaptiveButton(SvgIcon icon, string label, Expr? onPressed = null,
        ButtonVariant variant = ButtonVariant.Outline, Command? command = null, SvgIcon? alternate = null)
    {
        return Button(Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
            Icon(icon, 18).Class("ui-adaptive-icon-primary"),
            alternate is { } alt ? Icon(alt, 18).Class("ui-adaptive-icon-alternate") : null,
            Text(label).Class("ui-adaptive-label").Attr("data-action-label"),
        ]),
            onPressed, variant, command).Class(alternate is null ? "ui-adaptive-btn" : "ui-adaptive-btn ui-adaptive-has-alt")
            .Attr("aria-label", label).Attr("title", label);
    }

    // Fields

    /// <summary>A text input bound to a signal. Like Flutter's TextField, it takes all of the available width.</summary>
    public static Widget TextField(Signal<string> bind, string? placeholder = null, Expr? onSubmit = null,
        InputType type = default, string? name = null, string? autocomplete = null, bool invalid = false, Key? key = null,
        bool disabled = false, bool readOnly = false, bool required = false, string? pattern = null,
        string? min = null, string? max = null, string? step = null)
    {
        var input = RawInput(bind, type, placeholder, name, autocomplete, onSubmit, key, disabled, readOnly, required, min, max, step, pattern)
            .Class("ui-field").Attr("data-hw", "field");
        return invalid ? input.Attr("aria-invalid", "true") : input;
    }

    /// <summary>
    /// A text input with no signal. Its form sends the value by <paramref name="name"/>, through <c>Submit(route)</c> or a
    /// native post. Use it for a password, a one-time code or any text that must stay out of signals.
    /// A password input renders no <paramref name="value"/>.
    /// </summary>
    public static Widget TextField(string name, InputType type = default, string? value = null, string? placeholder = null,
        string? autocomplete = null, bool invalid = false, Key? key = null, bool disabled = false, bool readOnly = false,
        bool required = false, string? pattern = null, string? min = null, string? max = null, string? step = null)
    {
        var input = RawInput(name, type, value, placeholder, autocomplete, key, disabled, readOnly, required, min, max, step, pattern)
            .Class("ui-field").Attr("data-hw", "field");
        return invalid ? input.Attr("aria-invalid", "true") : input;
    }

    /// <summary>
    /// A number, date or time input. The signal's type picks the input: <c>int</c>, <c>long</c>, <c>float</c>, <c>double</c>
    /// and <c>decimal</c> give a number, <c>DateOnly</c> a date, <c>TimeOnly</c> a time and <c>DateTime</c> a date with a time.
    /// See <see cref="Widgets.RawValueInput{T}"/> for the rules about initial values.
    /// </summary>
    public static Widget InputField<T>(Signal<T> bind, string? name = null, Expr? onSubmit = null, bool disabled = false,
        bool readOnly = false, bool required = false, string? min = null, string? max = null, string? step = null,
        bool invalid = false, Key? key = null)
    {
        var input = RawValueInput(bind, name, onSubmit, key, disabled, readOnly, required, min, max, step).Class("ui-field").Attr("data-hw", "field");
        return invalid ? input.Attr("aria-invalid", "true") : input;
    }

    /// <summary>A named number, date or time field with an optional invariant initial value.</summary>
    public static Widget InputField<T>(string name, T? value = null, bool disabled = false,
        bool readOnly = false, bool required = false, string? min = null, string? max = null, string? step = null,
        bool invalid = false, Key? key = null) where T : struct, IFormattable
    {
        var type = ValueInputType<T>(nameof(value));
        var format = value switch
        {
            DateOnly _ => "yyyy-MM-dd",
            TimeOnly _ => "HH:mm:ss.FFFFFFF",
            DateTime _ => "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
            _ => null,
        };
        return TextField(name, type, value?.ToString(format, System.Globalization.CultureInfo.InvariantCulture),
            invalid: invalid, key: key, disabled: disabled, readOnly: readOnly, required: required,
            min: min, max: max, step: step);
    }

    /// <summary>A named native date input with optional initial value and typed ISO limits.</summary>
    public static Widget DateField(string name, DateOnly? value = null, DateOnly? min = null, DateOnly? max = null,
        int? stepDays = null, bool disabled = false, bool readOnly = false, bool required = false,
        bool invalid = false, string? lang = null, Key? key = null)
    {
        var (minText, maxText, stepText) = DateAttributes(min, max, stepDays);
        return StyleDate(InputField(name, value, disabled, readOnly, required, minText, maxText, stepText, invalid, key), lang);
    }

    /// <summary>
    /// A native date input bound to a <see cref="DateOnly"/> signal with typed ISO date limits.
    /// The browser formats and edits the date in the user's locale while always submitting an
    /// invariant <c>yyyy-MM-dd</c> value without time-zone conversion.
    /// </summary>
    public static Widget DateField(
        Signal<DateOnly> bind,
        DateOnly? min = null,
        DateOnly? max = null,
        int? stepDays = null,
        string? name = null,
        Expr? onSubmit = null,
        bool disabled = false,
        bool readOnly = false,
        bool required = false,
        bool invalid = false,
        string? lang = null,
        Key? key = null)
    {
        var (minText, maxText, stepText) = DateAttributes(min, max, stepDays);
        return StyleDate(InputField(bind, name, onSubmit, disabled, readOnly, required, minText, maxText, stepText, invalid, key), lang);
    }

    private static Widget StyleDate(Widget input, string? lang)
    {
        input = input.Class("ui-date");
        return string.IsNullOrWhiteSpace(lang) ? input : input.Attr("lang", lang);
    }

    private static (string? Min, string? Max, string? Step) DateAttributes(DateOnly? min, DateOnly? max, int? stepDays)
    {
        if (min > max)
            throw new ArgumentException("Minimum date cannot be after maximum date.", nameof(min));
        if (stepDays is <= 0)
            throw new ArgumentOutOfRangeException(nameof(stepDays), "Step days must be positive.");

        return (min is { } lo ? DateConstraints.FormatIso(lo) : null,
            max is { } hi ? DateConstraints.FormatIso(hi) : null,
            stepDays?.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Two named native date fields with independent optional initial values.</summary>
    public static Widget DateRange(Key key, string legend, string startName, string endName,
        DateOnly? start = null, DateOnly? end = null, string startLabel = "Start date", string endLabel = "End date",
        DateOnly? min = null, DateOnly? max = null, int? stepDays = null, bool allowOpenStart = true,
        bool allowOpenEnd = true, string? hint = null, string? error = null, bool disabled = false,
        bool readOnly = false, string? lang = null)
    {
        var (minText, maxText, stepText) = DateAttributes(min, max, stepDays);
        Widget Input(string name, DateOnly? value, string id, bool required) =>
            InputField(name, value, disabled, readOnly, required, minText, maxText, stepText, error is not null, id);

        return DateRangeFields(key, legend, startLabel, endLabel, hint, error, lang,
            Input(startName, start, key.Value + "-start", !allowOpenStart),
            Input(endName, end, key.Value + "-end", !allowOpenEnd));
    }

    /// <summary>
    /// A paired start and end native date range bound to ISO <c>yyyy-MM-dd</c> string signals so either bound may stay empty.
    /// Validation errors are announced through a shared alert element and associated with both controls via
    /// <c>aria-describedby</c> and <c>aria-invalid="true"</c>.
    /// </summary>
    public static Widget DateRange(
        Key key,
        string legend,
        Signal<string> start,
        Signal<string> end,
        string startLabel = "Start date",
        string endLabel = "End date",
        DateOnly? min = null,
        DateOnly? max = null,
        int? stepDays = null,
        bool allowOpenStart = true,
        bool allowOpenEnd = true,
        string? hint = null,
        string? error = null,
        bool disabled = false,
        bool readOnly = false,
        string? lang = null)
    {
        var (minText, maxText, stepText) = DateAttributes(min, max, stepDays);
        Widget Input(Signal<string> signal, string id, bool required) =>
            TextField(signal, type: InputType.Date, name: id, invalid: error is not null, key: id,
                disabled: disabled, readOnly: readOnly, required: required, min: minText, max: maxText, step: stepText);

        return DateRangeFields(key, legend, startLabel, endLabel, hint, error, lang,
            Input(start, key.Value + "-start", !allowOpenStart),
            Input(end, key.Value + "-end", !allowOpenEnd));
    }

    private static Widget DateRangeFields(Key key, string legend, string startLabel, string endLabel,
        string? hint, string? error, string? lang, Widget start, Widget end)
    {
        var startId = key.Value + "-start";
        var endId = key.Value + "-end";
        var legendId = key.Value + "-legend";
        var description = error ?? hint;
        var descriptionId = description is null ? null : key.Value + "-description";
        var hasError = error is not null;

        Widget Describe(Widget field)
        {
            var date = StyleDate(field, lang);
            return descriptionId is null ? date : date.Attr("aria-describedby", descriptionId);
        }

        var startCol = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            new FieldLabel(startLabel, startId),
            Describe(start),
        ]).Class("ui-date-range-field");

        var endCol = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, children: [
            new FieldLabel(endLabel, endId),
            Describe(end),
        ]).Class("ui-date-range-field");

        Widget? descriptionWidget = null;
        if (description is not null)
        {
            var desc = Text(description, key: descriptionId)
                .Class(hasError ? "ui-hint ui-error" : "ui-hint")
                .Part("date-range-description");
            descriptionWidget = hasError ? desc.Attr("role", "alert") : desc;
        }

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, key: key, children: [
            Text(legend, key: legendId).Class("ui-label").Part("date-range-legend"),
            Row(spacing: Space.Sm, children: [Expanded(startCol), Expanded(endCol)])
                .Class("ui-date-range-fields")
                .Part("date-range-fields"),
            descriptionWidget,
        ])
        .Class("ui-date-range")
        .Attr("role", "group")
        .Attr("aria-labelledby", legendId)
        .Attr("data-hw", "date-range");
    }

    /// <summary>
    /// A file input with no signal. Put it in a <see cref="PostForm"/> with <c>multipart: true</c>, and an endpoint reads the
    /// chosen files from <c>form.Files</c> under <paramref name="name"/>. <paramref name="accept"/> takes the browser's list,
    /// such as <c>"image/*,.pdf"</c>.
    /// </summary>
    public static Widget FileField(string name, string? accept = null, bool multiple = false,
        bool disabled = false, bool required = false, bool invalid = false, Key? key = null)
    {
        var input = RawFileInput(name, accept, multiple, disabled, required, key).Class("ui-field ui-file").Attr("data-hw", "field");
        return invalid ? input.Attr("aria-invalid", "true") : input;
    }

    /// <summary>
    /// A form whose fields the browser validates before it runs <paramref name="onSubmit"/>. Put a <see cref="SubmitButton"/>
    /// inside it. Enter in a field submits it too. Show the server's verdict with <see cref="Field"/>'s <c>error</c>, and
    /// send the form's own state back as a patch, as every other action does.
    /// </summary>
    public static Widget Form(IReadOnlyList<Widget?> children, Expr onSubmit, Space spacing = default, Key? key = null) =>
        RawForm(children, onSubmit, spacing: spacing.IsZero ? Space.Md : spacing, key: key);

    /// <summary>A multi-line text input bound to a signal. It takes all of the available width.</summary>
    public static Widget TextArea(Signal<string> bind, int rows = 3, string? placeholder = null, string? name = null,
        int? maxLength = null, bool disabled = false, bool readOnly = false, bool required = false, bool invalid = false, Key? key = null)
    {
        var area = RawTextArea(bind, rows, placeholder, name, maxLength, disabled, readOnly, required, key).Class("ui-field ui-area").Attr("data-hw", "field");
        return invalid ? area.Attr("aria-invalid", "true") : area;
    }

    /// <summary>A multi-line text input with no signal. Its form sends the text by <paramref name="name"/>.</summary>
    public static Widget TextArea(string name, string? value = null, int rows = 3, string? placeholder = null,
        int? maxLength = null, bool disabled = false, bool readOnly = false, bool required = false, bool invalid = false, Key? key = null)
    {
        var area = RawTextArea(name, value, rows, placeholder, maxLength, disabled, readOnly, required, key).Class("ui-field ui-area").Attr("data-hw", "field");
        return invalid ? area.Attr("aria-invalid", "true") : area;
    }

    /// <summary>A native select bound to a signal that holds the value of the chosen option.</summary>
    public static Widget Select(Signal<string> bind, IReadOnlyList<ChoiceOption> options, string? name = null,
        bool disabled = false, bool required = false, bool invalid = false, Key? key = null)
    {
        var select = RawSelect(bind, options, name, disabled, required, key).Class("ui-field ui-select").Attr("data-hw", "field");
        return invalid ? select.Attr("aria-invalid", "true") : select;
    }

    /// <summary>A native select with no signal. Its form sends the value of the chosen option by <paramref name="name"/>.</summary>
    public static Widget Select(string name, IReadOnlyList<ChoiceOption> options, string? selected = null,
        bool disabled = false, bool required = false, bool invalid = false, Key? key = null)
    {
        var select = RawSelect(name, options, selected, disabled, required, key).Class("ui-field ui-select").Attr("data-hw", "field");
        return invalid ? select.Attr("aria-invalid", "true") : select;
    }

    /// <summary>A column of radio buttons that share one name and no signal. Its form sends the value of the chosen radio by <paramref name="name"/>.</summary>
    public static Widget RadioGroup(string name, IReadOnlyList<ChoiceOption> options, string? selected = null,
        string? label = null, bool disabled = false, Key? key = null, bool invalid = false)
    {
        var group = RawRadioGroup(name, options, selected, label, disabled, key).Class("ui-radios").Attr("data-hw", "radio-group");
        return invalid ? group.Attr("aria-invalid", "true") : group;
    }

    /// <summary>A checkbox with no signal. Its form sends <paramref name="value"/> under <paramref name="name"/> when the box is checked.</summary>
    public static Widget Checkbox(string name, string label, bool isChecked = false, string value = "true", Key? key = null, bool invalid = false)
    {
        var check = RawCheckbox(name, Text(label), isChecked, value, key).Class("ui-check").Attr("data-hw", "checkbox");
        return invalid ? check.Attr("aria-invalid", "true") : check;
    }

    /// <summary>A switch with no signal. It sends <paramref name="value"/> under <paramref name="name"/> when it is on.</summary>
    public static Widget Switch(string name, string label, bool isChecked = false, string value = "true", Key? key = null, bool invalid = false)
    {
        var toggle = RawCheckbox(name, Text(label), isChecked, value, key).Class("ui-switch").Attr("data-hw", "switch");
        return invalid ? toggle.Attr("aria-invalid", "true") : toggle;
    }

    /// <summary>A column of radio buttons that share one signal. Pass a label for the group, so that screen readers name it.</summary>
    public static Widget RadioGroup(Signal<string> bind, IReadOnlyList<ChoiceOption> options, string name,
        string? label = null, bool disabled = false, Key? key = null, bool invalid = false)
    {
        var group = RawRadioGroup(bind, options, name, label, disabled, key).Class("ui-radios").Attr("data-hw", "radio-group");
        return invalid ? group.Attr("aria-invalid", "true") : group;
    }

    /// <summary>A checkbox bound to a boolean signal, with a text label.</summary>
    public static Widget Checkbox(Signal<bool> bind, string label, Key? key = null, bool invalid = false)
    {
        var check = RawCheckbox(bind, Text(label), key).Class("ui-check").Attr("data-hw", "checkbox");
        return invalid ? check.Attr("aria-invalid", "true") : check;
    }

    /// <summary>A labelled native checkbox styled as a switch.</summary>
    public static Widget Switch(Signal<bool> bind, string label, Key? key = null, bool invalid = false)
    {
        var toggle = RawCheckbox(bind, Text(label), key).Class("ui-switch").Attr("data-hw", "switch");
        return invalid ? toggle.Attr("aria-invalid", "true") : toggle;
    }

    /// <summary>
    /// A labelled control with an optional hint or error below it. It stretches the control across its width.
    /// The label points at the control's key or an explicitly supplied id. Otherwise the id comes from the field's
    /// key or label. Pass a key when one page has two fields with the same label.
    /// </summary>
    public static Widget Field(string label, Widget control, string? hint = null, string? error = null, Key? key = null, string? controlId = null)
    {
        var existingId = control.ElementId?.Value ?? controlId;
        controlId = existingId ?? (key is null ? "ui-field-" + Css.Ident(label) : key + "-control");
        var description = error ?? hint;
        var descriptionId = description is null ? null : controlId + "-description";
        if (existingId is null) control = control.Attr("id", controlId);
        if (descriptionId is not null) control = control.Attr("aria-describedby", descriptionId);
        if (error is not null) control = control.Attr("aria-invalid", "true");

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, key: key, children: [
            new FieldLabel(label, controlId),
            control,
            description is not null ? Text(description, key: descriptionId).Class(error is not null ? "ui-hint ui-error" : "ui-hint") : null,
        ]);
    }

    private sealed record FieldLabel(string Value, string For) : Widget
    {
        protected internal override void RenderCore(RenderContext ctx)
        {
            var label = ctx.Element("label", Key, ctx.Layout.Fill((false, false))).Class("ui-label").Attr("for", For).Attr("data-hw", "label");
            label.Open();
            RenderChild(Text(Value), ctx.Child(ctx.Layout.SingleChild((false, false))));
            label.Close();
        }
    }

    // Surfaces

    /// <summary>A surface styled by the host’s Card recipe.</summary>
    public static Widget Card(Widget child, Key? key = null) =>
        Container(child: child, key: key).Class("ui-card").Attr("data-hw", "card");

    /// <summary>A card with a title, an optional trailing widget and a rule under the header.</summary>
    public static Widget Panel(string title, Widget child, Widget? trailing = null, Key? key = null) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Row(children: [Expanded(Text(title, style: TextStyle.Title).Class("ui-panel-title").Part("panel-title")), trailing]).Class("ui-panel-head"),
            child,
        ]), key);

    /// <summary>A coloured dot with a text, such as "Synced". The text carries the meaning, so the dot is never the only cue.</summary>
    public static Widget StatusDot(Status status, string text, Key? key = null) =>
        Row(mainAxisSize: MainAxisSize.Min, key: key, children: [
            SizedBox().Class("ui-dot"),
            Text(text),
        ]).Class("ui-status " + status switch
        {
            Status.Success => "ui-success",
            Status.Warning => "ui-warning",
            Status.Danger => "ui-danger",
            _ => "ui-neutral",
        }).Attr("data-hw", "status");

    /// <summary>
    /// Renders a native <c>&lt;progress&gt;</c> indicator for determinate or indeterminate work.
    /// Omit <paramref name="value"/> (or pass <see langword="null"/>) for an indeterminate indicator.
    /// Always provide an accessible <paramref name="label"/> describing the operation.
    /// </summary>
    public static Widget Progress(string label, double? value = null, double max = 100, Key? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (!double.IsFinite(max) || max <= 0)
            throw new ArgumentOutOfRangeException(nameof(max), max, "Maximum must be a finite positive number.");
        double? clamped = null;
        if (value is { } v)
        {
            if (!double.IsFinite(v))
                throw new ArgumentOutOfRangeException(nameof(value), v, "Progress value must be finite.");
            clamped = Math.Clamp(v, 0, max);
        }
        return new ProgressWidget(label, clamped, max) { Key = key };
    }

    private sealed record ProgressWidget(string Label, double? Value, double Max) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var el = ctx.Element("progress", Key, ctx.Layout.Fill(Expands(ctx)))
                .Class(Value is null ? "ui-progress ui-progress-indeterminate" : "ui-progress")
                .Attr("data-hw", "progress")
                .Attr("aria-label", Label);
            if (Value is { } v)
            {
                el.Attr("value", v.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .Attr("max", Max.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            el.Open();
            el.Close();
        }
    }

    /// <summary>Sets the height of controls and the padding of cards for a part of the page.</summary>
    public static Widget WithDensity(Density density, Widget child) => density switch
    {
        Density.Compact => child.Class("ui-compact"),
        Density.Comfortable => child.Class("ui-comfortable"),
        _ => child,
    };

    // Navigation

    /// <summary>A navigation link. The current page gets <c>aria-current</c> and the accent rule.</summary>
    public static Widget NavItem(string label, string href, bool active, Key? key = null, SvgIcon? icon = null,
        LinkNavigation navigation = LinkNavigation.Document)
    {
        Widget content = icon is { } drawing
            ? Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 8, children: [Icon(drawing), Text(label)])
            : Text(label);
        var link = Link(href, content, key, navigation).Class("ui-nav-item").Attr("data-hw", "nav-item");
        return active ? link.Attr("aria-current", "page") : link;
    }

    /// <summary>A navigation link to a typed route. The current page gets <c>aria-current</c> and the accent rule.</summary>
    public static Widget NavItem(string label, IRoute route, bool active, Key? key = null, SvgIcon? icon = null,
        LinkNavigation navigation = LinkNavigation.Document) =>
        NavItem(label, route.Url, active, key, icon, navigation);

    /// <summary>
    /// The path to the current page, as a labelled navigation landmark that holds an ordered list. Pass the steps from the
    /// root to the current page. The last step is the current page: it is plain text with <c>aria-current="page"</c>, even
    /// if it has an <see cref="Crumb.Href"/>. An earlier step without an href is plain text too. Long labels end in an
    /// ellipsis, and the full text stays in the title. In a container narrower than 30 rem only the last two steps remain,
    /// and the browser hides the rest from assistive technology as well, so keep the parent step meaningful.
    /// The separator follows the text direction. <paramref name="label"/> names the landmark.
    /// </summary>
    public static Widget Breadcrumbs(IReadOnlyList<Crumb> items, string label = "Breadcrumb", Key? key = null) =>
        Container(tag: SemanticTag.Nav, key: key, child:
            Row(tag: SemanticTag.OrderedList, spacing: 0, children: [
                .. items.Select((item, index) =>
                {
                    var last = index == items.Count - 1;
                    var text = Text(item.Label);
                    Widget content = last
                        ? text.Class("ui-crumb ui-crumb-current").Attr("aria-current", "page").Attr("title", item.Label)
                        : item.Href is { } href
                            ? Link(href, text).Class("ui-crumb").Attr("title", item.Label)
                            : text.Class("ui-crumb").Attr("title", item.Label);
                    return Container(child: content, tag: SemanticTag.ListItem)
                        .Class(index == items.Count - 2 ? "ui-crumb-item ui-crumb-parent" : last ? "ui-crumb-item" : "ui-crumb-item ui-crumb-far");
                }),
            ]).Class("ui-crumb-list"))
        .Class("ui-crumbs").Attr("aria-label", label).Attr("data-hw", "breadcrumbs");

    /// <summary>
    /// Tabs that switch between panels in the browser. <paramref name="selected"/> holds the <see cref="TabPanel.Value"/> of the
    /// chosen tab and starts as the first tab's value. Give it a name that starts with an underscore to keep it off the wire, or
    /// read it on the server like any other signal. The tab list is a <c>tablist</c> with <c>aria-selected</c> and a roving tab
    /// stop. Arrow keys, Home and End move focus between tabs, and Enter or Space selects the focused tab. Each panel is a
    /// <c>tabpanel</c> that the browser hides with a class, so every panel is in the page. Use <see cref="RouteTabs"/> when each
    /// tab is a page of its own.
    /// </summary>
    public static Widget Tabs(Key key, Signal<string> selected, IReadOnlyList<TabPanel> tabs, string label)
    {
        if (tabs.Count == 0) throw new ArgumentException("Tabs needs at least one tab.", nameof(tabs));
        if (tabs.Select(t => t.Value).Distinct().Count() != tabs.Count) throw new ArgumentException("Tab values must be unique.", nameof(tabs));
        static string Literal(string value) => "\"" + System.Text.Json.JsonEncodedText.Encode(value) + "\"";
        string TabId(TabPanel tab) => key + "-tab-" + Css.Ident(tab.Value);
        string PanelId(TabPanel tab) => key + "-panel-" + Css.Ident(tab.Value);
        var first = tabs[0];
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, key: key, children: [
            Row(spacing: 0, children: [
                .. tabs.Select(tab => RawButton(Text(tab.Label), selected.Set(new Expr(Literal(tab.Value))), key: TabId(tab))
                    .Class("ui-tab")
                    .Attr("role", "tab")
                    .Attr("aria-controls", PanelId(tab))
                    .Attr("aria-selected", tab == first ? "true" : "false")
                    .Attr("tabindex", tab == first ? "0" : "-1")
                    .AttrFrom("aria-selected", new Expr($"${selected.Name} === {Literal(tab.Value)} ? 'true' : 'false'"))
                    .AttrFrom("tabindex", new Expr($"${selected.Name} === {Literal(tab.Value)} ? 0 : -1"))),
            ]).Class("ui-tablist").Attr("role", "tablist").Attr("aria-label", label),
            .. tabs.Select(tab =>
            {
                var panel = Container(child: tab.Content, key: PanelId(tab))
                    .Class("ui-tabpanel")
                    .Attr("role", "tabpanel")
                    .Attr("tabindex", "0")
                    .Attr("aria-labelledby", TabId(tab))
                    .ClassWhen("ui-tab-off", new Expr($"${selected.Name} !== {Literal(tab.Value)}"));
                return tab == first ? panel : panel.Class("ui-tab-off");
            }),
        ]).Signals($"{{{selected.Name}: {Literal(first.Value)}}}", ifMissing: true).Class("ui-tabs").Attr("data-hw", "tabs");
    }

    /// <summary>
    /// Tabs that are ordinary links to pages, so each page has its own URL and deep links work. They are a labelled navigation
    /// landmark and the current page gets <c>aria-current="page"</c>. They are links, not a <c>tablist</c>, so Tab moves between
    /// them and Enter follows one. Render the current page's content below them.
    /// </summary>
    public static Widget RouteTabs(IReadOnlyList<RouteTab> tabs, string label, Key? key = null) =>
        Container(tag: SemanticTag.Nav, key: key, child:
            Row(spacing: 0, children: [
                .. tabs.Select(tab => tab.Active
                    ? Link(tab.Href, Text(tab.Label)).Class("ui-tab").Attr("aria-current", "page")
                    : Link(tab.Href, Text(tab.Label)).Class("ui-tab")),
            ]).Class("ui-tablist"))
        .Class("ui-tabs-nav").Attr("aria-label", label).Attr("data-hw", "route-tabs");

    /// <summary>
    /// The page frame with a title, optional header actions and a navigation drawer. On a container at least 900 px wide the
    /// navigation sits beside the body. On a narrower one it becomes a drawer that the menu button opens, so the
    /// same navigation element serves both and no key appears twice.
    /// </summary>
    public static Widget AppShell(Widget title, Widget navigation, Widget body, Widget? actions = null, Key? key = null) =>
        new AppShell(title, [navigation], body) { Drawer = true, Actions = actions, Key = key ?? "shell" };

    /// <summary>
    /// A frame with an independently composed header, navigation and main content. Its one navigation landmark
    /// becomes a bottom bar below 900 px of shell width. Use short labelled links, such as <see cref="NavItem(string, string, bool, Key?, SvgIcon?, LinkNavigation)"/>.
    /// The frame scrolls with the document when height is unbounded and scrolls its main content when height is bounded.
    /// </summary>
    public static Widget AppShellFrame(Widget header, IReadOnlyList<Widget> navigation, Widget body,
        string navigationLabel = "Main", Key? key = null) =>
        new AppShell(header, navigation, body) { NavigationLabel = navigationLabel, Key = key ?? "shell" };

    // Public sites

    /// <summary>A site header with a brand and document links. On narrow screens a native Menu disclosure contains the links.</summary>
    public static Widget SiteHeader(Widget brand, IReadOnlyList<SiteLink> links, Key? key = null) =>
        new SiteHeader(brand, links) { Key = key };

    /// <summary>A full-width section with centred content and gutters unless <paramref name="fullBleed"/> is true.</summary>
    public static Widget SiteSection(Widget child, bool fullBleed = false, Key? key = null) =>
        new SiteBand("section", "ui-site-section", child, fullBleed) { Key = key };

    /// <summary>A feature that places content beside or over its media, without fixing its height to the viewport.</summary>
    public static Widget SiteHero(Widget content, Widget media, SiteHeroLayout layout = SiteHeroLayout.Split, Key? key = null) =>
        new SiteHero(content, media, layout) { Key = key };

    /// <summary>A responsive grid of widgets. An item can include a linked image, a figure with a caption, or both.</summary>
    public static Widget SiteGallery(IReadOnlyList<Widget> items, Key? key = null) =>
        new SiteGallery(items) { Key = key };

    /// <summary>A full-width site footer with centred content and gutters.</summary>
    public static Widget SiteFooter(Widget child, Key? key = null) =>
        new SiteBand("footer", "ui-site-footer", child, FullBleed: false) { Key = key };

    // Overlays

    // Popovers, menus and dialogs fade in from the size that the theme's motion style gives.
    private static readonly Frame PopoverPose = new(Opacity: 0, Scale: MotionStyles.EntryScale);

    /// <summary>
    /// A button that toggles a popover anchored below it. The browser positions the popover with CSS anchor
    /// positioning and closes it on a click outside or on Escape. <paramref name="openOnHover"/> also opens it while a mouse
    /// points at it, and a click then keeps it open. A tap and the keyboard work the same either way.
    /// </summary>
    public static Widget Popover(Key key, Widget trigger, Widget content, ButtonVariant variant = ButtonVariant.Outline, bool openOnHover = false) =>
        OpenOnHover(openOnHover, Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
            Button(trigger, variant: variant, command: Command.TogglePopover(key))
                .Class("ui-popover-trigger").Var("--ui-anchor", AnchorName(key)),
            Container(key: key, child: content).Popover()
                .Class("ui-popover").Attr("data-hw", "popover").Var("--ui-anchor", AnchorName(key))
                .Enters(PopoverPose).Leaves(PopoverPose),
        ]));

    private static Widget OpenOnHover(bool enabled, Widget overlay) => enabled ? overlay.Attr("data-ui-hover", "") : overlay;

    /// <summary>
    /// A short description that appears beside <paramref name="trigger"/> on hover and keyboard focus. It is a
    /// <c>popover="hint"</c>, so showing it leaves an open menu or popover open. Touch does not show it, so keep the
    /// trigger's own label meaningful. The trigger gets <c>aria-describedby</c>, and a tooltip gives no new actions.
    /// </summary>
    public static Widget Tooltip(Key key, Widget trigger, string text) =>
        Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
            trigger.Class("ui-tip-trigger").Var("--ui-anchor", AnchorName(key))
                .Attr("data-ui-tip", key.Value).Attr("aria-describedby", key.Value),
            Container(key: key, child: Text(text)).Popover(PopoverMode.Hint)
                .Class("ui-tip").Attr("data-hw", "tooltip").Attr("role", "tooltip").Var("--ui-anchor", AnchorName(key)),
        ]);

    /// <summary>
    /// A popover of actions and links. Each item closes the menu, and arrow keys move between items.
    /// <paramref name="openOnHover"/> also opens it while a mouse points at it, as for <see cref="Popover"/>.
    /// </summary>
    public static Widget Menu(Key key, string label, IReadOnlyList<MenuItem> items, ButtonVariant variant = ButtonVariant.Outline, bool openOnHover = false) =>
        OpenOnHover(openOnHover, Column(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, children: [
            Button(label, variant: variant, command: Command.TogglePopover(key), key: key + "-trigger")
                .Attr("aria-haspopup", "menu")
                .Attr("aria-expanded", "false")
                .Class("ui-popover-trigger")
                .Var("--ui-anchor", AnchorName(key)),
            Container(key: key, child:
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    .. items.Select((item, index) =>
                    {
                        var control = (item.Href is not null
                                ? Link(item.Href, Text(item.Label), item.Key, item.Navigation)
                                : RawButton(Text(item.Label), item.OnPressed, Command.HidePopover(key), item.Key))
                            .Class(item.Danger ? "ui-menu-item ui-danger" : "ui-menu-item");
                        return index == 0 ? control.Attr("autofocus") : control;
                    }),
                ])
                .Attr("focusgroup", "menu wrap nomemory")
                .Attr("aria-labelledby", key + "-trigger"))
                .Popover()
                .Class("ui-popover")
                .Attr("data-hw", "menu")
                .Var("--ui-anchor", AnchorName(key))
                .Enters(PopoverPose).Leaves(PopoverPose),
        ]));

    /// <summary>
    /// A modal dialog with a title, a body and optional actions. Open it with <c>Button(..., command: Command.ShowModal(key))</c>.
    /// It closes on Escape, on a click on the backdrop and from its close button.
    /// </summary>
    public static Widget Dialog(Key key, string title, Widget body, IReadOnlyList<Widget?>? actions = null) =>
        BuildDialog(key, title, body, actions, compact: false);

    /// <summary>
    /// A modal dialog that asks before an action that can't be undone. Open it with <c>Command.ShowModal(key)</c> from the
    /// button that starts the action. Cancel, Escape and a click on the backdrop close it without a request, and the browser
    /// returns focus to the button that opened it. The confirm button runs <paramref name="onConfirm"/> once and closes the
    /// dialog. Focus starts on Cancel, so Enter alone never confirms. <paramref name="danger"/> gives the confirm button the
    /// danger variant. The server still checks the request that <paramref name="onConfirm"/> sends.
    /// </summary>
    public static Widget ConfirmDialog(Key key, string title, string message, Expr onConfirm, string confirmLabel = "Confirm",
        string cancelLabel = "Cancel", bool danger = true) =>
        BuildDialog(key, title, Text(message, key: key + "-message"), [
            Button(cancelLabel, variant: ButtonVariant.Outline, command: Command.Close(key), key: key + "-cancel").Attr("autofocus"),
            Button(confirmLabel, onConfirm, danger ? ButtonVariant.Danger : ButtonVariant.Primary, Command.Close(key), key + "-confirm"),
        ], compact: true).Attr("role", "alertdialog").Attr("aria-describedby", key + "-message");

    /// <summary>A compact modal dialog with a scrollable body and actions that remain visible.</summary>
    public static Widget CompactDialog(Key key, string title, Widget body, IReadOnlyList<Widget?>? actions = null) =>
        BuildDialog(key, title, body, actions, compact: true);

    private static Widget BuildDialog(Key key, string title, Widget body, IReadOnlyList<Widget?>? actions, bool compact) =>
        RawDialog(key, Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            OverlayHead(key, title, "dialog"),
            Container(child: body).Class("ui-overlay-body").Part("dialog-body"),
            actions is { Count: > 0 } ? Row(children: actions).Class("ui-overlay-actions").Part("dialog-actions") : null,
        ])).Attr("data-hw", "dialog").Attr("aria-labelledby", key + "-title").Class(compact ? "ui-dialog ui-dialog-compact" : "ui-dialog").Enters(PopoverPose);

    /// <summary>
    /// A bottom sheet on a narrow viewport and a centred dialog on a wide one. On a phone the sheet is a native
    /// scroll container with snap points, so a swipe moves it with the compositor's momentum and a swipe down
    /// closes it. Open it with <c>Command.ShowModal(key)</c>. <paramref name="placement"/> moves it to the side of a wide
    /// viewport, which suits a form that belongs to the page behind it.
    /// </summary>
    public static Widget Sheet(Key key, string title, Widget body, IReadOnlyList<Widget?>? actions = null, SheetPlacement placement = SheetPlacement.Center) =>
        RawDialog(key,
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                // The scroller lays its children out bottom to top, so it starts scrolled to the panel.
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    SizedBox().Class("ui-grabber"),
                    OverlayHead(key, title, "sheet"),
                    Container(child: body).Class("ui-overlay-body"),
                    actions is { Count: > 0 } ? Row(children: actions).Class("ui-overlay-actions") : null,
                ]).Class("ui-sheet-panel"),
                SizedBox().Class("ui-sheet-spacer"),
            ]).Class("ui-sheet-scroller"))
        .Attr("aria-labelledby", key + "-title")
        .Attr("data-hw", "sheet")
        .Class(placement == SheetPlacement.End ? "ui-sheet ui-sheet-end" : "ui-sheet");

    private static Widget OverlayHead(Key key, string title, string component) =>
        Row(children: [
            Expanded(Text(title, style: TextStyle.Title, key: key + "-title").Class("ui-heading").Attr("data-hw", "heading").Part(component + "-title")),
            Button("Close", variant: ButtonVariant.Ghost, command: Command.Close(key)),
        ]).Class("ui-overlay-head").Part(component + "-header");

    /// <summary>
    /// A modal command palette built on <see cref="Dialog"/> and the shared search script. Register the script with
    /// <see cref="HyperUIOptions.UseCommandPalette"/>. Without <paramref name="onQuery"/>, the browser filters commands
    /// locally against each command's label, description and group. With <paramref name="onQuery"/>, the server receives
    /// debounced input and submit requests so it can patch <see cref="CommandPaletteList"/>. Ctrl+K, Command+K or / opens
    /// the palette, arrow keys move across enabled commands, Enter runs the selected command, and Escape closes and
    /// restores focus.
    /// </summary>
    public static Widget CommandPalette(
        Key key,
        Signal<string> query,
        IReadOnlyList<PaletteCommand> commands,
        string title = "Command palette",
        string placeholder = "Type a command or search...",
        Expr? onQuery = null,
        string emptyText = "No matching commands.",
        Widget? header = null,
        IReadOnlyList<Widget?>? actions = null)
    {
        var input = TextField(query, type: InputType.Search, placeholder: placeholder, name: key.Value + "-query", onSubmit: onQuery)
            .Attr("data-search-input", "")
            .Attr("role", "combobox")
            .Attr("aria-autocomplete", "list")
            .Attr("aria-controls", key.Value + "-options")
            .Attr("aria-expanded", "true")
            .Attr("aria-label", title)
            .Attr("autofocus", "")
            .Part("command-palette-input");
        if (onQuery is { } queryExpr)
            input = input.On("input__debounce.150ms", queryExpr);

        var body = Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            input,
            header,
            CommandPaletteList(key, commands, emptyText),
            Row(children: [
                PaletteHint("↑ ↓", "navigate"),
                PaletteHint("Enter", "run"),
                PaletteHint("Esc", "close"),
            ]).Class("ui-palette-hints"),
        ]).Signals(query, "", ifMissing: true);

        var dialog = Dialog(key, title, body, actions)
            .Class("ui-palette")
            .Attr("data-hw", "command-palette")
            .Attr("data-search-dialog", "");
        return onQuery is null ? dialog.Attr("data-palette-filter", "local") : dialog;
    }

    /// <summary>
    /// The keyed results region inside a <see cref="CommandPalette"/>. Return it from a server query route inside
    /// <c>Patch.Widgets</c> to replace the matching commands without resetting the input.
    /// </summary>
    public static Widget CommandPaletteList(
        Key paletteKey,
        IReadOnlyList<PaletteCommand> commands,
        string emptyText = "No matching commands.",
        string? statusText = null)
    {
        var noun = commands.Count == 1 ? "command" : "commands";
        var summary = statusText ?? $"{commands.Count} {noun}";
        var groupOrder = new List<string?>();
        var grouped = new Dictionary<string, List<(PaletteCommand Command, int Index)>>(StringComparer.Ordinal);
        var ungrouped = new List<(PaletteCommand Command, int Index)>();
        for (var i = 0; i < commands.Count; i++)
        {
            var cmd = commands[i];
            if (string.IsNullOrWhiteSpace(cmd.Group))
            {
                if (ungrouped.Count == 0) groupOrder.Add(null);
                ungrouped.Add((cmd, i));
                continue;
            }
            if (!grouped.TryGetValue(cmd.Group, out var bucket))
            {
                bucket = [];
                grouped[cmd.Group] = bucket;
                groupOrder.Add(cmd.Group);
            }
            bucket.Add((cmd, i));
        }

        var listChildren = new List<Widget>();
        var groupIndex = 0;
        foreach (var groupName in groupOrder)
        {
            if (groupName is null)
            {
                foreach (var (cmd, idx) in ungrouped)
                    listChildren.Add(RenderPaletteOption(paletteKey, cmd, idx));
            }
            else
            {
                var headingKey = new Key($"{paletteKey.Value}-group-{groupIndex++}");
                listChildren.Add(
                    Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                        Label(groupName, key: headingKey).Class("ui-palette-group-label"),
                        .. grouped[groupName].Select(item => RenderPaletteOption(paletteKey, item.Command, item.Index)),
                    ])
                    .Attr("role", "group")
                    .Attr("aria-labelledby", headingKey.Value)
                    .Attr("data-palette-group", ""));
            }
        }

        var empty = Text(emptyText, style: TextStyle.Muted)
            .Class("ui-palette-empty")
            .Attr("data-palette-empty", "");
        if (commands.Count > 0)
            empty = empty.Attr("hidden", "");

        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 6, key: paletteKey + "-results", children: [
            Text(summary, style: TextStyle.Muted)
                .Class("ui-palette-status")
                .Attr("role", "status")
                .Attr("aria-live", "polite")
                .Attr("aria-atomic", "true")
                .Attr("data-palette-status", ""),
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, key: paletteKey + "-options", children: listChildren)
                .Class("ui-palette-list")
                .Part("command-palette-list")
                .Attr("role", "listbox")
                .Attr("aria-label", "Commands"),
            empty,
        ]);
    }

    private static Widget RenderPaletteOption(Key paletteKey, PaletteCommand cmd, int index)
    {
        var isDisabled = cmd.Disabled || (cmd.Href is null && cmd.OnPressed is null);
        var optionKey = cmd.Key ?? new Key($"{paletteKey.Value}-option-{index}");
        var textCol = Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 2, children: [
            Text(cmd.Label).Class("ui-palette-option-label"),
            string.IsNullOrWhiteSpace(cmd.Description) ? null : Text(cmd.Description, style: TextStyle.Small).Class("ui-palette-option-desc"),
        ]);
        var content = Row(mainAxisSize: MainAxisSize.Max, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 10, children: [
            cmd.Icon is { } icon ? Icon(icon, 16) : null,
            Expanded(textCol),
            string.IsNullOrWhiteSpace(cmd.Shortcut) ? null : Mono(cmd.Shortcut).Class("ui-palette-kbd").Attr("aria-hidden", "true"),
        ]);

        Widget control;
        if (isDisabled)
            control = RawButton(content, onPressed: null, key: optionKey).Attr("aria-disabled", "true");
        else if (cmd.Href is not null)
            control = Link(cmd.Href, content, optionKey, cmd.Navigation);
        else
            control = RawButton(content, onPressed: cmd.OnPressed, key: optionKey);

        var searchText = string.Join(" ", new[] { cmd.Label, cmd.Description, cmd.Group }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return control
            .Class("ui-palette-option")
            .Part("command-palette-option")
            .Attr("role", "option")
            .Attr("aria-selected", "false")
            .Attr("tabindex", "-1")
            .Attr("data-command-search", searchText);
    }

    private static Widget PaletteHint(string keys, string label) =>
        Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, children: [
            Mono(keys).Class("ui-palette-kbd"),
            Text(label, style: TextStyle.Small),
        ]);

    /// <summary>
    /// A scoped container that queues toast notifications, announces them through polite and assertive live regions,
    /// pauses auto-dismiss timers on focus or hover, and supports manual dismissal. Register the browser script with
    /// <see cref="HyperUIOptions.UseToasts"/>. Append new items with <c>Patch.Append(key, Kit.Toast(...))</c>.
    /// </summary>
    public static Widget ToastRegion(Key key, IReadOnlyList<Widget?>? toasts = null, string label = "Notifications",
        int maxVisible = 5)
    {
        var limit = Math.Max(1, maxVisible);
        var children = new List<Widget?>
        {
            SizedBox().Class("ui-toast-live")
                .Attr("role", "status")
                .Attr("aria-live", "polite")
                .Attr("aria-atomic", "true")
                .Attr("data-toast-live", "polite"),
            SizedBox().Class("ui-toast-live")
                .Attr("role", "alert")
                .Attr("aria-live", "assertive")
                .Attr("aria-atomic", "true")
                .Attr("data-toast-live", "assertive"),
        };
        if (toasts is not null) children.AddRange(toasts);
        return Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8, tag: SemanticTag.Section, key: key, children: children)
            .Class("ui-toast-region")
            .Attr("role", "region")
            .Attr("aria-label", label)
            .Attr("data-hw", "toast-region")
            .Attr("data-toast-region", "")
            .Attr("data-toast-max", limit.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// A single notification inside a <see cref="ToastRegion"/>. <see cref="Status.Danger"/> announces assertively;
    /// other statuses announce politely. Pass <paramref name="durationMs"/> as <c>0</c> to keep the toast open until dismissed.
    /// </summary>
    public static Widget Toast(Key key, string message, Status status = Status.Neutral, string? title = null,
        string? actionLabel = null, Expr? onAction = null, int durationMs = 5000, bool dismissible = true)
    {
        var statusName = status switch
        {
            Status.Success => "success",
            Status.Warning => "warning",
            Status.Danger => "danger",
            _ => "neutral",
        };
        var body = Expanded(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 2, children: [
            title is not null ? Text(title).Class("ui-toast-title").Part("toast-title") : null,
            Text(message).Class("ui-toast-message").Part("toast-message"),
        ]));
        Widget? actions = null;
        if (actionLabel is not null || dismissible)
        {
            actions = Row(mainAxisSize: MainAxisSize.Min, crossAxisAlignment: CrossAxisAlignment.Center, spacing: 4, children: [
                actionLabel is not null
                    ? Button(actionLabel, onPressed: onAction, variant: ButtonVariant.Outline)
                        .Class("ui-toast-action")
                        .Attr("data-toast-action", "")
                    : null,
                dismissible
                    ? Button("Dismiss", onPressed: Js("void 0"), variant: ButtonVariant.Ghost)
                        .Class("ui-toast-dismiss")
                        .Attr("data-toast-dismiss", "")
                        .Attr("aria-label", title is not null ? $"Dismiss {title}" : "Dismiss notification")
                    : null,
            ]).Class("ui-toast-actions").Part("toast-actions");
        }
        return Row(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 10, key: key, children: [body, actions])
            .Class("ui-toast")
            .Attr("data-hw", "toast")
            .Attr("data-toast", "")
            .Attr("data-toast-status", statusName)
            .Attr("data-toast-live-mode", status == Status.Danger ? "assertive" : "polite")
            .Attr("data-toast-duration", Math.Max(0, durationMs).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static string AnchorName(Key key) => "--ui-a-" + Css.Ident(key.Value);

    /// <summary>
    /// A keyed hierarchical tree with WAI-ARIA treeview semantics, roving tabindex, expansion and selection.
    /// Register the keyboard navigation script with <see cref="HyperUIOptions.UseTree"/>.
    /// </summary>
    public static Widget Tree(Key key, IReadOnlyList<TreeNode> nodes, string label)
    {
        var initialKey = FindInitialTreeFocusKey(nodes);
        return Column(tag: SemanticTag.UnorderedList, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2, key: key, children: [
            .. nodes.Select((node, index) => RenderTreeNode(node, level: 1, setSize: nodes.Count, posInSet: index + 1, initialKey)),
        ])
        .Class("ui-tree")
        .Attr("role", "tree")
        .Attr("aria-label", label)
        .Attr("data-hw", "tree")
        .Attr("data-tree", "");
    }

    private static Key? FindInitialTreeFocusKey(IReadOnlyList<TreeNode> nodes)
    {
        static Key? FindSelected(IReadOnlyList<TreeNode> list)
        {
            foreach (var node in list)
            {
                if (node.Selected) return node.Key;
                if (node.IsBranch && node.Expanded && node.Children.Count > 0 && FindSelected(node.Children) is { } hit)
                    return hit;
            }
            return null;
        }
        return FindSelected(nodes) ?? (nodes.Count > 0 ? nodes[0].Key : null);
    }

    private static Widget RenderTreeNode(TreeNode node, int level, int setSize, int posInSet, Key? initialKey)
    {
        var toggleOrIndent = node.IsBranch
            ? RawButton(Text("▸").Class("ui-tree-chevron"), onPressed: node.OnToggle ?? Js("void 0"))
                .Class("ui-tree-toggle")
                .Attr("tabindex", "-1")
                .Attr("aria-hidden", "true")
                .Attr("data-tree-toggle", "")
            : SizedBox().Class("ui-tree-indent").Attr("aria-hidden", "true");

        var labelWidget = node.Href is not null
            ? Link(node.Href, Text(node.Label), navigation: node.Navigation).Attr("tabindex", "-1").Class("ui-tree-link")
            : Text(node.Label).Class("ui-tree-label");

        var row = Row(crossAxisAlignment: CrossAxisAlignment.Center, spacing: 6, key: node.Key + "-item", children: [
            toggleOrIndent,
            node.Icon is { } icon ? Icon(icon, 16) : null,
            Expanded(labelWidget),
        ])
        .Class("ui-tree-item")
        .Part("tree-item")
        .Attr("role", "treeitem")
        .Attr("data-tree-item", "")
        .Attr("aria-selected", node.Selected ? "true" : "false")
        .Attr("aria-level", level.ToString(System.Globalization.CultureInfo.InvariantCulture))
        .Attr("aria-setsize", setSize.ToString(System.Globalization.CultureInfo.InvariantCulture))
        .Attr("aria-posinset", posInSet.ToString(System.Globalization.CultureInfo.InvariantCulture))
        .Attr("tabindex", initialKey == node.Key ? "0" : "-1");

        if (node.IsBranch)
            row = row.Attr("aria-expanded", node.Expanded ? "true" : "false");
        if (node.OnSelect is { } onSelect)
            row = row.On("click", onSelect);

        Widget? group = null;
        if (node.IsBranch)
        {
            var groupWidget = Column(tag: SemanticTag.UnorderedList, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2,
                key: node.Key + "-group",
                children: [
                    .. node.Children.Select((child, index) =>
                        RenderTreeNode(child, level + 1, node.Children.Count, index + 1, initialKey)),
                ])
                .Class("ui-tree-group")
                .Part("tree-group")
                .Attr("role", "group")
                .Attr("data-tree-group", "")
                .Attr("data-tree-level", level.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (node.LoadChildren is { } route)
                groupWidget = groupWidget.Attr("data-tree-load-url", route.Url).Attr("data-tree-load-method", route.Method);
            if (node.Loaded || node.Children.Count > 0)
                groupWidget = groupWidget.Attr("data-tree-loaded", "true");
            group = node.Expanded ? groupWidget : groupWidget.Attr("hidden", "");
        }

        return Column(tag: SemanticTag.ListItem, crossAxisAlignment: CrossAxisAlignment.Stretch, key: node.Key, children: [row, group])
            .Attr("role", "none")
            .Attr("data-tree-node", "");
    }

    /// <summary>
    /// Renders the keyed child group for a lazily expanded <see cref="TreeNode"/>. Return it inside
    /// <c>Patch.Widgets</c> from the branch's <see cref="TreeNode.LoadChildren"/> typed route.
    /// </summary>
    public static Widget TreeChildren(Key parentKey, IReadOnlyList<TreeNode> children, int parentLevel = 1)
    {
        IReadOnlyList<Widget?> items = children.Count == 0
            ? [Container(tag: SemanticTag.ListItem, child: Text("No items.", style: TextStyle.Muted)).Class("ui-tree-status").Attr("role", "none")]
            : [.. children.Select((child, index) => RenderTreeNode(child, parentLevel + 1, children.Count, index + 1, initialKey: null))];

        return Column(tag: SemanticTag.UnorderedList, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 2,
            key: parentKey + "-group", children: items)
            .Class("ui-tree-group")
            .Part("tree-group")
            .Attr("role", "group")
            .Attr("data-tree-group", "")
            .Attr("data-tree-loaded", "true")
            .Attr("data-tree-level", parentLevel.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    // Data

    /// <summary>
    /// Rows of data in aligned columns. On a container narrower than 40 rem, each row reflows into a card that
    /// labels each value with its column header. It keeps table semantics through ARIA roles in both forms.
    /// Pass <paramref name="maxHeight"/> to scroll the rows under a pinned header. A wide list then scrolls sideways
    /// too, and a column marked <see cref="DataColumn{T}.Sticky"/> stays at the start edge.
    /// </summary>
    public static Widget DataList<T>(IReadOnlyList<T> rows, IReadOnlyList<DataColumn<T>> columns,
        Func<T, string>? rowKey = null, Widget? empty = null, Length? maxHeight = null, Key? key = null) =>
        new DataList<T>(rows, columns) { RowKey = rowKey, Empty = empty, MaxHeight = maxHeight, Key = key };
}

/// <summary>One action or link in a <see cref="Kit.Menu"/>.</summary>
public sealed record MenuItem(string Label, Expr? OnPressed = null)
{
    /// <summary>Shows the item in the danger colour, for actions that delete or can't be undone.</summary>
    public bool Danger { get; init; }

    /// <summary>A destination URL, turning the item into a native link instead of a command button.</summary>
    public string? Href { get; init; }

    /// <summary>How a link item navigates. It applies only when <see cref="Href"/> is set.</summary>
    public LinkNavigation Navigation { get; init; } = LinkNavigation.Document;

    /// <summary>The key of the item's element, for patches.</summary>
    public Key? Key { get; init; }

    public static MenuItem Link(string label, string href, LinkNavigation navigation = LinkNavigation.Document, Key? key = null) =>
        new(label) { Href = href, Navigation = navigation, Key = key };

    public static MenuItem Link(string label, IRoute route, LinkNavigation navigation = LinkNavigation.Document, Key? key = null) =>
        Link(label, route.Url, navigation, key);
}

/// <summary>One action or route destination in a <see cref="Kit.CommandPalette"/>.</summary>
public sealed record PaletteCommand(string Label, Expr? OnPressed = null)
{
    /// <summary>A destination URL, turning the command into a native link instead of a button.</summary>
    public string? Href { get; init; }

    /// <summary>How a link command navigates. It applies only when <see cref="Href"/> is set.</summary>
    public LinkNavigation Navigation { get; init; } = LinkNavigation.Document;

    /// <summary>Optional short explanation shown beneath the label.</summary>
    public string? Description { get; init; }

    /// <summary>Optional group heading used to cluster related commands.</summary>
    public string? Group { get; init; }

    /// <summary>Optional decorative shortcut hint shown beside the command.</summary>
    public string? Shortcut { get; init; }

    /// <summary>Optional leading icon for the command.</summary>
    public SvgIcon? Icon { get; init; }

    /// <summary>Prevents keyboard selection and activation when true.</summary>
    public bool Disabled { get; init; }

    /// <summary>The key of the command's element, for patches and unique option ids.</summary>
    public Key? Key { get; init; }

    /// <summary>Creates a command that navigates to a URL.</summary>
    public static PaletteCommand Link(string label, string href, LinkNavigation navigation = LinkNavigation.Document,
        string? description = null, string? group = null, string? shortcut = null, SvgIcon? icon = null,
        bool disabled = false, Key? key = null) =>
        new(label) { Href = href, Navigation = navigation, Description = description, Group = group, Shortcut = shortcut, Icon = icon, Disabled = disabled, Key = key };

    /// <summary>Creates a command that navigates to a typed route.</summary>
    public static PaletteCommand Link(string label, IRoute route, LinkNavigation navigation = LinkNavigation.Document,
        string? description = null, string? group = null, string? shortcut = null, SvgIcon? icon = null,
        bool disabled = false, Key? key = null) =>
        Link(label, route.Url, navigation, description, group, shortcut, icon, disabled, key);

    /// <summary>Creates a command that runs a typed expression.</summary>
    public static PaletteCommand Action(string label, Expr? onPressed,
        string? description = null, string? group = null, string? shortcut = null, SvgIcon? icon = null,
        bool disabled = false, Key? key = null) =>
        new(label, onPressed) { Description = description, Group = group, Shortcut = shortcut, Icon = icon, Disabled = disabled, Key = key };
}

/// <summary>One keyed node inside a <see cref="Kit.Tree"/>.</summary>
public sealed record TreeNode(Key Key, string Label)
{
    /// <summary>Child nodes rendered inside the branch group.</summary>
    public IReadOnlyList<TreeNode> Children { get; init; } = [];

    /// <summary>Whether the branch starts expanded.</summary>
    public bool Expanded { get; init; }

    /// <summary>Marks the node as a branch even before children are loaded.</summary>
    public bool HasChildren { get; init; }

    /// <summary>Marks the node as the initially selected item.</summary>
    public bool Selected { get; init; }

    /// <summary>Optional leading icon for the node.</summary>
    public SvgIcon? Icon { get; init; }

    /// <summary>Optional expression run when the node is selected.</summary>
    public Expr? OnSelect { get; init; }

    /// <summary>Optional expression run when the branch disclosure toggle is activated.</summary>
    public Expr? OnToggle { get; init; }

    /// <summary>Optional destination URL rendered as a link inside the node.</summary>
    public string? Href { get; init; }

    /// <summary>How a link node navigates. Applies only when <see cref="Href"/> is set.</summary>
    public LinkNavigation Navigation { get; init; } = LinkNavigation.Document;

    /// <summary>Optional typed route fetched when this branch expands and has not yet loaded children.</summary>
    public IRoute? LoadChildren { get; init; }

    /// <summary>Marks a lazy branch as already loaded so expanding again does not re-fetch.</summary>
    public bool Loaded { get; init; }

    /// <summary>True when the node has children, a lazy load route, or is marked as expandable.</summary>
    public bool IsBranch => HasChildren || LoadChildren is not null || Children.Count > 0;
}

/// <summary>Helpers for formatting, parsing and validating ISO date-only values used by <c>Kit.DateField</c>.</summary>
public static class DateConstraints
{
    private const string IsoFormat = "yyyy-MM-dd";

    /// <summary>Formats a <see cref="DateOnly"/> as an invariant <c>yyyy-MM-dd</c> string.</summary>
    public static string FormatIso(DateOnly value) =>
        value.ToString(IsoFormat, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Parses a strict invariant <c>yyyy-MM-dd</c> string into a <see cref="DateOnly"/>.</summary>
    public static bool TryParseIso(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, IsoFormat, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out date);

    /// <summary>Parses an optional strict invariant <c>yyyy-MM-dd</c> string, returning <c>true</c> with <c>null</c> for blank input.</summary>
    public static bool TryParseOptionalIso(string? value, out DateOnly? date)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            date = null;
            return true;
        }
        var ok = TryParseIso(value, out var parsed);
        date = ok ? parsed : null;
        return ok;
    }

    /// <summary>Validates <paramref name="value"/> against optional inclusive bounds and formats any error in <paramref name="culture"/>.</summary>
    public static string? Validate(DateOnly value, DateOnly? min = null, DateOnly? max = null,
        System.Globalization.CultureInfo? culture = null)
    {
        if (min is { } minBound && max is { } maxBound && minBound > maxBound)
            throw new ArgumentException("Minimum date cannot be after maximum date.", nameof(min));
        var fmt = culture ?? System.Globalization.CultureInfo.CurrentCulture;
        if (min is { } lo && value < lo)
            return $"Enter a date on or after {lo.ToString("d", fmt)}.";
        if (max is { } hi && value > hi)
            return $"Enter a date on or before {hi.ToString("d", fmt)}.";
        return null;
    }

    /// <summary>Validates a paired start/end date range with configurable open bounds and equality.</summary>
    public static string? ValidateRange(
        DateOnly? start,
        DateOnly? end,
        DateOnly? min = null,
        DateOnly? max = null,
        bool allowEqual = true,
        bool allowOpenStart = true,
        bool allowOpenEnd = true,
        System.Globalization.CultureInfo? culture = null)
    {
        if (min is { } minBound && max is { } maxBound && minBound > maxBound)
            throw new ArgumentException("Minimum date cannot be after maximum date.", nameof(min));
        if (!allowOpenStart && start is null)
            return "Enter a start date.";
        if (!allowOpenEnd && end is null)
            return "Enter an end date.";
        if (start is { } s && Validate(s, min, max, culture) is { } startError)
            return startError;
        if (end is { } e && Validate(e, min, max, culture) is { } endError)
            return endError;
        if (start is { } lo && end is { } hi)
        {
            if (lo > hi)
                return "End date must be on or after start date.";
            if (!allowEqual && lo == hi)
                return "End date must be after start date.";
        }
        return null;
    }
}
