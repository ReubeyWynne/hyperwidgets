using System.Collections.Immutable;
using System.Text;

namespace Hyper;

/// <summary>
/// Everything a widget needs while it renders: the output, the constraints from its parent,
/// and any attributes that wrapper widgets want on the next element.
/// </summary>
public sealed record RenderContext
{
    internal RenderShared Shared { get; init; } = null!;
    public required BuildContext Build { get; init; }
    public LayoutContext Layout { get; init; } = LayoutContext.Viewport;
    internal RootAttrs Root { get; init; } = RootAttrs.Empty;

    internal PathNode? Node { get; init; }

    /// <summary>
    /// The chain of widget names from the root, for error messages. It is built only when something asks for it,
    /// because building it for every widget costs time and memory in proportion to the depth.
    /// </summary>
    public string Path => Node?.ToString() ?? "";

    /// <summary>Starts an element. The element takes the fill styles and any pending root attributes.</summary>
    public El Element(string tag, string? key, (bool Width, bool Height) fill) => new(this, tag, key, fill);

    /// <summary>A context for a child element: new constraints and no pending root attributes.</summary>
    public RenderContext Child(LayoutContext layout) => this with { Layout = layout, Root = RootAttrs.Empty };

    /// <summary>Adds a style to the next element that renders, for wrapper widgets that render no element.</summary>
    public RenderContext WithRootStyle(string property, string value) =>
        this with { Root = Root with { Styles = Root.Styles.Add((property, value)) } };

    /// <summary>Adds an attribute to the next element that renders.</summary>
    public RenderContext WithRootAttr(string name, string? value) =>
        this with { Root = Root with { Attrs = Root.Attrs.Add((name, value)) } };

    /// <summary>Adds attributes and classes to the next element that renders, in one step.</summary>
    internal RenderContext WithRootAttrs(ImmutableList<(string Name, string? Value)> attrs, ImmutableList<string> classes) =>
        attrs.Count == 0 && classes.Count == 0
            ? this
            : this with { Root = Root with { Attrs = Root.Attrs.AddRange(attrs), Classes = Root.Classes.AddRange(classes) } };

    /// <summary>Adds a class to the next element that renders.</summary>
    public RenderContext WithRootClass(string name) =>
        this with { Root = Root with { Classes = Root.Classes.Add(name) } };

    public RenderContext WithRootId(string id)
    {
        if (Root.Id is not null && Root.Id != id)
            throw Error($"Two keys ('{Root.Id}' and '{id}') apply to the same element.");
        return this with { Root = Root with { Id = id } };
    }

    public LayoutException Error(string message) => new(message, Path);

    internal HtmlBuffer Out => Shared.Out;
}

/// <summary>One step in the chain of widgets from the root. Names are only read when a layout error needs them.</summary>
internal sealed class PathNode(Widget widget, PathNode? parent)
{
    public PathNode? Parent { get; } = parent;

    public override string ToString()
    {
        var names = new List<string>();
        for (var n = this; n is not null; n = n.Parent) names.Add(n.widget.DisplayName);
        names.Reverse();
        return string.Join(" > ", names);
    }

    private readonly Widget widget = widget;
}

internal sealed record RootAttrs(
    string? Id,
    ImmutableList<(string Name, string Value)> Styles,
    ImmutableList<(string Name, string? Value)> Attrs,
    ImmutableList<string> Classes)
{
    public static RootAttrs Empty { get; } = new(null, [], [], []);
}

/// <summary>State that every context in one render shares.</summary>
internal sealed class RenderShared(IReadOnlySet<string>? capture = null)
{
    /// <summary>The rendered HTML. The code that renders the tree disposes it once the HTML has been written.</summary>
    public HtmlBuffer Out { get; } = new();
    // Rendering never awaits, so one thread renders one tree at a time. The caches are reused by the next render
    // on the same thread, which keeps their storage off the large object heap after the first big page.
    [ThreadStatic] private static Dictionary<object, Widget>? spareBuilt;
    [ThreadStatic] private static Dictionary<object, (bool, bool)>? spareExpands;

    private readonly Dictionary<object, Widget> built =
        Interlocked.Exchange(ref spareBuilt, null) ?? new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<object, (bool, bool)> expands =
        Interlocked.Exchange(ref spareExpands, null) ?? new(ReferenceEqualityComparer.Instance);

    /// <summary>Hands the caches to the next render on this thread. Call once, when the tree has rendered.</summary>
    public void ReleaseCaches()
    {
        built.Clear();
        expands.Clear();
        var pool = spareValueObjects ??= new Stack<TemplateValues>();
        foreach (var v in values.Values)
        {
            v.Reset();
            if (pool.Count < 256) pool.Push(v);
        }
        values.Clear();
        spareBuilt = built;
        spareExpands = expands;
        spareValues = values;
    }

    public (bool Width, bool Height) Expands(Widget widget, RenderContext ctx)
    {
        if (!expands.TryGetValue(widget, out var result))
            expands[widget] = result = widget.Expands(ctx);
        return result;
    }

