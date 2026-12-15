using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>
/// A list of fixed-height rows that keeps only the rows near the view mounted. The browser keeps the scroll geometry: it
/// knows the total, so spacers above and below the mounted rows give the list its full height, and it asks for rows when
/// the view comes near the edge of the mounted ones. The server sends only the rows that the browser doesn't have, and
/// the browser removes rows that are far from the view.
/// </summary>
/// <remarks>
/// <para>
/// The list needs a scrolling ancestor with a bounded height, such as a <c>SizedBox</c> around a <c>Scroll</c>, or the
/// body of the <c>AppShell</c>. Every row has the height <see cref="RowHeight"/>, and the widget clips a taller row.
/// </para>
/// <para>
/// <see cref="Load"/> is a GET route that the browser asks with four query parameters added: <c>first</c> and
/// <c>count</c> for the rows that it wants, and <c>from</c> and <c>have</c> for the rows that it holds. The route needs
/// <c>int First</c>, <c>int Count</c>, <c>int From</c> and <c>int Have</c> properties, which <see cref="Next"/> takes.
/// The query that the route already carries, such as a filter, stays in the URL.
/// </para>
/// <para>
/// Ranges are positions, so a row that another user inserts shifts every later row. A change to the data, such as a new
/// filter, sends <see cref="First"/> again with a new <c>version</c>. The keys inside the list include the version, so
/// a response to the old list finds nothing to attach to and changes nothing.
/// </para>
/// <para>
/// Only mounted rows exist for keyboard navigation, browser find and fragment links. Each row carries
/// <c>aria-posinset</c> and <c>aria-setsize</c>, so a screen reader announces its place in the whole list. A focused row stays
/// mounted while it is within 100 rows of the view, and focus returns to the page when a jump takes the view further away.
/// See <c>docs/experiments/virtual-column.md</c> for measurements.
/// </para>
/// </remarks>
/// <param name="Key">The key of the list element. It may contain only ASCII letters, digits, <c>-</c> and <c>_</c>.</param>
/// <param name="Row">Builds the widget of one item. It needs no key, because the list wraps it in a keyed row.</param>
/// <param name="RowHeight">The height of every row, in pixels.</param>
/// <param name="Load">The GET route that loads a range. See the remarks for its properties.</param>
public sealed record VirtualColumn<T>(string Key, Func<T, Widget> Row, int RowHeight, IRoute Load)
{
    /// <summary>How many rows to keep mounted beyond each edge of the view.</summary>
    public int Overscan { get; init; } = 20;

    /// <summary>How many rows the first render mounts.</summary>
    public int InitialCount { get; init; } = 40;

    /// <summary>
    /// The list with its first rows. <paramref name="read"/> returns <c>count</c> items from an offset, and the list calls it only
    /// for the rows that it sends.
    /// </summary>
    /// <param name="total">The number of items in the whole list.</param>
    /// <param name="read">Reads the items at an offset and a count.</param>
    /// <param name="version">Names the query. Use a different value for every filter or sort order.</param>
    public Widget First(int total, Func<int, int, IReadOnlyList<T>> read, string version = "")
    {
        Check(total, version);
        ArgumentNullException.ThrowIfNull(read);
        return Window(0, Math.Min(total, InitialCount), total, read, version);
    }

    /// <summary>
    /// The patch that answers a request. Rows that the browser already holds aren't sent again. A request that doesn't
    /// touch the held rows gets the whole window instead. The arguments are the route's own properties.
    /// </summary>
    /// <param name="first">The first row that the browser wants.</param>
    /// <param name="count">How many rows it wants. At most 500 are sent.</param>
    /// <param name="from">The first row that it holds.</param>
    /// <param name="have">How many rows it holds, or 0 when it holds none that are in order.</param>
    /// <param name="total">The number of items in the whole list.</param>
    /// <param name="read">Reads the items at an offset and a count.</param>
    /// <param name="version">The version of the query that the request belongs to.</param>
    public Patch Next(int first, int count, int from, int have, int total, Func<int, int, IReadOnlyList<T>> read, string version = "")
    {
        Check(total, version);
        ArgumentNullException.ThrowIfNull(read);
        if (total == 0) return Patch.None;
        var start = Math.Clamp(first, 0, total - 1);
        var end = Math.Min(total, start + Math.Clamp(count, 1, 500));
        var heldStart = Math.Max(0, from);
        var heldEnd = have > 0 ? Math.Min(total, heldStart + have) : heldStart;
        if (have <= 0 || start > heldEnd || end < heldStart || heldStart >= total)
            return Patch.Widgets(Window(start, end - start, total, read, version));

        var patch = Patch.None;
        if (start < heldStart)
            patch += Patch.After(TopKey(version), Rows(start, Math.Min(end, heldStart) - start, total, read, version));
        if (end > heldEnd)
            patch += Patch.After(RowKey(version, heldEnd - 1), Rows(Math.Max(start, heldEnd), end - Math.Max(start, heldEnd), total, read, version));
        return patch;
    }

    private Widget Window(int start, int count, int total, Func<int, int, IReadOnlyList<T>> read, string version)
    {
        var children = new List<Widget?> { Spacer(TopKey(version), start, "data-vtop") };
        children.AddRange(Rows(start, count, total, read, version));
        children.Add(Spacer(BottomKey(version), Math.Max(0, total - start - count), "data-vbottom"));
        return Column(key: Key, crossAxisAlignment: CrossAxisAlignment.Stretch, children: children)
            .Attr("role", "list")
            .Attr("data-ui-virtual")
            .Attr("data-ui-virtual-row", Number(RowHeight))
            .Attr("data-ui-virtual-overscan", Number(Overscan))
            .Attr("data-ui-virtual-total", Number(total))
            .Attr("data-ui-virtual-url", Load.Url)
            .On("hw-range", Js("@get(evt.detail.url, {requestCancellation: evt.detail.abort})"));
    }

    private Widget Spacer(string key, int rows, string marker) =>
        Container(key: key, height: (double)rows * RowHeight).Attr(marker).Attr("aria-hidden", "true");

    private IReadOnlyList<Widget> Rows(int start, int count, int total, Func<int, int, IReadOnlyList<T>> read, string version)
    {
        if (count <= 0) return [];
        var items = read(start, count);
        var rows = new List<Widget>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var index = start + i;
            rows.Add(Container(key: RowKey(version, index), height: RowHeight, child: Row(items[i]))
                .Class("ui-virtual-row")
                .Attr("role", "listitem")
                .Attr("data-vi", Number(index))
                .Attr("aria-setsize", Number(total))
                .Attr("aria-posinset", Number(index + 1)));
        }
        return rows;
    }

    private string TopKey(string version) => $"{Key}-{Digest(version)}-top";

    private string BottomKey(string version) => $"{Key}-{Digest(version)}-bottom";

    private string RowKey(string version, int index) => $"{Key}-{Digest(version)}-r{Number(index)}";

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Digest(string version) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(version)), 0, 4).ToLowerInvariant();

    private void Check(int total, string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentOutOfRangeException.ThrowIfNegative(total);
        if (Key.Length == 0 || !Key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ArgumentException($"The key '{Key}' may contain only ASCII letters, digits, '-' and '_'.", nameof(Key));
        if (RowHeight <= 0) throw new ArgumentOutOfRangeException(nameof(RowHeight), "A row needs a positive height.");
        if (!string.Equals(Load.Method, "GET", StringComparison.Ordinal))
            throw new ArgumentException("The route that loads a range must be a GET route.", nameof(Load));
    }
}
