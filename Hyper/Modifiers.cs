using System.Globalization;
using System.Text;

namespace Hyper;

/// <summary>
/// Datastar event modifiers. Each flag becomes a <c>__name</c> suffix on the <c>data-on</c> attribute.
/// </summary>
[Flags]
public enum EventModifiers
{
    None = 0,
    /// <summary>Listens on the window instead of the element, for example to end a drag outside it.</summary>
    Window = 1,
    /// <summary>Calls <c>preventDefault</c>, for example to stop a wheel event from scrolling the page.</summary>
    Prevent = 2,
    /// <summary>Calls <c>stopPropagation</c>.</summary>
    Stop = 4,
    /// <summary>Runs the action only the first time that the event fires.</summary>
    Once = 8,
    /// <summary>Registers a passive listener.</summary>
    Passive = 16,
    /// <summary>Listens in the capture phase.</summary>
    Capture = 32,
    /// <summary>Fires when the event happens outside the element.</summary>
    Outside = 64,
}

/// <summary>Which crossing of the viewport edge runs an <see cref="WidgetModifiers.OnIntersect(Widget, Expr, IntersectEdge, int, bool)"/> action.</summary>
public enum IntersectEdge
{
    /// <summary>Runs when the element starts to overlap the viewport, or the scroll container that clips it.</summary>
    Enter,
    /// <summary>
    /// Runs when the element stops overlapping it. The browser also reports an element that starts outside the
    /// viewport, so this action runs once at once for such an element.
    /// </summary>
    Exit,
}

/// <summary>
/// Chainable methods that add Datastar attributes, other attributes and classes to a widget's element. Each call on
/// the result of another call adds to the same attribute wrapper, so a chain stays one wrapper:
/// <code>
/// Container(key: "map", child: world)
///     .Class("map")
///     .Signals("{_x: 0, _drag: false}", ifMissing: true)
///     .On("pointerdown", Js("$_drag = true"))
///     .On("pointerup", Js("$_drag = false"), EventModifiers.Window)
/// </code>
/// The element gets the attributes in the order of the calls, which matters when one attribute uses a signal that an
/// earlier one declares.
/// </summary>
public static class WidgetModifiers
{
    public static Widget AriaHidden(this Widget child, bool hidden = true) =>
        child.Attr("aria-hidden", hidden ? "true" : "false");

    public static Widget AsStatus(this Widget child) => child.Attr("role", "status");

    public static Widget QueryContainer(this Widget child) => child.Class("hw-cq");

    /// <summary>
    /// Keeps a control at least this many screen pixels wide and tall to a finger, however small it is drawn or far a
    /// viewer is zoomed out. The control looks the same.
    /// </summary>
    public static Widget TouchTarget(this Widget child, double pixels = 46)
    {
        if (!(double.IsFinite(pixels) && pixels > 0)) throw new ArgumentOutOfRangeException(nameof(pixels));
        return child.Var("--hw-target", Css.Px(pixels)).Class("hw-touch");
    }

    public static Widget HideBelow(this Widget child, Breakpoint breakpoint)
    {
        if (breakpoint.MinWidthPx <= 0) throw new ArgumentOutOfRangeException(nameof(breakpoint));
        return child.Class($"hw-hide-below-{breakpoint.Name}");
    }

    /// <summary>Adds any attribute. A null value writes the attribute without a value.</summary>
    public static Widget Attr(this Widget child, string name, string? value = null) => Node(child).Add(name, value);

    /// <summary>Adds an attribute whose value is a Datastar expression.</summary>
    public static Widget Attr(this Widget child, string name, Expr value) => Node(child).Add(name, value.Code);

