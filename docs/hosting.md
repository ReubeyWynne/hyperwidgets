# Hosting

Configure each host with `AddHyper`, then serve it over HTTP/2, refuse cross-site writes and publish it with Native AOT. Every request reads its settings from the host's services, so two hosts in one process keep separate themes, CSS and switches. A host that doesn't call `AddHyper` uses `HyperOptions.Default`, which can't be changed.

<a id="the-demos-programcs-shows-a-complete-setup"></a>

## Set up a host

```csharp
builder.UseHttp2(httpsPort: 5080);
builder.Services.AddHyper(options =>
{
    options.UseHyperUI(Ui.AppTheme);
    options.AddTheme(Ui.Promo);
    options.VerifyTemplates = builder.Environment.IsDevelopment();
});

var app = builder.Build();
app.UseScriptNonces();
app.UseHyperCsrf();
app.MapHyperAssets();

var site = app.MapGroup("").WithLayout((body, _) => new SiteLayout(body));
site.MapGet("/", (CounterStore counter) => new HomePage(counter.Value));
site.MapRoutes();                                   // the routes that have no group, with this group's layout
```

<a id="hyperoptions-holds-these-settings"></a>

## Configure `HyperOptions`

| Setting | Effect |
|---|---|
| `Theme` | The page's theme. `UseHyperUI(theme)` sets it together with the kit's CSS and script. |
| `AddTheme(theme)` | Registers a scoped theme, so that every page's stylesheet has its class. |
| `AddCss(css)`, `AddComponentCss(css)` | Adds app CSS in `@layer hw.app`, or component CSS in `@layer hw.components`. |
| `AddScript(js)` | Adds a classic script to `hyper.js`, which every page runs before Datastar. |
| `AddStylesheet(url)` | Loads the app's own CSS file on every page, into `@layer hw.app`. |
| `AddModule(owner, names)` | Serves embedded JavaScript modules through `MapHyperAssets` and loads them on every scripted page. Names are relative to the owner’s namespace. |
| `AddModule(url)` | Loads a JavaScript module, such as a Datastar plugin, on every page. |
| `AddBreakpoint(breakpoint)` | Registers a custom container-query breakpoint for `Split`. |
| `AddJsonTypes(resolver)` | Adds source-generated JSON metadata for the app's own types to this host. |
| `Csrf` | How `UseHyperCsrf` protects unsafe requests: `Origin` (the default), `Token` or `Off`. |
| `CsrfHeaderName`, `CsrfTokenUrl` | The header that carries the antiforgery token (`X-CSRF-TOKEN`) and the URL that serves it (`/_hyper/csrf`). |
| `AddTrustedOrigin(origin)` | Lets pages at another origin send unsafe requests. |
| `DatastarUrl` | The URL of the Datastar script. The default is Datastar 1.0.2 on jsDelivr. |
| `DatastarIntegrity` | The Subresource Integrity hash of the Datastar script, written with `crossorigin="anonymous"`. The default is none. |
| `Language`, `Direction` | The `lang` (default `en`) and `dir` attributes of `<html>`. Null leaves an attribute out. |
| `AddHeadElement(html)` | Adds markup, such as a favicon or manifest link, to the head of every page. |
| `AssetPrefix` | The URL prefix of the cached assets (default `/_hyper` when `MapHyperAssets` is called), or null to inline them. |
| `StreamSections`, `SectionTimeout` | Whether pages stream their `Deferred` sections, and how long a section may take (default `true`, `10s`). |
| `CompiledTemplates`, `MaxTemplatesPerComponent`, `VerifyTemplates` | The switches for compiled templates. |
| `ShowLayoutErrorDetails` | Shows layout error reasons and widget paths in the browser. `AddHyper` enables it in `Development` only. |
| `ShowErrorCorrelationId` | Shows the request's correlation ID on error screens and failed deferred sections (default `true`). Logging and pre-start `X-Correlation-Id` headers stay on either way. |

