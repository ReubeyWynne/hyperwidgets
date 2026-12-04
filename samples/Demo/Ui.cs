namespace Demo;

/// <summary>
/// App-level factory functions and themes. A plain static method is the lightest kind of component:
/// it needs no key and no BuildContext, and with <c>using static Demo.Ui</c> it reads like a built-in widget.
/// </summary>
public static class Ui
{
    public static Widget SectionTitle(string text) => Headline(text);

    /// <summary>The app's theme: the kit's Drafting look as it ships.</summary>
    public static ThemeData AppTheme => Drafting.Theme;

    /// <summary>
    /// A scoped theme for one section of a page. It changes only the accent and two structural tokens: the browser
    /// derives the soft tint, the text on the accent and the focus ring, and the kit's container style queries switch
    /// the labels to plain text and the cards to rules. Program.cs registers it.
    /// </summary>
    public static ThemeData Promo { get; } = (Drafting.Theme with { Name = "promo" })
        .With(Colors.Accent, "#c2410c", "#fb923c")
        .With(Tokens.LabelStyle, "plain")
        .With(Tokens.PanelStyle, "ruled");
}