    public static Widget Part(this Widget child, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name[0] is < 'a' or > 'z' || name.Any(c => !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c != '-'))
            throw new ArgumentException("Use a lowercase part name such as dialog-body.", nameof(name));
        return child.Attr("data-hw-part", name);
    }

    /// <summary>Adds one or more space-separated CSS classes, for an app's own stylesheet rules.</summary>
    public static Widget Class(this Widget child, string names) => Node(child).AddClass(names);

    /// <summary>Adds CSS class names to an SVG shape without changing its typed geometry.</summary>
    public static SvgNode Class(this SvgNode node, string names) => node.WithAttribute("class", names, ' ');

    /// <summary>
    /// Makes the element a popover: hidden until a button's <see cref="Command.ShowPopover"/> or
    /// <see cref="Command.TogglePopover"/> opens it in the top layer. The element needs a key.
    /// </summary>
    public static Widget Popover(this Widget child, PopoverMode mode = PopoverMode.Auto) =>
        Node(child).Add("popover", mode switch { PopoverMode.Manual => "manual", PopoverMode.Hint => "hint", _ => "auto" });

    /// <summary>
    /// Sets a CSS custom property, such as <c>--ui-cols</c>, on the element. Use it to pass a value to a kit's or an
    /// app's stylesheet rules. Characters that could end the declaration become spaces, so data can't add declarations.
    /// </summary>
    public static Widget Var(this Widget child, string property, string value)
    {
        if (!property.StartsWith("--", StringComparison.Ordinal) || property.Length < 3 || Css.Ident(property) != property)
            throw new ArgumentException($"'{property}' isn't a custom property such as --ui-cols.", nameof(property));
        return new Nodes.CustomProperty(property, Css.Value(value), child);
    }

    /// <summary>Runs an action when an event fires on the element: <c>data-on:event</c>.</summary>
    public static Widget On(this Widget child, string @event, Expr action, EventModifiers modifiers = EventModifiers.None) =>
        Node(child).Add("data-on:" + @event + Suffix(modifiers), action.Code);

    /// <summary>
    /// Runs an action when the element enters or leaves the viewport: <c>data-on-intersect</c>. Datastar watches the
    /// element with one <c>IntersectionObserver</c>, which also sees the clipping of a scrolling ancestor.
    /// </summary>
    /// <param name="action">The action to run, such as a <c>Get</c> request for the next batch of a list.</param>
    /// <param name="edge">Whether the action runs on entry or on exit.</param>
    /// <param name="thresholdPercent">
    /// How much of the element must be visible before it counts as entering, from 0 (any overlap) to 100 (all of it).
    /// Datastar reads whole percentages only, so this is an integer. An exit action needs 0, because the browser
    /// reports an element as leaving only when no part of it remains visible.
    /// </param>
    /// <param name="once">Stops watching after the first run, for the lifetime of this element.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="thresholdPercent"/> is outside 0 to 100.</exception>
    /// <exception cref="ArgumentException"><paramref name="edge"/> is <see cref="IntersectEdge.Exit"/> with a threshold above 0.</exception>
    public static Widget OnIntersect(this Widget child, Expr action, IntersectEdge edge = IntersectEdge.Enter, int thresholdPercent = 0,
        bool once = false)
    {
        if (thresholdPercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(thresholdPercent), thresholdPercent, "A threshold is a percentage from 0 to 100.");
        if (edge == IntersectEdge.Exit && thresholdPercent != 0)
            throw new ArgumentException("An exit action can't have a threshold, because the browser reports an exit only when no part of the element is visible.", nameof(thresholdPercent));
        var name = "data-on-intersect" + (edge == IntersectEdge.Exit ? "__exit" : "") + (once ? "__once" : "")
            + (thresholdPercent > 0 ? "__threshold." + thresholdPercent.ToString(CultureInfo.InvariantCulture) : "");
        return Node(child).Add(name, action.Code);
    }

    /// <summary>Runs an action at a fixed interval while the element is on the page: <c>data-on-interval</c>.</summary>
    public static Widget Every(this Widget child, TimeSpan interval, Expr action) =>
        Node(child).Add($"data-on-interval__duration.{Milliseconds(interval)}ms", action.Code);

    /// <summary>Runs an action once, when the element is added to the page: <c>data-init</c>.</summary>
    public static Widget Init(this Widget child, Expr action) => Node(child).Add("data-init", action.Code);

    /// <summary>Shows the element only while an expression is true: <c>data-show</c>.</summary>
    public static Widget Show(this Widget child, Expr when) => Node(child).Add("data-show", when.Code);

    /// <summary>
    /// Declares signals with a JavaScript object literal, such as <c>{_x: 0, _drag: false}</c>: <c>data-signals</c>.
    /// With <paramref name="ifMissing"/>, a patch of the element leaves the browser's current values alone.
    /// </summary>
    public static Widget Signals(this Widget child, string objectLiteral, bool ifMissing = false) =>
        Node(child).Add(ifMissing ? "data-signals__ifmissing" : "data-signals", objectLiteral);

    /// <summary>Adds a class while an expression is true: <c>data-class:name</c>.</summary>
    public static Widget ClassWhen(this Widget child, string className, Expr when) =>
        Node(child).Add("data-class:" + className, when.Code);

    /// <summary>Applies a registered named theme while the client expression is true.</summary>
    public static Widget ThemeWhen(this Widget child, ThemeData theme, Expr when) =>
        new Nodes.ConditionalTheme(child, theme, when);

    /// <inheritdoc cref="ThemeWhen(Widget, ThemeData, Expr)"/>
    public static Widget ThemeWhen(this Widget child, ThemeData theme, [ClientLambda] Func<bool> when) => throw ClientCode.NotTranslated();

    /// <summary>Adds a class to a shape inside an SVG while an expression is true: <c>data-class:name</c>.</summary>
    public static SvgNode ClassWhen(this SvgNode node, string className, Expr when) =>
        node.WithAttribute("data-class:" + className, when.Code, ' ');

    /// <inheritdoc cref="ClassWhen(SvgNode, string, Expr)"/>
    public static SvgNode ClassWhen(this SvgNode node, string className, [ClientLambda] Func<bool> when) => throw ClientCode.NotTranslated();

    /// <summary>Keeps one CSS property equal to an expression: <c>data-style:property</c>.</summary>
    public static Widget StyleFrom(this Widget child, string property, Expr value) =>
        Node(child).Add("data-style:" + property, value.Code);

    /// <summary>Keeps one attribute equal to an expression: <c>data-attr:name</c>.</summary>
    public static Widget AttrFrom(this Widget child, string name, Expr value) =>
        Node(child).Add("data-attr:" + name, value.Code);

    // Typed overloads. The generator translates each lambda into a Datastar expression at compile time and calls the
    // Expr overload with it. Server values in a lambda go in as JSON literals. These bodies only run when the
    // generator couldn't translate the lambda, and then they throw.

    /// <summary>
    /// Declares a signals group of text values, such as counts that a stream later changes with
    /// <see cref="Patch.Signals(string, IReadOnlyDictionary{string, string?})"/>.
    /// </summary>
    public static Widget Signals(this Widget child, string group, IReadOnlyDictionary<string, string?> values, bool ifMissing = false) =>
        Node(child).Add($"data-signals:{ClientNames.Kebab(group)}{(ifMissing ? "__ifmissing" : "")}", GroupJson(values));

    private static string GroupJson(IReadOnlyDictionary<string, string?> values)
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var w = new System.Text.Json.Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            foreach (var (k, v) in values)
                if (v is null) w.WriteNull(k);
                else w.WriteString(k, v);
            w.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>
    /// Restores a browser-local signal from local storage and saves it when it changes.
    /// The signal name must start with an underscore so it stays out of requests.
    /// </summary>
    public static Widget PersistedSignals<T>(this Widget child, Signal<T> signal, T initial, string storageKey) =>
        Persist(child, ClientNames.Check(signal.Name, nameof(signal)), ClientJson.Value(initial), storageKey, nameof(signal));

    /// <summary>
    /// Restores a browser-local signals group from local storage and saves it when any property changes.
    /// The group's name must start with an underscore so it stays out of requests.
    /// </summary>
    public static Widget PersistedSignals(this Widget child, ClientSignals initial, string storageKey) =>
        Persist(child, ClientNames.Check(initial.SignalName, nameof(initial)), ClientJson.Value(initial), storageKey, nameof(initial));

    private static Widget Persist(Widget child, string name, string initialJson, string storageKey, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        if (!name.StartsWith('_')) throw new ArgumentException("Persistent signals must be browser-local.", paramName);
        var key = ClientJson.Value(storageKey);
        var kebab = ClientNames.Kebab(name);
        return Node(child)
            .Add($"data-signals:{kebab}__ifmissing", $"hyperStorage.load({key},{initialJson})")
            .Add($"data-hyper-persist:{kebab}", $$"""{"name":{{ClientJson.Value(name)}},"key":{{key}}}""");
    }

    /// <summary>
    /// Declares one signal with its initial value: <c>data-signals:name</c>. The same <see cref="Signal{T}"/> binds
    /// the input and reads the value on the server, so the name is written once.
    /// With <paramref name="ifMissing"/>, a patch of the element leaves the browser's current value alone.
    /// </summary>
    public static Widget Signals<T>(this Widget child, Signal<T> signal, T initial, bool ifMissing = false) =>
        Node(child).Add($"data-signals:{ClientNames.Kebab(signal.Name)}{(ifMissing ? "__ifmissing" : "")}", ClientJson.Value(initial));

    /// <summary>Declares a signals group with its initial values: <c>data-signals</c>.</summary>
    /// <remarks>
    /// Each group gets its own keyed attribute, such as <c>data-signals:_camera</c>, so one element can declare several.
    /// </remarks>
    public static Widget Signals(this Widget child, ClientSignals initial, bool ifMissing = false) =>
        Node(child).Add($"data-signals:{ClientNames.Kebab(initial.SignalName)}{(ifMissing ? "__ifmissing" : "")}", ClientJson.Value(initial));

    /// <summary>Runs a translated lambda when an event fires. The lambda can read the typed event object.</summary>
    public static Widget On<TEvent>(this Widget child, EventName<TEvent> @event, [ClientLambda] Action<TEvent> action,
        EventModifiers modifiers = EventModifiers.None) where TEvent : DomEvent => throw ClientCode.NotTranslated();

    /// <summary>Runs a translated lambda when an event fires.</summary>
    public static Widget On<TEvent>(this Widget child, EventName<TEvent> @event, [ClientLambda] Action action,
        EventModifiers modifiers = EventModifiers.None) where TEvent : DomEvent => throw ClientCode.NotTranslated();

    public static Widget On<TEvent>(this Widget child, EventName<TEvent> @event, Expr action,
        EventModifiers modifiers = EventModifiers.None) where TEvent : DomEvent => child.On(@event.Name, action, modifiers);

    public static Widget Every(this Widget child, TimeSpan interval, [ClientLambda] Action action) => throw ClientCode.NotTranslated();

    public static Widget Init(this Widget child, [ClientLambda] Action action) => throw ClientCode.NotTranslated();

    public static Widget OnIntersect(this Widget child, [ClientLambda] Action action, IntersectEdge edge = IntersectEdge.Enter,
        int thresholdPercent = 0, bool once = false) => throw ClientCode.NotTranslated();

    public static Widget Show(this Widget child, [ClientLambda] Func<bool> when) => throw ClientCode.NotTranslated();

    public static Widget ClassWhen(this Widget child, string className, [ClientLambda] Func<bool> when) => throw ClientCode.NotTranslated();

    public static Widget AttrFrom<T>(this Widget child, string name, [ClientLambda] Func<T> value) => throw ClientCode.NotTranslated();

    /// <summary>Keeps inline styles equal to a translated <see cref="CssStyle"/>: <c>data-style</c>.</summary>
    public static Widget Style(this Widget child, [ClientLambda] Func<CssStyle> style) => throw ClientCode.NotTranslated();

    public static Widget Style(this Widget child, Expr style) => Node(child).Add("data-style", style.Code);

    private static Nodes.Attributes Node(Widget child) => child as Nodes.Attributes ?? new Nodes.Attributes(child);

    private static string Suffix(EventModifiers modifiers)
    {
        if (modifiers == EventModifiers.None) return "";
        var sb = new StringBuilder();
        if (modifiers.HasFlag(EventModifiers.Window)) sb.Append("__window");
        if (modifiers.HasFlag(EventModifiers.Outside)) sb.Append("__outside");
        if (modifiers.HasFlag(EventModifiers.Prevent)) sb.Append("__prevent");
        if (modifiers.HasFlag(EventModifiers.Stop)) sb.Append("__stop");
        if (modifiers.HasFlag(EventModifiers.Once)) sb.Append("__once");
        if (modifiers.HasFlag(EventModifiers.Passive)) sb.Append("__passive");
        if (modifiers.HasFlag(EventModifiers.Capture)) sb.Append("__capture");
        return sb.ToString();
    }

    private static string Milliseconds(TimeSpan interval) =>
        Math.Round(interval.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
}
