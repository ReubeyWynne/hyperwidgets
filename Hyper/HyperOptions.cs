using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Hyper;

/// <summary>
/// The settings of one host: themes, CSS, scripts and rendering switches. <see cref="HyperServiceExtensions.AddHyper"/>
/// registers one instance for each host, and every request reads it from the host's services. Two hosts in one
/// process, such as two test servers, therefore keep separate settings. Configure it before the host starts.
/// </summary>
public sealed class HyperOptions
{
    /// <summary>The settings of a host that didn't call <c>AddHyper</c>. It can't be changed.</summary>
    public static HyperOptions Default { get; } = new() { frozen = true };

    private bool frozen;

    private void Change()
    {
        if (frozen)
            throw new InvalidOperationException("These are the default Hyper settings. Call builder.Services.AddHyper(options => ...) to change them.");
    }

    /// <summary>The settings of the host that serves this request.</summary>
    public static HyperOptions For(HttpContext http) => http.RequestServices?.GetService<HyperOptions>() ?? Default;

    /// <summary>How <see cref="CsrfExtensions.UseHyperCsrf"/> protects unsafe requests. The default is <see cref="CsrfMode.Origin"/>.</summary>
    public CsrfMode Csrf
    {
        get;
        set { Change(); field = value; }
    } = CsrfMode.Origin;

    /// <summary>The request header that carries the antiforgery token in <see cref="CsrfMode.Token"/> mode.</summary>
    public string CsrfHeaderName
    {
        get;
        set { Change(); field = value; }
    } = "X-CSRF-TOKEN";

    /// <summary>The URL where the browser script fetches the antiforgery token. <see cref="CsrfExtensions.MapHyperCsrf"/> maps it.</summary>
    public string CsrfTokenUrl
    {
        get;
        set { Change(); field = value; }
    } = "/_hyper/csrf";

    private ImmutableList<string> trustedOrigins = [];

    /// <summary>The origins, such as <c>https://admin.example.com</c>, that may send unsafe requests from another site.</summary>
    public IReadOnlyList<string> TrustedOrigins => trustedOrigins;

