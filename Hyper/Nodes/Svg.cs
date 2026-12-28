using System.Globalization;
using System.Text;

namespace Hyper.Nodes
{

/// <summary>
/// An inline SVG drawing. The drawing has a fixed size in CSS pixels, like an image, and its shapes are typed
/// <see cref="SvgNode"/> records, so every attribute and text is escaped. Patch the drawing by its key, or a shape
/// inside it by its <c>id</c> attribute. A patch sends a shape in the SVG namespace, so the browser parses it as SVG.
/// </summary>
internal sealed record Svg(double Width, double Height, IReadOnlyList<SvgNode> Children) : Widget
{
    /// <summary>The coordinate system of the shapes, such as <c>0 0 100 50</c>. Without one, a unit is one CSS pixel.</summary>
    public string? ViewBox { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var el = ctx.FastElement("svg", Key, ctx.Layout.Fill((false, false)));
        el.Attr("xmlns", "http://www.w3.org/2000/svg");
        el.Attr("width", SvgNode.Num(Width));
        el.Attr("height", SvgNode.Num(Height));
        if (ViewBox is not null) el.Attr("viewBox", ViewBox);
        el.Open();
        foreach (var child in Children) child.Write(ctx.Out, ctx.Shared);
        el.Close();
    }
}

}

namespace Hyper
{
public enum StrokeCap { Butt, Round, Square }
public enum StrokeJoin { Miter, Round, Bevel }

/// <summary>A stroke colour and width in SVG user units.</summary>
public readonly struct Stroke
{
    public Color Color { get; }
    public double Width { get; }

    public StrokeCap Cap { get; }
    public StrokeJoin Join { get; }
    private readonly string? dashArray;

    public Stroke(Color color, double width = 1, StrokeCap cap = StrokeCap.Butt, StrokeJoin join = StrokeJoin.Miter, params double[] dashes)
    {
        if (!double.IsFinite(width) || width < 0)
            throw new ArgumentOutOfRangeException(nameof(width), width, "Stroke width must be finite and nonnegative.");
        Color = color;
        Width = width;
        Cap = cap;
        Join = join;
        ArgumentNullException.ThrowIfNull(dashes);
        if (dashes.Any(d => !double.IsFinite(d) || d < 0))
            throw new ArgumentOutOfRangeException(nameof(dashes));
        dashArray = dashes.Length == 0 ? null : string.Join(" ", dashes.Select(d => d.ToString(CultureInfo.InvariantCulture)));
    }

    internal (string Name, string Value)[] Attributes(Color? fill = null)
    {
        List<(string, string)> attrs = [("stroke", Color.Css), ("stroke-width", Width.ToString(CultureInfo.InvariantCulture))];
        if (fill is { } paint) attrs.Add(("fill", paint.Css));
        if (Cap != StrokeCap.Butt) attrs.Add(("stroke-linecap", Cap == StrokeCap.Round ? "round" : "square"));
        if (Join != StrokeJoin.Miter) attrs.Add(("stroke-linejoin", Join == StrokeJoin.Round ? "round" : "bevel"));
        if (dashArray is not null) attrs.Add(("stroke-dasharray", dashArray));
        return attrs.ToArray();
    }
}

/// <summary>One shape or group in an SVG drawing.</summary>
public abstract record SvgNode
{
    internal abstract void Write(HtmlBuffer o, RenderShared? shared);

    /// <summary>Adds to an attribute's value, such as another class name.</summary>
    internal SvgNode WithAttribute(string name, string value, char separator)
    {
        if (this is not SvgElement element) throw new ArgumentException("A frozen drawing can't be changed.");
        var attrs = element.Attrs.ToList();
        var at = attrs.FindIndex(a => a.Name == name);
        if (at < 0) attrs.Add((name, value));
        else attrs[at] = (name, attrs[at].Value.TrimEnd(separator) + separator + value);
        return element with { Attrs = attrs };
    }

    internal static string Num(double value) =>
        Math.Round(value, 2).ToString(CultureInfo.InvariantCulture);

    /// <summary>An element with attributes, child shapes and optional text.</summary>
    public static SvgNode El(string tag, IReadOnlyList<(string Name, string Value)> attrs, IReadOnlyList<SvgNode>? children = null, string? text = null) =>
        new SvgElement(tag, attrs, children ?? [], text);

    public static SvgNode Group(IReadOnlyList<SvgNode> children, params (string Name, string Value)[] attrs) =>
        new SvgElement("g", attrs, children, null);

    public static SvgNode Path(string d, params (string Name, string Value)[] attrs) =>
        new SvgElement("path", [("d", d), .. attrs], [], null);

