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
        if (s.LineHeight is { } lineHeight) Add("line-height", Css.Value(lineHeight.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        if (s.Tabular) Add("font-variant-numeric", "tabular-nums");
        if (s.LetterSpacing is { } letterSpacing) Add("letter-spacing", letterSpacing.Css);
        if (s.NoWrap || s.Overflow is not null) Add("white-space", "nowrap");
        if (s.AlignmentCss is { } alignment) Add("text-align", alignment);
        if (s.Overflow is { } overflow)
        {
            Add("display", "inline-block");
            Add("max-width", "100%");
            Add("overflow", "hidden");
            Add("text-overflow", overflow == TextOverflow.Ellipsis ? "ellipsis" : "clip");
        }
        if (has) o.Append('"');
    }
}
