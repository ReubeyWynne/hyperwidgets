namespace Hyper;

/// <summary>
/// Factory methods for every built-in widget. With <c>using static Hyper.Widgets;</c> a widget tree reads
/// like Flutter: no <c>new</c>, named arguments, and defaults suited to web layouts.
/// The records in <see cref="Nodes"/> stay plain data, and the factories own the defaults and overloads.
/// </summary>
public static class Widgets
{
    public static Widget InteractiveViewer(Key key, string label, Widget child, double minScale = 1, double maxScale = 4, bool panFromControls = false, TimeSpan glide = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (!double.IsFinite(minScale) || minScale <= 0 || minScale > 1) throw new ArgumentOutOfRangeException(nameof(minScale));
        if (!double.IsFinite(maxScale) || maxScale < 1) throw new ArgumentOutOfRangeException(nameof(maxScale));
        ArgumentOutOfRangeException.ThrowIfLessThan(glide, TimeSpan.Zero);
        // The plugin owns the layer's transform, so a morph that carries server HTML must not clear it.
        return Container(Container(child).Class("hw-viewer-layer").Attr("data-preserve-attr", "style"), key: key)
            .Attr("role", "region").Attr("aria-label", label).Attr("tabindex", "0")
            .Attr("data-hyper-viewer", FormattableString.Invariant($"{minScale},{maxScale}") + (panFromControls ? ",drag" : glide > TimeSpan.Zero ? "," : "")
                + (glide > TimeSpan.Zero ? FormattableString.Invariant($",{glide.TotalMilliseconds}") : ""));
    }

    /// <summary>Builds an inert placeholder from a widget tree. Components build once during projection.</summary>
    /// <remarks>Supply a layout for unrecognised leaves through fallback. Its output is also projected.</remarks>
    public static Widget Skeleton(Widget source, Func<Widget, Widget?>? fallback = null) =>
        Hyper.Skeleton.Create(source, fallback);

    // Layout

    public static Widget Column(
        IReadOnlyList<Widget?> children,
        MainAxisAlignment mainAxisAlignment = MainAxisAlignment.Start,
        CrossAxisAlignment crossAxisAlignment = CrossAxisAlignment.Stretch,
        MainAxisSize mainAxisSize = MainAxisSize.Max,
        Space spacing = default,
        SemanticTag tag = default,
        bool hairlines = false,
        Key? key = null) =>
        new Nodes.Flex(Axis.Vertical, children)
        {
            MainAxisAlignment = mainAxisAlignment,
            CrossAxisAlignment = crossAxisAlignment,
            MainAxisSize = mainAxisSize,
            Spacing = spacing,
            Tag = tag,
            Hairlines = hairlines,
            Key = key,
        };

    public static Widget Row(
        IReadOnlyList<Widget?> children,
        MainAxisAlignment mainAxisAlignment = MainAxisAlignment.Start,
        CrossAxisAlignment crossAxisAlignment = CrossAxisAlignment.Center,
        MainAxisSize mainAxisSize = MainAxisSize.Max,
        Space spacing = default,
        SemanticTag tag = default,
        bool hairlines = false,
        Key? key = null) =>
        new Nodes.Flex(Axis.Horizontal, children)
        {
            MainAxisAlignment = mainAxisAlignment,
            CrossAxisAlignment = crossAxisAlignment,
            MainAxisSize = mainAxisSize,
            Spacing = spacing,
            Tag = tag,
            Hairlines = hairlines,
            Key = key,
        };

    public static Widget Expanded(Widget child, int flex = 1, Key? key = null) =>
        new Nodes.Expanded(child, flex) { Key = key };

    public static Widget Flexible(Widget child, int flex = 1, FlexFit fit = FlexFit.Loose, Key? key = null) =>
        new Nodes.Flexible(child, flex, fit) { Key = key };

    public static Widget Spacer(int flex = 1) =>
        new Nodes.Expanded(new Nodes.Box { Label = "SizedBox" }, flex);

    public static Widget SizedBox(Length? width = null, Length? height = null, Widget? child = null, Key? key = null) =>
        new Nodes.Box { Width = width, Height = height, Child = child, Label = "SizedBox", Key = key };

    public static Widget Padding(EdgeInsets padding, Widget child, Key? key = null) =>
        new Nodes.Box { Padding = padding, Child = child, Label = "Padding", Key = key };