Every setting, including `AddJsonTypes`, belongs to one host. `HyperOptions.For(http)` reads the host's instance, falling back to the frozen `HyperOptions.Default` if `AddHyper` was omitted. Generated code serialises captured values without a request in its hands, so each request enters its host's JSON metadata when it starts. `AddHyper` registers a startup filter that does this for every request, and Hyper repeats it when it renders a page, executes a patch or binds signals, so a test that builds its own `HttpContext` works too. Code that runs outside any request uses the default settings, which hold only Hyper's own types.

<a id="usehttp2-serves-the-app-over-https-so-that-browsers-use-http2"></a>

## Serve over HTTP/2

Each open stream holds one HTTP request. Over HTTP/1.1, a browser opens at most six connections to a site, so a seventh tab with a live stream waits for a free connection and doesn't load. Over HTTP/2, the browser carries every request and stream of the site over one connection. Kestrel allows 100 streams on each HTTP/2 connection by default.

Browsers use HTTP/2 only over TLS. They don't support HTTP/2 over plain TCP, which is called h2c. `builder.UseHttp2(httpsPort)` does two things:

1. It listens on `https://localhost:{httpsPort}` unless `--urls`, `ASPNETCORE_URLS` or the `urls` setting names other addresses. Kestrel offers HTTP/1.1 and HTTP/2 on an HTTPS address by default, and the browser picks HTTP/2.
2. It sends an HTTP/2 ping every 30 seconds and closes a connection that doesn't answer within 30 seconds. A live stream that has nothing to send never writes, so without the ping, a browser that went away without closing its connection would keep the stream and its `While` resource open.

Kestrel uses the .NET development certificate when no other certificate is configured. Run `dotnet dev-certs https --trust` once to create and trust it. A deployed app configures a real certificate in the `Kestrel` section of its settings, or runs behind a proxy that speaks HTTP/2 to browsers. h2c is useful only between such a proxy and Kestrel.

Hyper logs one message for each host when a stream runs over HTTP/1.1, so that a missing HTTPS setup shows in the log. The browser tests in `tests/browser/streams.mjs` check that the demo serves HTTP/2, that a link click closes the old page's stream, and that eight tabs can each hold a stream.

<a id="usehypercsrf-refuses-writes-that-another-site-sent"></a>

## Refuse cross-site writes

Datastar actions such as `Call`, `Submit`, `Post`, `Put` and `Delete`, and every `[Region]` command, send the browser's cookies. An app with cookie authentication is therefore open to cross-site request forgery unless something checks where a write came from. `app.UseHyperCsrf()` adds that check as middleware. Call it once, after the routing that `WebApplication` adds by default, so that it can see each endpoint's metadata.

In `Origin` mode, the default, the middleware lets `GET`, `HEAD`, `OPTIONS` and `TRACE` through and checks every other method:

1. A request with a `Sec-Fetch-Site` header passes when the value is `same-origin` or `none`, and gets status 403 when it is `same-site` or `cross-site`.
2. A request without that header, from an older browser, passes when its `Origin` header names the request's own scheme, host and port, and gets status 403 otherwise. The origin `null` is refused.
3. A request with neither header passes. Browsers send `Origin` on every cross-site write, so a request without it can't carry a victim's cookies. Examples are `curl` and a server-to-server call.

The check protects cookies and other credentials that a browser sends by itself. It does nothing for credentials that a script adds, such as a bearer token, because another site can't make the browser add those.

Two settings change the check:

```csharp
builder.Services.AddHyper(options =>
{
    options.Csrf = CsrfMode.Origin;                          // or CsrfMode.Off behind a proxy that already checks
    options.AddTrustedOrigin("https://admin.example.com");   // may write from another site
});
```

`[SkipCsrf]` on a route's `Handle` method, or `.SkipCsrf()` on a mapped endpoint, exempts that one endpoint, for example a webhook that another service calls:

```csharp
site.MapPost("/webhooks/payment", (PaymentEvent e) => Results.Ok()).SkipCsrf();
```

A request that a trusted origin sends passes only when it carries that origin in its `Origin` header.

<a id="token-mode-checks-aspnet-cores-antiforgery-token"></a>

### Check antiforgery tokens

