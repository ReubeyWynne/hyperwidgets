using System.Globalization;

namespace Hyper.UI;

/// <summary>The width of a <see cref="DataColumn{T}"/>: a CSS grid track.</summary>
public readonly record struct ColumnWidth
{
    private readonly string? css;

    private ColumnWidth(string css) => this.css = css;

    internal string Css => css ?? "minmax(max-content,auto)";

    /// <summary>As wide as the widest cell.</summary>
    public static ColumnWidth Auto => default;

    /// <summary>A share of the space left over, like <c>Expanded(flex: n)</c>.</summary>
    public static ColumnWidth Flex(double share = 1) =>
        new($"minmax(0,{share.ToString(CultureInfo.InvariantCulture)}fr)");

    public static ColumnWidth Fixed(Length width) => new(width.Css);
}

/// <summary>One column of a <see cref="Kit.DataList{T}"/>: its header and how to build its cell from a row.</summary>
public sealed record DataColumn<T>(string Header, Func<T, Widget> Cell)
{
    public ColumnWidth Width { get; init; }

    /// <summary>Aligns the cell to the end of the column, for numbers. In the narrow card form, every value aligns to the start.</summary>
    public bool AlignEnd { get; init; }

    /// <summary>
    /// Keeps the column in view at the start edge while the list scrolls sideways. Use it on the first column of a
    /// list that has a <c>maxHeight</c> or is wider than its container. In the narrow card form, it has no effect.
    /// </summary>
    public bool Sticky { get; init; }
}