    public static Widget Container(
        Widget? child = null,
        Length? width = null,
        Length? height = null,
        EdgeInsets? padding = null,
        Color? color = null,
        Radius? radius = null,
        BorderSide? border = null,
        SemanticTag tag = default,
        Key? key = null) =>
        new Nodes.Box
        {
            Child = child, Width = width, Height = height, Padding = padding,
            Color = color, Radius = radius, Border = border, Tag = tag, Key = key,
        };

    public static Widget ConstrainedBox(
        Widget? child = null,
        Length? minWidth = null,
        Length? maxWidth = null,
        Length? minHeight = null,
        Length? maxHeight = null,
        Key? key = null) =>
        new Nodes.ConstrainedBox(child)
        {
            MinWidth = minWidth, MaxWidth = maxWidth, MinHeight = minHeight, MaxHeight = maxHeight, Key = key,
        };

    public static Widget Wrap(
        IReadOnlyList<Widget?> children,
        Space spacing = default,
        Space runSpacing = default,
        MainAxisAlignment alignment = MainAxisAlignment.Start,
        CrossAxisAlignment crossAxisAlignment = CrossAxisAlignment.Start,
        bool balance = false,
        bool hairlines = false,
        Key? key = null) =>
        new Nodes.Wrap(children)
        {
            Spacing = spacing, RunSpacing = runSpacing, Alignment = alignment, CrossAxisAlignment = crossAxisAlignment,
            Balance = balance, Hairlines = hairlines, Key = key,
        };

    public static Widget AutoGrid(
        Length minChildWidth,
        IReadOnlyList<Widget?> children,
        Space spacing = default,
        Space runSpacing = default,
        bool hairlines = false,
        Key? key = null) =>
        new Nodes.AutoGrid(minChildWidth, children) { Spacing = spacing, RunSpacing = runSpacing, Hairlines = hairlines, Key = key };

    public static Widget Split(
        Breakpoint breakpoint,
        Widget primary,
        Widget secondary,
        Length secondaryWidth,
        Space spacing = default,
        Key? key = null) =>
        new Nodes.Split(breakpoint, primary, secondary, secondaryWidth) { Spacing = spacing, Key = key };

    public static Widget Center(Widget child, Key? key = null) =>
        new Nodes.Align(child, Alignment.Center) { Key = key };

    public static Widget Align(Alignment alignment, Widget child, Key? key = null) =>
        new Nodes.Align(child, alignment) { Key = key };

    public static Widget Stack(
        IReadOnlyList<Widget?> children,
        Alignment? alignment = null,
        StackFit fit = StackFit.Loose,
        Key? key = null) =>
        new Nodes.Stack(children) { Alignment = alignment ?? Alignment.TopLeft, Fit = fit, Key = key };

    public static Widget Positioned(
        Widget child,
        Length? left = null,
        Length? top = null,
        Length? right = null,
        Length? bottom = null,
        Key? key = null) =>
        new Nodes.Positioned(child) { Left = left, Top = top, Right = right, Bottom = bottom, Key = key };

    public static Widget Scroll(Widget child, Axis direction = Axis.Vertical, Key? key = null) =>
        new Nodes.Scroll(child, direction) { Key = key };

    // Semantic landmarks

    public static Widget Main(Widget child, EdgeInsets? padding = null, Color? color = null, Key? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Main, key: key);

    public static Widget Nav(Widget child, EdgeInsets? padding = null, Color? color = null, Key? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Nav, key: key);

    public static Widget Header(Widget child, EdgeInsets? padding = null, Color? color = null, Key? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Header, key: key);

    public static Widget Footer(Widget child, EdgeInsets? padding = null, Color? color = null, Key? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Footer, key: key);

    public static Widget Section(Widget child, EdgeInsets? padding = null, Color? color = null, Key? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Section, key: key);

    // Content & unstyled primitives

    public static Widget Text(string value, TextStyle? style = null, Key? key = null) =>
        new Nodes.Text { Value = value, Style = style, Key = key };

    /// <summary>Text that Datastar keeps equal to an expression, such as a signal.</summary>
    public static Widget Text(Expr bind, TextStyle? style = null, Key? key = null) =>
        new Nodes.Text { Bound = bind, Style = style, Key = key };

