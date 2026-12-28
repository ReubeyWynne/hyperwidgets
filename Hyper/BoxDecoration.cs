namespace Hyper;

public sealed class BoxShadow
{
    public Color Color { get; }
    public double X { get; }
    public double Y { get; }
    public double Blur { get; }
    public double Spread { get; }
    public bool Inset { get; }

    public BoxShadow(Color color, double x = 0, double y = 0, double blur = 0, double spread = 0, bool inset = false)
    {
        if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x));
        if (!double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(y));
        if (!double.IsFinite(blur) || blur < 0) throw new ArgumentOutOfRangeException(nameof(blur));
        if (!double.IsFinite(spread)) throw new ArgumentOutOfRangeException(nameof(spread));
        (Color, X, Y, Blur, Spread, Inset) = (color, x, y, blur, spread, inset);
    }

    private readonly (Length X, Length Y, Length Blur, Length Spread)? lengths;

    /// <summary>A shadow whose offsets and blur are lengths, such as theme tokens, so that a theme can reshape it.</summary>
    public BoxShadow(Color color, Length x, Length y, Length blur, Length spread = default, bool inset = false)
    {
        (Color, Inset) = (color, inset);
        lengths = (x, y, blur, spread);
    }

    internal string Value => (Inset ? "inset " : "") + (lengths is var (x, y, blur, spread)
        ? $"{x.Css} {y.Css} {blur.Css} {spread.Css} {Color.Css}"
        : $"{Css.Px(X)} {Css.Px(Y)} {Css.Px(Blur)} {Css.Px(Spread)} {Color.Css}");

    // drop-shadow() takes no spread and no inset, and the browser drops the whole filter if it gets one.
    internal string DropShadow => Inset || Spread != 0 || lengths is { Spread.IsZero: false }
        ? throw new ArgumentException("A glow takes no spread and can't be inset.")
        : lengths is var (x, y, blur, _)
            ? $"drop-shadow({x.Css} {y.Css} {blur.Css} {Color.Css})"
            : $"drop-shadow({Css.Px(X)} {Css.Px(Y)} {Css.Px(Blur)} {Color.Css})";
}

/// <summary>Typed visual properties applied to a widget's root element.</summary>
public sealed class BoxDecoration
{
    public Color? Color { get; init; }
    public BoxShadow? Shadow { get; init; }
    public Radius? Radius { get; init; }
    public EdgeInsets? Padding { get; init; }
    public Length? MinWidth { get; init; }
    public BorderSide? BottomBorder { get; init; }
    public BorderSide? Outline { get; init; }
}

public static class DecorationExtensions
{
    public static Widget Decorate(this Widget child, BoxDecoration decoration)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(decoration);
        if (decoration.Color is { } color) child = new Nodes.CustomProperty("background-color", color.Css, child);
        if (decoration.Radius is { } radius) child = new Nodes.CustomProperty("border-radius", radius.Css, child);
        if (decoration.Padding is { } padding) child = new Nodes.CustomProperty("padding", padding.Css, child);
        if (decoration.MinWidth is { } width) child = new Nodes.CustomProperty("min-width", width.Css, child);
        if (decoration.BottomBorder is { } border) child = new Nodes.CustomProperty("border-bottom", border.Css, child);
        if (decoration.Outline is { } outline) child = new Nodes.CustomProperty("outline", outline.Css, child);
        if (decoration.Shadow is { } shadow) child = new Nodes.CustomProperty("box-shadow", shadow.Value, child);
        return child;
    }
}
