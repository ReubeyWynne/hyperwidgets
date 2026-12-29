namespace Demo.Pages;

[Route("GET /styling-proof", Group = "styling-proof")]
public sealed partial record StylingProofPage : Page
{
    public override bool DocumentScroll => false;
    public override string Title => "Styling proof";

    public static ThemeValues Vault { get; } = ThemeValues.Named("vault")
        .With(Colors.Surface, "#ede8de", "#211d19")
        .With(Colors.SurfaceSubtle, "#e5dfd2", "#2a2520")
        .With(Colors.Border, "#cfc6b5", "#3d352d")
        .With(Colors.BorderStrong, "#8c2424", "#e07668");

    public static ThemeValues Compact { get; } = ThemeValues.Named("compact")
        .With(Tokens.CardPadding, 12)
        .With(CoreTokens.FontFamily, "system-ui, sans-serif")
        .With(CoreTokens.Body, Length.Rem(.875), FontWeight.W400)
        .With(HyperStyles.MotionDuration, TimeSpan.FromMilliseconds(120));

    private static ColorToken Grid { get; } = new(StyleContract.TokenName("com.acme.charts", "grid"));
    public static StyleContract Charts { get; } = new("com.acme.charts",
        new ThemeData().With(Grid, "#ddddee", "#454555"), [HyperStyles.Contract]);

    protected override Widget Scaffold() => Column(spacing: 16, children: [
        Heading(HeadingLevel.H1, "Styling proof"),
        ThemeScope(Vault, Card(Column(spacing: 8, children: [
            Button("Primary", onPressed: Js("void 0"), key: "proof-primary"),
            Button("Danger", onPressed: Js("void 0"), variant: ButtonVariant.Danger, key: "proof-danger"),
            Button("Ghost", onPressed: Js("void 0"), variant: ButtonVariant.Ghost, key: "proof-ghost"),
            Button("Outline", onPressed: Js("void 0"), variant: ButtonVariant.Outline, key: "proof-outline"),
            Button("Unavailable"),
        ]), key: "proof-vault")),
        ThemeScope(Compact, Card(Text("Caller clearing"), new Style(Fill: StyleFill.None, Ink: StyleInk.Inherit, Edge: Edge.None), key: "proof-clear")),
        Container(Button("Ghost on accent", onPressed: Js("void 0"), variant: ButtonVariant.Ghost, key: "proof-accent-ghost"),
            color: Colors.Accent),
        Theme(Brightness.Dark, ThemeScope(Vault, Card(
            Theme(Brightness.Light, Card(Text("Light inside dark"), key: "proof-inner-light")),
            key: "proof-outer-dark"))),
        Text("Chart role").Appearance(new Style(Ink: Grid)),
    ]);

    public static StylingProofPage Handle(StylingProofPage route) => route;
}