    /// <summary>Text that Datastar keeps equal to a translated lambda.</summary>
    public static Widget Text([ClientLambda] Func<string> bind, TextStyle? style = null, Key? key = null) =>
        throw ClientCode.NotTranslated();

    public static Widget Heading(HeadingLevel level, string value, TextStyle? style = null, Key? key = null) =>
        new Nodes.Text { Value = value, Style = style, Heading = level, Key = key };

    public static Widget RichText(IReadOnlyList<TextSpan> spans, TextStyle? style = null, Key? key = null) =>
        new Nodes.RichText(spans) { Style = style, Key = key };

    public static TextSpan Span(string value, TextStyle? style = null) => new Nodes.PlainSpan(value, style);
    public static TextSpan Strong(string value, TextStyle? style = null) => new Nodes.TaggedSpan("strong", [Span(value)], style);
    public static TextSpan Em(string value, TextStyle? style = null) => new Nodes.TaggedSpan("em", [Span(value)], style);
    public static TextSpan Code(string value, TextStyle? style = null) => new Nodes.TaggedSpan("code", [Span(value)], style);
    public static TextSpan InlineLink(string href, string label, TextStyle? style = null) => new Nodes.InlineLinkSpan(href, [Span(label)], style);
    public static TextSpan InlineLink(IRoute route, string label, TextStyle? style = null) => InlineLink(route.Url, label, style);

    public static Widget RawButton(Widget child, Expr? onPressed = null, Command? command = null, Key? key = null,
        bool submit = false, string? name = null, string? value = null) =>
        new Nodes.RawButton(child) { OnPressed = onPressed, Command = command, Key = key, Submit = submit, Name = name, Value = value };

    /// <summary>A native button with externally supplied behaviour, such as a registered clipboard script.</summary>
    public static Widget RawButton(Widget child, bool enabled, Key? key = null) =>
        new Nodes.RawButton(child) { Enabled = enabled, Key = key };

    /// <summary>Builds a widget from the browser page path for each render, including action patches.</summary>
    public static Widget PagePath(Func<string, Widget> build) => new Nodes.PagePath(build);

    /// <summary>A native disclosure with a keyboard-operable summary and content revealed by the browser.</summary>
    public static Widget Details(Widget summary, Widget content, bool open = false, Key? key = null) =>
        new Nodes.Details(summary, content) { Open = open, Key = key };

    /// <summary>
    /// An unstyled native form. When the viewer submits it with a <see cref="RawButton(Widget, Expr?, Command?, Key?, bool, string?, string?)"/> that has <c>submit: true</c>,
    /// or with Enter in a field, the browser first checks the fields' <c>required</c>, <c>min</c>, <c>max</c>,
    /// <c>step</c> and <c>pattern</c> rules and shows its own messages. Only a valid form runs <paramref name="onSubmit"/>,
    /// such as <c>Post("/save")</c>, which sends the signals. The page never reloads.
    /// </summary>
    public static Widget RawForm(
        IReadOnlyList<Widget?> children,
        Expr onSubmit,
        CrossAxisAlignment crossAxisAlignment = CrossAxisAlignment.Stretch,
        Space spacing = default,
        Key? key = null) =>
        Column(children, crossAxisAlignment: crossAxisAlignment, mainAxisSize: MainAxisSize.Min, spacing: spacing, tag: SemanticTag.Form, key: key)
            .Attr("data-on:submit__prevent", onSubmit);

    /// <summary>
    /// An unstyled native table: <c>table</c>, <c>thead</c>, <c>tbody</c>, <c>tr</c>, <c>th scope="col"</c> and <c>td</c>.
    /// Each entry of <paramref name="rows"/> is one row of cells, in the order of <paramref name="headers"/>.
    /// A row's key, when <paramref name="rowKeys"/> gives one, becomes the id of its <c>tr</c>, so that a patch can
    /// target the row. The table keeps the browser's own table layout and has no look.
    /// </summary>
    public static Widget RawTable(
        IReadOnlyList<Widget?> headers,
        IReadOnlyList<IReadOnlyList<Widget?>> rows,
        IReadOnlyList<string?>? rowKeys = null,
        string? caption = null,
        Key? key = null) =>
        new Nodes.RawTable(headers, rows) { RowKeys = rowKeys, Caption = caption, Key = key };