    private readonly Stack<List<(string, string)>> stylePool = new();
    private readonly Stack<List<(string, string?)>> attrPool = new();
    private readonly Stack<List<string>> classPool = new();

    public List<(string, string)> RentStyles() => stylePool.TryPop(out var list) ? list : new(4);
    public List<(string, string?)> RentAttrs() => attrPool.TryPop(out var list) ? list : new(2);
    public List<string> RentClasses() => classPool.TryPop(out var list) ? list : new(4);

    public void Return(List<(string, string)> styles, List<(string, string?)> attrs, List<string> classes)
    {
        styles.Clear();
        attrs.Clear();
        classes.Clear();
        stylePool.Push(styles);
        attrPool.Push(attrs);
        classPool.Push(classes);
    }

    /// <summary>
    /// When set, records the context in which each captured key's outermost widget rendered, so that a live stream can
    /// later render that widget alone in the same layout.
    /// </summary>
    public Dictionary<string, RenderContext>? Contexts { get; init; }

    /// <summary>
    /// Records the context that a keyed container gives its children, so that a live list can render a new item alone
    /// even when the list was empty in the last full render.
    /// </summary>
    public void RecordItems(string? id, RenderContext childContext)
    {
        if (Contexts is { } contexts && id is not null && Capture!.Contains(id))
            contexts.TryAdd(ItemsKey(id), childContext with { Node = null });
    }

    /// <summary>The key under which <see cref="RecordItems"/> stores a container's child context. No element id holds a NUL.</summary>
    public static string ItemsKey(string id) => id + "\0items";

    /// <summary>The keys whose HTML to record, for patches of part of a page.</summary>
    public IReadOnlySet<string>? Capture { get; } = capture;
    public Dictionary<string, byte[]> Captured { get; } = [];

    /// <summary>Where each captured element starts and ends in <see cref="Out"/>, so that deferred sections inside it can be found.</summary>
    public Dictionary<string, (int Start, int End)> CapturedRanges { get; } = [];

    public void AddCaptured(string id, int start)
    {
        Captured[id] = Out.ToArray(start, Out.Length - start);
        CapturedRanges[id] = (start, Out.Length);
    }

    /// <summary>Captured ids that belong to SVG shapes. A patch must send them in the SVG namespace.</summary>
    public HashSet<string> SvgCaptured { get; } = [];

    /// <summary>The deferred sections whose placeholders this render wrote, in the order of the output.</summary>
    public List<PendingSection> Pending { get; } = [];

    /// <summary>
    /// Builds each component once per render. A parent asks a child whether it expands
    /// before the child renders, so the result is needed twice.
    /// </summary>
    public Widget Built(Component component, BuildContext context)
    {
        if (!built.TryGetValue(component, out var widget))
            built[component] = widget = component.BuildFor(context);
        return widget;
    }

    /// <summary>Set while a template records. Hole widgets and element ids report to it.</summary>
    public Recording? Recording { get; init; }

    [ThreadStatic] private static Dictionary<object, TemplateValues>? spareValues;
    [ThreadStatic] private static Stack<TemplateValues>? spareValueObjects;

    private readonly Dictionary<object, TemplateValues> values =
        Interlocked.Exchange(ref spareValues, null) ?? new(ReferenceEqualityComparer.Instance);

    /// <summary>Evaluates a templated component's data once per render, because both expansion and rendering need it.</summary>
    public TemplateValues Values(Component component, ITemplated templated, BuildContext context)
    {
        if (!values.TryGetValue(component, out var result))
        {
            result = (spareValueObjects ??= new Stack<TemplateValues>()).TryPop(out var spare) ? spare : new TemplateValues();
            templated.Evaluate(context, result);
            values[component] = result;
        }
        return result;
    }
}

/// <summary>Writes one HTML element.</summary>
public sealed class El
{
    private readonly RenderContext ctx;
    private readonly string tag;
    private readonly string? id;
    // Rented from the render's pool when the element opens, and returned as soon as the start tag is written,
    // so that a render needs only as many lists as its deepest chain of elements that are building at once.
    private readonly List<string> classes;
    private readonly List<(string Name, string Value)> styles;
    private readonly List<(string Name, string? Value)> attrs;
    private int start = -1;

    internal El(RenderContext ctx, string tag, string? key, (bool Width, bool Height) fill)
    {
        this.ctx = ctx;
        this.tag = tag;
        id = key;
        if (ctx.Root.Id is { } rootId)
        {
            if (id is not null && id != rootId)
                throw ctx.Error($"Two keys ('{rootId}' and '{id}') apply to the same element.");
            id = rootId;
        }

        classes = ctx.Shared.RentClasses();
        styles = ctx.Shared.RentStyles();
        attrs = ctx.Shared.RentAttrs();
        AddFill(ctx.Layout, fill);
        styles.AddRange(ctx.Root.Styles);
        attrs.AddRange(ctx.Root.Attrs);
        foreach (var name in ctx.Root.Classes) Class(name);
    }

