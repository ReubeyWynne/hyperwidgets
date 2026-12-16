using System.Security.Cryptography;
using System.Text;
using static Hyper.Widgets;

namespace Hyper.UI;

/// <summary>
/// One batch of a <see cref="LazyColumn{T}"/>: the items to show and the cursor of the batch after them.
/// A null cursor means that this batch is the last one. The cursor is an opaque string that the app understands,
/// such as an offset or the last key that it sent.
/// </summary>
/// <param name="Items">The items of this batch, in display order.</param>
/// <param name="Cursor">The cursor that asks for the next batch, or null when there is no next batch.</param>
public sealed record LazyBatch<T>(IReadOnlyList<T> Items, string? Cursor);

/// <summary>Helpers that build a <see cref="LazyBatch{T}"/> from a source without reading all of it.</summary>
public static class LazyBatch
{
    /// <summary>
    /// Takes <paramref name="size"/> items from <paramref name="offset"/>, and reads one item more to learn whether another
    /// batch follows. The cursor is the offset of the next batch. A list reads by index, so a batch costs
    /// <c>size + 1</c> reads. Any other sequence runs up to <c>offset + size + 1</c> items, which a source that can seek,
    /// such as a database query with <c>Skip</c>, avoids.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="offset"/> is negative or <paramref name="size"/> is not positive.</exception>
    public static LazyBatch<T> Offset<T>(IEnumerable<T> source, int offset, int size)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var items = new List<T>(Math.Min(size, 256));
        var more = false;
        if (source is IReadOnlyList<T> list)
        {
            for (var i = offset; i < list.Count && i - offset <= size; i++)
            {
                if (items.Count == size) { more = true; break; }
                items.Add(list[i]);
            }
        }
        else
        {
            foreach (var item in source.Skip(offset))
            {
                if (items.Count == size) { more = true; break; }
                items.Add(item);
            }
        }
        return new LazyBatch<T>(items, more ? (offset + size).ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
    }
}

/// <summary>
/// A column that grows by appending batches. It renders the first batch and a "Load more" button. The button asks for
/// the next batch when it is pressed or when it scrolls into view, whichever comes first, and the response replaces
/// the button with the new rows and a fresh button, or with the rows alone after the last batch.
/// </summary>
/// <remarks>
/// <para>
/// The app keeps the state. The route that <c>loadMore</c> returns carries the cursor and any query, such as a filter, so a
/// request describes itself, and the server checks it like any other request. The widget holds no cursor of its own.
/// </para>
/// <para>
/// Each button sits in a slot element whose key comes from the list key, the <c>version</c> and the cursor. A response
/// patches only that slot, so a response that arrives after the list has been replaced, for example when a filter
/// changed, finds no slot and changes nothing. Pass a <c>version</c> that differs for every query. The patch moves the rows into the list and removes the old slot.
/// </para>
/// <para>
/// Loaded rows stay mounted, so the page keeps one element tree for every row that has loaded. Use
/// <see cref="Kit.DataList{T}"/> pagination when the number of rows can grow without a limit.
/// </para>
/// </remarks>
/// <param name="Key">The key of the list element. It may contain only ASCII letters, digits, <c>-</c> and <c>_</c>.</param>
/// <param name="Row">Builds the widget of one item.</param>
/// <param name="LoadMore">Gives the route that loads the batch at a cursor. Its handler returns <see cref="Next"/>.</param>
public sealed record LazyColumn<T>(string Key, Func<T, Widget> Row, Func<string, IRoute> LoadMore)
{
    /// <summary>The label of the button.</summary>
    public string MoreLabel { get; init; } = "Load more";

    /// <summary>The gap between rows.</summary>
    public Space Spacing { get; init; }

    /// <summary>What to show when the first batch has no items.</summary>
    public Widget? Empty { get; init; }