    /// <summary>
    /// An unstyled native input with no signal. Its form sends the value, either through <c>Submit(route)</c> or a native
    /// post. It needs a <paramref name="name"/>, because the browser leaves an unnamed field out of the form.
    /// Use it for confidential text, which must never go into a signal. A password input renders no value.
    /// </summary>
    public static Widget RawInput(
        string name,
        InputType type = default,
        string? value = null,
        string? placeholder = null,
        string? autocomplete = null,
        Key? key = null,
        bool disabled = false,
        bool readOnly = false,
        bool required = false,
        string? min = null,
        string? max = null,
        string? step = null,
        string? pattern = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Nodes.RawInput(null)
        {
            Type = type, Value = value, Placeholder = placeholder, FieldName = name, Autocomplete = autocomplete, Key = key,
            Disabled = disabled, ReadOnly = readOnly, Required = required, Min = min, Max = max, Step = step, Pattern = pattern,
        };
    }

    /// <summary>
    /// The antiforgery token as a hidden field, so that a form that posts without script passes
    /// <see cref="CsrfMode.Token"/> mode. Put it inside every form that posts natively on a page with
    /// <see cref="PageScripts.None"/>. The kit's <c>PostForm</c> adds it for you. The page's response is marked
    /// <c>no-store</c>, because the token belongs to one viewer. In <see cref="CsrfMode.Origin"/> and
    /// <see cref="CsrfMode.Off"/> it renders nothing.
    /// </summary>
    public static Widget CsrfToken(Key? key = null) => new Nodes.CsrfToken { Key = key };

    /// <summary>
    /// A hidden input with no signal. The server owns its value, such as an idempotency ID, a revision or a marker,
    /// and the form sends it by <paramref name="name"/>.
    /// </summary>
    public static Widget HiddenInput(string name, string value, Key? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(value);
        return new Nodes.HiddenInput(name, value) { Key = key };
    }

    public static Widget RawInput(
        Signal<string> bind,
        InputType type = default,
        string? placeholder = null,
        string? name = null,
        string? autocomplete = null,
        Expr? onSubmit = null,
        Key? key = null,
        bool disabled = false,
        bool readOnly = false,
        bool required = false,
        string? min = null,
        string? max = null,
        string? step = null,
        string? pattern = null) =>
        new Nodes.RawInput(bind)
        {
            Type = type, Placeholder = placeholder, FieldName = name, Autocomplete = autocomplete, OnSubmit = onSubmit, Key = key,
            Disabled = disabled, ReadOnly = readOnly, Required = required, Min = min, Max = max, Step = step, Pattern = pattern,
        };

    /// <summary>
    /// An unstyled input whose signal holds a number, a date or a time. The signal's type picks the input type:
    /// <c>int</c>, <c>long</c>, <c>float</c>, <c>double</c> and <c>decimal</c> give <c>number</c>, <c>DateOnly</c> gives
    /// <c>date</c>, <c>TimeOnly</c> gives <c>time</c>, and <c>DateTime</c> gives <c>datetime-local</c>. Pass
    /// <paramref name="type"/> to choose another, such as <see cref="InputType.Range"/> for a number. A number input
    /// sends a number only when the signal starts with one, so give it an initial value. An empty date or time sends an
    /// empty string, which a typed signal can't read, so give those an initial value as well. <paramref name="min"/>,
    /// <paramref name="max"/> and <paramref name="step"/> take the text that the browser expects, such as <c>"2026-01-31"</c>.
    /// </summary>
    public static Widget RawValueInput<T>(
        Signal<T> bind,
        string? name = null,
        Expr? onSubmit = null,
        Key? key = null,
        bool disabled = false,
        bool readOnly = false,
        bool required = false,
        string? min = null,
        string? max = null,
        string? step = null,
        InputType type = default)
    {
        ArgumentNullException.ThrowIfNull(bind);
        var inferred = ValueInputType<T>(nameof(bind));
        return new Nodes.RawInput(new Signal<string>(bind.Name))
        {
            Type = type == default ? inferred : type, FieldName = name, OnSubmit = onSubmit, Key = key,
            Disabled = disabled, ReadOnly = readOnly, Required = required, Min = min, Max = max, Step = step,
        };
    }

