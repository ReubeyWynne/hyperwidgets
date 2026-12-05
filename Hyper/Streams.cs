using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.IO.Pipelines;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hyper;
/// <summary>The stream entry points of <see cref="Patch"/>.</summary>
public sealed partial class Patch
{
    /// <summary>
    /// Keeps the response open and lets the handler send patches over time, for example while a job runs.
    /// The stream ends when the handler returns or the browser disconnects.
    /// </summary>
    public static IResult Stream(Func<PatchStream, CancellationToken, Task> run) => new StreamResult(run);

    /// <summary>
    /// Keeps the response open and sends each patch that the sequence yields, in order. A patch that renders a page
    /// finishes, deferred sections included, before the sequence moves on. The stream ends when the sequence ends or the
    /// browser disconnects.
    /// </summary>
    /// <remarks>
    /// The sequence is enumerated with the request's cancellation token, so an <c>[EnumeratorCancellation]</c> parameter
    /// of an iterator receives it. Patches with no steps and no id are skipped. An id-only patch writes just its id.
    /// </remarks>
    /// <param name="patches">The patches to send, such as an <c>async</c> iterator that waits for changes.</param>
    public static IResult Stream(IAsyncEnumerable<Patch> patches)
    {
        ArgumentNullException.ThrowIfNull(patches);
        return new FeedResult(_ => patches);
    }

    /// <summary>
    /// Like <see cref="Stream(IAsyncEnumerable{Patch})"/>, but builds the sequence for each request. The request gives
    /// the <c>Last-Event-ID</c> of a reconnecting browser, the request services and the cancellation token, so the
    /// sequence can resume from the id of the last patch that the browser received.
    /// </summary>
    /// <param name="feed">Builds the sequence of patches for one request.</param>
    public static IResult Stream(Func<StreamRequest, IAsyncEnumerable<Patch>> feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        return new FeedResult(feed);
    }

    internal sealed class FeedResult(Func<StreamRequest, IAsyncEnumerable<Patch>> feed) : IResult
    {
        public async Task ExecuteAsync(HttpContext http)
        {
            StreamResult.NoteHttp1(http);
            var sse = SseWriter.Start(http);
            var stats = new PatchStreamStats();
            var request = new StreamRequest(PatchStream.ReadLastEventId(http), http.RequestServices, http.RequestAborted, stats);
            try
            {
                await foreach (var patch in feed(request).WithCancellation(http.RequestAborted))
                {
                    if (patch.IsEmpty && patch.EventId is null) continue;
                    await patch.WriteAsync(http, sse, stats);
                }
            }
            catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
            {
                // The browser went away. The work that the stream was watching carries on.
            }
        }
    }

    internal sealed class StreamResult(Func<PatchStream, CancellationToken, Task> run) : IResult
    {
        public async Task ExecuteAsync(HttpContext http)
        {
            NoteHttp1(http);
            var stream = new PatchStream(http, SseWriter.Start(http));
            try
            {
                await run(stream, http.RequestAborted);
            }
            catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
            {
                // The browser went away. The work that the stream was watching carries on.
            }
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
}

/// <summary>What a patch feed learns about the request that opened its stream.</summary>
/// <param name="LastEventId">The id of the last event that the browser received before it reconnected, from the
/// <c>Last-Event-ID</c> header, or null on a first connection.</param>
/// <param name="Services">The request services.</param>
/// <param name="Aborted">Set when the browser disconnects. The pump also passes it to the sequence's enumerator.</param>
/// <param name="Stats">What the pump has rendered and sent so far on this stream, as <see cref="PatchStream.Stats"/> does.
/// The pump updates it after each patch that it writes, so a feed can read it when it asks for the next patch.</param>
public sealed record StreamRequest(string? LastEventId, IServiceProvider Services, CancellationToken Aborted, PatchStreamStats Stats);

/// <summary>An open SSE response that a handler writes patches to.</summary>
public sealed class PatchStream
{
    private readonly HttpContext http;
    private readonly SseWriter sse;

    internal PatchStream(HttpContext http, SseWriter sse)
    {
        this.http = http;
        this.sse = sse;
    }

    /// <summary>What this stream has rendered and sent so far.</summary>
    public PatchStreamStats Stats { get; } = new();

    /// <summary>
    /// The id of the last event that the browser received before it reconnected, from the <c>Last-Event-ID</c> header,
    /// or null on a first connection. Send each patch with an id, such as the revision of the state that it shows, and
    /// a stream that reconnects can resume from that point.
    /// </summary>
    public string? LastEventId => ReadLastEventId(http);

    internal static string? ReadLastEventId(HttpContext http) =>
        http.Request.Headers["Last-Event-ID"] is { Count: > 0 } id ? id.ToString() : null;

    /// <summary>
    /// Renders and sends a patch of any kind, including page-based patches and their deferred sections, and waits until
    /// it is all sent. <paramref name="id"/> becomes the SSE event id, after the patch, and replaces an id that
    /// <see cref="Patch.WithId"/> set. The browser sends it back as <see cref="LastEventId"/> when it reconnects. A
    /// layout error in a page shows as the in-page error screen and does not end the stream.
    /// </summary>
    public Task Send(Patch patch, string? id = null)
    {
        ArgumentNullException.ThrowIfNull(patch);
        return patch.WriteAsync(http, sse, Stats, id);
    }
}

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