    public static SvgNode Polygon(IEnumerable<(double X, double Y)> points, params (string Name, string Value)[] attrs) =>
        new SvgElement("polygon", [("points", Points(points)), .. attrs], [], null);

    public static SvgNode Line(double x1, double y1, double x2, double y2, params (string Name, string Value)[] attrs) =>
        new SvgElement("line", [("x1", Num(x1)), ("y1", Num(y1)), ("x2", Num(x2)), ("y2", Num(y2)), .. attrs], [], null);

    public static SvgNode Line(double x1, double y1, double x2, double y2, Stroke stroke) =>
        Line(x1, y1, x2, y2, stroke.Attributes());

    public static SvgNode Path(string d, Stroke stroke, Color? fill = null) =>
        Path(d, stroke.Attributes(fill));

    public static SvgNode Circle(double cx, double cy, double r, Stroke stroke, Color? fill = null) =>
        Circle(cx, cy, r, stroke.Attributes(fill));

    public static SvgNode Polygon(IEnumerable<(double X, double Y)> points, Stroke stroke, Color? fill = null) =>
        Polygon(points, stroke.Attributes(fill));

    /// <summary>A rectangle with a stroke and a fill. A radius above 0 rounds the corners.</summary>
    public static SvgNode Rect(double x, double y, double width, double height, Stroke stroke, Color? fill = null, double radius = 0) =>
        Rect(x, y, width, height, radius > 0 ? [("rx", Num(radius)), .. stroke.Attributes(fill)] : stroke.Attributes(fill));

    public static SvgNode Circle(double cx, double cy, double r, params (string Name, string Value)[] attrs) =>
        new SvgElement("circle", [("cx", Num(cx)), ("cy", Num(cy)), ("r", Num(r)), .. attrs], [], null);

    public static SvgNode Rect(double x, double y, double width, double height, params (string Name, string Value)[] attrs) =>
        new SvgElement("rect", [("x", Num(x)), ("y", Num(y)), ("width", Num(width)), ("height", Num(height)), .. attrs], [], null);

    public static SvgNode Text(double x, double y, string text, params (string Name, string Value)[] attrs) =>
        new SvgElement("text", [("x", Num(x)), ("y", Num(y)), .. attrs], [], text);

    /// <summary>
    /// Shapes that never change, such as terrain, encoded once. Rendering a frozen node copies the stored bytes,
    /// so a large static drawing costs a memory copy per render.
    /// </summary>
    public static SvgNode Freeze(IReadOnlyList<SvgNode> children)
    {
        var buffer = new HtmlBuffer(64 * 1024);
        try
        {
            foreach (var child in children) child.Write(buffer, null);
            return new FrozenSvg(buffer.ToArray(0, buffer.Length));
        }
        finally
        {
            buffer.Dispose();
        }
    }

    public static string Points(IEnumerable<(double X, double Y)> points)
    {
        var sb = new StringBuilder();
        foreach (var (x, y) in points)
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(Num(x)).Append(',').Append(Num(y));
        }
        return sb.ToString();
    }
}

internal sealed record SvgElement(string Tag, IReadOnlyList<(string Name, string Value)> Attrs, IReadOnlyList<SvgNode> Children, string? Content) : SvgNode
{
    internal override void Write(HtmlBuffer o, RenderShared? shared)
    {
        // A shape with an id can be patched on its own, in the SVG namespace.
        string? id = null;
        foreach (var (name, value) in Attrs) if (name == "id") id = value;
        var start = id is not null && shared?.ShouldCapture(id) == true ? o.Length : -1;
        WriteElement(o, shared);
        if (start >= 0)
        {
            shared!.AddCaptured(id!, start);
            shared.SvgCaptured.Add(id!);
        }
    }

    private void WriteElement(HtmlBuffer o, RenderShared? shared)
    {
        o.Append('<').Append(Tag);
        for (var i = 0; i < Attrs.Count; i++)
        {
            var (name, value) = Attrs[i];
            Html.AppendAttr(o.Append(' ').Append(name).AppendUtf8("=\""u8), value).Append('"');
        }
        if (Children.Count == 0 && Content is null)
        {
            o.AppendUtf8("/>"u8);
            return;
        }
        o.Append('>');
        if (Content is not null) Html.AppendText(o, Content);
        for (var i = 0; i < Children.Count; i++) Children[i].Write(o, shared);
        o.AppendUtf8("</"u8).Append(Tag).Append('>');
    }
}

internal sealed record FrozenSvg(byte[] Utf8) : SvgNode
{
    internal override void Write(HtmlBuffer o, RenderShared? shared) => o.AppendUtf8(Utf8);
}
}
