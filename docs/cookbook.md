# Cookbook

Practical recipes for building production applications with `Hyper`, `Hyper.UI`, `[Region]`, `Patch`, and ASP.NET Core.

## 1. Guarded pages and regions with authorisation

Standard ASP.NET Core attributes such as `[Authorize]` and `[AllowAnonymous]` work on both `[Route]` handlers and `[Region]` classes. Place attributes on a `[Region]` class to protect both its initial SSR `[Load]` and all `[Command]` endpoints automatically:

```csharp title="AdminAuditRegion.cs"
[Authorize(Roles = "Admin")]
[Region("/regions/audit-log")]
public sealed partial record AdminAuditRegion : Region
{
    protected override Widget Placeholder() =>
        Text("Checking permissions...", style: TextStyle.Muted);

    [Load]
    public Widget Load(AuditStore store) =>
        AuditTable(store.RecentEntries());

    protected override Widget OnUnauthorized() =>
        Card(StatusDot(Status.Warning, "Administrator access required to view the audit log."));
}
```

When an unauthenticated viewer loads a page containing `AdminAuditRegion`, Hyper runs `AuthorizeAsync` against `[Load]`, skips executing `Load(store)`, and renders `OnUnauthorized()` cleanly in place without crashing the surrounding page.

## 2. Independent loading with `Deferred` and `RegionLoad.Lazy`

Choose `Deferred` for a slow, one-off data query during initial SSR, and `RegionLoad.Lazy` for a shared interactive region that should fetch on mount after first paint:

```csharp title="DashboardPage.cs"
protected override Widget Scaffold() =>
    Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 24, children: [
        Deferred("sales-summary", ct => reports.LoadAsync(ct),
            build: summary => SalesCard(summary),
            placeholder: SizedBox(height: 120, child: Text("Loading summary...", style: TextStyle.Muted))),
        new RecentReleasesRegion("dashboard") { LoadMode = RegionLoad.Lazy },
    ]);
```

> [!WARNING]
> A `Deferred` section resolves its final content using the placeholder's `LayoutContext`. Both the placeholder and the resolved widget must expand on the same axes (`Width`, `Height`), or the streamed section throws a `LayoutException`.

## 3. Validated forms with file uploads

Combine HTML5 constraint validation (`required`, `min`, `max`, `accept`) with typed `Signals` reading on the server. Datastar reads files selected in `FileField` as base64 JSON payloads matching `Signal<UploadedFile[]>`, so handlers inspect uploads without parsing multipart bodies:

```csharp title="ReleaseFormRegion.cs"
[Region("/regions/release-form")]
public sealed partial record ReleaseFormRegion : Region
{
    private static readonly Signal<string> Tag = new("releaseTag");
    private static readonly Signal<UploadedFile[]> Manifest = new("releaseManifest");

    protected override Widget Placeholder() => Text("Loading form...", style: TextStyle.Muted);

    [Load]
    public Widget Load() => BuildForm();

    [Command("POST /")]
    public Patch Submit(string tag, UploadedFile[]? manifest)
    {
        if (tag.Trim() is not { Length: > 0 } version || version.Contains(' '))
            return Replace(BuildForm(tagError: "Enter a semantic version tag without spaces."));

        if (manifest?.FirstOrDefault() is not { } file)
            return Replace(BuildForm(manifestError: "Choose a manifest file to upload."));

        return Patch.Maybe(
            file.ReadBytes,
            bytes => Replace(BuildForm(confirmation: StatusDot(Status.Success, $"Uploaded {version} ({bytes.Length:N0} bytes)")))
                + Patch.Signals(Manifest, []),
            _ => Replace(BuildForm(manifestError: "The manifest could not be read.")));
    }

    private Widget BuildForm(string? tagError = null, string? manifestError = null, Widget? confirmation = null) =>
        Card(Form(spacing: Space.Md, onSubmit: Actions.Submit(), children: [
            Field("Release tag", TextField(Tag, required: true, name: "tag"), error: tagError),
            Field("Manifest file", FileField(Manifest, accept: ".json,.txt", name: "manifest"), error: manifestError),
            SubmitButton("Publish release"),
            confirmation,
        ]).Signals("{releaseTag: '', releaseManifest: []}", ifMissing: true));
}
```