Set `options.Csrf = CsrfMode.Token` and call `app.MapHyperCsrf()` next to `MapHyperAssets()`. `AddHyper` registers `IAntiforgery`, so a host that already configures `AddAntiforgery` keeps its cookie settings, and Hyper only sets `HeaderName` from `CsrfHeaderName`.

1. `hyper.js` replaces `window.fetch` with a wrapper. The wrapper adds the header to every same-origin request that isn't `GET`, `HEAD` or `OPTIONS`, so `Call`, `Submit`, `Post`, `Put`, `Delete` and `[Region]` commands all carry it.
2. The wrapper fetches the token from `CsrfTokenUrl` (mapped with `Cache-Control: no-store` by `MapHyperCsrf()`) on the first write and keeps it in memory. Another site can't read it because the browser's same-origin policy hides the response of a cross-site request.
3. The middleware calls `IAntiforgery.ValidateRequestAsync` for every unsafe request and answers status 400 when the token or the cookie is missing or wrong.

Pages don't embed the token unless a form asks for it, so a cached page, a whole-page patch, a long-lived stream and a compiled template are the same for every viewer. Endpoints that call `DisableAntiforgery()` and endpoints with `[SkipCsrf]` skip the check. A form that posts without Datastar needs the token in a field, because the wrapper only changes `fetch`. The kit's `PostForm` adds it, and `CsrfToken()` adds it to any other native form. The field carries this viewer's token, so the response that holds it is sent with `Cache-Control: no-store`, and a template that contains it renders normally. In `Origin` and `Off` modes the field renders nothing. The demo turns Token mode on when `HYPER_CSRF=token`.

## Send an expired Datastar command to sign-in

When a write to an `[Authorize]` endpoint needs sign-in, an OpenID Connect challenge can redirect the Datastar fetch to another origin. Use `DatastarChallenge.TryRedirectAsync` in the host's `IAuthorizationMiddlewareResultHandler` to answer with a single `Patch.Redirect`. The browser loads your local sign-in page as a document. That page can then start the normal cookie or OpenID Connect flow.

```csharp
using Hyper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.WebUtilities;

// After registering authentication and authorization, before builder.Build().
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, CommandSignIn>();

// Put this type after the app's top-level statements.
sealed class CommandSignIn : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler fallback = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext http, AuthorizationPolicy policy, PolicyAuthorizationResult result)
    {
        if (!await DatastarChallenge.TryRedirectAsync(http, result, returnTo =>
            QueryHelpers.AddQueryString(http.Request.PathBase + "/sign-in", "returnTo", returnTo)))
            await fallback.HandleAsync(next, http, policy, result);
    }
}
```

If the host already has a result handler, call the helper from that handler before it sends its challenge. Limit it to the browser endpoints that should use the local sign-in flow. The helper handles challenged Datastar writes and leaves successful requests, forbidden requests, document requests and live-stream GETs to the host's existing pipeline. The challenged command never reaches the endpoint and is never replayed after sign-in. Earlier middleware can still reject the request. In particular, if Token-mode CSRF runs before authorization, an expired identity-bound token can produce its existing 400 response before the challenge handler runs.

The callback receives the referring page's path and query when its scheme, host and port match the request. It receives the application root when the browser omits the referrer or the address fails validation. Configure trusted forwarded headers before authentication when using a reverse proxy so the request reflects its public origin. Validate `returnTo` again in the sign-in endpoint, since a browser can call that endpoint directly. Configure that endpoint as accessible before sign-in and let it control the provider and allowed return pages.

Sign-in loads a new document. A host can pass a client-only `Signal<bool>` and a loss warning to `DatastarChallenge.TryRedirectAsync` for a command that edits a form. Set the flag on the form's input and change events, including for native named inputs submitted through Datastar. Track edits only. Leave the field values in their original controls. Use a distinct flag for each independently submitted form.

```csharp
private static readonly Signal<bool> NoteDirty = new("_noteDirty");

// Apply to the form widget that calls the protected command.
form.Signals(NoteDirty, false, ifMissing: true)
    .On(Events.Input, _ => NoteDirty.Value = true)
    .On(Events.Change, _ => NoteDirty.Value = true);

// In the authorization result handler for the note command.
await DatastarChallenge.TryRedirectAsync(http, result, signInUrl, NoteDirty,
    "Sign in again? Leaving this page will discard your unsaved changes.");
```

