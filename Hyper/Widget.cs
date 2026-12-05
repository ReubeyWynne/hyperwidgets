using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Hyper;

/// <summary>
/// An immutable description of part of the UI. Widgets are records, so a tree of widgets is plain data
/// that you build with the factory methods in <see cref="Widgets"/> and render to HTML.
/// </summary>
public abstract record Widget
{
    /// <summary>
    /// The DOM id of the element that this widget renders. A key makes the widget a patch target:
    /// Datastar morphs incoming elements into the page by matching ids.
    /// </summary>
    public virtual string? Key { get; init; }

    /// <summary>The name that layout errors use in the widget path.</summary>
    protected virtual string Name => GetType().Name;

    internal string DisplayName => Name;

    internal void Render(RenderContext ctx)
    {
        RenderCore(ctx with { Node = new PathNode(this, ctx.Node) });
    }

    /// <summary>
    /// The key of the element that this widget renders, including a key that a wrapper passes through from its child,
    /// such as the attributes that <c>.Class</c> adds. A patch of the widget targets the element with this key.
    /// </summary>
    internal virtual string? RegionKey => Key;

    protected internal abstract void RenderCore(RenderContext ctx);

    /// <summary>
    /// Whether the widget grows to fill a bounded axis. This is the part of Flutter's
    /// "size to the max constraint" behaviour that the CSS needs to know about.
    /// </summary>
    protected internal virtual (bool Width, bool Height) Expands(RenderContext ctx) => (false, false);

    /// <summary>
    /// <see cref="Expands"/> with a cache for the current render. A parent asks its child, and the child then asks
    /// itself while it renders, so a chain of wrappers would otherwise repeat the walk at every level.
    /// </summary>
    protected internal (bool Width, bool Height) ExpandsCached(RenderContext ctx) => ctx.Shared.Expands(this, ctx);

    /// <summary>Renders a child widget. Widgets in other assemblies, such as a kit's, render their children with it.</summary>
    protected static void RenderChild(Widget child, RenderContext ctx) => child.Render(ctx);

    /// <summary>Passes this widget's key down to the element that a child renders.</summary>
    protected RenderContext ForwardKey(RenderContext ctx) => Key is null ? ctx : ctx.WithRootId(Key);
}

/// <summary>
/// A widget that is built from other widgets, like Flutter's StatelessWidget.
/// Override <see cref="Key"/> to make the component a patch target.
/// </summary>
public abstract record Component : Widget
{
    protected abstract Widget Build(BuildContext context);

    private Widget Built(RenderContext ctx) => ctx.Shared.Built(this, ctx.Build);

    internal Widget BuildFor(BuildContext context) => Build(context);

    protected internal sealed override (bool Width, bool Height) Expands(RenderContext ctx) =>
        this is ITemplated templated && ctx.Build.Options.CompiledTemplates
            ? TemplateEngine.Expands(this, templated, ctx)
            : Built(ctx).ExpandsCached(ctx);

    protected internal sealed override void RenderCore(RenderContext ctx)
    {
        if (this is ITemplated templated && ctx.Build.Options.CompiledTemplates && TemplateEngine.TryRender(this, templated, ctx))
            return;
        RenderWithoutTemplate(ctx);
    }

    internal void RenderWithoutTemplate(RenderContext ctx) => Built(ctx).Render(ForwardKey(ctx));
}

/// <summary>
/// A routable component. Returning a page from a minimal API endpoint renders it inside the
/// layouts that the endpoint's route groups declare with <see cref="HyperEndpointExtensions.WithLayout{TBuilder}"/>.
/// </summary>
public abstract record Page : Component, IResult
{
    public abstract string Title { get; }

    /// <summary>Metadata to include in the head of a full document response.</summary>
    public virtual PageMetadata? Metadata => null;

    /// <summary>
    /// Whether a full page load sends the page before its <see cref="Nodes.Deferred"/> sections have loaded, and then
    /// each section as it finishes. When false, the response waits for every section and sends the finished page.
    /// </summary>
    /// <remarks>Null, the default, uses <see cref="HyperOptions.StreamSections"/>.</remarks>
    public virtual bool? StreamSections => null;

    /// <summary>
    /// A handle to the element with this key inside this page. Pass it to <see cref="Patch.Widgets"/>, which then works
    /// like <see cref="Patch.PageElements"/>, or to <see cref="Patch.Append"/>, <see cref="Patch.Prepend"/> and
    /// <see cref="Patch.After"/>. The element renders inside the page render, so it gets the page's layouts and CSS, and
    /// every handle of one patch shares that one render. The handle is not a real widget: rendering it throws.
    /// </summary>
    /// <param name="key">The key of the element in the rendered page.</param>
    public Widget Element(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return new ElementHandle(this, key) { Key = key };
    }

    /// <summary>A reference to a keyed element of a page, for a patch to send from the page's render.</summary>
    internal sealed record ElementHandle(Page Owner, string ElementKey) : Widget
    {
        internal override string? RegionKey => ElementKey;

        protected override string Name => $"Page element '{ElementKey}'";

        protected internal override void RenderCore(RenderContext ctx) =>
            throw new InvalidOperationException($"{Name} is a handle for a patch. Pass it to Patch.Widgets, Append, Prepend or After instead of rendering it.");
    }


    public Task ExecuteAsync(HttpContext httpContext) => PageRenderer.WritePageAsync(this, httpContext);
}

/// <summary>Request information and services that a component can use while it builds.</summary>
public sealed class BuildContext(HttpContext http)
{
    public HttpContext Http { get; } = http;

    /// <summary>The settings of the host that serves this request.</summary>
    public HyperOptions Options { get; } = HyperOptions.For(http);

    /// <summary>
    /// The path of the page in the browser. For a Datastar action such as a POST to
    /// <c>/todos/3/toggle</c>, this is the page that sent the request, not the action URL.
    /// </summary>
    public string PagePath
    {
        get
        {
            var request = Http.Request;
            if (!HttpMethods.IsGet(request.Method)
                && Uri.TryCreate(request.Headers.Referer.ToString(), UriKind.Absolute, out var referer))
                return referer.AbsolutePath;
            return request.Path.Value ?? "/";
        }
    }

    public T Service<T>() where T : notnull => Http.RequestServices.GetRequiredService<T>();

    /// <summary>
    /// The mode that the user picked with the theme toggle, from the <c>hw-theme</c> cookie. Use it rarely:
    /// colours follow the mode in the browser without it, and output that depends on it differs between requests.
    /// </summary>
    public ThemeMode ThemeMode => ReadThemeMode(Http);

    internal static ThemeMode ReadThemeMode(HttpContext http) => http.Request.Cookies["hw-theme"] switch
    {
        "light" => ThemeMode.Light,
        "dark" => ThemeMode.Dark,
        _ => ThemeMode.System,
    };
}

/// <summary>
/// Thrown when a widget tree breaks a layout rule that Flutter would also reject,
/// such as an <c>Expanded</c> inside an axis that has no bounded size.
/// </summary>
public sealed class LayoutException(string message, string widgetPath)
    : Exception($"{message}\n  at {widgetPath}")
{
    public string Reason { get; } = message;
    public string WidgetPath { get; } = widgetPath;
}