    internal static InputType ValueInputType<T>(string parameterName) =>
        typeof(T) == typeof(int) || typeof(T) == typeof(long) || typeof(T) == typeof(float)
            || typeof(T) == typeof(double) || typeof(T) == typeof(decimal) ? InputType.Number
            : typeof(T) == typeof(DateOnly) ? InputType.Date
            : typeof(T) == typeof(TimeOnly) ? InputType.Time
            : typeof(T) == typeof(DateTime) ? InputType.DateTimeLocal
            : throw new ArgumentException($"The type {typeof(T)} has no matching input type. Use int, long, float, double, decimal, DateOnly, TimeOnly or DateTime.", parameterName);

    /// <summary>
    /// An unstyled file input with no signal. The browser sends the chosen files under <paramref name="name"/> when its
    /// form posts as <c>multipart/form-data</c>, and an endpoint reads them from <c>form.Files</c>. Files never go into
    /// signals. <paramref name="accept"/> takes the browser's list, such as <c>"image/*,.pdf"</c>.
    /// </summary>
    public static Widget RawFileInput(
        string name,
        string? accept = null,
        bool multiple = false,
        bool disabled = false,
        bool required = false,
        Key? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Nodes.RawFileInput(name)
        {
            Accept = accept, Multiple = multiple, Disabled = disabled, Required = required, Key = key,
        };
    }

    /// <summary>An unstyled multi-line text input bound to a signal. It takes all of the available width.</summary>
    public static Widget RawTextArea(
        string name,
        string? value = null,
        int rows = 3,
        string? placeholder = null,
        int? maxLength = null,
        bool disabled = false,
        bool readOnly = false,
        bool required = false,
        Key? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Nodes.RawTextArea(null)
        {
            Value = value, Rows = rows, Placeholder = placeholder, FieldName = name, MaxLength = maxLength,
            Disabled = disabled, ReadOnly = readOnly, Required = required, Key = key,
        };
    }

    public static Widget RawTextArea(
        Signal<string> bind,
        int rows = 3,
        string? placeholder = null,
        string? name = null,
        int? maxLength = null,
        bool disabled = false,
        bool readOnly = false,
        bool required = false,
        Key? key = null) =>
        new Nodes.RawTextArea(bind)
        {
            Rows = rows, Placeholder = placeholder, FieldName = name, MaxLength = maxLength,
            Disabled = disabled, ReadOnly = readOnly, Required = required, Key = key,
        };

    /// <summary>
    /// An unstyled native select with no signal. Its form sends the value of the chosen option by <paramref name="name"/>.
    /// <paramref name="selected"/> is the value of the option that starts chosen.
    /// </summary>
    public static Widget RawSelect(
        string name,
        IReadOnlyList<ChoiceOption> options,
        string? selected = null,
        bool disabled = false,
        bool required = false,
        Key? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(options);
        return new Nodes.RawSelect(null, options) { FieldName = name, Selected = selected, Disabled = disabled, Required = required, Key = key };
    }

    /// <summary>An unstyled native select bound to a signal that holds the value of the chosen option.</summary>
    public static Widget RawSelect(
        Signal<string> bind,
        IReadOnlyList<ChoiceOption> options,
        string? name = null,
        bool disabled = false,
        bool required = false,
        Key? key = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new Nodes.RawSelect(bind, options) { FieldName = name, Disabled = disabled, Required = required, Key = key };
    }

    /// <summary>
    /// A column of native radio buttons that share one name and no signal. Its form sends the value of the chosen radio
    /// by <paramref name="name"/>. <paramref name="selected"/> is the value of the radio that starts chosen.
    /// </summary>
    public static Widget RawRadioGroup(
        string name,
        IReadOnlyList<ChoiceOption> options,
        string? selected = null,
        string? label = null,
        bool disabled = false,
        Key? key = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(name);
        var group = Column(
            crossAxisAlignment: CrossAxisAlignment.Start,
            key: key,
            children: [.. options.Select(o => (Widget)new Nodes.RawRadio(null, name, o, disabled) { Checked = selected is not null && o.Value == selected })])
            .Attr("role", "radiogroup");
        return label is null ? group : group.Attr("aria-label", label);
    }

