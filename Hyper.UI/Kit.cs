using Hyper.UI.Nodes;
using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>How much a button stands out, from Primary (the main action) to Ghost (the least).</summary>
public enum ButtonVariant { Primary, Accent, Outline, Ghost, Danger }

/// <summary>The meaning of a status dot or a hint.</summary>
public enum Status { Neutral, Success, Warning, Danger }

/// <summary>The size of controls and the padding of cards in a part of the page.</summary>
public enum Density { Compact, Default, Comfortable }

/// <summary>Places hero content beside or over its media.</summary>
public enum SiteHeroLayout { Split, Overlay }

/// <summary>A labelled document link in a site header.</summary>
public sealed record SiteLink(string Label, IRoute Route);

/// <summary>
/// Factory methods for the kit's widgets. With <c>using static Hyper.UI.Kit;</c> beside <c>using static Hyper.Widgets;</c>,
/// they read like built-in widgets. Each one is built from Hyper's unstyled primitives and a class from the kit's
/// stylesheet, so a template compiles it like any other widget.
/// </summary>
public static class Kit
{
    // Text

    /// <summary>A page or section heading in the kit's heading font. Level 1 uses the headline role, and the others the title role.</summary>
    public static Widget Headline(string text, HeadingLevel level = HeadingLevel.H1, string? key = null) =>
        Heading(level, text, style: level == HeadingLevel.H1 ? TextStyle.Headline : TextStyle.Title, key: key).Class("ui-heading");

    /// <summary>A micro-label: monospace capitals in Drafting, set by the <see cref="Tokens.LabelStyle"/> token.</summary>
    public static Widget Label(string text, string? key = null) => Text(text, key: key).Class("ui-label");

    /// <summary>Numbers and codes in the monospace font, with digits of equal width.</summary>
    public static Widget Mono(string text, TextStyle? style = null, string? key = null) => Text(text, style: style, key: key).Class("ui-mono");

    /// <summary>Numbers in the body font with digits of equal width, so columns and counters stay aligned without a monospace font.</summary>
    public static Widget Tabular(string text, TextStyle? style = null, string? key = null) => Text(text, style: style, key: key).Class("ui-tabular");

    /// <summary>A hairline rule across the parent.</summary>
    public static Widget Rule() => SizedBox().Class("ui-rule");

    // Buttons

    /// <summary>A button with a text label. Pass <paramref name="onPressed"/> to run an action, or <paramref name="command"/> to open or close a popover or dialog.</summary>
    public static Widget Button(string label, Expr? onPressed = null, ButtonVariant variant = ButtonVariant.Primary,
        Command? command = null, string? key = null) =>
        Button(Text(label), onPressed, variant, command, key);

    /// <summary>A button that runs a translated lambda.</summary>
    public static Widget Button(string label, [ClientLambda] Action onPressed, ButtonVariant variant = ButtonVariant.Primary,
        Command? command = null, string? key = null) =>
        throw ClientCode.NotTranslated();

    /// <summary>A button with any widget as its label.</summary>
    public static Widget Button(Widget label, Expr? onPressed = null, ButtonVariant variant = ButtonVariant.Primary,
        Command? command = null, string? key = null) =>
        RawButton(label, onPressed, command, key).Class(ButtonClass(variant));

    /// <summary>A button that submits the <see cref="Form"/> around it, after the browser has checked the form's fields.</summary>
    public static Widget SubmitButton(string label, ButtonVariant variant = ButtonVariant.Primary, string? key = null) =>
        RawButton(Text(label), key: key, submit: true).Class(ButtonClass(variant));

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
    /// The label comes from CSS, so the HTML is the same for every user and every mode.
    /// </summary>
    public static Widget ThemeToggle(ButtonVariant variant = ButtonVariant.Ghost, string? key = null) =>
        Button(
            Row(mainAxisSize: MainAxisSize.Min, children: [
                Text("Theme: System").Class("hw-mode hw-mode-system"),
                Text("Theme: Light").Class("hw-mode hw-mode-light"),
                Text("Theme: Dark").Class("hw-mode hw-mode-dark"),
            ]),
            onPressed: Js("hyperTheme.cycle()"),
            variant: variant,
            key: key)
        .Attr("title", "Switch between the system, light and dark themes");

    // Fields

    /// <summary>A text input bound to a signal. Like Flutter's TextField, it takes all of the available width.</summary>
    public static Widget TextField(Signal<string> bind, string? placeholder = null, Expr? onSubmit = null,
        InputType type = default, string? name = null, string? autocomplete = null, bool invalid = false, string? key = null,
        bool disabled = false, bool readOnly = false, bool required = false, string? pattern = null,
        string? min = null, string? max = null, string? step = null)
    {
        var input = RawInput(bind, type, placeholder, name, autocomplete, onSubmit, key, disabled, readOnly, required, min, max, step, pattern)
            .Class("ui-field");
        return invalid ? input.Attr("aria-invalid", "true") : input;
    }

