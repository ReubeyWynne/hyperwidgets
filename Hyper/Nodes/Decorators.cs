using System.Collections.Immutable;

namespace Hyper.Nodes;

// Decorators render no element. They add attributes to the element that their child renders,
// like Flutter's GestureDetector and Visibility, so they never change the layout.

/// <summary>
/// Adds several attributes and classes to the child's element. The chainable methods in <see cref="WidgetModifiers"/>
/// build this node, and each call on an existing node adds to its lists instead of wrapping it again. The element
/// gets the attributes in the order of the calls.
/// </summary>
internal sealed record Attributes(Widget Child) : Widget
{
    private Key? key;

    public override Key? Key
    {
        get => key ?? Child.Key;
        init => key = value;
    }
    public ImmutableList<(string Name, string? Value)> Attrs { get; init; } = [];
    public ImmutableList<string> Classes { get; init; } = [];

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    internal override Key? RegionKey => Key ?? Child.RegionKey;
    public override Key? ElementId => Key ?? Attrs.FirstOrDefault(a => a.Name.Equals("id", StringComparison.OrdinalIgnoreCase)).Value ?? Child.ElementId;

    protected internal override void RenderCore(RenderContext ctx)
    {
        var next = key is null ? ctx : ForwardKey(ctx);
        // Factories and marked locals can wrap a hole. Coalesce the decorations with the live widget at replay.
        if ((Attrs.Count != 0 || Classes.Count != 0) && Child is HoleWidget hole && hole.Values.Kinds[hole.Index] == HoleKind.Widget)
            hole.Record(next, this);
        else
            Child.Render(next.WithRootAttrs(Attrs, Classes));
    }

    internal Attributes Add(string name, string? value)
    {
        // The element writes its own class and style attributes, and a browser ignores a second one.
        if (name.Equals("class", StringComparison.OrdinalIgnoreCase) || name.Equals("style", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Attr can't set '{name}'. Use Class, or a widget's own styling arguments.");
        return this with { Attrs = Attrs.Add((name, value)) };
    }

    internal Attributes AddClass(string names) => this with { Classes = Classes.Add(names) };
}

/// <summary>
/// Applies a theme to the child and everything inside it, through CSS inheritance. With a brightness, the subtree
/// uses that mode's half of every token. With a registered theme, the subtree uses that theme's tokens.
/// </summary>
internal sealed record Theme(Widget Child) : Widget
{
    public Brightness? Brightness { get; init; }
    public ThemeData? Data { get; init; }
    public bool IsPalette { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    internal override Key? RegionKey => Key ?? Child.RegionKey;
    public override Key? ElementId => Key ?? Child.ElementId;

    internal static string RequireRegistered(ThemeData data, RenderContext ctx)
    {
        if (data.Name is not { } name || ctx.Request.Options.FindTheme(name) is not { } registered
            || !(ReferenceEquals(registered, data) || registered == data))
            throw new InvalidOperationException(
                $"The theme '{data.Name}' isn't registered. Register it in AddHyper so that every page has its stylesheet.");
        return name;
    }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var next = ForwardKey(ctx);
        PaletteRoot? witness = null;
        if (Data is { } data)
        {
            var name = RequireRegistered(data, ctx);
            ctx.Shared.Recording?.Themes.Add(data);
            if (IsPalette)
            {
                if (next.Palette is { } prior)
                {
                    if (prior.Name != name)
                        throw ctx.Error("Two different palettes cannot decorate the same element.");
                }
                else
                {
                    witness = new PaletteRoot(name);
                    next = next.WithRootAttrs([("data-palette", name)], []).WithRootClass("hw-t-" + name)
                        with { Palette = witness };
                }
            }
            else
                next = next.WithRootClass("hw-t-" + name);
        }
        if (Brightness is { } b) next = next.WithRootClass(b == Hyper.Brightness.Dark ? "hw-dark" : "hw-light");
        Child.Render(next);
        if (witness is { Claimed: false }) throw ctx.Error("ThemeScope needs exactly one owning element.");
    }
}

internal sealed record ConditionalTheme(Widget Child, ThemeData Data, Expr When) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);
    internal override Key? RegionKey => Key ?? Child.RegionKey;
    public override Key? ElementId => Key ?? Child.ElementId;
    protected internal override void RenderCore(RenderContext ctx)
    {
        var name = Theme.RequireRegistered(Data, ctx);
        ctx.Shared.Recording?.Themes.Add(Data);
        Child.Render(ForwardKey(ctx).WithRootAttrs([("data-class:hw-t-" + name, When.Code)], []));
    }
}
