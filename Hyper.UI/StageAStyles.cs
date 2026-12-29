namespace Hyper.UI;

/// <summary>Kit appearance slots in the Stage A proof.</summary>
public static class StageAStyles
{
    public static StyleSlot Card { get; } = new("hyper.kit:card", "ui-card");
    public static LengthToken CardPaddingInline { get; } = new("ui-card-pad-inline");

    private static Style Boxed => new(Fill: Colors.Surface, Edge: Edge.Hairline, Corners: Corners.Soft, Elevation: Elevation.Flat);
    private static Style Ruled => new(Fill: StyleFill.None, Edge: Edge.RuleBlock, Corners: Corners.Square, Elevation: Elevation.Flat);

    public static StyleContract Contract { get; } = new("hyper.kit",
        Drafting.Theme.With(Card, Boxed).With(CardPaddingInline, Tokens.CardPadding),
        dependencies: [HyperStyles.Contract], css: "@layer hw.components{\n" + HyperUIOptions.ComponentStyles.Value + "\n}\n" + Asset());

    public static ThemeData UseRuledCards(this ThemeData theme) => theme.With(Card, Ruled).With(CardPaddingInline, Length.Zero);

    public static ThemeData UseBoxedCards(this ThemeData theme) => theme.With(Card, Boxed).With(CardPaddingInline, Tokens.CardPadding);

    private static string Asset()
    {
        using var stream = typeof(StageAStyles).Assembly.GetManifestResourceStream("Hyper.UI.StageAStyles.css")
            ?? throw new InvalidOperationException("Missing Kit appearance stylesheet.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