    /// <summary>
    /// A column of native radio buttons that share one name and one signal. The browser moves focus between the radios
    /// with the arrow keys and picks the focused one, so the group needs no script. The group name is required because
    /// it is what makes the radios one group.
    /// </summary>
    public static Widget RawRadioGroup(
        Signal<string> bind,
        IReadOnlyList<ChoiceOption> options,
        string name,
        string? label = null,
        bool disabled = false,
        Key? key = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(name);
        var group = Column(
            crossAxisAlignment: CrossAxisAlignment.Start,
            key: key,
            children: [.. options.Select(o => (Widget)new Nodes.RawRadio(bind, name, o, disabled))])
            .Attr("role", "radiogroup");
        return label is null ? group : group.Attr("aria-label", label);
    }

    /// <summary>
    /// An unstyled native dialog. Give it a key, and open it from a button with <see cref="Command.ShowModal"/>.
    /// </summary>
    public static Widget RawDialog(Key key, Widget child, DialogClosedBy closedBy = DialogClosedBy.Any) =>
        new Nodes.RawDialog(child) { ClosedBy = closedBy, Key = key };

    public static Widget RawCheckbox(Signal<bool> bind, Widget label, Key? key = null) =>
        new Nodes.RawCheckbox(bind, label) { Key = key };

    /// <summary>
    /// An unstyled native checkbox with no signal. Its form sends <paramref name="value"/>, which is <c>"true"</c> by default,
    /// under <paramref name="name"/> when the box is checked, and sends nothing when it isn't.
    /// </summary>
    public static Widget RawCheckbox(string name, Widget label, bool isChecked = false, string value = "true", Key? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(value);
        return new Nodes.RawCheckbox(null, label) { FieldName = name, Checked = isChecked, Value = value, Key = key };
    }

    /// <summary>A link that loads a document by default. Opt into patch navigation with <see cref="LinkNavigation.Datastar"/>.</summary>
    public static Widget Link(string href, Widget child, Key? key = null, LinkNavigation navigation = LinkNavigation.Document) =>
        new Nodes.Link(href, child) { Key = key, Navigation = navigation };

    /// <summary>A link to a route's URL.</summary>
    public static Widget Link(IRoute route, Widget child, Key? key = null, LinkNavigation navigation = LinkNavigation.Document) =>
        Link(route.Url, child, key, navigation);

    /// <summary>A native image. Pass an empty <paramref name="alt"/> for a decorative image.</summary>
    public static Widget Image(
        ImageSource source,
        string alt,
        ImageLoading loading = ImageLoading.Auto,
        FetchPriority fetchPriority = FetchPriority.Auto,
        Key? key = null)
    {
        if (fetchPriority == FetchPriority.High && loading == ImageLoading.Lazy)
            throw new ArgumentException("An image can't combine FetchPriority.High with ImageLoading.Lazy.", nameof(fetchPriority));
        return new Nodes.Image(source, alt) { Key = key, Loading = loading, FetchPriority = fetchPriority };
    }

    /// <summary>A native picture that tries <paramref name="sources"/> in order before using the fallback image.</summary>
    public static Widget Picture(
        ImageSource fallback,
        string alt,
        IReadOnlyList<PictureSource> sources,
        ImageLoading loading = ImageLoading.Auto,
        FetchPriority fetchPriority = FetchPriority.Auto,
        Key? key = null)
    {
        if (fetchPriority == FetchPriority.High && loading == ImageLoading.Lazy)
            throw new ArgumentException("An image can't combine FetchPriority.High with ImageLoading.Lazy.", nameof(fetchPriority));
        return new Nodes.Picture(fallback, alt, sources) { Key = key, Loading = loading, FetchPriority = fetchPriority };
    }

    /// <summary>An inline SVG drawing of a fixed size. Patch it as a whole by its key.</summary>
    public static Widget Svg(double width, double height, IReadOnlyList<SvgNode> children, string? viewBox = null, Key? key = null) =>
        new Nodes.Svg(width, height, children) { ViewBox = viewBox, Key = key };

    // Streaming

    /// <summary>
    /// A section that loads after the rest of the page. The page shows <paramref name="placeholder"/> at once, and the
    /// content replaces it when <paramref name="load"/> finishes. On a full page load, the browser gets the rest of the page
    /// first and each section as soon as it is ready. The placeholder and the content must fill the same axes.
    /// </summary>
    public static Widget Deferred(Key key, Func<CancellationToken, Task<Widget>> load, Widget placeholder, Func<Exception, Widget>? onError = null) =>
        new Nodes.Deferred(load, placeholder) { Key = key, OnError = onError };

