using Microsoft.AspNetCore.Http;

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
    public virtual Key? Key { get; init; }

    /// <summary>The name that layout errors use in the widget path.</summary>
    protected virtual string DiagnosticName => GetType().Name;

    /// <summary>Enumerates direct, non-null children in declaration order without rendering, building components or loading data.</summary>
    /// <remarks>Components and unknown nodes are opaque. A deferred section exposes only its placeholder.</remarks>
    public IEnumerable<Widget> LayoutChildren() => Structure.Children(this);

    internal string DisplayName => DiagnosticName;

    internal void Render(RenderContext ctx)
    {
        var shared = ctx.Shared;
        if (shared.Recording is not null && !CanBakeTemplate)
            throw new TemplateNotSupportedException("A widget in the template requires live rendering.");
        shared.PushPath(this);
        try { RenderCore(ctx); }
        finally { shared.PopPath(); }
    }

    /// <summary>
    /// The key of the element that this widget renders, including a key that a wrapper passes through from its child,
    /// such as the attributes that <c>.Class</c> adds. A patch of the widget targets the element with this key.
    /// </summary>
    internal virtual Key? RegionKey => Key;

    /// <summary>The widget's declared DOM id, including an id that a decorator passes through from its child.</summary>
    public virtual Key? ElementId => Key;

    /// <summary>Whether this widget can be recorded into a compiled template's static HTML.</summary>
    /// <remarks>Return false if rendering reads request data. As a template hole, the widget still renders per request.</remarks>
    protected virtual bool CanBakeTemplate => true;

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
    internal (bool Width, bool Height) ExpandsCached(RenderContext ctx) => ctx.Shared.Expands(this, ctx);

    /// <summary>Renders a child widget. Widgets in other assemblies, such as a kit's, render their children with it.</summary>
    protected static void RenderChild(Widget child, RenderContext ctx) => child.Render(ctx);

    /// <summary>Passes this widget's key down to the element that a child renders.</summary>
    protected RenderContext ForwardKey(RenderContext ctx) => Key is { } key ? ctx.WithRootId(key.Value) : ctx;
}

/// <summary>
/// A widget that is built from other widgets, like Flutter's StatelessWidget.
/// Override <c>Key</c> to make the component a patch target.
/// </summary>
public abstract record Component : Widget
{
    protected abstract Widget Build();

    private Widget Built(RenderContext ctx) => ctx.Shared.Built(this);

    internal Widget BuildFor() => Build();

    internal virtual Type TemplateType => GetType();

    protected internal sealed override (bool Width, bool Height) Expands(RenderContext ctx) =>
        this is ITemplated templated && ctx.Request.Options.CompiledTemplates
            ? TemplateEngine.Expands(this, templated, ctx)
            : Built(ctx).ExpandsCached(ctx);

    protected internal sealed override void RenderCore(RenderContext ctx)
    {
        if (ctx.Palette is null && this is ITemplated templated && ctx.Request.Options.CompiledTemplates && TemplateEngine.TryRender(this, templated, ctx))
            return;
        RenderWithoutTemplate(ctx);
    }

    internal void RenderWithoutTemplate(RenderContext ctx) => Built(ctx).Render(ForwardKey(ctx));
}

/// <summary>Which scripts a full page load sends.</summary>
public enum PageScripts
{
    /// <summary>Hyper's script, the import map and Datastar, as every page has by default.</summary>
    Hyper,

    /// <summary>No script at all. The page works as plain HTML with native form posts and links.</summary>
    None,
}

/// <summary>
/// An HTTP page with a scaffold composed of widgets. Returning a page from a minimal API endpoint renders it inside the
/// layouts that the endpoint's route groups declare with <see cref="HyperEndpointExtensions.WithLayout{TBuilder}"/>.
/// </summary>
public abstract record Page : IResult
{
    public abstract string Title { get; }

    /// <summary>
    /// The HTTP status code of a full page load, such as 404 for a page that says that something is missing. The default is 200.
    /// </summary>
    /// <remarks>
    /// A Datastar navigation always answers 200, because the browser's fetch discards the body of a failed response and the
    /// page would not appear. A layout error still sends 500.
    /// </remarks>
    public virtual int StatusCode => StatusCodes.Status200OK;

    /// <summary>Let the document grow vertically and scroll. Override to false for a viewport-bounded page.</summary>
    /// <remarks>The page and its layouts receive unbounded height. Expanded requires a bounded ancestor.</remarks>
    public virtual bool DocumentScroll => true;

    /// <summary>Metadata to include in the head of a full document response.</summary>
    public virtual PageMetadata? Metadata => null;

    /// <summary>
    /// Whether the page loads Hyper's script and Datastar. The default, <see cref="PageScripts.Hyper"/>, loads them.
    /// <see cref="PageScripts.None"/> sends no <c>script</c> element, import map or <c>data-*</c> expression, so the
    /// page can use <c>script-src 'none'</c> and nothing on it can read a password. Rendering a widget that needs script
    /// on such a page, or in a layout around it, throws a layout error.
    /// </summary>
    /// <remarks>A page without script waits for every <see cref="Widgets.Deferred"/> section and sends the finished page.</remarks>
    public virtual PageScripts Scripts => PageScripts.Hyper;

    /// <summary>
    /// Whether a full page load sends the page before its <see cref="Widgets.Deferred"/> sections have loaded, and then
    /// each section as it finishes. When false, the response waits for every section and sends the finished page.
    /// </summary>
    /// <remarks>Null, the default, uses <see cref="HyperOptions.StreamSections"/>.</remarks>
    public virtual bool? StreamSections => null;

    /// <summary>Builds the widget tree for the page body.</summary>
    protected abstract Widget Scaffold();

    internal Widget AsRenderable() => this is ITemplated template ? new CompiledScaffold(this, template) : Scaffold();

    public Task ExecuteAsync(HttpContext httpContext) => PageRenderer.WritePageAsync(this, httpContext);

    private sealed record CompiledScaffold(Page Page, ITemplated Template) : Component, ITemplated
    {
        internal override Type TemplateType => Page.GetType();
        protected override string DiagnosticName => Page.GetType().Name;
        protected override Widget Build() => Page.Scaffold();
        void ITemplated.Evaluate(TemplateValues values) => Template.Evaluate(values);
        Widget ITemplated.BuildMarked(TemplateMarkers markers) => Template.BuildMarked(markers);
    }
}

/// <summary>Request information for rendering HTML.</summary>
public sealed class RenderRequest(HttpContext http)
{
    public HttpContext Http { get; } = http;

    /// <summary>The settings of the host that serves this request.</summary>
    public HyperOptions Options { get; } = Enter(HyperOptions.For(http));

    private static HyperOptions Enter(HyperOptions options)
    {
        HyperJson.Enter(options);
        return options;
    }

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