    /// <summary>Lets pages at this origin send unsafe requests to this app, even though the browser calls them cross-site.</summary>
    public HyperOptions AddTrustedOrigin(string origin)
    {
        Change();
        origin = origin.TrimEnd('/');
        if (!trustedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)) trustedOrigins = trustedOrigins.Add(origin);
        return this;
    }

    internal bool IsTrustedOrigin(string origin) => trustedOrigins.Contains(origin.TrimEnd('/'), StringComparer.OrdinalIgnoreCase);

    internal const string DefaultDatastarUrl = "/_hyper/datastar.js";

    /// <summary>The URL of the Datastar script. MapHyperAssets serves the bundled version by default.</summary>
    public string DatastarUrl
    {
        get;
        set { Change(); field = value; }
    } = DefaultDatastarUrl;

    /// <summary>
    /// The Subresource Integrity value of the Datastar script, such as <c>sha384-...</c>, or null for none. The browser
    /// refuses to run a script from <see cref="DatastarUrl"/> whose bytes differ from the hash, and the page adds
    /// <c>crossorigin="anonymous"</c> so that a CDN response can be checked. Pair it with a pinned file, because a new
    /// release of the script has a new hash.
    /// </summary>
    public string? DatastarIntegrity
    {
        get;
        set { Change(); field = value; }
    }

    /// <summary>The language of every page, written as <c>&lt;html lang&gt;</c>. The default is <c>en</c>. Set null to leave it out.</summary>
    public string? Language
    {
        get;
        set { Change(); field = value; }
    } = "en";

    /// <summary>The text direction of every page, written as <c>&lt;html dir&gt;</c>: <c>ltr</c>, <c>rtl</c> or <c>auto</c>. Null leaves it out.</summary>
    public string? Direction
    {
        get;
        set { Change(); field = value; }
    }

    private ImmutableList<string> headElements = [];

    /// <summary>The markup that <see cref="AddHeadElement"/> added, in order.</summary>
    public IReadOnlyList<string> HeadElements => headElements;

    /// <summary>
    /// Adds markup to the <c>&lt;head&gt;</c> of every page, after the title and before Hyper's styles and scripts. Use it for
    /// a favicon, a web manifest link or a meta tag. The markup is written as given, so pass only text that you wrote, never
    /// request data. A <c>script</c> element here has no nonce, so under <c>UseScriptNonces</c> load code with
    /// <see cref="AddModule(string)"/> instead.
    /// </summary>
    public HyperOptions AddHeadElement(string html)
    {
        Change();
        if (!headElements.Contains(html)) headElements = headElements.Add(html);
        return this;
    }

    /// <summary>Renders generated components from cached templates. Turn off to compare against normal rendering.</summary>
    public bool CompiledTemplates
    {
        get;
        set { Change(); field = value; }
    } = true;

    /// <summary>
    /// The most templates that one component type keeps. Each combination of structure values and layout context gets
    /// its own template, and a lookup scans them all, so a component past the limit renders new combinations normally.
    /// </summary>
    public int MaxTemplatesPerComponent
    {
        get;
        set { Change(); field = value; }
    } = 64;

    /// <summary>
    /// Renders every templated component both ways and throws if the output differs. This doubles the cost of rendering,
    /// so use it in development and tests only.
    /// </summary>
    public bool VerifyTemplates
    {
        get;
        set { Change(); field = value; }
    }

    /// <summary>
    /// Whether a layout error shows its reason and widget path in the page. <see cref="HyperServiceExtensions.AddHyper"/>
    /// turns it on in the Development environment only. Otherwise the page shows a generic message, so that a response
    /// does not reveal the widget tree. The server logs the full error either way.
    /// </summary>
    public bool ShowLayoutErrorDetails
    {
        get;
        set { Change(); field = value; }
    }

    /// <summary>
    /// Whether error screens and failed deferred sections include the request's correlation ID so viewers can quote it
    /// against server logs. Defaults to <see langword="true"/> in every environment. The server still logs the ID and
    /// writes <c>X-Correlation-Id</c> when the response has not started.
    /// </summary>
    public bool ShowErrorCorrelationId
    {
        get;
        set { Change(); field = value; }
    } = true;

    /// <summary>Sends pages before their deferred sections have loaded. A page can override it with <see cref="Page.StreamSections"/>.</summary>
    public bool StreamSections
    {
        get;
        set { Change(); field = value; }
    } = true;

    /// <summary>How long a deferred section may take to load before it shows an error instead.</summary>
    public TimeSpan SectionTimeout
    {
        get;
        set { Change(); field = value; }
    } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The URL prefix where <see cref="HyperEndpointExtensions.MapHyperAssets"/> serves <c>styles.css</c> and
    /// <c>hyper.js</c>, or null to inline both in the document head.
    /// </summary>
    public string? AssetPrefix
    {
        get;
        internal set { Change(); field = value; RefreshModules(); }
    }

    internal bool ViewerEnabled { get; private set; }

    public HyperOptions UseInteractiveViewer()
    {
        Change();
        if (ViewerEnabled) return this;
        ViewerEnabled = true;
        return AddComponentCss(ViewerCss.Value);
    }

    private ImmutableList<string> modules = [];
    private readonly List<(string? Url, AssetFile? Asset)> moduleEntries = [];
    private readonly HashSet<string> moduleResources = [];
    internal IEnumerable<AssetFile> EmbeddedModules => moduleEntries.Where(e => e.Asset is not null).Select(e => e.Asset!).DistinctBy(ModuleId);

    internal static string ModuleId(AssetFile asset) => Convert.ToHexStringLower(SHA256.HashData(asset.Utf8));
    private void RefreshModules() => modules = moduleEntries.Select(e => e.Url ?? $"{AssetPrefix ?? "/_hyper"}/modules/{ModuleId(e.Asset!)}.js?v={e.Asset!.Hash}").ToImmutableList();

    /// <summary>The JavaScript modules that every page loads after Datastar, such as an app's own Datastar plugins.</summary>
    public IReadOnlyList<string> Modules => modules;

    /// <summary>
    /// Loads a JavaScript module on every page, for example a module that registers Datastar plugins. The page shell
    /// maps the import <c>datastar</c> to <see cref="DatastarUrl"/>, so a module can write
    /// <c>import { attribute } from 'datastar'</c> and get the same copy of Datastar as the page.
    /// </summary>
    public HyperOptions AddModule(string url)
    {
        Change();
        if (!moduleEntries.Any(e => e.Url == url))
        {
            moduleEntries.Add((url, null));
            RefreshModules();
        }
        return this;
    }

    /// <summary>Loads embedded JavaScript modules from the owner's namespace. MapHyperAssets serves them.</summary>
    public HyperOptions AddModule(Type owner, params string[] names)
    {
        Change();
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(names);
        foreach (var name in names)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            var resource = owner.Namespace is { } ns ? ns + "." + name : name;
            if (Path.GetExtension(name) != ".js")
                throw new ArgumentException($"Expected a JS module, got '{resource}'.", nameof(names));
            var key = owner.Assembly.FullName + ":" + resource;
            if (moduleResources.Contains(key)) continue;
            using var stream = owner.Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"Missing embedded asset '{resource}' in '{owner.Assembly.GetName().Name}'.");
            using var reader = new StreamReader(stream);
            var asset = AssetFile.Create(reader.ReadToEnd(), "text/javascript; charset=utf-8");
            moduleResources.Add(key);
            if (!moduleEntries.Any(e => e.Asset is { } existing && ModuleId(existing) == ModuleId(asset)))
                moduleEntries.Add((null, asset));
            RefreshModules();
        }
        return this;
    }

    private ImmutableList<string> stylesheets = [];

    /// <summary>The stylesheet files that every page loads into <c>@layer hw.app</c>, in the order that they were added.</summary>
    public IReadOnlyList<string> Stylesheets => stylesheets;

    /// <summary>
    /// Loads an app's own CSS file on every page, for example one that <c>MapStaticAssets</c> serves. The file's rules go into
    /// <c>@layer hw.app</c>, as <see cref="AddCss"/> does, so they override layout classes without <c>!important</c> and
    /// the file needs no <c>@layer</c> block of its own. Put a version in the URL, such as <c>/app.css?v=3</c>, when the
    /// browser caches the file and a change must reach it.
    /// </summary>
    public HyperOptions AddStylesheet(string url)
    {
        Change();
        if (!stylesheets.Contains(url)) stylesheets = stylesheets.Add(url);
        return this;
    }

    /// <summary>
    /// Adds JSON metadata for the app's own types, such as its <see cref="ClientSignals"/> groups. Native AOT turns off
    /// reflection-based serialisation, so an AOT app registers a source-generated
    /// <see cref="System.Text.Json.Serialization.JsonSerializerContext"/> here. Set <c>UseStringEnumConverter = true</c>
    /// on the context to write enums as strings. The metadata belongs to this host, so two hosts in one process can
    /// register different contexts, and adding the same resolver twice has no effect.
    /// </summary>
    public HyperOptions AddJsonTypes(IJsonTypeInfoResolver resolver)
    {
        Change();
        lock (gate)
        {
            if (jsonResolvers.Contains(resolver)) return this;
            jsonResolvers = jsonResolvers.Add(resolver);
            json = null;
        }
        return this;
    }

    private ImmutableList<IJsonTypeInfoResolver> jsonResolvers = [];
    private volatile JsonSettings? json;

    internal JsonSettings Json
    {
        get
        {
            if (json is { } s) return s;
            lock (gate) return json ??= new JsonSettings(jsonResolvers);
        }
    }

    private readonly Lock gate = new();
    private string componentCss = "";
    private string extraCss = "";
    private ThemeData theme = ThemeData.Default;
    private ImmutableList<ThemeData> scopedThemes = [];
    private ImmutableList<Breakpoint> breakpoints = [];
    private AssetFile? stylesheetAsset;

    /// <summary>
    /// Adds CSS to the <c>@layer hw.components</c> layer, for design-system or reusable component packages.
    /// Rules in this layer override layout classes cleanly without <c>!important</c>.
    /// </summary>
    public HyperOptions AddComponentCss(string css)
    {
        Change();
        lock (gate)
        {
            componentCss += css + "\n";
            stylesheetAsset = null;
        }
        return this;
    }

    /// <summary>
    /// Adds CSS to the <c>@layer hw.app</c> layer, for an app's own classes. Use theme tokens such as
    /// <c>var(--hw-primary)</c> in it, so that it follows the mode.
    /// </summary>
    public HyperOptions AddCss(string css)
    {
        Change();
        lock (gate)
        {
            extraCss += css + "\n";
            stylesheetAsset = null;
        }
        return this;
    }

    /// <summary>
    /// The app's theme. The library's default theme has a light and a dark scheme, so an app without its own
    /// theme still follows the operating system's mode.
    /// </summary>
    public ThemeData Theme
    {
        get => theme;
        set
        {
            Change();
            lock (gate)
            {
                theme = value;
                stylesheetAsset = null;
            }
        }
    }

    /// <summary>
    /// Registers a theme that the <c>Theme</c> widget can apply
    /// to part of a page. Every page's stylesheet carries one class per registered theme.
    /// </summary>
    public HyperOptions AddTheme(ThemeData scoped)
    {
        Change();
        if (scoped.Name is null)
            throw new ArgumentException("A scoped theme needs a Name, which becomes its CSS class.", nameof(scoped));
        lock (gate)
        {
            if (scopedThemes.Any(t => t.Name == scoped.Name))
                throw new InvalidOperationException($"A theme named '{scoped.Name}' is already registered.");
            scopedThemes = scopedThemes.Add(scoped);
            stylesheetAsset = null;
        }
        return this;
    }

    /// <summary>Registers a named value-only palette.</summary>
    public HyperOptions AddThemeValues(ThemeValues scope) => AddTheme(scope.Data);

    private ImmutableList<string> motions = [];

    /// <summary>Writes animations into the stylesheet, so that <c>Plays</c> can play them.</summary>
    public HyperOptions AddMotions(params Motion[] animations)
    {
        Change();
        ArgumentNullException.ThrowIfNull(animations);
        foreach (var animation in animations)
        {
            // The same key means the same poses, and for a motion that waits on a class, the same class.
            if (motions.Contains(animation.Key)) continue;
            motions = motions.Add(animation.Key);
            AddComponentCss(animation.Css);
        }
        return this;
    }

    private ImmutableList<string> styleNames = [];

    /// <summary>Writes typed styles into the stylesheet, so that <c>Styled</c> can apply them.</summary>
    public HyperOptions AddStyles(params StyleClass[] styles)
    {
        Change();
        ArgumentNullException.ThrowIfNull(styles);
        foreach (var style in styles)
        {
            if (styleNames.Contains(style.Name))
                throw new InvalidOperationException($"A style named '{style.Name}' is already registered.");
            styleNames = styleNames.Add(style.Name);
            AddCss(style.ToCss());
        }
        return this;
    }

    /// <summary>
    /// Registers a custom container-query breakpoint for <see cref="Widgets.Split"/>, so that every page's stylesheet
    /// carries its <c>@container</c> rule.
    /// </summary>
    public HyperOptions AddBreakpoint(Breakpoint breakpoint)
    {
        Change();
        if (breakpoint.BuiltIn) return this;
        lock (gate)
        {
            if (breakpoints.Any(b => b.Name == breakpoint.Name))
                throw new InvalidOperationException($"A breakpoint named '{breakpoint.Name}' is already registered.");
            breakpoints = breakpoints.Add(breakpoint);
            stylesheetAsset = null;
        }
        return this;
    }

    internal bool HasBreakpoint(Breakpoint breakpoint) =>
        breakpoint.BuiltIn || breakpoints.Any(b => b.Name == breakpoint.Name && b.MinWidthPx == breakpoint.MinWidthPx);

    internal ThemeData? FindTheme(string name) => scopedThemes.Find(t => t.Name == name);

    /// <summary>
    /// The stylesheet that every page carries: layers, tokens, layout classes, component rules and app CSS.
    /// Development hosts can reread manifest-listed CSS when the stylesheet is requested.
    /// </summary>
    public string Stylesheet => CurrentStylesheetAsset.Text;

    internal bool Development { get; init; }
    internal bool HasLiveStylesheet => Development && theme.Contracts.Any(contract => contract.HasDevelopmentSources);

    internal AssetFile CurrentStylesheetAsset => HasLiveStylesheet
        ? AssetFile.Create(ThemeCss.Build(theme, scopedThemes, breakpoints, componentCss, extraCss, development: true),
            "text/css; charset=utf-8")
        : StylesheetAsset;

    internal AssetFile StylesheetAsset
    {
        get
        {
            if (stylesheetAsset is { } asset) return asset;
            lock (gate)
                return stylesheetAsset ??= AssetFile.Create(
                    ThemeCss.Build(theme, scopedThemes, breakpoints, componentCss, extraCss),
                    "text/css; charset=utf-8");
        }
    }

    /// <summary>Loads embedded CSS and classic scripts from the owner's namespace in registration order.</summary>
    public HyperOptions AddAssets(Type owner, params string[] names)
    {
        Change();
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(names);
        foreach (var name in names)
        {
            var resource = owner.Namespace is { } ns ? ns + "." + name : name;
            using var stream = owner.Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"Missing embedded asset '{resource}' in '{owner.Assembly.GetName().Name}'.");
            using var reader = new StreamReader(stream);
            switch (Path.GetExtension(name))
            {
                case ".css": AddCss(reader.ReadToEnd()); break;
                case ".js": AddScript(reader.ReadToEnd()); break;
                default: throw new ArgumentException($"Expected a CSS or JS asset, got '{resource}'.", nameof(names));
            }
        }
        return this;
    }

    private string extraScript = "";
    private AssetFile? clientScriptAsset;
    private static readonly Lazy<string> StorageScript = new(() => EmbeddedAsset.Read("Scripts.hyper-storage.js"));
    private static readonly Lazy<string> ViewerCss = new(() => EmbeddedAsset.Read("Styles.viewer.css"));
    private static readonly Lazy<string> CsrfTemplate = new(() => EmbeddedAsset.Read("Scripts.hyper-csrf.js"));

    /// <summary>
    /// Adds a classic script to <c>hyper.js</c>, the head script that every page runs before Datastar. A kit uses it
    /// for small behaviours that HTML and CSS can't express, such as closing a sheet after a swipe. The script runs
    /// under the page's nonce, so it works with <c>UseScriptNonces</c>.
    /// </summary>
    public HyperOptions AddScript(string js)
    {
        Change();
        lock (gate)
        {
            extraScript += js.TrimEnd() + "\n";
            clientScriptAsset = null;
        }
        return this;
    }

    /// <summary>The script that adds the antiforgery token to the unsafe requests that Datastar sends.</summary>
    private string CsrfScript => Csrf != CsrfMode.Token ? "" : CsrfTemplate.Value.Replace("__HEADER__", HyperJson.String(CsrfHeaderName)).Replace("__URL__", HyperJson.String(CsrfTokenUrl));


    internal AssetFile ClientScriptAsset
    {
        get
        {
            if (clientScriptAsset is { } asset) return asset;
            lock (gate)
                return clientScriptAsset ??= AssetFile.Create(DocumentHead.ClientScript + StorageScript.Value + CsrfScript + extraScript, "text/javascript; charset=utf-8");
        }
    }

    /// <summary>The encoded document heads, one for each theme mode, rebuilt when a setting that they show changes.</summary>
    internal readonly DocumentHead?[] Heads = new DocumentHead?[3];

    /// <summary>The document heads of pages that send no script, one for each theme mode.</summary>
    internal readonly DocumentHead?[] ScriptFreeHeads = new DocumentHead?[3];

    /// <summary>1 once this host has logged that a stream runs over HTTP/1.1.</summary>
    internal int NotedHttp1;
}

