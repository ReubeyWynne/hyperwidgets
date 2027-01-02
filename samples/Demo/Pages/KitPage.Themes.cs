namespace Demo.Pages;

public sealed partial record KitPage
{
    internal static ThemeData Vault { get; } = new ThemeData().Named("vault")
        .With(Colors.Surface, "#ede8de", "#211d19")
        .With(Colors.SurfaceSubtle, "#e5dfd2", "#2a2520")
        .With(Colors.Border, "#cfc6b5", "#3d352d")
        .With(Colors.BorderStrong, "#8c2424", "#e07668")
        .With(Tokens.LabelStyle, "initial").With(Tokens.IndicatorStyle, " ");

    internal static ThemeData Compact { get; } = new ThemeData().Named("compact")
        .With(Tokens.CardPadding, 12)
        .With(CoreTokens.FontFamily, "system-ui, sans-serif")
        .With(CoreTokens.Body, Length.Rem(.875), FontWeight.W400)
        .With(HyperStyles.MotionDuration, TimeSpan.FromMilliseconds(120));

    internal static ThemeData Ruled { get; } = new ThemeData().Named("ruled").UseRuledCards();

    private static Widget ThemeExamples() => Column(spacing: 16, children: [
        Heading(HeadingLevel.H2, "Themes and states"),
        Theme(Vault, Card(Column(spacing: 8, children: [
            Theme(Vault, Label("Scoped label").Attr("id", "kit-root-label")),
            Label("Inherited label").Attr("id", "kit-inherited-label"),
            Theme(Vault, NavItem("Styled navigation", "/kit", true, key: "kit-root-nav")),
            NavItem("Inherited navigation", "/kit", true, key: "kit-inherited-nav"),
            Button("Primary", onPressed: Js("void 0"), key: "proof-primary"),
            Button("Danger", onPressed: Js("void 0"), variant: ButtonVariant.Danger, key: "proof-danger"),
            Button("Ghost", onPressed: Js("void 0"), variant: ButtonVariant.Ghost, key: "proof-ghost"),
            Button("Outline", onPressed: Js("void 0"), variant: ButtonVariant.Outline, key: "proof-outline"),
            Button("Unavailable"),
        ]), key: "proof-vault")),
        Theme(Ruled, Card(Text("Ruled card"), key: "proof-ruled")),
        Theme(Compact, Card(Text("Compact card"), key: "proof-compact")),
        Container(Button("Ghost on accent", onPressed: Js("void 0"), variant: ButtonVariant.Ghost, key: "proof-accent-ghost"),
            color: Colors.Accent),
        Theme(Brightness.Dark, Theme(Vault, Card(
            Theme(Brightness.Light, Card(Text("Light inside dark"), key: "proof-inner-light")),
            key: "proof-outer-dark"))),
    ]);

}
