using static Hyper.Widgets;

namespace Hyper;

/// <summary>Maps a partial page record and its load and command methods in the page's route group.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PageRouteAttribute(string path) : Attribute
{
    public string Path { get; } = path;
    public string? Group { get; init; }
}

/// <summary>Loads a keyed region after the scaffold and serves subsequent refreshes of that region.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class LoadAttribute(string region) : Attribute
{
    public string Region { get; } = region;
}

/// <summary>Maps a write endpoint relative to the page route and coordinates it with the region's refreshes.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CommandAttribute(string region, string route) : Attribute
{
    public string Region { get; } = region;
    public string Route { get; } = route;
}

/// <summary>A named, independently loaded part of a page. Generated page code supplies its route and loader.</summary>
public sealed class PageRegion(string key, IRoute refresh, Func<CancellationToken, Task<Widget>>? load = null)
{
    public string Key { get; } = key;
    private string ContentKey => Key + "-content";

    /// <summary>Renders the loading view in a stable container and fills it when the server load finishes.</summary>
    public Widget Mount(Widget placeholder) =>
        Column(key: Key, crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            Deferred(ContentKey, load ?? throw new InvalidOperationException($"No initial loader was bound for '{Key}'."), Content,
                placeholder: Content(placeholder)),
        ]).Attr("data-hyper-region", "");

    /// <summary>Replaces only this region's contents, keeping its mounted container.</summary>
    public Patch Replace(Widget content) => Patch.Widgets(Content(content) with { Key = ContentKey });

    public Expr Refresh() => Request(refresh, write: false);

    /// <summary>Sends a write and cancels a pending refresh of this region.</summary>
    public Expr Command(IRoute route) => Request(route, write: true);

    private Expr Request(IRoute route, bool write) => new(
        $"@hyperRegion({ClientJson.String(Key)}, {ClientJson.String(route.Method.ToLowerInvariant())}, {ClientJson.String(route.Url)}, {(write ? "true" : "false")})");

    private static Widget Content(Widget widget) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [widget]);
}
