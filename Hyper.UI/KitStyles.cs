namespace Hyper.UI;

/// <summary>Kit stylesheet contract and Card presets.</summary>
public static class KitStyles
{
    public static LengthToken CardPaddingInline { get; } = new("ui-card-pad-inline");
    private static readonly KeywordToken CardFill = new("ui-card-fill");
    private static readonly LengthToken CardInlineBorder = new("ui-card-inline-border");
    private static readonly KeywordToken CardRadius = new("ui-card-radius");

    private static readonly KeywordToken LabelStyle = new("ui-label");
    private static readonly KeywordToken IndicatorStyle = new("ui-indicator");

    /// <summary>Choose monospace uppercase labels or plain labels.</summary>
    public static ThemeData UseMonoLabels(this ThemeData theme, bool enabled = true) =>
        theme.With(LabelStyle, enabled ? "initial" : " ");

    /// <summary>Choose a rule or a filled background for active navigation.</summary>
    public static ThemeData UseRuleIndicators(this ThemeData theme, bool enabled = true) =>
        theme.With(IndicatorStyle, enabled ? "initial" : " ");

    public static StyleContract Contract => ContractHolder.Value;

    private static class ContractHolder
    {
        internal static readonly StyleContract Value = StyleContract.DeclareKit(
        Drafting.Theme.UseBoxedCards(),
        css: "@layer hw.components{\n" + HyperUIOptions.ComponentStyles.Value + "\n}\n", adjacentOwner: typeof(KitStyles));
    }

    public static ThemeData UseRuledCards(this ThemeData theme) => theme
        .With(CardFill, "transparent").With(CardInlineBorder, 0).With(CardRadius, "0")
        .With(CardPaddingInline, 0);

    public static ThemeData UseBoxedCards(this ThemeData theme) => theme
        .With(CardFill, "initial").With(CardInlineBorder, 1).With(CardRadius, "initial")
        .With(CardPaddingInline, Length.FromCss("initial"));
}
