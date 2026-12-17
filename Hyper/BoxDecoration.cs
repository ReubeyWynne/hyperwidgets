namespace Hyper;

/// <summary>Typed visual properties applied to a widget's root element.</summary>
public sealed class BoxDecoration
{
    public Color? Color { get; init; }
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
        return child;
    }
}
