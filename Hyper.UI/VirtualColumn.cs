using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>
/// Displays a window of fixed or measured rows in a scrolling parent. Register UseVirtualColumns on the host.
/// Supply a stable ordering and change the version when the source, filter or sort order changes.
/// </summary>
public sealed record VirtualColumn<T>(string Key, Func<T, Widget> Row, int RowHeight, IRoute Load)
{
    /// <summary>Measure rendered rows and use RowHeight as the estimate for unseen rows.</summary>
    public bool VariableHeight { get; init; }

    /// <summary>Additional mounted rows on each side of the viewport.</summary>
    public int Overscan { get; init; } = 20;

    /// <summary>Rows to render in the initial document.</summary>
    public int InitialCount { get; init; } = 40;

    /// <summary>Renders the initial rows and reserves the remaining scroll height.</summary>
    public Widget First(int total, Func<int, int, IReadOnlyList<T>> read, string version = "")
    {
        var prefix = Prefix(total, version);
        var count = Math.Min(total, InitialCount);
        return Column(key: Key, crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Container(key: prefix + "-top", height: 0).Attr("data-vtop").Attr("aria-hidden", "true"),
            .. Rows(prefix, 0, count, total, read),
            Container(key: prefix + "-bottom", height: (double)(total - count) * RowHeight)
                .Attr("data-vbottom").Attr("aria-hidden", "true"),
        ])
            .Attr("role", "list").Attr("tabindex", "-1")
            .Attr("data-ui-virtual", prefix)
            .Attr("data-ui-virtual-sizing", VariableHeight ? "measured" : "fixed")
            .Attr("data-ui-virtual-row", Number(RowHeight))
            .Attr("data-ui-virtual-overscan", Number(Overscan))
            .Attr("data-ui-virtual-total", Number(total))
            .Attr("data-ui-virtual-url", Load.Url)
            .On("hw-range", Js("@get(evt.detail.url, {requestCancellation: evt.detail.abort, retry: 'never'}).then(evt.detail.done, evt.detail.done)"));
    }

    /// <summary>Delivers at most 128 rows to the requesting window. The client supplies first, count and request.</summary>
    public Patch Next(int first, int count, int request, int total, Func<int, int, IReadOnlyList<T>> read, string version = "")
    {
        var prefix = Prefix(total, version);
        if (first < 0 || first >= total || count is < 1 or > 128 || request <= 0) return Patch.None;
        var rows = Rows(prefix, first, Math.Min(total - first, count), total, read);
        return Patch.Widgets(Column(key: $"{prefix}-request-{Number(request)}", children: rows,
            crossAxisAlignment: CrossAxisAlignment.Stretch).Attr("hidden").Attr("data-vresponse"));
    }

    private IReadOnlyList<Widget> Rows(string prefix, int first, int count, int total, Func<int, int, IReadOnlyList<T>> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (count == 0) return [];
        var items = read(first, count);
        if (items.Count != count)
            throw new InvalidOperationException("The source must return the requested row count. Refresh the list when its total changes.");
        var rows = new Widget[count];
        for (var i = 0; i < count; i++)
        {
            var index = first + i;
            rows[i] = Container(key: $"{prefix}-r{Number(index)}", height: VariableHeight ? null : (Length)RowHeight, child: Row(items[i]))
                .Class("ui-virtual-row").Attr("role", "listitem").Attr("data-vi", Number(index))
                .Attr("aria-setsize", Number(total)).Attr("aria-posinset", Number(index + 1));
        }
        return rows;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private string Prefix(int total, string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentOutOfRangeException.ThrowIfNegative(total);
        if (string.IsNullOrEmpty(Key) || !Key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ArgumentException("Use a non-empty key containing ASCII letters, digits, '-' or '_'.", nameof(Key));
        if (RowHeight <= 0) throw new ArgumentOutOfRangeException(nameof(RowHeight));
        if (Overscan is < 0 or > 64) throw new ArgumentOutOfRangeException(nameof(Overscan));
        if (InitialCount is < 1 or > 128) throw new ArgumentOutOfRangeException(nameof(InitialCount));
        if (!string.Equals(Load.Method, "GET", StringComparison.Ordinal))
            throw new ArgumentException("The route that loads a range must use GET.", nameof(Load));
        return Key + (VariableHeight ? "-measured-" : "-") + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(version)), 0, 12).ToLowerInvariant();
    }
}