    /// <summary>A deferred section that loads data and then builds its content from the data.</summary>
    public static Widget Deferred<T>(Key key, Func<CancellationToken, Task<T>> load, Func<T, Widget> build, Widget placeholder, Func<Exception, Widget>? onError = null) =>
        new Nodes.Deferred(async ct => build(await load(ct).ConfigureAwait(false)), placeholder) { Key = key, OnError = onError };

    // Theming

    /// <summary>Renders the child and everything inside it in one mode, whatever mode the page is in.</summary>
    public static Widget ThemeScope(ThemeValues scope, Widget child) =>
        new Nodes.Theme(child) { Data = scope.Data, IsPalette = true };

    public static Widget Theme(Brightness brightness, Widget child, Key? key = null) =>
        new Nodes.Theme(child) { Brightness = brightness, Key = key };

    /// <summary>Applies a scoped theme to the child. Register the theme with <see cref="HyperOptions.AddTheme"/> first.</summary>
    public static Widget Theme(ThemeData data, Widget child, Brightness? brightness = null, Key? key = null) =>
        new Nodes.Theme(child) { Data = data, Brightness = brightness, Key = key };

    // Client actions. Each one becomes a Datastar expression in a data-on attribute.

    // The URL goes in as a JSON literal, so a quote, a line break, @, $ or a backtick in it stays inside the string.
    // Call, Submit and Listen take a typed route. The verb helpers take a URL that has no route record.

    /// <summary>
    /// Makes one request to a route, with the route's own verb, such as
    /// <c>POST /todos/5/toggle</c>. GET and write requests omit signals by default. Use <see cref="Call(IRoute, SignalFilter)"/> to choose. Use it as an action, or inside a translated
    /// lambda, where the route is a server value. The browser never repeats a write by itself. A route whose verb isn't
    /// GET, POST, PUT, PATCH or DELETE throws.
    /// </summary>
    public static Expr Call(IRoute route) => Request(route, form: false, signals: null);

    /// <summary>Makes one request to a route with the signals that <paramref name="signals"/> names. See <see cref="Call(IRoute)"/>.</summary>
    public static Expr Call(IRoute route, SignalFilter signals)
    {
        ArgumentNullException.ThrowIfNull(signals);
        return Request(route, form: false, signals);
    }

    /// <summary>
    /// Makes one request to a route with the named fields of the form around the element, as the browser's own submit
    /// does, and without the page's signals. The browser checks the fields first and sends nothing while one is invalid. A
    /// handler reads the fields from the request's form, or from its query string for a GET route.
    /// </summary>
    public static Expr Submit(IRoute route) => Request(route, form: true, signals: null);

    /// <summary>
    /// Opens the stream of a GET route, such as a <see cref="Hyper.Patch.Stream"/> endpoint that <c>Init</c> opens. The
    /// browser closes it when the element that opened it leaves the page, for example after a link click shows another
    /// page. Use <see cref="Call(IRoute)"/> for a one-off request, because a response that replaces its own element would
    /// otherwise stop early.
    /// </summary>
    /// <param name="route">The stream. Another verb than GET throws, because a write must not be repeated.</param>
    /// <param name="reopen">
    /// Opens the stream again after every end, also after an error status, until the element leaves the page or the server
    /// answers with status 204. Datastar otherwise treats a stream that ends normally as finished, which suits a progress
    /// stream. Use this for a stream that lasts as long as its page.
    /// </param>
    public static Expr Listen(IRoute route, bool reopen = false)
    {
        _ = ClientCode.StreamVerb(route);
        return Listen(route.Url, reopen);
    }

    /// <summary>Opens the stream of a GET route with the signals that <paramref name="signals"/> names. See <see cref="Listen(IRoute, bool)"/>.</summary>
    public static Expr Listen(IRoute route, SignalFilter signals, bool reopen = false)
    {
        ArgumentNullException.ThrowIfNull(signals);
        _ = ClientCode.StreamVerb(route);
        return new($"@get({ClientJson.String(route.Url)}, {StreamOptions(reopen, signals)})");
    }

    /// <summary>Opens the stream at a URL that has no route record. See <see cref="Listen(IRoute, bool)"/>.</summary>
    public static Expr Listen(string url, bool reopen = false) =>
        new($"@get({ClientJson.String(url)}, {(reopen ? Reopen : CloseWithElement)})");

