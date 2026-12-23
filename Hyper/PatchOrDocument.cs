using Microsoft.AspNetCore.Http;

namespace Hyper;

/// <summary>
/// One answer for both kinds of request: a <see cref="Hyper.Patch"/> for a page that is open in the browser, and a
/// document for a request without Datastar, such as a page load, a shared link or a form post without script. Build it
/// with <see cref="Patch.WithDocument(Page)"/> or <see cref="Patch.WithDocument(IRoute)"/>.
/// </summary>
/// <remarks>
/// It isn't a patch, so it can't be added to one or sent in a stream, where a document has no meaning. Only the answer
/// that the request needs is rendered.
/// </remarks>
public sealed class PatchOrDocument : IResult
{
    internal PatchOrDocument(Patch patch, IResult document)
    {
        Patch = patch;
        Document = document;
    }

    /// <summary>The answer to a Datastar request.</summary>
    public Patch Patch { get; }

    /// <summary>The answer to any other request: a <see cref="Page"/>, or a <see cref="Patch.Redirect(IRoute)"/>.</summary>
    public IResult Document { get; }

    /// <summary>Sends the patch or the document, and tells caches that the answer depends on the <c>Datastar-Request</c> header.</summary>
    public Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        httpContext.Response.Headers.Append("Vary", "Datastar-Request");
        IResult answer = PageRenderer.IsDatastarRequest(httpContext) ? Patch : Document;
        return answer.ExecuteAsync(httpContext);
    }
}
