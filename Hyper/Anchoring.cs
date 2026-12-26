namespace Hyper;

/// <summary>The side of its anchor that a popover opens on.</summary>
public enum AnchorSide { Below, Above, Start, End }

/// <summary>
/// Places a popover beside the control that it belongs to, with CSS anchor positioning. A browser without it
/// centres the popover on the screen, as it does any popover.
/// </summary>
public static class AnchorExtensions
{
    /// <summary>Marks the control that a popover opens beside.</summary>
    public static Widget Anchor(this Widget child, Key name) =>
        child.Var("--hw-anchor-name", Name(name)).Class("hw-anchor");

    /// <summary>Opens a popover beside the control that <see cref="Anchor"/> marked with the same name. It flips
    /// to the other side when there is no room.</summary>
    /// <param name="gap">The space between the two, in pixels.</param>
    public static Widget AnchoredTo(this Widget popover, Key name, AnchorSide side = AnchorSide.Below, double gap = 8)
    {
        ArgumentNullException.ThrowIfNull(popover);
        var space = Css.Px(gap);
        var (area, margin) = side switch
        {
            AnchorSide.Above => ("block-start", $"0 0 {space}"),
            AnchorSide.Start => ("inline-start", $"0 {space} 0 0"),
            AnchorSide.End => ("inline-end", $"0 0 0 {space}"),
            _ => ("block-end", $"{space} 0 0"),
        };
        return popover.Var("--hw-anchor-to", Name(name)).Var("--hw-anchor-area", area).Var("--hw-anchor-gap", margin)
            .Class("hw-anchored");
    }

    private static string Name(Key key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return "--hw-a-" + Css.Ident(key.Value);
    }
}
