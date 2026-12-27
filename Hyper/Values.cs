using System.Globalization;

namespace Hyper;

/// <summary>A number that C# writes as it is, or that the browser reads from a theme's <see cref="NumberToken"/>.</summary>
public readonly struct Number
{
    private readonly string? css;

    private Number(string css) => this.css = css;

    internal string Css => css ?? "0";

    public static implicit operator Number(double value) => double.IsFinite(value)
        ? new(Math.Round(value, 3).ToString(CultureInfo.InvariantCulture))
        : throw new ArgumentOutOfRangeException(nameof(value));

    public static implicit operator Number(NumberToken token) => new(token.Var);

    /// <summary>The number as an angle, such as <c>90deg</c>.</summary>
    internal string Degrees => Css.StartsWith("var(", StringComparison.Ordinal) ? $"calc({Css} * 1deg)" : Css + "deg";
}

/// <summary>A time that C# writes as it is, or that the browser reads from a theme's <see cref="DurationToken"/>.</summary>
public readonly struct Duration
{
    private readonly string? css;

    private Duration(string css) => this.css = css;

    internal string Css => css ?? "0ms";

    public static implicit operator Duration(TimeSpan time) => time >= TimeSpan.Zero
        ? new(time.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) + "ms")
        : throw new ArgumentOutOfRangeException(nameof(time));

    public static implicit operator Duration(DurationToken token) => new(token.Var);
}
