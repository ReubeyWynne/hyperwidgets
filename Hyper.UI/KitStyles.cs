namespace Hyper.UI;

/// <summary>Kit stylesheet contract and Card presets.</summary>
public static class KitStyles
{
    public static LengthToken CardPaddingInline { get; } = new("ui-card-pad-inline");
    private static readonly KeywordToken CardFill = new("ui-card-fill");
    private static readonly LengthToken CardInlineBorder = new("ui-card-inline-border");
    private static readonly KeywordToken CardRadius = new("ui-card-radius");

    public static StyleContract Contract { get; } = StyleContract.DeclareKit(
        Drafting.Theme.UseBoxedCards(),
        css: "@layer hw.components{\n" + HyperUIOptions.ComponentStyles.Value + "\n}\n", adjacentOwner: typeof(KitStyles));

    public static ThemeData UseRuledCards(this ThemeData theme) => theme
        .With(CardFill, "transparent").With(CardInlineBorder, 0).With(CardRadius, "0")
        .With(CardPaddingInline, 0);

    public static ThemeData UseBoxedCards(this ThemeData theme) => theme
        .With(CardFill, "initial").With(CardInlineBorder, 1).With(CardRadius, "initial")
        .With(CardPaddingInline, Length.FromCss("initial"));
}
