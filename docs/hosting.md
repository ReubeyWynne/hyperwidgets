# Hosting

Each host configures Hyper with `AddHyper`, and every request reads the settings from the host's services. Two hosts in one process, such as two test servers, therefore keep separate themes, CSS and switches. A host that doesn't call `AddHyper` renders with `HyperOptions.Default`, which can't be changed.

## The demo's `Program.cs` shows a complete setup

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

## `HyperOptions` holds these settings

| Setting | Effect |
|---|---|
| `Theme` | The page's theme. `UseHyperUI(theme)` sets it together with the kit's CSS and script. |
| `AddTheme(theme)` | Registers a scoped theme, so that every page's stylesheet has its class. |
| `AddCss(css)`, `AddComponentCss(css)` | Adds app CSS in `@layer hw.app`, or component CSS in `@layer hw.components`. |
| `AddScript(js)` | Adds a classic script to `hyper.js`, which every page runs before Datastar. |
| `AddStylesheet(url)` | Loads the app's own CSS file on every page, into `@layer hw.app`. |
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
| `AssetPrefix` | The URL prefix of the cached assets, or null to inline them. |
| `StreamSections`, `SectionTimeout` | Whether pages stream their `Deferred` sections, and how long a section may take. |
| `CompiledTemplates`, `MaxTemplatesPerComponent`, `VerifyTemplates` | The switches for compiled templates. |

Every setting, including `AddJsonTypes`, belongs to one host. Generated code serialises captured values without a request in its hands, so each request enters its host's JSON metadata when it starts. `AddHyper` registers a startup filter that does this for every request, and Hyper repeats it when it renders a page, executes a patch or binds signals, so a test that builds its own `HttpContext` works too. Code that runs outside any request uses the default settings, which hold only Hyper's own types.

## `UseHttp2` serves the app over HTTPS, so that browsers use HTTP/2

Each open stream holds one HTTP request. Over HTTP/1.1, a browser opens at most six connections to a site, so a seventh tab with a live stream waits for a free connection and doesn't load. Over HTTP/2, the browser carries every request and stream of the site over one connection. Kestrel allows 100 streams on each HTTP/2 connection by default.

Browsers use HTTP/2 only over TLS. They don't support HTTP/2 over plain TCP, which is called h2c. `builder.UseHttp2(httpsPort)` does two things:

1. It listens on `https://localhost:{httpsPort}` unless `--urls`, `ASPNETCORE_URLS` or the `urls` setting names other addresses. Kestrel offers HTTP/1.1 and HTTP/2 on an HTTPS address by default, and the browser picks HTTP/2.
2. It sends an HTTP/2 ping every 30 seconds and closes a connection that doesn't answer within 30 seconds. A live stream that has nothing to send never writes, so without the ping, a browser that went away without closing its connection would keep the stream and its `While` resource open.

Kestrel uses the .NET development certificate when no other certificate is configured. Run `dotnet dev-certs https --trust` once to create and trust it. A deployed app configures a real certificate in the `Kestrel` section of its settings, or runs behind a proxy that speaks HTTP/2 to browsers. h2c is useful only between such a proxy and Kestrel.

Hyper logs one message for each host when a stream runs over HTTP/1.1, so that a missing HTTPS setup shows in the log. The browser tests in `tests/browser/streams.mjs` check that the demo serves HTTP/2, that a link click closes the old page's stream, and that eight tabs can each hold a stream.

## `UseHyperCsrf` refuses writes that another site sent

Datastar actions such as `Post`, `Put`, `Delete` and `Send`, and every `[Region]` command, send the browser's cookies. An app with cookie authentication is therefore open to cross-site request forgery unless something checks where a write came from. `app.UseHyperCsrf()` adds that check as middleware. Call it once, after the routing that `WebApplication` adds by default, so that it can see each endpoint's metadata.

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

### `Token` mode checks ASP.NET Core's antiforgery token

Set `options.Csrf = CsrfMode.Token` and call `app.MapHyperCsrf()` next to `MapHyperAssets()`. `AddHyper` registers `IAntiforgery`, so a host that already configures `AddAntiforgery` keeps its cookie settings, and Hyper only sets `HeaderName` from `CsrfHeaderName`.

1. `hyper.js` replaces `window.fetch` with a wrapper. The wrapper adds the header to every same-origin request that isn't `GET`, `HEAD` or `OPTIONS`, so `Post`, `Put`, `Delete`, `Send` and `[Region]` commands all carry it.
2. The wrapper fetches the token from `CsrfTokenUrl` on the first write and keeps it in memory. The response has `Cache-Control: no-store`, and another site can't read it, because the browser's same-origin policy hides the response of a cross-site request.
3. The middleware calls `IAntiforgery.ValidateRequestAsync` for every unsafe request and answers status 400 when the token or the cookie is missing or wrong.

