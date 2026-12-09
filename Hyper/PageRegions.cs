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
public sealed class PageRegion
{
    private readonly IRoute refresh;
    private readonly Length? height;
    private readonly Func<CancellationToken, Task<Widget>>? load;

    public PageRegion(string key, IRoute refresh, Func<CancellationToken, Task<Widget>>? load = null, Length? height = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ValidateRoute(refresh, write: false);
        if (height is { IsInfinity: true })
            throw new ArgumentException("A refreshable region needs a finite height.", nameof(height));
        Key = key;
        this.refresh = refresh;
        this.load = load;
        this.height = height;
    }

    public string Key { get; }
    private string ContentKey => Key + "-content";

    /// <summary>Mounts a stable region. A request-bound loader streams its content; otherwise the browser fetches it.</summary>
    public Widget Mount(Widget placeholder, Func<Exception, Widget>? onError = null)
    {
        ArgumentNullException.ThrowIfNull(placeholder);
        var initial = Content(placeholder);
        var body = load is null
            ? (initial with { Key = ContentKey }).Attr("data-hyper-load", refresh.Url)
            : Deferred(ContentKey, load, Content, initial, onError is null ? null : error => Content(onError(error)));
        return Container(height: height, key: Key, child: body).Attr("data-hyper-region", "");
    }

    /// <summary>Replaces only this region's contents, keeping its mounted container.</summary>
    public Patch Replace(Widget content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Patch.Widgets(Content(content) with { Key = ContentKey });
    }

    public Expr Refresh() => Request(refresh, write: false);

    /// <summary>Sends a write and cancels a pending refresh of this region.</summary>
    public Expr Command(IRoute route) => Request(route, write: true);

    private Expr Request(IRoute route, bool write)
    {
        var verb = ValidateRoute(route, write);
        return new($"@hyperRegion({ClientJson.String(Key)}, {ClientJson.String(verb)}, {ClientJson.String(route.Url)}, {(write ? "true" : "false")})");
    }

    private static string ValidateRoute(IRoute route, bool write)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentException.ThrowIfNullOrWhiteSpace(route.Url);
        var verb = ClientCode.VerbName(route);
        if ((verb == "get") == write)
            throw new ArgumentException(write ? "A command needs a write route." : "A refresh needs a GET route.", nameof(route));
        return verb;
    }

    private Widget Content(Widget widget) => new RegionContent(widget, height);

    private sealed record RegionContent(Widget Child, Length? Height) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) =>
            (true, Height is null || Height.Value.IsInfinity);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var fill = ctx.Layout.Fill(Expands(ctx));
            var fixedHeight = Height is { IsInfinity: false };
            var bounded = ctx.Layout.BoundedHeight || fixedHeight;
            var element = ctx.Element("div", Key, fill);
            if (fixedHeight && !fill.Height) element.Style("height", Height!.Value.Css);
            element.Open();
            RenderChild(Child, ctx.Child(ctx.Layout.SingleChild((fill.Width, fill.Height || fixedHeight)) with
            {
                BoundedHeight = bounded,
                FlexAxis = Axis.Vertical,
                FlexMainBounded = bounded,
            }));
            element.Close();
        }
    }
}
