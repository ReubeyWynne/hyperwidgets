namespace Hyper;

/// <summary>An inline piece of text inside <see cref="Widgets.RichText"/>.</summary>
public abstract record TextSpan
{
    internal abstract void Write(HtmlBuffer o);

    internal static void WriteStyle(HtmlBuffer o, TextStyle? s)
    {
        if (s is null) return;
        var has = false;
        void Add(string name, string value)
        {
            o.Append(has ? ";" : " style=\"");
            Html.AppendAttr(o.Append(name).Append(':'), value);
            has = true;
        }
        if (s.Size is { } size) Add("font-size", size.Css);
        else if (s.Role is { } role) Add("font-size", role.SizeVar);
        if (s.Weight is { } weight) Add("font-weight", weight.Css);
        else if (s.Role is { } role) Add("font-weight", role.WeightVar);
        if (s.Color is { } color) Add("color", color.Css);
        if (s.Decoration is { } decoration) Add("text-decoration", decoration switch
        {
            TextDecoration.Underline => "underline",
            TextDecoration.LineThrough => "line-through",
            TextDecoration.Overline => "overline",
            _ => "none",
        });
        if (has) o.Append('"');
    }
}
