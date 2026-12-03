namespace Demo;

/// <summary>
/// App-level factory functions. A plain static method is the lightest kind of component:
/// it needs no key and no BuildContext, and with <c>using static Demo.Ui</c> it reads like a built-in widget.
/// </summary>
public static class Ui
{
    public static Widget Card(Widget child, string? key = null) =>
        Container(
            key: key,
            padding: EdgeInsets.All(Space.Md),
            color: Colors.SurfaceContainer,
            radius: Radius.Lg,
            border: new BorderSide(Colors.OutlineVariant),
            child: child);

    public static Widget SectionTitle(string text) => Heading(HeadingLevel.H1, text, style: TextStyle.Headline);

    /// <summary>A role that Material 3 lacks. The app gives it a value in each mode, in the themes below.</summary>
    public static readonly ColorRole Success = new("success");

    /// <summary>The app's theme: the library default plus the success role.</summary>
    public static ThemeData AppTheme { get; } = ThemeData.Default.WithRole(Success, light: "#15803d", dark: "#4ade80");

    /// <summary>A scoped theme with a teal brand colour, for one section of a page. Program.cs registers it.</summary>
    public static ThemeData Promo { get; } = AppTheme with
    {
        Name = "promo",
        Light = ColorScheme.DefaultLight with
        {
            Primary = "#0f766e", PrimaryContainer = "#ccfbf1", OnPrimaryContainer = "#134e4a", SurfaceContainer = "#f0fdfa",
        },
        Dark = ColorScheme.DefaultDark with
        {
            Primary = "#5eead4", OnPrimary = "#042f2e", PrimaryContainer = "#134e4a", OnPrimaryContainer = "#ccfbf1",
            SurfaceContainer = "#0c2a2a",
        },
    };
}