    /// <summary>
    /// Turns "fill this axis" into CSS classes in <c>@layer hw.layout</c>. The class depends on the kind of container
    /// that the parent is, which is why widgets need the layout context and cannot render in isolation.
    /// </summary>
    private void AddFill(LayoutContext layout, (bool Width, bool Height) fill)
    {
        switch (layout.Parent)
        {
            case ParentKind.FlexColumn:
                if (fill.Height) AddFlex(layout.FlexFactor, FlexFit.Tight);
                else if (layout.FlexFactor > 0 && layout.FlexFit == FlexFit.Loose) AddFlex(layout.FlexFactor, FlexFit.Loose);
                if (fill.Width) Class("hw-as-s");
                break;
            case ParentKind.FlexRow:
                if (fill.Width) AddFlex(layout.FlexFactor, FlexFit.Tight);
                else if (layout.FlexFactor > 0 && layout.FlexFit == FlexFit.Loose) AddFlex(layout.FlexFactor, FlexFit.Loose);
                if (fill.Height) Class("hw-as-s");
                break;
            case ParentKind.Grid:
                if (fill.Width) Class("hw-js-s");
                if (fill.Height) Class("hw-as-s");
                break;
        }
    }

    private void AddFlex(int factor, FlexFit fit)
    {
        if (fit == FlexFit.Loose)
        {
            if (factor <= 1) Class("hw-fa");
            else Style("flex", $"0 {factor} auto");
            return;
        }
        if (factor <= 1) Class("hw-f1");
        else Style("flex", $"{factor} 1 0");
    }

    public El Class(string name)
    {
        if (!string.IsNullOrEmpty(name)) classes.Add(name);
        return this;
    }

    public El Style(string property, string value) { styles.Add((property, value)); return this; }

    public El Attr(string name, string? value = null) { attrs.Add((name, value)); return this; }

    /// <summary>Writes the start tag.</summary>
    public void Open()
    {
        var o = ctx.Out;
        if (id is not null && ctx.Shared.Capture?.Contains(id) == true)
            start = o.Length;

        o.Append('<').Append(tag);
        if (id is not null)
        {
            Html.AppendAttr(o.Append(" id=\""), id).Append('"');
            ctx.Shared.Recording?.Ids.Add(id);
        }
        o.Append(" class=\"w");
        for (var i = 0; i < classes.Count; i++)
            Html.AppendAttr(o.Append(' '), classes[i]);
        o.Append('"');
        if (styles.Count > 0)
        {
            o.Append(" style=\"");
            for (var i = 0; i < styles.Count; i++)
            {
                if (i > 0) o.Append(';');
                Html.AppendAttr(o.Append(styles[i].Name).Append(':'), styles[i].Value);
            }
            o.Append('"');
        }
        foreach (var (name, value) in attrs)
        {
            o.Append(' ').Append(name);
            if (value is not null) Html.AppendAttr(o.Append("=\""), value).Append('"');
        }
        o.Append('>');

        ctx.Shared.Return(styles, attrs, classes);
    }

    /// <summary>Writes a void element such as <c>input</c>, which has no end tag.</summary>
    public void OpenVoid()
    {
        Open();
        EndCapture();
    }

    public void Close()
    {
        ctx.Out.Append("</").Append(tag).Append('>');
        EndCapture();
    }

    private void EndCapture()
    {
        if (start >= 0) ctx.Shared.AddCaptured(id!, start);
    }
}

internal static class Html
{
    /// <summary>Appends an attribute value with escaping, without creating an escaped copy of the string.</summary>
    public static HtmlBuffer AppendAttr(HtmlBuffer sb, string value)
    {
        var span = value.AsSpan();
        while (true)
        {
            var i = span.IndexOfAny("&<>\"");
            if (i < 0) return sb.Append(span);
            sb.Append(span[..i]).Append(span[i] switch { '&' => "&amp;", '<' => "&lt;", '>' => "&gt;", _ => "&quot;" });
            span = span[(i + 1)..];
        }
    }

    public static HtmlBuffer AppendText(HtmlBuffer sb, string value)
    {
        var span = value.AsSpan();
        while (true)
        {
            var i = span.IndexOfAny("&<>");
            if (i < 0) return sb.Append(span);
            sb.Append(span[..i]).Append(span[i] switch { '&' => "&amp;", '<' => "&lt;", _ => "&gt;" });
            span = span[(i + 1)..];
        }
    }

    public static string Attr(string value) => Escape(value, attribute: true);

    public static string Text(string value) => Escape(value, attribute: false);

    private static string Escape(string value, bool attribute)
    {
        if (value.AsSpan().IndexOfAny("&<>\"") < 0) return value;
        var sb = new StringBuilder(value.Length + 16);
        foreach (var c in value)
        {
            sb.Append(c switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' when attribute => "&quot;",
                _ => c.ToString(),
            });
        }
        return sb.ToString();
    }
}