    /// <summary>
    /// A number, date or time input. The signal's type picks the input: <c>int</c>, <c>long</c>, <c>float</c>, <c>double</c>
    /// and <c>decimal</c> give a number, <c>DateOnly</c> a date, <c>TimeOnly</c> a time and <c>DateTime</c> a date with a time.
    /// See <see cref="Widgets.RawValueInput{T}"/> for the rules about initial values.
    /// </summary>
    public static Widget InputField<T>(Signal<T> bind, string? name = null, Expr? onSubmit = null, bool disabled = false,
        bool readOnly = false, bool required = false, string? min = null, string? max = null, string? step = null,
        bool invalid = false, string? key = null)
    {
        var input = RawValueInput(bind, name, onSubmit, key, disabled, readOnly, required, min, max, step).Class("ui-field");
        return invalid ? input.Attr("aria-invalid", "true") : input;
    }

    /// <summary>
    /// A file input. The signal holds the chosen files with their contents, which an endpoint reads as
    /// <see cref="UploadedFile"/> values. <paramref name="accept"/> takes the browser's list, such as <c>"image/*,.pdf"</c>.
    /// </summary>
    public static Widget FileField(Signal<UploadedFile[]> bind, string? accept = null, bool multiple = false, string? name = null,
        bool disabled = false, bool required = false, bool invalid = false, string? key = null)
    {
        var input = RawFileInput(bind, accept, multiple, name, disabled, required, key).Class("ui-field ui-file");
        return invalid ? input.Attr("aria-invalid", "true") : input;
    }

    /// <summary>
    /// A form whose fields the browser validates before it runs <paramref name="onSubmit"/>. Put a <see cref="SubmitButton"/>
    /// inside it. Enter in a field submits it too. Show the server's verdict with <see cref="Field"/>'s <c>error</c>, and
    /// send the form's own state back as a patch, as every other action does.
    /// </summary>
    public static Widget Form(IReadOnlyList<Widget?> children, Expr onSubmit, Space spacing = default, string? key = null) =>
        RawForm(children, onSubmit, spacing: spacing.IsZero ? Space.Md : spacing, key: key);

    /// <summary>A multi-line text input bound to a signal. It takes all of the available width.</summary>
    public static Widget TextArea(Signal<string> bind, int rows = 3, string? placeholder = null, string? name = null,
        int? maxLength = null, bool disabled = false, bool readOnly = false, bool required = false, bool invalid = false, string? key = null)
    {
        var area = RawTextArea(bind, rows, placeholder, name, maxLength, disabled, readOnly, required, key).Class("ui-field ui-area");
        return invalid ? area.Attr("aria-invalid", "true") : area;
    }

    /// <summary>A native select bound to a signal that holds the value of the chosen option.</summary>
    public static Widget Select(Signal<string> bind, IReadOnlyList<ChoiceOption> options, string? name = null,
        bool disabled = false, bool required = false, bool invalid = false, string? key = null)
    {
        var select = RawSelect(bind, options, name, disabled, required, key).Class("ui-field ui-select");
        return invalid ? select.Attr("aria-invalid", "true") : select;
    }

    /// <summary>A column of radio buttons that share one signal. Pass a label for the group, so that screen readers name it.</summary>
    public static Widget RadioGroup(Signal<string> bind, IReadOnlyList<ChoiceOption> options, string name,
        string? label = null, bool disabled = false, string? key = null) =>
        RawRadioGroup(bind, options, name, label, disabled, key).Class("ui-radios");

    /// <summary>A checkbox bound to a boolean signal, with a text label.</summary>
    public static Widget Checkbox(Signal<bool> bind, string label, string? key = null) =>
        RawCheckbox(bind, Text(label), key).Class("ui-check");

    /// <summary>
    /// A labelled control with an optional hint or error below it. It stretches the control across its width.
    /// The label points at the control's key or an explicitly supplied id. Otherwise the id comes from the field's
    /// key or label. Pass a key when one page has two fields with the same label.
    /// </summary>
    public static Widget Field(string label, Widget control, string? hint = null, string? error = null, string? key = null, string? controlId = null)
    {
        var existingId = control.ElementId ?? controlId;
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
        protected override void RenderCore(RenderContext ctx)
        {
            var label = ctx.Element("label", Key, ctx.Layout.Fill((false, false))).Class("ui-label").Attr("for", For);
            label.Open();
            RenderChild(Text(Value), ctx.Child(ctx.Layout.SingleChild((false, false))));
            label.Close();
        }
    }

