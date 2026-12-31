using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hyper;
/// <summary>The stream entry points of <see cref="Patch"/>.</summary>
public sealed partial class Patch
{
    /// <summary>
    /// Builds a patch sequence for each request and sends its patches in order. Each patch finishes before the next
    /// one is requested. The request provides the last event id, services, cancellation and stream statistics.
    /// </summary>
    /// <remarks>
    /// The sequence is enumerated with the request's cancellation token. An empty patch is skipped unless it has an id.
    /// </remarks>
    /// <param name="feed">Builds the sequence of patches for one request.</param>
    public static IResult Stream(Func<StreamRequest, IAsyncEnumerable<Patch>> feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        return new FeedResult(feed);
    }

    /// <summary>
    /// Ends a patch stream after sending the optional final patch. A reconnect carrying the terminal cursor receives
    /// HTTP 204. Wrap the final patch after composing it. Use this only in a <see cref="Stream"/> feed.
    /// </summary>
    public static Patch End(Patch? final = null)
    {
        final ??= None;
        return new Patch(final.page, final.steps, final.viewTransition, StreamCursor.Terminal, final.viewTransitionScope);
    }

    internal sealed class FeedResult(Func<StreamRequest, IAsyncEnumerable<Patch>> feed) : IResult
    {
        public async Task ExecuteAsync(HttpContext http)
        {
            if (http.GetEndpoint()?.Metadata.GetMetadata<SessionStreamAttribute>() is not null)
            {
                await ExecuteSessionStreamAsync(http, feed);
                return;
            }

            if (StreamCursor.TryStop(http)) return;

            NoteHttp1(http);
            var sse = SseWriter.Start(http);
            var stats = new PatchStreamStats();
            var request = new StreamRequest(StreamCursor.Read(http), http.RequestServices, http.RequestAborted, stats);
            try
            {
                await RunFeedAsync(request, feed, new DirectStreamSink(http, sse, stats));
            }
            catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
            {
                // The browser went away. The work that the stream was watching carries on.
            }
            catch (Exception e)
            {
                var correlationId = ErrorCorrelation.IdFor(http);
                http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Stream")
                    .LogError(e, "A patch stream failed (CorrelationId: {CorrelationId}).", correlationId);
                var error = ErrorCorrelation.GenericErrorHtml(http, correlationId);
                stats.AddPatches(error.Length);
                await sse.PatchElements(error);
            }
        }
    }

    private interface IStreamSink
    {
        ValueTask<bool> WriteAsync(Patch patch);
    }

    private readonly struct DirectStreamSink(HttpContext http, SseWriter sse, PatchStreamStats stats) : IStreamSink
    {
        public async ValueTask<bool> WriteAsync(Patch patch)
        {
            await patch.WriteAsync(http, sse, stats);
            return true;
        }
    }

    private static async Task<bool> RunFeedAsync<TSink>(StreamRequest request,
        Func<StreamRequest, IAsyncEnumerable<Patch>> feed, TSink sink) where TSink : IStreamSink
    {
        await foreach (var patch in feed(request).WithCancellation(request.Aborted))
        {
            if (patch.IsEmpty && patch.EventId is null) continue;
            if (!await sink.WriteAsync(patch)) return false;
            if (patch.EventId == StreamCursor.Terminal) return true;
        }
        return false;
    }

    /// <summary>
    /// Logs once for each host when a stream runs over HTTP/1.1. A browser opens at most six HTTP/1.1 connections
    /// to one site, and each open stream holds one, so a seventh tab with a stream can't load.
    /// </summary>
    internal static void NoteHttp1(HttpContext http)
    {
        if (!HttpProtocol.IsHttp10(http.Request.Protocol) && !HttpProtocol.IsHttp11(http.Request.Protocol)) return;
        var options = HyperOptions.For(http);
        if (Interlocked.Exchange(ref options.NotedHttp1, 1) == 1) return;
        http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Streams").LogInformation(
            "A stream is running over {Protocol}. Browsers open at most six HTTP/1.1 connections to a site, and each " +
            "open stream holds one, so a seventh tab with a stream can't load. Serve the app over HTTPS, where " +
            "browsers use HTTP/2, or behind a proxy that speaks HTTP/2 to browsers.", http.Request.Protocol);
    }
}

internal static class StreamCursor
{
    internal const string Terminal = "~hyper-session-ended";
    private const string Header = "Last-Event-ID";

    internal static string? Read(HttpContext http) =>
        http.Request.Headers[Header] is { Count: > 0 } id ? id.ToString() : null;

    internal static bool TryStop(HttpContext http)
    {
        if (http.Request.Headers[Header] != Terminal) return false;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.StatusCode = StatusCodes.Status204NoContent;
        return true;
    }
}

/// <summary>What a patch feed learns about the request that opened its stream.</summary>
/// <param name="LastEventId">The id of the last event that the browser received before it reconnected, from the
/// <c>Last-Event-ID</c> header, or null on a first connection.</param>
/// <param name="Services">The request services.</param>
/// <param name="Aborted">Set when the browser disconnects. The pump also passes it to the sequence's enumerator.</param>
/// <param name="Stats">What the pump has rendered and sent so far on this stream.
/// The pump updates it after each patch that it writes, so a feed can read it when it asks for the next patch.</param>
public sealed record StreamRequest(string? LastEventId, IServiceProvider Services, CancellationToken Aborted, PatchStreamStats Stats);

/// <summary>Counts what one patch stream has rendered and sent.</summary>
public sealed class PatchStreamStats
{
    /// <summary>How many times the stream rendered widgets for a patch.</summary>
    public int Renders { get; private set; }

    /// <summary>How many SSE events the stream sent.</summary>
    public int Patches { get; private set; }

    /// <summary>The bytes of HTML and JSON that the stream sent, without the SSE framing.</summary>
    public long Bytes { get; private set; }

    public TimeSpan RenderTime { get; private set; }
    public TimeSpan LastRender { get; private set; }

    internal void AddRender(TimeSpan time)
    {
        Renders++;
        RenderTime += time;
        LastRender = time;
    }

    internal void AddPatches(int bytes, int events = 1)
    {
        Patches += events;
        Bytes += bytes;
    }

    internal void AddPatches((int Bytes, int Events) sent) => AddPatches(sent.Bytes, sent.Events);
}
