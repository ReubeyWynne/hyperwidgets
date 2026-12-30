namespace Hyper.UI;

/// <summary>Kit root recipes and their defaults.</summary>
public static class KitStyles
{
    public static StyleSlot Card { get; } = new("hyper.kit:card", "ui-card");
    public static LengthToken CardPaddingInline { get; } = new("ui-card-pad-inline");

    private static Style Boxed => new(Fill: Colors.Surface, Edge: Edge.Hairline, Corners: Corners.Soft, Elevation: Elevation.Flat);
    private static Style Ruled => new(Fill: StyleFill.None, Edge: Edge.RuleBlock, Corners: Corners.Square, Elevation: Elevation.Flat);

    public static StyleContract Contract { get; } = StyleContract.DeclareKit(
        Drafting.Theme.With(Card, Boxed).With(CardPaddingInline, Tokens.CardPadding),
        css: "@layer hw.components{\n" + HyperUIOptions.ComponentStyles.Value + "\n}\n", adjacentOwner: typeof(KitStyles));

    public static ThemeData UseRuledCards(this ThemeData theme) => theme.With(Card, Ruled).With(CardPaddingInline, Length.Zero);

    public static ThemeData UseBoxedCards(this ThemeData theme) => theme.With(Card, Boxed).With(CardPaddingInline, Tokens.CardPadding);
}
