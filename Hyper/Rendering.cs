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

    /// <summary>The chain of widget names from the root, for error messages.</summary>
    public string Path { get; init; } = "";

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

    public RenderContext WithRootId(string id)
    {
        if (Root.Id is not null && Root.Id != id)
            throw Error($"Two keys ('{Root.Id}' and '{id}') apply to the same element.");
        return this with { Root = Root with { Id = id } };
    }

    public LayoutException Error(string message) => new(message, Path);

    internal StringBuilder Out => Shared.Out;
}

internal sealed record RootAttrs(
    string? Id,
    ImmutableList<(string Name, string Value)> Styles,
    ImmutableList<(string Name, string? Value)> Attrs)
{
    public static RootAttrs Empty { get; } = new(null, [], []);
}

/// <summary>State that every context in one render shares.</summary>
internal sealed class RenderShared(IReadOnlySet<string>? capture = null)
{
    public StringBuilder Out { get; } = new();
    private readonly Dictionary<object, Widget> built = new(ReferenceEqualityComparer.Instance);

    /// <summary>The keys whose HTML to record, for patches of part of a page.</summary>
    public IReadOnlySet<string>? Capture { get; } = capture;
    public Dictionary<string, string> Captured { get; } = [];

    /// <summary>
    /// Builds each component once per render. A parent asks a child whether it expands
    /// before the child renders, so the result is needed twice.
    /// </summary>
    public Widget Built(Component component, Func<Widget> build)
    {
        if (!built.TryGetValue(component, out var widget))
            built[component] = widget = build();
        return widget;
    }
}

/// <summary>Writes one HTML element.</summary>
public sealed class El
{
    private readonly RenderContext ctx;
    private readonly string tag;
    private readonly string? id;
    private readonly List<string> classes = ["w"];
    private readonly List<(string Name, string Value)> styles = [];
    private readonly List<(string Name, string? Value)> attrs = [];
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

        AddFill(ctx.Layout, fill);
        styles.AddRange(ctx.Root.Styles);
        attrs.AddRange(ctx.Root.Attrs);
    }

    /// <summary>
    /// Turns "fill this axis" into CSS. The property depends on the kind of container that the parent is,
    /// which is why widgets need the layout context and cannot render in isolation.
    /// </summary>
    private void AddFill(LayoutContext layout, (bool Width, bool Height) fill)
    {
        var flex = $"{Math.Max(layout.FlexFactor, 1)} 1 0";
        switch (layout.Parent)
        {
            case ParentKind.FlexColumn:
                if (fill.Height) Style("flex", flex);
                if (fill.Width) Style("align-self", "stretch");
                break;
            case ParentKind.FlexRow:
                if (fill.Width) Style("flex", flex);
                if (fill.Height) Style("align-self", "stretch");
                break;
            case ParentKind.Grid:
                if (fill.Width) Style("justify-self", "stretch");
                if (fill.Height) Style("align-self", "stretch");
                break;
        }
    }

    public El Class(string name) { classes.Add(name); return this; }

    public El Style(string property, string value) { styles.Add((property, value)); return this; }

    public El Attr(string name, string? value = null) { attrs.Add((name, value)); return this; }

    /// <summary>Writes the start tag.</summary>
    public void Open()
    {
        var o = ctx.Out;
        if (id is not null && ctx.Shared.Capture?.Contains(id) == true)
            start = o.Length;

        o.Append('<').Append(tag);
        if (id is not null) o.Append(" id=\"").Append(Html.Attr(id)).Append('"');
        o.Append(" class=\"").Append(Html.Attr(string.Join(' ', classes))).Append('"');
        if (styles.Count > 0)
            o.Append(" style=\"").Append(Html.Attr(string.Join(";", styles.Select(s => $"{s.Name}:{s.Value}")))).Append('"');
        foreach (var (name, value) in attrs)
        {
            o.Append(' ').Append(name);
            if (value is not null) o.Append("=\"").Append(Html.Attr(value)).Append('"');
        }
        o.Append('>');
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
        if (start >= 0) ctx.Shared.Captured[id!] = ctx.Out.ToString(start, ctx.Out.Length - start);
    }
}

internal static class Html
{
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
