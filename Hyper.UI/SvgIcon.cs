using System.Globalization;
using System.Xml;

namespace Hyper.UI;

/// <summary>
/// An icon that <see cref="Kit.Icon"/> can draw: a view box and a list of shapes. A built-in <see cref="IconName"/> converts
/// to one, and <see cref="Parse"/> turns an SVG string, such as a file from an icon set, into one. An icon library can
/// expose its icons as <see cref="SvgIcon"/> values and an app uses them wherever it uses a built-in icon.
/// </summary>
public sealed class SvgIcon
{
    private static readonly HashSet<string> Elements = ["g", "path", "circle", "ellipse", "rect", "line", "polyline", "polygon"];

    private static readonly HashSet<string> Attributes =
    [
        "d", "cx", "cy", "r", "rx", "ry", "x", "y", "width", "height", "x1", "y1", "x2", "y2", "points", "transform",
        "fill", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin", "stroke-miterlimit", "stroke-dasharray",
        "stroke-dashoffset", "fill-rule", "clip-rule", "opacity", "fill-opacity", "stroke-opacity", "vector-effect",
    ];

    private static readonly string[] RootPaint =
        ["fill", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin", "stroke-miterlimit", "fill-rule", "clip-rule"];

    /// <summary>The coordinate system of the shapes, such as <c>0 0 24 24</c>.</summary>
    public string ViewBox { get; }

    internal IReadOnlyList<SvgNode> Shapes { get; }

    private SvgIcon(string viewBox, IReadOnlyList<SvgNode> shapes)
    {
        ViewBox = viewBox;
        Shapes = shapes;
    }

    /// <summary>An icon from shapes that you build with <see cref="SvgNode"/>.</summary>
    public static SvgIcon FromShapes(string viewBox, IReadOnlyList<SvgNode> shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        return new SvgIcon(CheckViewBox(viewBox), shapes);
    }

    public static implicit operator SvgIcon(IconName icon) => new("0 0 24 24", IconShapes.Of(icon));

    /// <summary>
    /// Reads an SVG string, such as the contents of an icon file. The result keeps only plain shapes (<c>path</c>,
    /// <c>circle</c>, <c>ellipse</c>, <c>rect</c>, <c>line</c>, <c>polyline</c>, <c>polygon</c> and <c>g</c>) and their
    /// geometry and paint attributes, and it re-encodes them, so markup from any source can't add a script, a style, a
    /// link or an event handler. Anything else throws a <see cref="FormatException"/>, so a problem shows up when the
    /// icon is created and not as a missing picture. An icon that sets <c>fill</c> or <c>stroke</c> on the root element keeps
    /// them, and one that sets neither is drawn as a filled glyph in the current colour.
    /// </summary>
    public static SvgIcon Parse(string svg)
    {
        ArgumentNullException.ThrowIfNull(svg);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true };
        try
        {
            using var reader = XmlReader.Create(new StringReader(svg), settings);
            reader.MoveToContent();
            if (reader.LocalName != "svg") throw new FormatException("The icon markup must start with an <svg> element.");
            var viewBox = "0 0 24 24";
            List<(string, string)> paint = [];
            var hasPaint = false;
            for (var more = reader.MoveToFirstAttribute(); more; more = reader.MoveToNextAttribute())
            {
                if (reader.LocalName == "viewBox") viewBox = CheckViewBox(reader.Value);
                else if (reader.NamespaceURI.Length == 0 && Array.IndexOf(RootPaint, reader.LocalName) >= 0)
                {
                    paint.Add((reader.LocalName, CheckValue(reader.LocalName, reader.Value)));
                    hasPaint |= reader.LocalName is "fill" or "stroke";
                }
            }
            reader.MoveToElement();
            if (!hasPaint) paint.AddRange([("fill", "currentColor"), ("stroke", "none")]);
            var shapes = reader.IsEmptyElement ? [] : ReadChildren(reader);
            return new SvgIcon(viewBox, [SvgNode.Group(shapes, paint.ToArray())]);
        }
        catch (XmlException e)
        {
            throw new FormatException("The icon markup is not valid XML: " + e.Message, e);
        }
    }

    private static List<SvgNode> ReadChildren(XmlReader reader)
    {
        var nodes = new List<SvgNode>();
        var depth = reader.Depth;
        while (reader.Read() && reader.Depth > depth)
        {
            if (reader.NodeType != XmlNodeType.Element) continue;
            if (reader.NamespaceURI.Length != 0 && reader.NamespaceURI != "http://www.w3.org/2000/svg")
                throw new FormatException($"The icon contains the element <{reader.Name}> from another namespace.");
            var tag = reader.LocalName;
            if (!Elements.Contains(tag)) throw new FormatException($"The icon contains <{tag}>, which isn't a plain shape.");
            var attrs = new List<(string, string)>();
            for (var more = reader.MoveToFirstAttribute(); more; more = reader.MoveToNextAttribute())
            {
                if (reader.Prefix is "xmlns" || reader.Name is "xmlns") continue;
                if (reader.NamespaceURI.Length != 0 || !Attributes.Contains(reader.LocalName))
                    throw new FormatException($"The icon's <{tag}> has the attribute '{reader.Name}', which isn't allowed.");
                attrs.Add((reader.LocalName, CheckValue(reader.LocalName, reader.Value)));
            }
            reader.MoveToElement();
            var children = reader.IsEmptyElement ? [] : ReadChildren(reader);
            nodes.Add(SvgNode.El(tag, attrs, children));
        }
        return nodes;
    }

    private static string CheckValue(string name, string value)
    {
        if (value.Contains("url(", StringComparison.OrdinalIgnoreCase) || value.Contains("javascript:", StringComparison.OrdinalIgnoreCase))
            throw new FormatException($"The icon attribute '{name}' can't refer to another resource.");
        return value;
    }

    private static string CheckViewBox(string viewBox)
    {
        var parts = viewBox.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4 || parts.Any(p => !double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n)))
            throw new FormatException("An icon's viewBox needs four numbers, such as '0 0 24 24'.");
        if (double.Parse(parts[2], CultureInfo.InvariantCulture) <= 0 || double.Parse(parts[3], CultureInfo.InvariantCulture) <= 0)
            throw new FormatException("An icon's viewBox needs a positive width and height.");
        return string.Join(' ', parts);
    }
}
