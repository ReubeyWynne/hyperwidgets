using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hyper.Widgets;

namespace Hyper;

/// <summary>Marks a partial <see cref="Region"/> record and gives its route template.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RegionAttribute(string template) : Attribute
{
    public string Template { get; } = template;
    public string? Group { get; init; }
}

/// <summary>Marks the method on a <see cref="Region"/> that loads its content on initial render and refresh.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class LoadAttribute : Attribute;

/// <summary>
/// Compiles a static or instance method that returns <see cref="Widget"/> into a template, as a <c>partial</c> component's
/// <c>Build</c> is. The containing type must be <c>partial</c>. The widget methods of a <see cref="Region"/> compile without it.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class TemplateAttribute : Attribute;

/// <summary>Marks a write endpoint on a <see cref="Region"/>, with a verb and a path relative to the region template.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CommandAttribute(string route) : Attribute
{
    public string Route { get; } = route;
}

/// <summary>Controls when a <see cref="Region"/> loads its content on an initial page render.</summary>
public enum RegionLoad { Stream, Lazy }

/// <summary>
/// A reusable, self-contained interactive region with its own load and command endpoints.
/// Drop a region into any page, layout, or overlay; Hyper streams it during SSR and coordinates
/// refreshes and commands by its mounted DOM element.
/// </summary>
public abstract record Region : Widget
{
    public RegionLoad LoadMode { get; init; } = RegionLoad.Stream;

    protected virtual Length? Height => null;

    /// <summary>The text that the default <see cref="Key"/> comes from. The generator builds it from the region's route path without query parameters, and <see cref="Hyper.Key.From(string)"/> turns it into a valid key, so <c>/regions/releases/kit</c> becomes <c>regions-releases-kit</c>.</summary>
    protected abstract string DefaultKey { get; }

    /// <summary>The URL used to refresh or lazy-load this region, including query parameters.</summary>
    protected abstract string RefreshUrl { get; }

    public override Key? Key
    {
        get => Hyper.Key.From(DefaultKey);
        init
        {
            if (value is not null)
                throw new NotSupportedException("Do not set Key in an initializer on a Region. Override Key from path parameters instead.");
        }
    }

    internal string EffectiveKey =>
        Key is { } k ? k.Value
        : throw new InvalidOperationException($"{GetType().Name}.Key must not be null or empty.");

    private string ContentKey => EffectiveKey + "-content";

    protected sealed override bool CanBakeTemplate => false;

    protected abstract Widget Placeholder();

    protected virtual Widget? OnError(Exception error) => null;

    protected virtual Widget? OnUnauthorized() => null;

    /// <summary>
    /// The alert that the browser shows below the content when a refresh fails before the server answers, so that no
    /// server error exists to render. The region sends it in a hidden element, and the script only removes the <c>hidden</c>
    /// attribute. The content stays as it was. Give the alert a button that runs <see cref="RetryExpr"/> to let the viewer try
    /// again. The default is a plain alert with a Retry button.
    /// </summary>
    protected virtual Widget? OnClientError() => null;

    protected abstract Task<Widget> LoadInRequestAsync(HttpContext http, CancellationToken ct);

    protected virtual Task<bool> AuthorizeInRequestAsync(HttpContext http) => Task.FromResult(true);

    /// <summary>Replaces only this region's contents, keeping its mounted container.</summary>
    protected Patch Replace(Widget content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Patch.Widgets(WrapContent(content) with { Key = ContentKey });
    }

    /// <summary>Reads the region again, for the first load of a lazy region and for the Retry button.</summary>
    internal Expr ReadExpr() =>
        new($"@hyperRegion({ClientJson.String(EffectiveKey)}, \"get\", {ClientJson.String(RefreshUrl)}, false)");