The browser asks before navigating from a dirty form. Cancelling keeps the document and its inputs. A clean form goes directly to sign-in. Clear the flag after confirmed save or explicit discard, and set it for programmatic edits that do not dispatch an input or change event. The flag stays in browser memory. A native document post has its usual authorization flow. Put a visible warning before submission on script-free forms that can lose their input during sign-in.

## End live streams when the session ends

A live stream is a long GET, so a cookie that expires or a sign-out would otherwise leave it open. Call `AddSessionStreams` after `AddAuthorization` and mark the stream's GET with `[Authorize, SessionStream]`. Hyper then gives each stream a lease that ends at the authentication ticket's expiry or after the host's maximum interval (five minutes by default), whichever comes first. When the lease ends, Hyper cancels the feed and sends a notice that stays in the current document, so unsaved input remains.

`AddSessionStreams` replaces the registered `IAuthorizationMiddlewareResultHandler`. A host that has its own handler, such as the one above, registers it afterwards and calls `SessionStreamChallenge.TryHandleAsync` first. Register an `ISessionStreamAuthority` when the host can check the current session and the requested resource. The [patches and streams guide](patches-and-streams.md#authorize-a-live-stream-with-the-viewers-session) describes the options, the 64 KiB patch limit and the reconnect rules.

<a id="usescriptnonces-sends-a-strict-script-policy"></a>

## Send a strict script policy

`app.UseScriptNonces()` gives each response a new 128-bit nonce and sends this `Content-Security-Policy` header:

```text
script-src 'nonce-…' 'unsafe-eval'; object-src 'none'; base-uri 'none'
```

Hyper writes the nonce on every script tag that it emits, including the scripts that move streamed sections into place. A patch that runs code, such as `Patch.Script` or the title and URL update after a link click, appends an element whose `data-init` runs the code. A patched script element couldn't know the page's nonce. Datastar evaluates its expressions with `Function`, so the policy still needs `'unsafe-eval'`.

`UseScriptNonces` takes an optional callback that receives the nonce and returns the whole header value. An app with its own policy middleware calls `http.SetScriptNonce(nonce)` instead.

## Send a page with no script

A page that overrides `Scripts` with `PageScripts.None` sends no `script` element, no import map, no module preload and no `data-on:popstate` on the body. Use it for a page where nothing should be able to read a password, such as a login page, and pair it with `script-src 'none'`.

```csharp
public sealed record LoginPage(string? Error) : Page
{
    public override string Title => "Sign in";
    public override PageScripts Scripts => PageScripts.None;
    protected override Widget Scaffold() => Kit.PostForm(Routes.SignIn, [
        Kit.TextField("user", autocomplete: "username"),
        Kit.TextField("password", type: InputType.Password, autocomplete: "current-password"),
        Kit.SubmitButton("Sign in"),
    ]);
}
```

A widget that needs script is an error on such a page, and so is one in a layout around it. The check covers the Datastar attributes (`data-bind`, `data-on`, `data-init`, `data-signals` and the others) and the `data-hyper-*` plugin attributes, and it runs when a widget writes its element. It does not check text that a compiled template already wrote. A page without script waits for every `Deferred` section, because streaming needs script in browsers without native support. `PostForm`, `Link`, `TextField(name)`, `TextArea(name)` and `HiddenInput` work as they are. `PostForm` carries the antiforgery token in a hidden field, so the form works in `Token` mode as well as `Origin` mode. The demo's `/login` page is a working example. It has `script-src 'none'`, no layout, and fields without a signal, and a failed sign-in shows its error and keeps the user name but never the password.

<a id="maphyperassets-serves-cacheable-css-and-script"></a>

## Cache CSS and script

`app.MapHyperAssets(prefix: "/_hyper", datastarFile: null)` serves `/_hyper/styles.css?v=<hash>`, `/_hyper/hyper.js?v=<hash>`, and `/_hyper/hyper-regions.js?v=<hash>` with an `ETag` and `Cache-Control: public, max-age=31536000, immutable`. Pass a custom `prefix` if `/_hyper` conflicts with existing routes, or skip `MapHyperAssets()` to inline styles and scripts into the document `<head>`.

<a id="the-document-head-takes-the-apps-language-icons-and-a-self-hosted-datastar"></a>

## Configure the document head

`options.Language` and `options.Direction` set `<html lang>` and `<html dir>` for every page. `options.AddHeadElement` writes markup after the title and before Hyper's styles and scripts, so a favicon or a web manifest needs no custom page shell:

```csharp title="Program.cs"
builder.Services.AddHyper(options =>
{
    options.Language = "ar";
    options.Direction = "rtl";
    options.AddHeadElement("""<link rel="icon" href="/favicon.svg" type="image/svg+xml">""");
    options.AddHeadElement("""<link rel="manifest" href="/app.webmanifest">""");
});
```

Hyper writes head elements as given, so pass only markup that you wrote. A `script` element there gets no nonce, so load code with `AddModule` when `UseScriptNonces` is on.

Hyper does not ship or redistribute Datastar. Pages load it from jsDelivr unless you change `DatastarUrl`, which can name any CDN link. To serve a bundle that you provide, download the version that you want and pass its path to `MapHyperAssets`:

```csharp
app.MapHyperAssets(datastarFile: "datastar.js");
```

Hyper then serves the file at `/_hyper/datastar.js?v=<hash>` with the same caching as its other assets, points `DatastarUrl` there, and sets `DatastarIntegrity` to the SHA-384 hash of the file unless you set it. A missing file stops the app at start-up. To use your own static file route instead, put the bundle in `wwwroot/datastar.js` and point the option at it:

```csharp
options.DatastarUrl = "/datastar.js";
```

Place the downloaded bundle in `wwwroot/datastar.js` when self-hosting. To keep a CDN copy while refusing a tampered or modified file, set `DatastarIntegrity` to the release's SHA-384 hash (prefixed with `sha384-`).

> [!TIP]
> Compute the SRI digest from your local bundle with `openssl dgst -sha384 -binary datastar.js | openssl base64 -A` whenever upgrading Datastar.

<a id="page-metadata-and-open-graph-shares"></a>

## Set page metadata

Override `Page.Metadata` with a `PageMetadata` value to emit a `<meta name="description">`, canonical link, and Open Graph `og:image` in the initial document HTML. `Page.Title` supplies both the document title and `og:title`. Omit any metadata field that the page does not need, and pass absolute public URLs for canonical and social image links rather than inferring hosts per request.

Links load a full document by default, including fresh head metadata. Opt into `LinkNavigation.Datastar` only when the destination returns a navigation patch. Datastar navigation updates `<title>` without replacing other head tags.

<a id="the-site-publishes-with-native-aot"></a>

## Publishing with Native AOT

Hyper compiles without trimming or Native AOT warnings out of the box. Publish your application using:

```sh title="Publish Native AOT binary"
dotnet publish -c Release -r linux-x64 -p:PublishAot=true
```

For an end-to-end verified example, run the command against `samples/Site/Site.csproj`. The compiled binary serves HTTPS and HTTP/2 identically to `dotnet run`.

> [!IMPORTANT]
> Native AOT disables reflection-based JSON serialisation. Register every custom record or signal group sent through `Signals` or `ClientSignals` on a source-generated `JsonSerializerContext`.

```csharp title="AppJson.cs"
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(Camera))]
public sealed partial class AppJson : JsonSerializerContext;

options.AddJsonTypes(AppJson.Default);
```

Set `UseStringEnumConverter = true` on the context to write enums as strings, because Hyper's general enum converter needs code that it generates at run time. When reflection is on, as in a normal JIT build, Hyper falls back to it for types that no context lists.

Translated lambdas read captured variables from the compiler's closure classes by field name. The compiler puts those classes inside the type that declares the lambda. The generated code passes that type to Hyper with a `[DynamicallyAccessedMembers(NonPublicNestedTypes)]` annotation, so Native AOT keeps the nested closure classes with their fields and still trims the rest of the app. Hyper checks that each closure is nested in the annotated type before it reads a field.
