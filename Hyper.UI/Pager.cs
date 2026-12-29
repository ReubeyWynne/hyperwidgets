using System.Globalization;
using static Hyper.Widgets;

namespace Hyper.UI;

public static partial class Kit
{
    /// <summary>
    /// Renders accessible pagination controls using typed links for numbered pages, unknown-total paging
    /// or opaque cursors. Works with no client script beyond standard navigation.
    /// </summary>
    public static Widget Pager(
        GridPage page,
        GridPaging paging,
        Func<GridPage, IRoute> link,
        IReadOnlyList<int>? pageSizes = null,
        string label = "Pagination",
        Key? key = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(paging);
        ArgumentNullException.ThrowIfNull(link);
        ArgumentOutOfRangeException.ThrowIfLessThan(page.Number, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(page.Size, 1);
        ArgumentException.ThrowIfNullOrEmpty(label);

        if (pageSizes is not null)
        {
            foreach (var size in pageSizes)
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size, nameof(pageSizes));
        }

        string statusText;
        var navItems = new List<Widget?>();

        switch (paging.Kind)
        {
            case GridPagingKind.Total:
            {
                var totalCount = paging.TotalCount ?? 0;
                var totalPages = totalCount == 0 ? 1 : 1 + (totalCount - 1) / page.Size;
                var current = Math.Clamp(page.Number, 1, totalPages);
                var noun = totalCount == 1 ? "item" : "items";
                statusText = $"Page {current} of {totalPages} ({totalCount} {noun})";

                navItems.Add(PageLink(
                    "Previous",
                    current > 1 ? link(new GridPage(current - 1, page.Size, null)) : null,
                    ariaLabel: "Previous page"));

                foreach (var entry in PageWindow(current, totalPages))
                {
                    if (entry is null)
                    {
                        navItems.Add(Text("...").Class("ui-pager-ellipsis").Attr("aria-hidden", "true"));
                    }
                    else
                    {
                        var num = entry.Value;
                        var text = num.ToString(CultureInfo.InvariantCulture);
                        navItems.Add(PageLink(
                            text,
                            num == current ? null : link(new GridPage(num, page.Size, null)),
                            current: num == current,
                            ariaLabel: $"Page {num}"));
                    }
                }

                navItems.Add(PageLink(
                    "Next",
                    current < totalPages ? link(new GridPage(current + 1, page.Size, null)) : null,
                    ariaLabel: "Next page"));
                break;
            }

            case GridPagingKind.Unknown:
            {
                statusText = $"Page {page.Number}";
                navItems.Add(PageLink(
                    "Previous",
                    page.Number > 1 ? link(new GridPage(page.Number - 1, page.Size, null)) : null,
                    ariaLabel: "Previous page"));
                navItems.Add(PageLink(
                    $"Page {page.Number}",
                    null,
                    current: true,
                    ariaLabel: $"Page {page.Number}"));
                navItems.Add(PageLink(
                    "Next",
                    paging.HasNext && page.Number < int.MaxValue ? link(new GridPage(page.Number + 1, page.Size, null)) : null,
                    ariaLabel: "Next page"));
                break;
            }

            case GridPagingKind.Cursor:
            {
                statusText = $"Showing up to {page.Size} per page";
                navItems.Add(PageLink(
                    "Previous",
                    !string.IsNullOrEmpty(paging.PreviousCursor) ? link(new GridPage(1, page.Size, paging.PreviousCursor)) : null,
                    ariaLabel: "Previous page"));
                navItems.Add(PageLink(
                    "Next",
                    !string.IsNullOrEmpty(paging.NextCursor) ? link(new GridPage(1, page.Size, paging.NextCursor)) : null,
                    ariaLabel: "Next page"));
                break;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(paging), paging.Kind, "Unsupported paging kind.");
        }

        Widget? sizesRow = null;
        if (pageSizes is { Count: > 0 })
        {
            var sizeItems = new List<Widget?>(pageSizes.Count + 1)
            {
                Text("Per page", style: TextStyle.Muted).Class("ui-pager-size-label"),
            };
            foreach (var size in pageSizes)
            {
                var text = size.ToString(CultureInfo.InvariantCulture);
                var isCurrent = size == page.Size;
                sizeItems.Add(isCurrent
                    ? Text(text).Class("ui-btn ui-primary ui-pager-link ui-pager-current").Attr("aria-current", "true").Attr("aria-label", $"{size} per page")
                    : Link(link(new GridPage(1, size, null)), Text(text), navigation: LinkNavigation.Datastar)
                        .Class("ui-btn ui-outline ui-pager-link")
                        .Attr("aria-label", $"{size} per page"));
            }
            sizesRow = Wrap(sizeItems, spacing: Space.Xs, runSpacing: Space.Xs, crossAxisAlignment: CrossAxisAlignment.Center)
                .Class("ui-pager-sizes")
                .Part("pager-sizes");
        }

        return Nav(
            Wrap([
                Text(statusText, style: TextStyle.Muted).Class("ui-pager-status").Part("pager-status"),
                Wrap(navItems, spacing: Space.Xs, runSpacing: Space.Xs, crossAxisAlignment: CrossAxisAlignment.Center)
                    .Class("ui-pager-nav")
                    .Part("pager-nav"),
                sizesRow,
            ], spacing: Space.Sm, runSpacing: Space.Sm, crossAxisAlignment: CrossAxisAlignment.Center),
            key: key)
            .Class("ui-pager")
            .Attr("aria-label", label)
            .Attr("data-hw", "pager");
    }

