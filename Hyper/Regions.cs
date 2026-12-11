using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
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

    /// <summary>The default DOM id derived by the generator from the region's route path without query parameters.</summary>
    protected abstract string DefaultKey { get; }

    /// <summary>The URL used to refresh or lazy-load this region, including query parameters.</summary>
    protected abstract string RefreshUrl { get; }

    public override string? Key
    {
        get => DefaultKey;
        init
        {
            if (value is not null)
                throw new NotSupportedException("Do not set Key in an initializer on a Region. Override Key from path parameters instead.");
        }
    }

    private string EffectiveKey =>
        Key is { Length: > 0 } k ? k
        : throw new InvalidOperationException($"{GetType().Name}.Key must not be null or empty.");

    private string ContentKey => EffectiveKey + "-content";

    protected sealed override bool CanBakeTemplate => false;

    protected abstract Widget Placeholder();

    protected virtual Widget? OnError(Exception error) => null;

    protected virtual Widget? OnUnauthorized() => null;

    protected abstract Task<Widget> LoadInRequestAsync(HttpContext http, CancellationToken ct);

    protected virtual Task<bool> AuthorizeInRequestAsync(HttpContext http) => Task.FromResult(true);

    /// <summary>Replaces only this region's contents, keeping its mounted container.</summary>
    protected Patch Replace(Widget content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Patch.Widgets(WrapContent(content) with { Key = ContentKey });
    }

    /// <summary>
    /// Runs a patch's view transition on this region's element only, so the rest of the page stays interactive. See
    /// <see cref="Patch.WithViewTransition(string?)"/>.
    /// </summary>
    protected Patch WithViewTransition(Patch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        return patch.WithViewTransition(EffectiveKey);
    }

    protected Expr RefreshExpr(IRoute route) => RequestExpr(route, write: false);

    /// <summary>Sends a write and cancels any pending refresh of this region.</summary>
    protected Expr CommandExpr(IRoute route) => RequestExpr(route, write: true);

    private Expr RequestExpr(IRoute route, bool write)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentException.ThrowIfNullOrWhiteSpace(route.Url);
        var verb = ClientCode.VerbName(route);
        if ((verb == "get") == write)
            throw new ArgumentException(write ? "A command needs a write route." : "A refresh needs a GET route.", nameof(route));
        return new($"@hyperRegion({ClientJson.String(EffectiveKey)}, {ClientJson.String(verb)}, {ClientJson.String(route.Url)}, {(write ? "true" : "false")})");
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
            body = (initial with { Key = ContentKey }).Attr("data-hyper-load", RefreshUrl);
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
                    error is OperationCanceledException ? "This section took too long to load." : "This section failed to load.",
                    (true, fixedHeight))));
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
            FlexMainBounded = boundedHeight,
        };
        RenderChild(body, ctx.Child(childLayout));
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
                FlexMainBounded = FixedHeight,
            }));
            el.Close();
        }
    }
}
