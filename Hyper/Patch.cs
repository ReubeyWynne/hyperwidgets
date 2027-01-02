using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Hyper;

/// <summary>The kind of one step of a <see cref="Patch"/>.</summary>
public enum PatchOpKind
{
    /// <summary>A keyed widget that renders alone and morphs into the element with the same key.</summary>
    Widget,

    /// <summary>An element of a rendered page, sent by key.</summary>
    PageElement,

    /// <summary>The whole <c>app</c> element of a rendered page.</summary>
    WholePage,

    /// <summary>A widget or page element added at the end of a list element.</summary>
    Append,

    /// <summary>A widget or page element added at the start of a list element.</summary>
    Prepend,

    /// <summary>A widget or page element added straight after a sibling element.</summary>
    After,

    /// <summary>An element removed from the page.</summary>
    Remove,

    /// <summary>Signal values set in the browser.</summary>
    Signals,

    /// <summary>JavaScript that runs in the browser.</summary>
    Script,

    /// <summary>A <see cref="Hyper.Command"/> that the browser runs on a dialog or a popover.</summary>
    Command,
}

/// <summary>
/// A set of changes to the current page, sent as Datastar events. A patch is immutable: it is a list of steps, and
/// <c>+</c>, <see cref="Combine"/> and the <c>With</c> methods return new patches.
/// </summary>
/// <remarks>
/// Build a patch from the static factories and join patches with <c>+</c>. Whatever the order of the steps, a patch
/// applies in four phases:
/// <list type="number">
/// <item>Elements of a rendered page through <see cref="PageElements"/> or <see cref="WholePage"/>.</item>
/// <item>Widget steps, in order: <see cref="Widgets"/>, <see cref="Append"/>, <see cref="Prepend"/>, <see cref="After"/> and
/// <see cref="Remove"/>. Each widget renders alone, so nothing renders twice and nothing is compared.</item>
/// <item>One event with all <c>Signals</c> steps, merged.</item>
/// <item>One event for each <see cref="Script"/> and <see cref="Run"/>, in order.</item>
/// </list>
/// A patched widget must render the same alone as inside the page. A patch that renders a page costs a full page render.
/// </remarks>
public sealed partial class Patch : IResult
{
    private readonly Page? page;
    private readonly Step[] steps;
    private readonly bool viewTransition;
    private readonly string? viewTransitionScope;
    private readonly string? id;

    private Patch(Page? page, Step[] steps, bool viewTransition = false, string? id = null, string? viewTransitionScope = null)
    {
        this.page = page;
        this.steps = steps;
        this.viewTransition = viewTransition;
        this.viewTransitionScope = viewTransitionScope;
        this.id = id;
    }

    /// <summary>
    /// The scope that two patches share. A patch with no transition leaves the other's scope as it is. Two transitions
    /// that name different scopes can't share one, so they run on the document.
    /// </summary>
    private static string? MergeScope(bool firstTransition, string? first, bool secondTransition, string? second) =>
        !firstTransition ? second : !secondTransition || first == second ? first : null;

    /// <summary>
    /// One step of a patch. <c>Widget</c> is the widget to render, <c>Value</c> is the payload of a signals or script step.
    /// </summary>
    internal readonly record struct Step(PatchOpKind Kind, string? Target, Widget? Widget = null, object? Value = null);

    /// <summary>A signals group that is already JSON, such as a <see cref="ClientSignals"/> object.</summary>
    private sealed record RawJson(string Json, string Name);

    /// <summary>A patch that changes nothing. It renders nothing and sends no event.</summary>
    public static Patch None { get; } = new(null, []);

    /// <summary>Whether the patch has no steps and so sends nothing. An id or a view transition does not make a patch send.</summary>
    public bool IsEmpty => steps.Length == 0;

    /// <summary>The SSE event id set by <see cref="WithId"/>, or null.</summary>
    internal string? EventId => id;

    private bool Inert => steps.Length == 0 && !viewTransition && id is null;

    /// <summary>
    /// Renders each keyed widget on its own and morphs it into the element with the same key. Nothing else renders.
    /// This is the cheapest patch: one small render and one event for each widget.
    /// </summary>
    /// <param name="widgets">The widgets to send. Null items are skipped.</param>
    /// <returns>The patch, or <see cref="None"/> when there are no widgets.</returns>
    /// <exception cref="ArgumentException">A widget has no key, or two widgets have the same key. The message names the
    /// widget, and for a missing key its position.</exception>
    public static Patch Widgets(params IEnumerable<Widget?> widgets) => Items(widgets, PatchOpKind.Widget, null);

