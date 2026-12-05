using System.Collections.Immutable;

namespace Hyper.Nodes;

// Decorators render no element. They add attributes to the element that their child renders,
// like Flutter's GestureDetector and Visibility, so they never change the layout.

/// <summary>Runs an action when an event fires on the child, like Flutter's GestureDetector.</summary>
public sealed record On(string Event, Expr Action, Widget Child) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx) =>
        Child.Render(ForwardKey(ctx).WithRootAttr($"data-on:{Event}", Action.Code));
}

/// <summary>Shows the child only while an expression is true. Datastar evaluates it in the browser.</summary>
public sealed record Show(Expr When, Widget Child) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx) =>
        Child.Render(ForwardKey(ctx).WithRootAttr("data-show", When.Code));
}

/// <summary>Adds any attribute to the child's element. This is the escape hatch for other Datastar attributes.</summary>
public sealed record Attribute(string AttrName, string? Value, Widget Child) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        // The element writes its own class and style attributes, and a browser ignores a second one.
        if (AttrName.Equals("class", StringComparison.OrdinalIgnoreCase) || AttrName.Equals("style", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Attribute can't set '{AttrName}'. Use the Class widget, or a widget's own styling arguments.");
        Child.Render(ForwardKey(ctx).WithRootAttr(AttrName, Value));
    }
}

/// <summary>
/// Adds several attributes and classes to the child's element. The chainable methods in <see cref="WidgetModifiers"/>
/// build this node, and each call on an existing node adds to its lists instead of wrapping it again. The element
/// gets the attributes in the order of the calls.
/// </summary>
public sealed record Attributes(Widget Child) : Widget
{
    public ImmutableList<(string Name, string? Value)> Attrs { get; init; } = [];
    public ImmutableList<string> Classes { get; init; } = [];

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    internal override string? RegionKey => Key ?? Child.RegionKey;

    protected internal override void RenderCore(RenderContext ctx) =>
        Child.Render(ForwardKey(ctx).WithRootAttrs(Attrs, Classes));

    internal Attributes Add(string name, string? value)
    {
        // The element writes its own class and style attributes, and a browser ignores a second one.
        if (name.Equals("class", StringComparison.OrdinalIgnoreCase) || name.Equals("style", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Attr can't set '{name}'. Use Class, or a widget's own styling arguments.");
        return this with { Attrs = Attrs.Add((name, value)) };
    }

    internal Attributes AddClass(string names) => this with { Classes = Classes.Add(names) };
}

/// <summary>Adds CSS classes to the child's element, for an app's own stylesheet rules.</summary>
public sealed record ClassName(string Names, Widget Child) : Widget
{
    protected override string Name => "Class";

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    internal override string? RegionKey => Key ?? Child.RegionKey;

    protected internal override void RenderCore(RenderContext ctx) =>
        Child.Render(ForwardKey(ctx).WithRootClass(Names));
}

/// <summary>
/// Applies a theme to the child and everything inside it, through CSS inheritance. With a brightness, the subtree
/// uses that mode's half of every token. With a registered theme, the subtree uses that theme's tokens.
/// </summary>
public sealed record Theme(Widget Child) : Widget
{
    public Brightness? Brightness { get; init; }
    public ThemeData? Data { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    internal override string? RegionKey => Key ?? Child.RegionKey;

    protected internal override void RenderCore(RenderContext ctx)
    {
        var next = ForwardKey(ctx);
        if (Data is { } data)
        {
            if (data.Name is not { } name || ctx.Build.Options.FindTheme(name) is not { } registered
                || !(ReferenceEquals(registered, data) || registered == data))
                throw new InvalidOperationException(
                    $"The theme '{data.Name}' isn't registered. Call options.AddTheme in AddHyper, so that every page's stylesheet has its class.");
            next = next.WithRootClass("hw-t-" + name);
        }
        if (Brightness is { } b) next = next.WithRootClass(b == Hyper.Brightness.Dark ? "hw-dark" : "hw-light");
        Child.Render(next);
    }
}