public static class HyperServiceExtensions
{
    /// <summary>Registers this host's Hyper settings. Pages and patches read them from the request's services.</summary>
    public static IServiceCollection AddHyper(this IServiceCollection services, Action<HyperOptions>? configure = null)
    {
        // Antiforgery is registered always because the settings are built lazily. Only Token mode uses it.
        services.AddAntiforgery();
        services.AddOptions<Microsoft.AspNetCore.Antiforgery.AntiforgeryOptions>()
            .Configure<HyperOptions>((antiforgery, options) =>
            {
                if (options.Csrf == CsrfMode.Token) antiforgery.HeaderName = options.CsrfHeaderName;
            });
        services.AddSingleton(sp =>
        {
            var isDevelopment = sp.GetService<Microsoft.Extensions.Hosting.IHostEnvironment>()?.EnvironmentName == "Development";
            var options = new HyperOptions
            {
                ShowLayoutErrorDetails = isDevelopment,
                Development = isDevelopment,
            };
            configure?.Invoke(options);
            if (!options.Theme.Contracts.IsEmpty) _ = options.StylesheetAsset;
            return options;
        });
        // Handlers build expressions before any render starts, so each request enters its host's JSON metadata first.
        services.AddTransient<IStartupFilter>(sp => new JsonStartupFilter(sp.GetRequiredService<HyperOptions>()));
        return services;
    }

    private sealed class JsonStartupFilter(HyperOptions options) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, nextMiddleware) =>
            {
                HyperJson.Enter(options);
                return nextMiddleware(http);
            });
            next(app);
        };
    }
}

internal static class EmbeddedAsset
{
    internal static string Read(string name)
    {
        var resource = "Hyper." + name;
        using var stream = typeof(HyperOptions).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing embedded asset '{resource}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