Pass any server error string back to `Field(..., error: ...)` to attach `aria-invalid="true"` and link the error element via `aria-describedby` in one round trip.

## 4. Resumable live streams with `closeWhenRemoved`

Keep progress panels and multiplayer feeds bounded cleanly across link navigation by attaching `closeWhenRemoved: true` to `.Init(Get(...))` and yielding SSE IDs from `Patch.Stream`:

```csharp title="JobProgressPanel.cs"
Container(key: $"job-{jobId}", child: JobStatusCard(job))
    .Init(Get($"/jobs/{jobId}/stream", closeWhenRemoved: true))
```

```csharp title="JobStreamEndpoints.cs"
site.MapGet("/jobs/{id:int}/stream", (int id, JobStore jobs) =>
    Patch.Stream(req => StreamJob(id, req, jobs)));

static async IAsyncEnumerable<Patch> StreamJob(
    int id, StreamRequest req, JobStore jobs,
    [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
{
    await foreach (var snap in jobs.Watch(id, req.LastEventId, ct))
    {
        var patch = snap.TooOld
            ? Patch.WholePage(new JobPage(snap.Job))
            : Patch.PageElements(new JobPage(snap.Job), $"job-{id}");
        yield return patch.WithId(snap.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
```

Using HTTP/2 (`builder.UseHttp2(...)`) shares one TCP connection across unlimited open tabs, avoiding the browser's six-connection HTTP/1.1 limit.

## 5. Custom brand theme in `@layer hw.app`

Override `Drafting.Theme` tokens with `With`, define scoped `ThemeData` variants, register everything once in `AddHyper`, and use `@layer hw.app` rules with `revert-layer` when customising specific kit buttons:

```csharp title="ThemeSetup.cs"
public static ThemeData BrandTheme { get; } = Drafting.Theme
    .With(Colors.Accent, "#0f52ba", "#60a5fa")
    .With(Colors.Canvas, "#fafaf9", "#0c0e12");

public static ThemeData DenseSidebar { get; } = (BrandTheme with { Name = "dense-side" })
    .With(Tokens.PanelStyle, "ruled")
    .With(Tokens.LabelStyle, "mono");

builder.Services.AddHyper(options =>
{
    options.UseHyperUI(BrandTheme);
    options.AddTheme(DenseSidebar);
    options.AddCss("""
        .brand-pill.ui-btn { background: revert-layer; border-radius: 999px; }
        """);
});
```

Place `Theme(DenseSidebar, child)` on a parent wrapper so container style queries cascade `--ui-panel: ruled` and `--ui-label: mono` down to descendant `Panel` and `Label` widgets.

## 6. Production checklist

Verify these settings before deploying to production:

- **HTTP/2 enabled**: Call `builder.UseHttp2(httpsPort: ...)` locally or terminate TLS with HTTP/2 behind your reverse proxy ([Hosting guide](hosting.md)).
- **CSP and CSRF active**: Call `app.UseScriptNonces()` and `app.UseHyperCsrf()` before `MapRoutes()`. Check whether external scripts or analytics need `AddModule(...)` or a custom CSP builder callback.
- **Static assets mapped**: Serve immutable static CSS and JS assets via `app.MapHyperAssets(datastarFile: localDatastar)` with local SRI integrity checks.
- **Source-generated JSON registered**: Register every signal payload and custom data class used in `ClientSignals` or `Patch.Signals` on a `JsonSerializerContext` passed to `options.AddJsonTypes(...)`.
- **Template verification scoped to dev/CI**: Keep `options.VerifyTemplates = builder.Environment.IsDevelopment() || Environment.GetEnvironmentVariable("HYPER_VERIFY") == "1"` so production skips redundant double renders while CI catches template drift.
- **Native AOT build verified**: Run `dotnet publish -c Release -r linux-x64 -p:PublishAot=true` cleanly with zero `IL2026` or `IL3050` warnings.
