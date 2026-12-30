namespace Demo;

/// <summary>
/// App-level factory functions and themes. A plain static method is the lightest kind of component:
/// it needs no key and no RenderRequest, and with <c>using static Demo.Ui</c> it reads like a built-in widget.
/// </summary>
public static class Ui
{
    public static Widget SectionTitle(string text) => Headline(text);

    /// <summary>The app's theme: the kit's Drafting look as it ships.</summary>
    public static ThemeData AppTheme => Drafting.Theme;

    /// <summary>
    /// A scoped accent for one section of the About page. Program.cs registers it.
    /// </summary>
    public static ThemeData Promo { get; } = Drafting.Theme.Named("promo")
        .With(Colors.Accent, "#c2410c", "#fb923c");
}