    /// <summary>
    /// Renders the whole page inside its layouts, then sends only the elements with these keys. Datastar morphs each
    /// one into the element with the same id. Layouts come from the endpoint handling the current request.
    /// </summary>
    /// <param name="page">The page to render.</param>
    /// <param name="keys">The keys of the elements to send.</param>
    /// <returns>The patch, or <see cref="None"/> when there are no keys.</returns>
    public static Patch PageElements(Page page, params IEnumerable<string> keys)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(keys);
        var buffer = keys.TryGetNonEnumeratedCount(out var n) ? new Step[n] : new Step[4];
        var count = 0;
        foreach (var key in keys)
        {
            if (count == buffer.Length) Array.Resize(ref buffer, Math.Max(4, count * 2));
            buffer[count++] = new Step(PatchOpKind.PageElement, key);
        }
        if (count == 0) return None;
        if (count != buffer.Length) Array.Resize(ref buffer, count);
        return new Patch(page, buffer);
    }

    /// <summary>
    /// Renders the entire page HTML again, inside its layouts, and sends the whole <c>app</c> element. This relies on
    /// Datastar to morph it into the current DOM, which leaves unchanged elements, focus and scroll position alone.
    /// It changes neither the title nor the URL. Layouts come from the handling endpoint. Deferred sections finish before sending.
    /// </summary>
    /// <param name="page">The page to render.</param>
    public static Patch WholePage(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return new Patch(page, [new Step(PatchOpKind.WholePage, "app")]);
    }

    /// <summary>
    /// Renders each item and adds it at the end of the element with <paramref name="listKey"/>. The items end up in the
    /// order given.
    /// </summary>
    /// <param name="listKey">The key of the list element.</param>
    /// <param name="items">The keyed items to add. Null items are skipped.</param>
    /// <exception cref="ArgumentException">An item has no key, or two items have the same key.</exception>
    public static Patch Append(Key listKey, params IEnumerable<Widget?> items)
    {
        ArgumentNullException.ThrowIfNull(listKey);
        return Items(items, PatchOpKind.Append, listKey.Value);
    }

    /// <summary>
    /// Renders each item and adds it at the start of the element with <paramref name="listKey"/>. The items end up in the
    /// order given, with the first item first. The first is prepended and each later one is sent after the previous.
    /// </summary>
    /// <param name="listKey">The key of the list element.</param>
    /// <param name="items">The keyed items to add. Null items are skipped.</param>
    /// <exception cref="ArgumentException">An item has no key, or two items have the same key.</exception>
    public static Patch Prepend(Key listKey, params IEnumerable<Widget?> items)
    {
        ArgumentNullException.ThrowIfNull(listKey);
        return Items(items, PatchOpKind.Prepend, listKey.Value);
    }

    /// <summary>
    /// Renders each item and adds it straight after the sibling with <paramref name="siblingKey"/>. The items end up in
    /// the order given: the first goes after the sibling and each later one after the previous item.
    /// </summary>
    /// <param name="siblingKey">The key of the element that the first item follows.</param>
    /// <param name="items">The keyed items to add. Null items are skipped.</param>
    /// <exception cref="ArgumentException">An item has no key, or two items have the same key.</exception>
    public static Patch After(Key siblingKey, params IEnumerable<Widget?> items)
    {
        ArgumentNullException.ThrowIfNull(siblingKey);
        return Items(items, PatchOpKind.After, siblingKey.Value);
    }

    /// <summary>Removes the elements with these keys from the page. Nothing renders.</summary>
    /// <param name="keys">The keys of the elements to remove.</param>
    /// <returns>The patch, or <see cref="None"/> when there are no keys.</returns>
    public static Patch Remove(params IEnumerable<Key> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var buffer = keys.TryGetNonEnumeratedCount(out var n) ? new Step[n] : new Step[4];
        var count = 0;
        foreach (var key in keys)
        {
            if (count == buffer.Length) Array.Resize(ref buffer, Math.Max(4, count * 2));
            buffer[count++] = new Step(PatchOpKind.Remove, key.Value);
        }
        if (count == 0) return None;
        if (count != buffer.Length) Array.Resize(ref buffer, count);
        return new Patch(null, buffer);
    }

    /// <summary>Sets a whole signals group in the browser. It replaces any earlier object for the group in the same patch.</summary>
    public static Patch Signals(ClientSignals values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var name = values.SignalName;
        return new Patch(null, [new Step(PatchOpKind.Signals, name, null, new RawJson(values.ToJson(), name))]);
    }

    /// <summary>
    /// Merges values into a signals group in the browser. A null value removes that entry. The patch keeps a copy, so
    /// later changes to <paramref name="values"/> do not change it. Two such steps for one group merge.
    /// </summary>
    public static Patch Signals(string group, IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(values);
        return new Patch(null, [new Step(PatchOpKind.Signals, group, null, new Dictionary<string, string?>(values))]);
    }

    /// <summary>
    /// Merges whole numbers into a signals group in the browser, such as a state for each part of a drawing. The values
    /// arrive as numbers, so a translated lambda can compare or mask them. Two such steps for one group merge.
    /// </summary>
    public static Patch Signals(string group, IReadOnlyDictionary<string, int> values)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(values);
        return new Patch(null, [new Step(PatchOpKind.Signals, group, null, new Dictionary<string, int>(values))]);
    }

    /// <summary>Sets one signal in the browser, for example to clear an input after a submit.</summary>
    public static Patch Signals<T>(Signal<T> signal, T value)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return new Patch(null, [new Step(PatchOpKind.Signals, signal.Name, null, value)]);
    }

    /// <summary>
    /// Runs JavaScript in the browser, as the last events of the patch. It goes through Datastar's expression
    /// evaluation, so it works under a policy without <c>'unsafe-inline'</c>. Never put untrusted text in it.
    /// </summary>
    public static Patch Script(string js)
    {
        ArgumentNullException.ThrowIfNull(js);
        return new Patch(null, [new Step(PatchOpKind.Script, null, null, js)]);
    }

    /// <summary>
    /// Runs a command on a dialog or a popover after the elements have changed, such as
    /// <c>Patch.Run(Command.Close("add-worker"))</c> once a form in that dialog has been saved. It is the same command that
    /// a button takes. A command that has nothing to do, such as closing a closed dialog or a missing one, does nothing.
    /// </summary>
    /// <param name="command">The command and the key of its target.</param>
    public static Patch Run(Command command)
    {
        if (command.Target is null) throw new ArgumentException("The command has no target. Build it with a factory such as Command.Close.", nameof(command));
        return new Patch(null, [new Step(PatchOpKind.Command, command.Target.Value, null, command)]);
    }

    /// <summary>
    /// Restores a keyed form's native defaults after widget updates. Missing targets and elements other than forms
    /// are ignored. The form's native reset event can cancel the reset.
    /// </summary>
    public static Patch ResetForm(Key formKey)
    {
        ArgumentNullException.ThrowIfNull(formKey);
        return new Patch(null, [new Step(PatchOpKind.Script, formKey.Value, null, new FormResetTarget(formKey))]);
    }

    private sealed record FormResetTarget(Key Key)
    {
        public string Script() =>
            $"((el) => {{ if (el instanceof HTMLFormElement) HTMLFormElement.prototype.reset.call(el); }})(document.getElementById({ClientJson.String(Key.Value)}))";
    }

    /// <summary>
    /// Sends the browser to another page of the app. A Datastar request gets a script that calls <c>location.assign</c>,
    /// which makes a full page load. Any other request gets a <c>303 See Other</c> response with a <c>Location</c> header.
    /// </summary>
    /// <param name="url">A path on this server, such as <c>/play/abc</c>. It must start with one slash.</param>
    /// <exception cref="ArgumentException">The URL is empty, has no leading slash, starts with <c>//</c> or <c>/\</c>, or contains a control character.</exception>
    public static Patch Redirect(string url) => Redirect(url, null, null);

    internal static Patch Redirect(string url, Signal<bool>? dirty, string? lossWarning)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (url.Length == 0 || url[0] != '/' || (url.Length > 1 && url[1] is '/' or '\\') || url.Any(char.IsControl))
            throw new ArgumentException("A redirect must go to a path on this server, such as \"/play\". It cannot be an absolute URL, start with \"//\" or contain control characters.", nameof(url));
        return new Patch(null, [new Step(PatchOpKind.Script, null, null, new RedirectTarget(url, dirty, lossWarning))]);
    }

    /// <summary>Sends the browser to the page that <paramref name="route"/> names. See <see cref="Redirect(string)"/>.</summary>
    public static Patch Redirect(IRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return Redirect(route.Url);
    }

    private sealed record RedirectTarget(string Url, Signal<bool>? Dirty, string? LossWarning)
    {
        public string Script() => Dirty is null
            ? $"location.assign({ClientJson.String(Url)})"
            : $"(!{Dirty.Ref.Code} || window.confirm({ClientJson.String(LossWarning!)})) && location.assign({ClientJson.String(Url)})";
    }

    /// <summary>
    /// Adds a browser history entry for <paramref name="url"/> without loading anything. Pair it with the patch that shows
    /// that URL's state, so that a link click updates only part of the page and reload, Back and a shared link still restore it.
    /// It adds no entry when the browser is already at <paramref name="url"/>, which is the case after Back or Forward.
    /// </summary>
    /// <param name="url">A path on this server, with an optional query string, such as <c>/orders?page=2</c>.</param>
    /// <exception cref="ArgumentException">The URL is empty, has no leading slash, starts with <c>//</c> or <c>/\</c>, or contains a control character.</exception>
    public static Patch PushUrl(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (url.Length == 0 || url[0] != '/' || (url.Length > 1 && url[1] is '/' or '\\') || url.Any(char.IsControl))
            throw new ArgumentException("A pushed URL must be a path on this server, such as \"/orders?page=2\". It cannot be an absolute URL, start with \"//\" or contain control characters.", nameof(url));
        return new Patch(null, [new Step(PatchOpKind.Script, null, null, PageRenderer.PushUrlScript(url))]);
    }

    /// <summary>Adds a history entry for the page that <paramref name="route"/> names. See <see cref="PushUrl(string)"/>.</summary>
    public static Patch PushUrl(IRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return PushUrl(route.Url);
    }

    /// <summary>Combines patches into one patch. The fixed phase order still applies. The last event id set wins.</summary>
    /// <exception cref="InvalidOperationException">The patches name different pages.</exception>
    public static Patch Combine(IEnumerable<Patch> patches)
    {
        ArgumentNullException.ThrowIfNull(patches);
        Patch? first = null;
        var buffer = Array.Empty<Step>();
        var count = 0;
        Page? pageOfAll = null;
        var transition = false;
        string? scope = null;
        string? lastId = null;
        var seen = 0;
        foreach (var patch in patches)
        {
            if (seen++ == 0)
            {
                first = patch;
                continue;
            }
            if (seen == 2)
            {
                buffer = new Step[Math.Max(4, first!.steps.Length + patch.steps.Length)];
                first.steps.CopyTo(buffer, 0);
                count = first.steps.Length;
                pageOfAll = first.page;
                transition = first.viewTransition;
                scope = first.viewTransitionScope;
                lastId = first.id;
            }
            if (count + patch.steps.Length > buffer.Length)
                Array.Resize(ref buffer, Math.Max(buffer.Length * 2, count + patch.steps.Length));
            patch.steps.CopyTo(buffer, count);
            count += patch.steps.Length;
            pageOfAll = SamePage(pageOfAll, patch.page);
            scope = MergeScope(transition, scope, patch.viewTransition, patch.viewTransitionScope);
            transition |= patch.viewTransition;
            lastId = patch.id ?? lastId;
        }
        if (seen <= 1) return first ?? None;
        if (count != buffer.Length) Array.Resize(ref buffer, count);
        return new Patch(pageOfAll, buffer, transition, lastId, scope);
    }

    /// <summary>
    /// The two patches one after the other, as a new patch. Neither operand changes. The phases of the patch still apply
    /// in their fixed order. The last id that was set wins. Pages in both patches must be the same page.
    /// </summary>
    /// <exception cref="InvalidOperationException">The patches name different pages.</exception>
    public static Patch operator +(Patch first, Patch second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (second.Inert) return first;
        if (first.Inert) return second;
        var merged = new Step[first.steps.Length + second.steps.Length];
        first.steps.CopyTo(merged, 0);
        second.steps.CopyTo(merged, first.steps.Length);
        return new Patch(SamePage(first.page, second.page), merged, first.viewTransition || second.viewTransition, second.id ?? first.id,
            MergeScope(first.viewTransition, first.viewTransitionScope, second.viewTransition, second.viewTransitionScope));
    }

    private static Page? SamePage(Page? a, Page? b)
    {
        if (a is null) return b;
        if (b is null || ReferenceEquals(a, b) || a.Equals(b)) return a;
        throw new InvalidOperationException("A patch can name only one page. These patches name different pages.");
    }

    /// <summary>
    /// Returns a copy that asks Datastar to apply the page-element steps inside one view transition. Elements that
    /// carry a <see cref="MotionExtensions.MovesAs"/> name animate from their old box to their new one. Browsers
    /// without view transitions, and users who prefer reduced motion, get the patch without animation.
    /// </summary>
    /// <remarks>
    /// Every event with a transition starts a new one and cancels the one before, so the keyed page elements go out as one
    /// event. Inserts and removals are separate events, so they apply at once, before the transition captures the old
    /// state, and don't animate. To animate a new or removed item, patch its whole list by key instead.
    /// </remarks>
    public Patch WithViewTransition() => WithViewTransition((string?)null);

    /// <summary>
    /// Returns a copy that runs the transition on one element instead of the document, with
    /// <c>element.startViewTransition()</c>. Only that element's subtree is captured and animated, so the rest of the
    /// page stays interactive, the element's own <c>overflow</c> clips the animation, and open popovers and dialogs stay
    /// above it. Several scoped transitions can run at once.
    /// </summary>
    /// <param name="scopeKey">The key of the element that contains every element that should animate, or null for the document.</param>
    /// <remarks>
    /// A browser without element-scoped transitions applies the patch without animation, as it does for a document
    /// transition that it can't run. Datastar chooses the scope, and falls back to the document when no element has the key.
    /// Combining two transitions that name different scopes runs them on the document.
    /// </remarks>
    public Patch WithViewTransition(string? scopeKey)
    {
        if (scopeKey is not null) ArgumentException.ThrowIfNullOrWhiteSpace(scopeKey);
        return viewTransition && viewTransitionScope == scopeKey ? this : new Patch(page, steps, true, id, scopeKey);
    }

    /// <summary>
    /// Returns a copy that runs the transition on a region's element only, so the rest of the page stays interactive.
    /// Chain it from a region's handler as <c>patch.WithViewTransition(this)</c>. See <see cref="WithViewTransition(string?)"/>.
    /// </summary>
    /// <param name="region">The region whose element contains every element that should animate.</param>
    public Patch WithViewTransition(Region region)
    {
        ArgumentNullException.ThrowIfNull(region);
        return WithViewTransition(region.EffectiveKey);
    }

    /// <summary>
    /// Returns a copy with an SSE event id. A stream writes the id after the patch, and the browser sends it back as
    /// <c>Last-Event-ID</c> when it reconnects. Combining patches keeps the last id that was set.
    /// </summary>
    /// <param name="id">The event id, such as the revision of the state that the patch shows.</param>
    public Patch WithId(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (id == StreamCursor.Terminal)
            throw new InvalidOperationException("The terminal cursor is reserved for Patch.End.");
        if (id.AsSpan().IndexOfAny('\r', '\n', '\0') >= 0)
            throw new ArgumentException("An event id cannot contain line breaks or null characters.", nameof(id));
        return new Patch(page, steps, viewTransition, id, viewTransitionScope);
    }

    /// <summary>
    /// Answers a Datastar request with this patch and any other request with <paramref name="page"/> as a full document,
    /// which keeps its <see cref="Page.StatusCode"/>. Use it when the page shows the same state as the patch, such as a
    /// sorted table, or when a form post without script needs a page of its own, such as a refusal.
    /// </summary>
    /// <param name="page">The document. It renders only when the request needs it.</param>
    public PatchOrDocument WithDocument(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return new PatchOrDocument(this, page);
    }

    /// <summary>
    /// Answers a Datastar request with this patch and any other request with <c>303 See Other</c> to
    /// <paramref name="route"/>. Use it after a successful write, so that a reload can't send the form again.
    /// </summary>
    /// <remarks>
    /// The name differs from <see cref="WithDocument"/> because a page record can be a route as well. One sends the page as
    /// it is, and the other makes the browser load it.
    /// </remarks>
    /// <param name="route">The page that shows the result of the write.</param>
    public PatchOrDocument WithDocumentAt(IRoute route) => new(this, Redirect(route));

    /// <summary>Builds the steps for <see cref="Widgets"/> and the three insert factories in one array.</summary>
    private static Patch Items(IEnumerable<Widget?> items, PatchOpKind mode, string? target)
    {
        ArgumentNullException.ThrowIfNull(items);
        var buffer = items.TryGetNonEnumeratedCount(out var n) ? new Step[n] : new Step[4];
        var count = 0;
        var position = 0;
        string? firstKey = null;
        HashSet<string>? seen = null;
        var previous = target;
        foreach (var item in items)
        {
            var at = position++;
            if (item is null) continue;
            var key = item.RegionKey?.Value
                ?? throw new ArgumentException($"{item.DisplayName} at position {at} has no key, so a patch cannot find its element.", nameof(items));
            if (count == 0) firstKey = key;
            else if ((seen ??= [firstKey!]).Add(key) is false)
                throw new ArgumentException($"{item.DisplayName} at position {at} has the key '{key}', which another widget in this patch already has.", nameof(items));

            Step step;
            if (mode == PatchOpKind.Widget)
                step = new Step(PatchOpKind.Widget, key, item);
            else if (count == 0 || mode == PatchOpKind.Append)
                step = new Step(mode, target, item);
            else
                step = new Step(PatchOpKind.After, previous, item);
            previous = key;

            if (count == buffer.Length) Array.Resize(ref buffer, Math.Max(4, count * 2));
            buffer[count++] = step;
        }
        if (count == 0) return None;
        if (count != buffer.Length) Array.Resize(ref buffer, count);
        return new Patch(null, buffer);
    }

    private static bool RendersAlone(in Step step) =>
        step.Kind is PatchOpKind.Widget or PatchOpKind.Append or PatchOpKind.Prepend or PatchOpKind.After;

    private static (string Selector, string Mode) InsertTarget(in Step step) => (SseWriter.IdSelector(step.Target!), step.Kind switch
    {
        PatchOpKind.Append => "append",
        PatchOpKind.Prepend => "prepend",
        _ => "after",
    });

    private bool SendsWholePage() => steps.Any(step => step.Kind == PatchOpKind.WholePage);

    private string[] PageKeys() => [.. steps.Where(step => step.Kind == PatchOpKind.PageElement).Select(step => step.Target!)];

    /// <summary>Renders each widget of the patch on its own, in the order of the steps.</summary>
    internal async Task<List<Fragment>> RenderWidgets(HttpContext http)
    {
        List<Fragment>? fragments = null;
        RenderRequest? request = null;
        foreach (var step in steps)
        {
            if (!RendersAlone(step)) continue;
            fragments ??= [];
            request ??= new RenderRequest(http);
            fragments.Add(await PageRenderer.AloneAsync(step.Widget!, http, request));
        }
        return fragments ?? [];
    }

    private (int Bytes, int Events) WriteBuffered(SseWriter sse, List<Fragment> fragments)
    {
        int bytes = 0, events = 0, next = 0;
        for (var i = 0; i < steps.Length; i++)
        {
            var step = steps[i];
            if (step.Kind == PatchOpKind.Remove)
            {
                events++;
                sse.WriteRemoveElements(SseWriter.IdSelector(step.Target!));
                continue;
            }
            if (!RendersAlone(step)) continue;
            events++;
            var fragment = fragments[next++];
            bytes += fragment.Html.Length;
            if (step.Kind == PatchOpKind.Widget)
            {
                sse.WriteElements(fragment.Html, fragment.Svg, null, null);
                continue;
            }
            var (selector, mode) = InsertTarget(step);
            sse.WriteElements(fragment.Html, fragment.Svg, selector, mode);
        }

        Dictionary<string, object?>? signals = null;
        for (var i = 0; i < steps.Length; i++)
            if (steps[i].Kind == PatchOpKind.Signals) MergeSignal(signals ??= [], steps[i].Target!, steps[i].Value);
        if (signals is not null)
        {
            var json = SignalsJson(signals);
            bytes += json.Length;
            events++;
            sse.WriteSignals(json);
        }

        for (var i = 0; i < steps.Length; i++)
        {
            var step = steps[i];
            if (step.Kind is not (PatchOpKind.Script or PatchOpKind.Command)) continue;
            events++;
            sse.WriteScript(step.Value switch
            {
                RedirectTarget redirect => redirect.Script(),
                FormResetTarget reset => reset.Script(),
                Command command => command.Script(),
                var js => (string)js!,
            });
        }
        return (bytes, events);
    }

    /// <summary>Writes the widget steps, removals, signals and scripts. Returns the bytes of HTML and JSON and the number of events.</summary>
    internal async Task<(int Bytes, int Events)> Write(SseWriter sse, List<Fragment> fragments)
    {
        var sent = WriteBuffered(sse, fragments);
        await sse.FlushAsync();
        return sent;
    }

    /// <summary>Writes the widget steps, removals, signals and scripts, and counts them. The write must not sit inside a <c>?.</c> chain, which would skip it when there are no stats.</summary>
    private void WriteAloneBuffered(SseWriter sse, List<Fragment> alone, PatchStreamStats? stats)
    {
        var sent = WriteBuffered(sse, alone);
        stats?.AddPatches(sent);
    }

    private static void MergeSignal(Dictionary<string, object?> signals, string name, object? value)
    {
        if (value is Dictionary<string, string?> entries && signals.GetValueOrDefault(name) is Dictionary<string, string?> earlier)
        {
            var merged = new Dictionary<string, string?>(earlier);
            foreach (var (k, v) in entries) merged[k] = v;
            signals[name] = merged;
        }
        else if (value is Dictionary<string, int> numbers && signals.GetValueOrDefault(name) is Dictionary<string, int> before)
        {
            var merged = new Dictionary<string, int>(before);
            foreach (var (k, v) in numbers) merged[k] = v;
            signals[name] = merged;
        }
        else signals[name] = value;
    }

    private static string SignalsJson(Dictionary<string, object?> signals)
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var w = new System.Text.Json.Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            foreach (var (name, value) in signals)
            {
                w.WritePropertyName(name);
                switch (value)
                {
                    case Dictionary<string, string?> entries:
                        w.WriteStartObject();
                        foreach (var (k, v) in entries)
                            if (v is null) w.WriteNull(k);
                            else w.WriteString(k, v);
                        w.WriteEndObject();
                        break;
                    case Dictionary<string, int> numbers:
                        w.WriteStartObject();
                        foreach (var (k, v) in numbers) w.WriteNumber(k, v);
                        w.WriteEndObject();
                        break;
                    case RawJson raw:
                        // ToJson writes the group inside an object named after it.
                        using (var doc = System.Text.Json.JsonDocument.Parse(raw.Json))
                            (doc.RootElement.TryGetProperty(raw.Name, out var inner) ? inner : doc.RootElement).WriteTo(w);
                        break;
                    default:
                        w.WriteRawValue(HyperJson.Serialize(value, HyperJson.Plain));
                        break;
                }
            }
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private void SendAllBuffered(SseWriter sse, List<Fragment> fragments, PatchStreamStats? stats)
    {
        var html = viewTransition ? fragments.Where(f => !f.Svg).Select(f => f.Html).ToArray() : [];
        if (html.Length > 0)
        {
            byte[] merged = [.. html.SelectMany(bytes => bytes)];
            sse.UseViewTransition = true;
            sse.ViewTransitionScope = viewTransitionScope;
            stats?.AddPatches(merged.Length);
            sse.WriteElements(merged);
        }
        sse.UseViewTransition = false;
        sse.ViewTransitionScope = null;
        for (var i = 0; i < fragments.Count; i++)
        {
            var fragment = fragments[i];
            if (html.Length == 0 || fragment.Svg)
            {
                stats?.AddPatches(fragment.Html.Length);
                sse.WriteElements(fragment.Html, fragment.Svg);
            }
        }
    }

    /// <summary>
    /// Renders and writes the patch as an SSE response. Page elements go first, then widget steps in order, then
    /// signals, then scripts. A page-based patch renders before the response starts, so an error can still become a 500.
    /// </summary>
    public async Task ExecuteAsync(HttpContext http)
    {
        HyperJson.Enter(HyperOptions.For(http));
        try
        {
            await WriteCoreAsync(http, null, null);
        }
        catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
        {
            // The browser left before every section had loaded.
        }
        catch (Exception e)
        {
            var correlationId = ErrorCorrelation.IdFor(http);
            ErrorCorrelation.AttachHeader(http, correlationId);
            http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Patch")
                .LogError(e, "A patch failed to execute (CorrelationId: {CorrelationId}).", correlationId);
            throw;
        }
    }

    /// <summary>
    /// Writes the patch to a response that has already started, then its event id. A layout error in the page shows as the in-page error screen, because a started
    /// response can no longer become a 500. Cancellation propagates to the caller.
    /// </summary>
    /// <param name="http">The request.</param>
    /// <param name="sse">The writer of the open response.</param>
    /// <param name="stats">Counts what this call renders and sends, or null.</param>
    /// <param name="canWrite">Optional check run before rendering and before writing bytes to the response.</param>
    /// <param name="flushCancel">Optional cancellation token for waiting on a blocked flush.</param>
    /// <returns>True when the patch was written, or false when <paramref name="canWrite"/> returned false before writing.</returns>
    internal Task<bool> WriteAsync(HttpContext http, SseWriter sse, PatchStreamStats? stats = null, Func<bool>? canWrite = null, CancellationToken flushCancel = default) =>
        WriteCoreAsync(http, sse, stats, canWrite, flushCancel);

    /// <summary>
    /// The one implementation of writing a patch. A null <paramref name="existing"/> writer means that the response has
    /// not started: it starts after the page and the widgets have rendered, so that an error can still become a 500.
    /// </summary>
    private async Task<bool> WriteCoreAsync(HttpContext http, SseWriter? existing, PatchStreamStats? stats, Func<bool>? canWrite = null, CancellationToken flushCancel = default)
    {
        if (existing is null && id == StreamCursor.Terminal)
            throw new InvalidOperationException("Patch.End can only be sent by a patch stream.");
        var sse = existing;
        if (existing is null && !http.IsDatastarRequest())
        {
            if (Array.Find(steps, s => s.Value is RedirectTarget) is { Value: RedirectTarget target })
            {
                // A plain request, such as a form post without Datastar, follows a redirect response, not a script.
                http.Response.StatusCode = StatusCodes.Status303SeeOther;
                http.Response.Headers.Location = target.Url;
                return true;
            }
            WarnWithoutDocument(http);
        }

        if (canWrite is not null && !canWrite()) return false;

        if (steps.Length > 0)
        {
            var started = Stopwatch.GetTimestamp();
            var alone = await RenderWidgets(http);
            if (alone.Count > 0) stats?.AddRender(Stopwatch.GetElapsedTime(started));

            if (canWrite is not null && !canWrite()) return false;

            if (page is null)
            {
                sse ??= SseWriter.Start(http);
                WriteAloneBuffered(sse, alone, stats);
            }
            else
            {
                sse = await WritePageAsync(http, existing, alone, stats, canWrite, flushCancel);
                if (sse is null) return false;
            }
        }

        if (canWrite is not null && !canWrite()) return false;

        sse ??= SseWriter.Start(http);
        if (id is not null) sse.WriteId(id);
        if (flushCancel.CanBeCanceled)
        {
            var flush = sse.FlushAsync(http.RequestAborted);
            if (!flush.IsCompletedSuccessfully) await flush.WaitAsync(flushCancel);
        }
        else
        {
            await sse.FlushAsync(id == StreamCursor.Terminal ? http.RequestAborted : default);
        }
        return true;
    }

    /// <summary>In development, warns that a request without Datastar receives events, which a browser shows as text.</summary>
    private static void WarnWithoutDocument(HttpContext http)
    {
        if (http.RequestServices?.GetService<IHostEnvironment>()?.IsDevelopment() != true) return;
        http.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Patch")
            .LogWarning("{Method} {Path} answered a request without Datastar with a patch, which a browser shows as text. Call WithDocument or WithDocumentAt on the patch to name the page that this request gets instead.",
                http.Request.Method, http.Request.Path);
    }

    /// <summary>
    /// Writes a page-based patch: the page elements, or the whole <c>app</c> element, then the widget steps, signals and
    /// scripts. Returns the writer, which starts here when the response had not started, or null if <paramref name="canWrite"/> returned false.
    /// </summary>
    private async Task<SseWriter?> WritePageAsync(HttpContext http, SseWriter? existing, List<Fragment> alone, PatchStreamStats? stats, Func<bool>? canWrite, CancellationToken flushCancel)
    {
        var sse = existing;
        var wrote = false;
        try
        {
            if (SendsWholePage())
            {
                // The whole app element waits for its deferred sections.
                sse = await PageRenderer.SendAppAsync(page!, http, sse, stream: false, viewTransition, viewTransitionScope, script: null, showLayoutError: false, stats, canWrite, flushCancel);
                if (sse is null) return null;
            }
            else if (page!.StreamSections ?? HyperOptions.For(http).StreamSections)
            {
                sse = await StreamKeys(http, sse, alone, PageKeys(), stats, canWrite, flushCancel);
                if (sse is null) return null;
                wrote = true;
            }
            else
            {
                // Render and load everything before the response starts, so that an error can still become a 500.
                var started = Stopwatch.GetTimestamp();
                var fragments = await PageRenderer.FragmentsAsync(page, http, PageKeys());
                stats?.AddRender(Stopwatch.GetElapsedTime(started));
                if (canWrite is not null && !canWrite()) return null;
                sse ??= SseWriter.Start(http);
                sse.UseViewTransition = viewTransition;
                sse.ViewTransitionScope = viewTransitionScope;
                SendAllBuffered(sse, fragments, stats);
            }
        }
        catch (LayoutException e) when (existing is not null)
        {
            if (canWrite is not null && !canWrite()) return null;
            // The response has started, so the error cannot become a 500. Show it in the page, as a page load does.
            var error = PageRenderer.LayoutErrorHtml(e, http);
            stats?.AddPatches(error.Length);
            existing.WriteElements(error);
        }

        if (canWrite is not null && !canWrite()) return null;
        sse ??= SseWriter.Start(http);
        sse.UseViewTransition = false;
        sse.ViewTransitionScope = null;
        if (!wrote) WriteAloneBuffered(sse, alone, stats);
        return sse;
    }

    /// <summary>
    /// Sends the elements at once with the placeholders of their deferred sections, then each section as it loads.
    /// The page renders before the response starts, so a layout error in it still becomes a 500 on a response that has
    /// not started. A section that fails later shows its error in place, as it does on a full page load.
    /// </summary>
    private async Task<SseWriter?> StreamKeys(HttpContext http, SseWriter? existing, List<Fragment> alone, string[] keys, PatchStreamStats? stats, Func<bool>? canWrite, CancellationToken flushCancel)
    {
        var started = Stopwatch.GetTimestamp();
        HashSet<string>? capture = keys.Length == 1 ? null : keys.ToHashSet();
        var captureSingle = keys.Length == 1 ? keys[0] : null;
        var shared = PageRenderer.Render(PageRenderer.Compose(page!, http), http, capture, captureSingle: captureSingle, documentScroll: page!.DocumentScroll);
        if (!shared.HasPending && !viewTransition)
        {
            try
            {
                var written = shared.Out.Written;
                // Validate all keys exist before starting the response.
                for (var i = 0; i < keys.Length; i++)
                {
                    if (!shared.TryGetCapturedRange(keys[i], out _))
                        throw new InvalidOperationException($"{page!.GetType().Name} rendered no element with the key '{keys[i]}'.");
                }
                stats?.AddRender(Stopwatch.GetElapsedTime(started));

                if (canWrite is not null && !canWrite()) return null;

                var sseFast = existing ?? SseWriter.Start(http);
                sseFast.UseViewTransition = false;
                sseFast.ViewTransitionScope = null;
                for (var i = 0; i < keys.Length; i++)
                {
                    var key = keys[i];
                    shared.TryGetCapturedRange(key, out var range);
                    var slice = written[range.Start..range.End];
                    stats?.AddPatches(slice.Length);
                    sseFast.WriteElements(slice, shared.IsSvgCaptured(key));
                }
                WriteAloneBuffered(sseFast, alone, stats);
                return sseFast;
            }
            finally
            {
                shared.Out.Dispose();
            }
        }

        capture ??= new HashSet<string> { captureSingle! };
        using var resolver = new Resolver(capture, http.RequestAborted);
        try
        {
            // A key that is inside a section can only be found by loading sections, so that key waits.
            var fragments = new List<Fragment>(keys.Length);
            List<PendingSection>? later = null;
            foreach (var key in keys)
            {
                if (shared.TryGetCapturedRange(key, out var range))
                {
                    fragments.Add(new Fragment(shared.Out.ToArray(range.Start, range.End - range.Start), shared.IsSvgCaptured(key)));
                    if (shared.HasPending)
                    {
                        later ??= [];
                        later.AddRange(shared.Pending.Where(p => p.Start >= range.Start && p.End <= range.End));
                    }
                }
                else
                {
                    fragments.Add(await Sections.Find(shared, key, resolver)
                        ?? throw new InvalidOperationException($"{page!.GetType().Name} rendered no element with the key '{key}'."));
                }
            }
            stats?.AddRender(Stopwatch.GetElapsedTime(started));

            if (canWrite is not null && !canWrite()) return null;

            var sse = existing ?? SseWriter.Start(http);
            sse.UseViewTransition = viewTransition;
            sse.ViewTransitionScope = viewTransitionScope;
            SendAllBuffered(sse, fragments, stats);
            sse.UseViewTransition = false;
            sse.ViewTransitionScope = null;
            WriteAloneBuffered(sse, alone, stats);
            if (later is { Count: > 0 })
            {
                if (flushCancel.CanBeCanceled)
                {
                    var flush = sse.FlushAsync(http.RequestAborted);
                    if (!flush.IsCompletedSuccessfully) await flush.WaitAsync(flushCancel);
                }
                else
                {
                    await sse.FlushAsync();
                }
                await foreach (var (_, content) in Sections.Stream(later.Distinct(), http.RequestAborted))
                {
                    try
                    {
                        if (canWrite is not null && !canWrite()) return null;
                        stats?.AddPatches(content.Out.Written.Length);
                        await sse.PatchElements(content.Out.Written);
                    }
                    finally { content.Out.Dispose(); }
                }
            }
            return sse;
        }
        finally
        {
            shared.Out.Dispose();
        }
    }
}
