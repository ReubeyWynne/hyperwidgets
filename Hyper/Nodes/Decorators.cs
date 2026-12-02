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

    protected internal override void RenderCore(RenderContext ctx) =>
        Child.Render(ForwardKey(ctx).WithRootAttr(AttrName, Value));
}
