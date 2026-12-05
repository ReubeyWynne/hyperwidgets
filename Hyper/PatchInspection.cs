using System.Text;
using Microsoft.AspNetCore.Http;

namespace Hyper;

/// <summary>
/// One step of a <see cref="Patch"/>, as <see cref="Patch.Ops"/> lists it.
/// </summary>
/// <param name="Kind">What the step does.</param>
/// <param name="Target">
/// The key of the element that the step sends, or for an insert the key of the list or sibling element that it goes into
/// or after. For <see cref="PatchOpKind.Signals"/> it is the signals group. For <see cref="PatchOpKind.WholePage"/> it is
/// <c>app</c>. For <see cref="PatchOpKind.Script"/> it is null.
/// </param>
public readonly record struct PatchOp(PatchOpKind Kind, string? Target);

/// <summary>
/// The HTML that one step of a <see cref="Patch"/> sends, as <see cref="Patch.RenderAsync"/> returns it.
/// </summary>
/// <param name="Kind">The kind of the step that produced the HTML.</param>
/// <param name="Target">The target of the step, as in <see cref="PatchOp.Target"/>.</param>
/// <param name="Html">The HTML that the browser receives for the step, as text.</param>
public sealed record PatchFragment(PatchOpKind Kind, string? Target, string Html);

public sealed partial class Patch
{
    private PatchOp[]? ops;

    /// <summary>
    /// The steps of the patch in the order they were added, without rendering anything. Use it to test what a patch
    /// does without a socket. The order of the list is not the order of sending: a patch still applies page elements
    /// first, then widget steps, then signals, then scripts.
    /// </summary>
    /// <remarks>
    /// <see cref="Widgets"/> gives one <see cref="PatchOpKind.Widget"/> op for each widget, with the widget's key as the
    /// target. <see cref="PageElements"/> gives one <see cref="PatchOpKind.PageElement"/> op for each key.
    /// <see cref="WholePage"/> gives one op with the target <c>app</c>. An insert of several items gives
    /// <see cref="PatchOpKind.Prepend"/> or <see cref="PatchOpKind.After"/> for the first item, then
    /// <see cref="PatchOpKind.After"/> for each later one, with the key of the previous item as its target. The list is
    /// built on first use and then kept, so a patch that nobody inspects pays nothing.
    /// </remarks>
    public IReadOnlyList<PatchOp> Ops
    {
        get
        {
            if (ops is { } built) return built;
            var list = new PatchOp[steps.Length];
            for (var i = 0; i < list.Length; i++) list[i] = new PatchOp(steps[i].Kind, steps[i].Target);
            return ops = list;
        }
    }

    /// <summary>
    /// Renders what the browser would receive for this patch, with no socket. It runs the patch against a
    /// <c>DefaultHttpContext</c> that has <paramref name="services"/> as its request services, and returns one fragment
    /// for each step that sends HTML, in the order the patch applies them: page elements and page inserts first, then
    /// widget steps. Removals, signals and scripts send no HTML, so they appear in <see cref="Ops"/> only.
    /// </summary>
    /// <remarks>
    /// A widget step renders exactly as it does in a response. A step that renders a page is only a close
    /// approximation, because the context has no endpoint: the page gets none of the layouts that its route declares.
    /// To include the layouts, render the patch against a context that has the endpoint. Rendering costs what the same
    /// patch costs in a response, and every deferred section that the sent elements contain is loaded first.
    /// </remarks>
    /// <param name="services">The services of the host, as built by <c>AddHyper</c>.</param>
    /// <returns>The fragments, in the order of sending.</returns>
    public async Task<IReadOnlyList<PatchFragment>> RenderAsync(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var http = new DefaultHttpContext { RequestServices = services };
        var result = new List<PatchFragment>(steps.Length);

        if (page is not null)
        {
            var pageSteps = PageSteps(out var whole, out _);
            if (whole)
            {
                var app = await PageRenderer.AssembledAsync(page, http);
                foreach (var step in steps)
                    if (step.Kind == PatchOpKind.WholePage)
                        result.Add(new PatchFragment(step.Kind, step.Target, Encoding.UTF8.GetString(app)));
            }
            else if (pageSteps.Length > 0)
            {
                var fragments = await PageRenderer.FragmentsAsync(page, http, [.. pageSteps.Select(s => s.Kind == PatchOpKind.PageElement ? s.Target! : s.Widget!.RegionKey!)]);
                for (var i = 0; i < pageSteps.Length; i++)
                    result.Add(new PatchFragment(pageSteps[i].Kind, pageSteps[i].Target, Encoding.UTF8.GetString(fragments[i].Html)));
            }
        }

        var alone = await RenderWidgets(http);
        var next = 0;
        foreach (var step in steps)
            if (RendersAlone(step))
                result.Add(new PatchFragment(step.Kind, step.Target, Encoding.UTF8.GetString(alone[next++].Html)));
        return result;
    }
}