    // Surfaces

    /// <summary>A bordered surface. With <see cref="Tokens.PanelStyle"/> set to <c>ruled</c>, only rules above and below remain.</summary>
    public static Widget Card(Widget child, string? key = null) =>
        Container(child: child, key: key).Class("ui-card");

    /// <summary>A card with a title, an optional trailing widget and a rule under the header.</summary>
    public static Widget Panel(string title, Widget child, Widget? trailing = null, string? key = null) =>
        Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Row(children: [Expanded(Text(title, style: TextStyle.Title).Class("ui-panel-title")), trailing]).Class("ui-panel-head"),
            child,
        ]), key);

    /// <summary>A coloured dot with a text, such as "Synced". The text carries the meaning, so the dot is never the only cue.</summary>
    public static Widget StatusDot(Status status, string text, string? key = null) =>
        Row(mainAxisSize: MainAxisSize.Min, key: key, children: [
            SizedBox().Class("ui-dot"),
            Text(text),
        ]).Class("ui-status " + status switch
        {
            Status.Success => "ui-success",
            Status.Warning => "ui-warning",
            Status.Danger => "ui-danger",
            _ => "ui-neutral",
        });

    /// <summary>Sets the height of controls and the padding of cards for a part of the page.</summary>
    public static Widget WithDensity(Density density, Widget child) => density switch
    {
        Density.Compact => child.Class("ui-compact"),
        Density.Comfortable => child.Class("ui-comfortable"),
        _ => child,
    };

    // Navigation

    /// <summary>A navigation link. The current page gets <c>aria-current</c> and the accent rule.</summary>
    public static Widget NavItem(string label, string href, bool active, string? key = null)
    {
        var link = Link(href, Text(label), key).Class("ui-nav-item");
        return active ? link.Attr("aria-current", "page") : link;
    }

    /// <summary>A navigation link to a typed route. The current page gets <c>aria-current</c> and the accent rule.</summary>
    public static Widget NavItem(string label, IRoute route, bool active, string? key = null) =>
        NavItem(label, route.Url, active, key);

    /// <summary>
    /// The page frame: a top bar, a navigation column and a scrolling body. On a container at least 900 px wide the
    /// navigation sits beside the body. On a narrower one it becomes a drawer that the menu button opens, so the
    /// same navigation element serves both and no key appears twice.
    /// </summary>
    public static Widget AppShell(Widget title, Widget navigation, Widget body, Widget? actions = null, string key = "shell") =>
        new AppShell(title, navigation, body) { Actions = actions, Key = key };

    // Public sites

    /// <summary>A site header with a brand and document links. On narrow screens a native Menu disclosure contains the links.</summary>
    public static Widget SiteHeader(Widget brand, IReadOnlyList<SiteLink> links, string? key = null) =>
        new SiteHeader(brand, links) { Key = key };

    /// <summary>A full-width section with centred content and gutters unless <paramref name="fullBleed"/> is true.</summary>
    public static Widget SiteSection(Widget child, bool fullBleed = false, string? key = null) =>
        new SiteBand("section", "ui-site-section", child, fullBleed) { Key = key };

    /// <summary>A feature that places content beside or over its media, without fixing its height to the viewport.</summary>
    public static Widget SiteHero(Widget content, Widget media, SiteHeroLayout layout = SiteHeroLayout.Split, string? key = null) =>
        new SiteHero(content, media, layout) { Key = key };

    /// <summary>A responsive grid of widgets. An item can include a linked image, a figure with a caption, or both.</summary>
    public static Widget SiteGallery(IReadOnlyList<Widget> items, string? key = null) =>
        new SiteGallery(items) { Key = key };

    /// <summary>A full-width site footer with centred content and gutters.</summary>
    public static Widget SiteFooter(Widget child, string? key = null) =>
        new SiteBand("footer", "ui-site-footer", child, FullBleed: false) { Key = key };

    // Overlays

    /// <summary>
    /// A button that toggles a popover anchored below it. The browser positions the popover with CSS anchor
    /// positioning and closes it on a click outside or on Escape.
    /// </summary>
    public static Widget Popover(string key, Widget trigger, Widget content, ButtonVariant variant = ButtonVariant.Outline) =>
        Column(mainAxisSize: MainAxisSize.Min, children: [
            Button(trigger, variant: variant, command: Command.TogglePopover(key))
                .Class("ui-popover-trigger").Var("--ui-anchor", AnchorName(key)),
            Container(key: key, child: content).Popover()
                .Class("ui-popover").Var("--ui-anchor", AnchorName(key)),
        ]);

    /// <summary>
    /// A short description that appears beside <paramref name="trigger"/> on hover and keyboard focus. It is a
    /// <c>popover="hint"</c>, so showing it leaves an open menu or popover open. Touch does not show it, so keep the
    /// trigger's own label meaningful. The trigger gets <c>aria-describedby</c>, and a tooltip gives no new actions.
    /// </summary>
    public static Widget Tooltip(string key, Widget trigger, string text) =>
        Column(mainAxisSize: MainAxisSize.Min, children: [
            trigger.Class("ui-tip-trigger").Var("--ui-anchor", AnchorName(key))
                .Attr("data-ui-tip", key).Attr("aria-describedby", key),
            Container(key: key, child: Text(text)).Popover(PopoverMode.Hint)
                .Class("ui-tip").Attr("role", "tooltip").Var("--ui-anchor", AnchorName(key)),
        ]);

    /// <summary>A popover of actions and links. Each item closes the menu, and arrow keys move between items.</summary>
    public static Widget Menu(string key, string label, IReadOnlyList<MenuItem> items, ButtonVariant variant = ButtonVariant.Outline) =>
        Column(mainAxisSize: MainAxisSize.Min, children: [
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
                .Var("--ui-anchor", AnchorName(key)),
        ]);

    /// <summary>
    /// A modal dialog with a title, a body and optional actions. Open it with <c>Button(..., command: Command.ShowModal(key))</c>.
    /// It closes on Escape, on a click on the backdrop and from its close button.
    /// </summary>
    public static Widget Dialog(string key, string title, Widget body, IReadOnlyList<Widget?>? actions = null) =>
        RawDialog(key, Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            OverlayHead(key, title),
            Container(child: body).Class("ui-overlay-body"),
            actions is { Count: > 0 } ? Row(children: actions).Class("ui-overlay-actions") : null,
        ])).Attr("aria-labelledby", key + "-title").Class("ui-dialog");

    /// <summary>
    /// A bottom sheet on a narrow viewport and a centred dialog on a wide one. On a phone the sheet is a native
    /// scroll container with snap points, so a swipe moves it with the compositor's momentum and a swipe down
    /// closes it. Open it with <c>Command.ShowModal(key)</c>.
    /// </summary>
    public static Widget Sheet(string key, string title, Widget body, IReadOnlyList<Widget?>? actions = null) =>
        RawDialog(key,
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                // The scroller lays its children out bottom to top, so it starts scrolled to the panel.
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
                    SizedBox().Class("ui-grabber"),
                    OverlayHead(key, title),
                    Container(child: body).Class("ui-overlay-body"),
                    actions is { Count: > 0 } ? Row(children: actions).Class("ui-overlay-actions") : null,
                ]).Class("ui-sheet-panel"),
                SizedBox().Class("ui-sheet-spacer"),
            ]).Class("ui-sheet-scroller"))
        .Attr("aria-labelledby", key + "-title")
        .Class("ui-sheet");

    private static Widget OverlayHead(string key, string title) =>
        Row(children: [
            Expanded(Text(title, style: TextStyle.Title, key: key + "-title").Class("ui-heading")),
            Button("Close", variant: ButtonVariant.Ghost, command: Command.Close(key)),
        ]).Class("ui-overlay-head");

    private static string AnchorName(string key) => "--ui-a-" + Css.Ident(key);

    // Data

    /// <summary>
    /// Rows of data in aligned columns. On a container narrower than 40 rem, each row reflows into a card that
    /// labels each value with its column header. It keeps table semantics through ARIA roles in both forms.
    /// Pass <paramref name="maxHeight"/> to scroll the rows under a pinned header. A wide list then scrolls sideways
    /// too, and a column marked <see cref="DataColumn{T}.Sticky"/> stays at the start edge.
    /// </summary>
    public static Widget DataList<T>(IReadOnlyList<T> rows, IReadOnlyList<DataColumn<T>> columns,
        Func<T, string>? rowKey = null, Widget? empty = null, Length? maxHeight = null, string? key = null) =>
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
    public LinkNavigation Navigation { get; init; }

    /// <summary>The key of the item's element, for patches.</summary>
    public string? Key { get; init; }

    public static MenuItem Link(string label, string href, LinkNavigation navigation = LinkNavigation.Datastar, string? key = null) =>
        new(label) { Href = href, Navigation = navigation, Key = key };

    public static MenuItem Link(string label, IRoute route, LinkNavigation navigation = LinkNavigation.Datastar, string? key = null) =>
        Link(label, route.Url, navigation, key);
}