Pages never embed the token, so a cached page, a whole-page patch, a long-lived stream and a compiled template are the same for every viewer. Endpoints that call `DisableAntiforgery()` and endpoints with `[SkipCsrf]` skip the check. A form that posts without Datastar must add the token itself, because the wrapper only changes `fetch`. The demo turns Token mode on when `HYPER_CSRF=token`.

## `UseScriptNonces` sends a strict script policy

`app.UseScriptNonces()` gives each response a new 128-bit nonce and sends this `Content-Security-Policy` header:

```text
script-src 'nonce-…' 'unsafe-eval'; object-src 'none'; base-uri 'none'
```

Hyper writes the nonce on every script tag that it emits, including the scripts that move streamed sections into place. A patch that runs code, such as `Patch.Script` or the title and URL update after a link click, appends an element whose `data-init` runs the code. A patched script element couldn't know the page's nonce. Datastar evaluates its expressions with `Function`, so the policy still needs `'unsafe-eval'`.

`UseScriptNonces` takes an optional callback that receives the nonce and returns the whole header value. An app with its own policy middleware calls `http.SetScriptNonce(nonce)` instead.

## `MapHyperAssets` serves cacheable CSS and script

`app.MapHyperAssets()` serves `/_hyper/styles.css?v=<hash>` and `/_hyper/hyper.js?v=<hash>` with an `ETag` and `Cache-Control: public, max-age=31536000, immutable`. An app that skips `MapHyperAssets()` gets inline `<style>` and `<script>` tags instead.

## The document head takes the app's language, icons and a self-hosted Datastar

`options.Language` and `options.Direction` set `<html lang>` and `<html dir>` for every page. `options.AddHeadElement` writes markup after the title and before Hyper's styles and scripts, so a favicon or a web manifest needs no custom page shell:

```csharp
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

Both samples do this when the file exists. To keep a CDN copy but refuse a changed file, set `DatastarIntegrity` to the file's hash, for example the output of `openssl dgst -sha384 -binary datastar.js | openssl base64 -A` after the `sha384-` prefix. The hash belongs to one release, so change it with the URL.

## Pages can set search and share metadata

Override `Page.Metadata` with a `PageMetadata` value to add a description, canonical URL and
Open Graph share image to the initial HTML. `Page.Title` supplies both the document title and
`og:title`. Omit any metadata field that the page does not need. Supply absolute, public URLs for
the canonical page and share image. Hyper writes them as supplied rather than inferring an origin
from the request.

Datastar navigation updates the title without replacing the rest of the head. Use
`LinkNavigation.Document` for links that should load the destination's complete head.

## GitHub Actions deploys the live site to Fly.io

The [Demo workflow](../.github/workflows/demo.yml) builds and checks the Docker image for
`samples/Site` on pull requests. After provisioning, it deploys from `main` and checks the public
service. Fly terminates HTTPS and sends HTTP to ASP.NET Core on port 8080. The site runs on one
512 MB Machine that stops when idle. Its in-memory state resets when the Machine restarts or a new
version replaces it.

Create a Fly app, then configure the GitHub repository from the checkout:

```sh
flyctl auth login
app=your-fly-app-name
flyctl apps create "$app"
flyctl tokens create deploy --app "$app" --expiry 2160h | gh secret set FLY_API_TOKEN
gh variable set FLY_APP_NAME --body "$app"
```

Use a globally unique app name. Its `https://<app>.fly.dev` address is passed as `Site__PublicOrigin`
so canonical and Open Graph metadata use the live host. The deploy job stays disabled until
`FLY_APP_NAME` is set. After the workflow reaches `main`, use
**Actions → Demo → Run workflow** to deploy without pushing another commit.

## The site publishes with Native AOT

This command publishes without trim or AOT warnings:

```sh
cd samples/Site && dotnet publish -c Release -r linux-x64 -p:PublishAot=true
```

The published app serves HTTPS and HTTP/2 as `dotnet run` does.

Native AOT turns off reflection-based JSON, so Hyper writes and reads JSON through source-generated metadata. Hyper's own context covers strings, numbers and other primitives. An app that sends its own types to the browser registers a `JsonSerializerContext` for them:

```csharp
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(Camera))]
public sealed partial class AppJson : JsonSerializerContext;

options.AddJsonTypes(AppJson.Default);
```

Set `UseStringEnumConverter = true` on the context to write enums as strings, because Hyper's general enum converter needs code that it generates at run time. When reflection is on, as in a normal JIT build, Hyper falls back to it for types that no context lists.

Translated lambdas read captured variables from the compiler's closure classes by field name. The compiler puts those classes inside the type that declares the lambda. The generated code passes that type to Hyper with a `[DynamicallyAccessedMembers(NonPublicNestedTypes)]` annotation, so Native AOT keeps the nested closure classes with their fields and still trims the rest of the app. Hyper checks that each closure is nested in the annotated type before it reads a field.