    /// <summary>
    /// Renders accessible pagination controls bound to a <see cref="GridQuery{TColumn}"/>, preserving active sort
    /// and filter parameters while resetting the page number and cursor when page size changes.
    /// </summary>
    /// <typeparam name="TColumn">An enum identifying columns in the grid.</typeparam>
    public static Widget Pager<TColumn>(
        GridQuery<TColumn> query,
        GridPaging paging,
        Func<GridQuery<TColumn>, IRoute> link,
        IReadOnlyList<int>? pageSizes = null,
        string label = "Pagination",
        Key? key = null)
        where TColumn : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(link);
        return Pager(
            query.Page,
            paging,
            nextPage => link(ApplyPage(query, nextPage)),
            pageSizes,
            label,
            key);
    }

    private static GridQuery<TColumn> ApplyPage<TColumn>(GridQuery<TColumn> query, GridPage nextPage)
        where TColumn : struct, Enum
    {
        if (nextPage.Size != query.Page.Size)
            return query.WithPageSize(nextPage.Size);
        if (!string.IsNullOrEmpty(nextPage.Cursor))
            return query.WithCursor(nextPage.Cursor);
        return query.WithPage(nextPage.Number);
    }

    private static Widget PageLink(string text, IRoute? route, bool current = false, string? ariaLabel = null)
    {
        Widget widget;
        if (current)
        {
            widget = Text(text)
                .Class("ui-btn ui-primary ui-pager-link ui-pager-current")
                .Attr("aria-current", "page");
        }
        else if (route is null)
        {
            widget = Text(text)
                .Class("ui-btn ui-outline ui-pager-link ui-pager-disabled")
                .Attr("aria-disabled", "true");
        }
        else
        {
            widget = Link(route, Text(text), navigation: LinkNavigation.Datastar).Class("ui-btn ui-outline ui-pager-link");
        }

        return ariaLabel is null ? widget : widget.Attr("aria-label", ariaLabel);
    }

    private static IEnumerable<int?> PageWindow(int current, int totalPages)
    {
        if (totalPages <= 7)
        {
            for (var i = 1; i <= totalPages; i++)
                yield return i;
            yield break;
        }

        yield return 1;
        if (current > 3)
            yield return null;

        var start = Math.Max(2, current - 1);
        var end = current >= totalPages - 1 ? totalPages - 1 : current + 1;
        for (var i = start; i <= end; i++)
            yield return i;

        if (current < totalPages - 2)
            yield return null;
        yield return totalPages;
    }
}