    // The URL goes in as a JSON literal, so a quote, a line break, @, $ or a backtick in it stays inside the string.
    /// <summary>Makes one GET request to a URL that has no route record. Use <see cref="Listen(string, bool)"/> for a stream.</summary>
    public static Expr Get(string url) => UrlRequest("get", url, null);
    public static Expr Get(string url, SignalFilter signals) => UrlRequest("get", url, signals);
    public static Expr Post(string url) => UrlRequest("post", url, null);
    public static Expr Post(string url, SignalFilter signals) => UrlRequest("post", url, signals);
    public static Expr Put(string url) => UrlRequest("put", url, null);
    public static Expr Put(string url, SignalFilter signals) => UrlRequest("put", url, signals);
    public static Expr Delete(string url) => UrlRequest("delete", url, null);
    public static Expr Delete(string url, SignalFilter signals) => UrlRequest("delete", url, signals);

    private static Expr UrlRequest(string verb, string url, SignalFilter? signals) =>
        new($"@{verb}({ClientJson.String(url)}{RouteOptionsText(verb, form: false, signals)})");

    private static Expr Request(IRoute route, bool form, SignalFilter? signals)
    {
        var verb = ClientCode.VerbName(route);
        return new($"@{verb}({ClientJson.String(route.Url)}{RouteOptionsText(verb, form, signals)})");
    }

    internal static string StreamOptions(bool reopen, SignalFilter signals)
    {
        var options = reopen ? Reopen : CloseWithElement;
        return signals.Option is { } filter ? options[..^1] + ", " + filter + "}" : options;
    }

    /// <summary>Datastar's options for a stream that closes with its element. The translator writes the same text.</summary>
    internal const string CloseWithElement = "{requestCancellation: 'cleanup'}";

    /// <summary>
    /// Datastar's options for a stream that also opens again after every end. The first wait is random, so that the
    /// browsers that lost one server don't all return at the same moment. The translator writes the same text.
    /// </summary>
    internal const string Reopen = "{requestCancellation: 'cleanup', retry: 'always', retryMaxCount: Infinity, retryInterval: 500 + Math.random() * 1000}";

    /// <summary>Datastar's options for requests that never retry on HTTP errors (<c>retry: 'never'</c>) or network errors (<c>retryMaxCount: 0</c>).</summary>
    internal const string NoRetry = "{retry: 'never', retryMaxCount: 0}";

    /// <summary>Datastar's options for one request, with the comma before them, or nothing when it needs none.</summary>
    internal static string RouteOptionsText(string verb, bool form, SignalFilter? signals = null)
    {
        // A form request sends its fields and no signals. Other requests send only explicitly selected signals.
        if (form) return verb == "get" ? ", {contentType: 'form'}" : ", {contentType: 'form', retry: 'never', retryMaxCount: 0}";
        var filter = (signals ?? SignalFilter.None).Option;
        if (verb == "get") return filter is null ? "" : ", {" + filter + "}";
        return filter is null ? ", " + NoRetry : ", " + NoRetry[..^1] + ", " + filter + "}";
    }

    /// <summary>
    /// A link click that fetches the page as a patch. A click with a modifier key or another button keeps the
    /// browser's own behaviour, such as opening the link in a new tab.
    /// </summary>
    internal static Expr Navigate() =>
        new("const a = evt.currentTarget; const u = new URL(a.href); " +
            "if (!evt.defaultPrevented && evt.button === 0 && !evt.metaKey && !evt.ctrlKey && !evt.shiftKey && !evt.altKey && " +
            "!a.hasAttribute('download') && (!a.target || a.target.toLowerCase() === '_self') && " +
            "(u.protocol === 'http:' || u.protocol === 'https:') && u.origin === location.origin && !u.href.includes('#')) " +
            "{ evt.preventDefault(); @get(u.href, {filterSignals: {include: /(?!)/}}) }");

    /// <summary>A raw Datastar expression. Prefer a lambda, which the generator translates and checks.</summary>
    public static Expr Js(string code) => new(code);

    /// <summary>A translated action, for any parameter that takes an <see cref="Expr"/>.</summary>
    public static Expr Js([ClientLambda] Action action) => throw ClientCode.NotTranslated();

    /// <summary>A translated value, for any parameter that takes an <see cref="Expr"/>.</summary>
    public static Expr Js<T>([ClientLambda] Func<T> value) => throw ClientCode.NotTranslated();
}
