using System.Text;

namespace Hyper;

public sealed class GridTrack
{
    private readonly bool repeat;
    private readonly bool flexible;

    private GridTrack(string css, bool repeat = false, bool flexible = false)
    {
        Css = css;
        this.repeat = repeat;
        this.flexible = flexible;
    }

    internal string Css { get; }

    public static GridTrack Auto { get; } = new("auto");
    public static GridTrack MinContent { get; } = new("min-content");
    public static GridTrack MaxContent { get; } = new("max-content");

    public static GridTrack Fixed(Length size) =>
        !size.IsInfinity ? new(size.Css) : throw new ArgumentOutOfRangeException(nameof(size));

    public static GridTrack Fraction(int value = 1) =>
        value > 0 ? new(FormattableString.Invariant($"{value}fr"), flexible: true) : throw new ArgumentOutOfRangeException(nameof(value));

    public static GridTrack Variable(string property)
    {
        if (!property.StartsWith("--", StringComparison.Ordinal) || property.Length < 3 || global::Hyper.Css.Ident(property) != property)
            throw new ArgumentException("Use a CSS custom property name.", nameof(property));
        return new($"var({property})");
    }

    public static GridTrack MinMax(GridTrack minimum, GridTrack maximum)
    {
        ArgumentNullException.ThrowIfNull(minimum);
        ArgumentNullException.ThrowIfNull(maximum);
        if (minimum.repeat || minimum.flexible || maximum.repeat ||
            minimum.Css.StartsWith("minmax(", StringComparison.Ordinal) || maximum.Css.StartsWith("minmax(", StringComparison.Ordinal))
            throw new ArgumentException("Use single track sizes and a non-flexible minimum.");
        return new($"minmax({minimum.Css},{maximum.Css})");
    }

    public static GridTrack Repeat(int count, GridTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
        if (track.repeat) throw new ArgumentException("Grid repetitions cannot be nested.", nameof(track));
        return new(FormattableString.Invariant($"repeat({count},{track.Css})"), repeat: true);
    }

    public override string ToString() => Css;
}

public static class GridLayoutModifiers
{
    public static Widget GridColumns(this Widget child, params GridTrack[] tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        if (tracks.Length == 0 || tracks.Any(t => t is null))
            throw new ArgumentException("Supply one or more grid tracks.", nameof(tracks));
        return child.Var("--hw-grid-columns", string.Join(" ", tracks.Select(t => t.Css))).Class("hw-grid-columns");
    }

    public static Widget GridColumnSpan(this Widget child, int columns)
    {
        if (columns < 1) throw new ArgumentOutOfRangeException(nameof(columns));
        return child.Var("--hw-grid-span", columns.ToString(System.Globalization.CultureInfo.InvariantCulture)).Class("hw-grid-span");
    }

    public static Widget At(this Widget child, Breakpoint breakpoint, ResponsiveLength property, Length value)
    {
        if (breakpoint.MinWidthPx <= 0) throw new ArgumentOutOfRangeException(nameof(breakpoint));
        if (value.IsInfinity) throw new ArgumentOutOfRangeException(nameof(value));
        var name = property switch
        {
            ResponsiveLength.Gap => "gap",
            ResponsiveLength.Padding => "padding",
            _ => throw new ArgumentOutOfRangeException(nameof(property)),
        };
        var rule = $"hw-at-{breakpoint.Name}-{name}";
        return child.Var("--" + rule, value.Css).Class(rule);
    }

    internal static string Stylesheet(IEnumerable<Breakpoint> breakpoints)
    {
        var css = new StringBuilder(".hw-grid-columns{display:grid;grid-template-columns:var(--hw-grid-columns)}.hw-grid-span{grid-column:span var(--hw-grid-span)}\n");
        foreach (var breakpoint in breakpoints.OrderBy(bp => bp.MinWidthPx))
        {
            css.Append("@container (min-width:").Append(breakpoint.CssWidth).Append("){");
            foreach (var property in new[] { "gap", "padding" })
            {
                var rule = $"hw-at-{breakpoint.Name}-{property}";
                css.Append('.').Append(rule).Append('{').Append(property).Append(":var(--").Append(rule).Append(")}");
            }
            css.Append("}\n");
        }
        return css.ToString();
    }
}

public enum ResponsiveLength { Gap, Padding }