    /// <summary>
    /// Runs a region read with <see cref="HyperOptions.SectionTimeout"/> and turns failures into an in-place error patch
    /// with a retry control and correlation ID. Generated <c>[Load]</c> endpoints call this helper.
    /// </summary>
    protected async Task<Patch> ReplaceLoadAsync(HttpContext http, Func<CancellationToken, Task<Widget>> load)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(load);
        var ct = http.RequestAborted;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(HyperOptions.For(http).SectionTimeout);
        try
        {
            var content = await load(timeout.Token).ConfigureAwait(false);
            return Replace(content);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            var correlationId = ErrorCorrelation.IdFor(http);
            ErrorCorrelation.AttachHeader(http, correlationId);
            http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Deferred")
                .LogError(e, "The deferred section {Key} failed to load (CorrelationId: {CorrelationId}).", ContentKey, correlationId);
            return Replace(OnError(e) ?? new SectionError(
                ErrorCorrelation.SectionErrorMessage(e, http, correlationId),
                (true, Height is not null),
                ReadExpr()));
        }
    }

    /// <summary>
    /// Refreshes this region. With <paramref name="history"/>, the page address takes the query string of the refresh URL
    /// once the refresh finishes, so the state that a link or a reload restores matches what the viewer sees.
    /// </summary>
    protected Expr RefreshExpr(IRoute route, bool history = false) => RequestExpr(route, write: false, history);

    /// <summary>Repeats the refresh that failed last, with the same URL, for the Retry button in <see cref="OnClientError"/>.</summary>
    protected Expr RetryExpr() => new($"@hyperRetry({ClientJson.String(EffectiveKey)})");

    /// <summary>Sends a write and cancels any pending refresh of this region.</summary>
    protected Expr CommandExpr(IRoute route) => RequestExpr(route, write: true);

    /// <summary>Sends a write with only the declared, non-local signals selected by the command.</summary>
    protected Expr CommandExpr(IRoute route, params INamedSignal[] signals) =>
        RequestExpr(route, write: true, signals: SignalFilter.Only(signals.Where(s => !s.Name.StartsWith('_')).ToArray()));

    private Expr RequestExpr(IRoute route, bool write, bool history = false, SignalFilter? signals = null)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentException.ThrowIfNullOrWhiteSpace(route.Url);
        var verb = ClientCode.VerbName(route);
        if ((verb == "get") == write)
            throw new ArgumentException(write ? "A command needs a write route." : "A refresh needs a GET route.", nameof(route));
        var options = signals?.Option is { } filter ? $", false, {{{filter}}}" : history ? ", true" : "";
        return new($"@hyperRegion({ClientJson.String(EffectiveKey)}, {ClientJson.String(verb)}, {ClientJson.String(route.Url)}, {(write ? "true" : "false")}{options})");
    }

    protected static async Task<bool> AuthorizeAsync(HttpContext http, IReadOnlyList<IAuthorizeData> policies)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(policies);
        if (policies.Count == 0) return true;
        var provider = http.RequestServices?.GetService<IAuthorizationPolicyProvider>()
            ?? throw new InvalidOperationException("Authorization services are not registered. Call builder.Services.AddAuthorization().");
        var authorization = http.RequestServices.GetService<IAuthorizationService>()
            ?? throw new InvalidOperationException("Authorization services are not registered. Call builder.Services.AddAuthorization().");
        var policy = await AuthorizationPolicy.CombineAsync(provider, policies).ConfigureAwait(false);
        if (policy is null) return true;
        var result = await authorization.AuthorizeAsync(http.User, resource: null, policy).ConfigureAwait(false);
        return result.Succeeded;
    }

    protected internal sealed override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal sealed override void RenderCore(RenderContext ctx)
    {
        var height = Height;
        if (height is { IsInfinity: true })
            throw ctx.Error($"{DiagnosticName}.Height must be finite.");

        var initial = WrapContent(Placeholder());
        var fixedHeight = height is not null;
        Widget body;
        if (LoadMode == RegionLoad.Lazy)
        {
            body = (initial with { Key = ContentKey }).Init(ReadExpr());
        }
        else
        {
            var http = ctx.Request.Http;
            body = Deferred(
                ContentKey,
                async ct =>
                {
                    if (!await AuthorizeInRequestAsync(http).ConfigureAwait(false))
                        return OnUnauthorized() ?? new SectionError("You do not have access to this section.", (true, fixedHeight));
                    return await LoadInRequestAsync(http, ct).ConfigureAwait(false);
                },
                WrapContent,
                initial,
                onError: error => WrapContent(OnError(error) ?? new SectionError(
                    ErrorCorrelation.SectionErrorMessage(error, http),
                    (true, fixedHeight),
                    ReadExpr())));
        }

        var fill = ctx.Layout.Fill((true, false));
        var el = ctx.Element("div", EffectiveKey, fill).Attr("data-hyper-region", "");
        if (height is { } h) el.Style("height", h.Css);
        el.Open();
        var boundedHeight = fixedHeight || ctx.Layout.BoundedHeight;
        var childLayout = ctx.Layout.SingleChild((fill.Width, fixedHeight)) with
        {
            BoundedHeight = boundedHeight,
            TightHeight = fixedHeight,
            FlexAxis = Axis.Vertical,
            FlexMainBounds = boundedHeight ? AxisBounds.Finite : AxisBounds.Unbounded,
        };
        RenderChild(body, ctx.Child(childLayout));
        ctx.Out.AppendUtf8("<div hidden data-hyper-error>"u8);
        RenderChild(
            OnClientError() ?? new SectionError("This section failed to load.", (true, fixedHeight), RetryExpr()),
            ctx.Child(childLayout));
        ctx.Out.AppendUtf8("</div>"u8);
        el.Close();
    }

    private Widget WrapContent(Widget widget) => new RegionContent(widget, Height is not null);

    private sealed record RegionContent(Widget Child, bool FixedHeight) : Widget
    {
        protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, FixedHeight);

        protected internal override void RenderCore(RenderContext ctx)
        {
            var fill = (Width: ctx.Layout.TightWidth || ctx.Layout.BoundedWidth, Height: FixedHeight);
            var el = ctx.Element("div", Key, fill);
            el.Open();
            RenderChild(Child, ctx.Child(ctx.Layout.SingleChild(fill) with
            {
                BoundedHeight = FixedHeight,
                TightHeight = FixedHeight,
                FlexAxis = Axis.Vertical,
                FlexMainBounds = FixedHeight ? AxisBounds.Finite : AxisBounds.Unbounded,
            }));
            el.Close();
        }
    }
}
