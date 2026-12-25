namespace Hyper;

/// <summary>Logical coordinates shared by a responsive SVG and independently keyed HTML widgets.</summary>
public sealed class CoordinateSpace
{
    public double Width { get; }
    public double Height { get; }

    public CoordinateSpace(double width, double height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (!double.IsFinite(width)) throw new ArgumentOutOfRangeException(nameof(width));
        if (!double.IsFinite(height)) throw new ArgumentOutOfRangeException(nameof(height));
        Width = width;
        Height = height;
    }

    public Widget Scene(IReadOnlyList<SvgNode> drawing, IReadOnlyList<Widget> children, Key? key = null) =>
        Widgets.Stack([
            Widgets.Svg(Width, Height, drawing, FormattableString.Invariant($"0 0 {Width} {Height}")).Class("hw-scene-art"),
            .. children,
        ], key: key).Class("hw-scene");

    public Widget Follow(PathGeometry path, double progress, Widget child, bool orient = false, Key? key = null)
    {
        var (x, y, angle) = path.Sample(progress);
        return Place(x, y, orient ? child.Transform(rotation: angle) : child, key: key);
    }

    /// <summary>A length of this many scene units. It needs the scene to have <c>QueryContainer()</c>.</summary>
    public Length Units(double value) => Length.Cqi(value / Width * 100);

    /// <summary>Places a child at a point of the scene, and gives it a size in scene units when you pass one.</summary>
    public Widget Place(double x, double y, Widget child, Alignment anchor = default, Key? key = null,
        double? width = null, double? height = null)
    {
        if (width is { } w && !(double.IsFinite(w) && w >= 0)) throw new ArgumentOutOfRangeException(nameof(width));
        if (height is { } h && !(double.IsFinite(h) && h >= 0)) throw new ArgumentOutOfRangeException(nameof(height));
        if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x));
        if (!double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(y));
        if (!double.IsFinite(anchor.X) || !double.IsFinite(anchor.Y))
            throw new ArgumentOutOfRangeException(nameof(anchor));
        return new Nodes.Positioned(child)
        {
            Left = Length.Percent(x / Width * 100),
            Top = Length.Percent(y / Height * 100),
            Anchor = anchor,
            Key = key,
            Width = width is { } wide ? Length.Percent(wide / Width * 100) : null,
            Height = height is { } tall ? Length.Percent(tall / Height * 100) : null,
        };
    }
}
