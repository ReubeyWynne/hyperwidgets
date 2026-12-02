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
            padding: EdgeInsets.All(16),
            color: "#fff",
            radius: 12,
            border: "1px solid #e2e8f0",
            child: child);

    public static Widget SectionTitle(string text) => Text(text, style: TextStyle.Headline);
}