    /// <summary>
    /// The list with its first batch. Pass the same <paramref name="version"/> that <see cref="Next"/> gets for requests
    /// of this query. A filter change sends this widget again, with a new version.
    /// </summary>
    public Widget First(LazyBatch<T> batch, string version = "")
    {
        Check(version);
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.Items.Count == 0 && batch.Cursor is null && Empty is not null)
            return Column(key: Key, crossAxisAlignment: CrossAxisAlignment.Stretch, children: [Empty]);
        return Column(key: Key, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: Spacing, children: Content(batch, version))
            .Attr("tabindex", "-1")
            .Class("ui-lazy")
            .Signals("{_lazyFocus: ''}", ifMissing: true);
    }

    /// <summary>
    /// The patch that answers a request for the batch at <paramref name="cursor"/>. It replaces the button that asked
    /// with the rows of <paramref name="batch"/> and the next button. If a keyboard user pressed the button, focus moves to the next button
    /// without scrolling, or to the list after the last batch.
    /// </summary>
    /// <param name="cursor">The cursor of the request, as the route carries it.</param>
    /// <param name="batch">The batch that the cursor asks for.</param>
    /// <param name="version">The version of the query that the request belongs to.</param>
    public Patch Next(string cursor, LazyBatch<T> batch, string version = "")
    {
        Check(version);
        ArgumentNullException.ThrowIfNull(cursor);
        ArgumentNullException.ThrowIfNull(batch);
        var asking = SlotKey(version, cursor);
        var focusTarget = batch.Cursor is { } following ? ControlKey(version, following) : Key;
        // The keys are checked, so they hold no quote, backslash, dollar sign or at sign.
#pragma warning disable HW0004
        var restoreFocus = Patch.Script(
            $"{{ const slot = document.getElementById(\"{asking}\"); slot?.replaceWith(...slot.childNodes); }} " +
            $"if ($_lazyFocus === \"{ControlKey(version, cursor)}\") {{ $_lazyFocus = ''; " +
            $"if (!document.activeElement || document.activeElement === document.body) " +
            $"document.getElementById(\"{focusTarget}\")?.focus({{preventScroll: true}}) }}");
#pragma warning restore HW0004
        return Patch.Widgets(Slot(asking, Content(batch, version))) + restoreFocus;
    }

    private IReadOnlyList<Widget?> Content(LazyBatch<T> batch, string version)
    {
        var parts = new List<Widget?>(batch.Items.Count + 1);
        foreach (var item in batch.Items) parts.Add(Row(item));
        if (batch.Cursor is { } cursor) parts.Add(Slot(SlotKey(version, cursor), [Control(version, cursor)]));
        return parts;
    }

    // The slot has no box of its own, so its children take part in the list's layout, and the gap applies between batches.
    private static Widget Slot(string key, IReadOnlyList<Widget?> children) =>
        Column(key: key, crossAxisAlignment: CrossAxisAlignment.Stretch, children: children).Class("ui-lazy-slot");

    private Widget Control(string version, string cursor)
    {
        var key = ControlKey(version, cursor);
        var route = LoadMore(cursor);
        if (!string.Equals(route.Method, "GET", StringComparison.Ordinal))
            throw new ArgumentException("A lazy column needs a GET route.", nameof(LoadMore));
        var request = Send(route);
        var press = Js($"$_lazyFocus = \"{key}\"") + request;
        return Kit.Button(MoreLabel, press, ButtonVariant.Outline, key: key).OnIntersect(request);
    }

    private string SlotKey(string version, string cursor) => $"{Key}-slot-{Digest(version, cursor)}";

    private string ControlKey(string version, string cursor) => $"{Key}-more-{Digest(version, cursor)}";

    private static string Digest(string version, string cursor) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(version + "\0" + cursor)), 0, 6).ToLowerInvariant();

    private void Check(string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        foreach (var c in Key)
            if (!(char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
                throw new ArgumentException($"The key '{Key}' may contain only ASCII letters, digits, '-' and '_'.", nameof(Key));
        if (Key.Length == 0) throw new ArgumentException("A lazy column needs a key.", nameof(Key));
    }
}
