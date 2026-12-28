using System.Buffers;
using System.IO.Pipelines;
using Microsoft.AspNetCore.Http;

namespace Hyper;

public sealed partial class Patch
{
    /// <summary>
    /// Streams standalone, non-deferred patches under a fresh host lease. A null lease denies access before replay.
    /// The result owns the returned lease. The feed must observe cancellation.
    /// </summary>
    /// <param name="authorize">Acquires a lease for the current viewer and resource on every new connection.</param>
    /// <param name="feed">Produces protected patches after authorization, with the client's resume cursor.</param>
    /// <param name="terminal">A standalone public notice, independent of protected state. Must contain a patch operation.</param>
    /// <param name="terminalCursor">A reserved cursor unique to this feed. A reconnect carrying it receives HTTP 204.</param>
    /// <param name="maxPatchBytes">Maximum staged SSE bytes per patch, including the cursor.</param>
    public static IResult GuardedStream(Func<HttpContext, ValueTask<StreamAuthorizationLease?>> authorize,
        Func<StreamRequest, IAsyncEnumerable<Patch>> feed, Patch terminal, string terminalCursor, int maxPatchBytes = 65536)
    {
        ArgumentNullException.ThrowIfNull(authorize);
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentException.ThrowIfNullOrWhiteSpace(terminalCursor);
        if (terminalCursor.Any(c => c is '\r' or '\n' or '\0'))
            throw new ArgumentException("Invalid terminal cursor.", nameof(terminalCursor));
        if (terminal.IsEmpty || terminal.page is not null || terminal.EventId is not null)
            throw new ArgumentException("Supply a standalone public patch without a cursor.", nameof(terminal));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPatchBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxPatchBytes, int.MaxValue - 4096);
        return new GuardedFeedResult(authorize, feed, terminal, terminalCursor, maxPatchBytes);
    }

    private sealed class GuardedFeedResult(Func<HttpContext, ValueTask<StreamAuthorizationLease?>> authorize,
        Func<StreamRequest, IAsyncEnumerable<Patch>> feed, Patch terminal, string terminalCursor, int maxPatchBytes) : IResult
    {
        public async Task ExecuteAsync(HttpContext http)
        {
            var cursor = http.Request.Headers["Last-Event-ID"].ToString();
            if (cursor == terminalCursor)
            {
                http.Response.Headers.CacheControl = "no-store";
                http.Response.StatusCode = StatusCodes.Status204NoContent;
                return;
            }

            try
            {
                using var lease = await authorize(http);
                var buffer = new StagedPatchBuffer(maxPatchBytes);
                var staged = new SseWriter(buffer);
                SseWriter.Start(http);
                http.Response.Headers.CacheControl = "no-store";

                if (lease?.IsActive == true)
                {
                    using var stop = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, lease.Lost);
                    var request = new StreamRequest(cursor.Length == 0 ? null : cursor, http.RequestServices, stop.Token, new PatchStreamStats());
                    try
                    {
                        await foreach (var patch in feed(request).WithCancellation(stop.Token))
                        {
                            if (!lease.IsActive) break;
                            if (patch.EventId == terminalCursor)
                                throw new InvalidOperationException("A protected patch cannot use the terminal cursor.");
                            if (patch.IsEmpty && patch.EventId is null) continue;
                            buffer.Reset();
                            var sent = await patch.StageAsync(http, staged, patch.EventId, request.Stats);
                            if (!lease.TryCommit(http.Response.BodyWriter, buffer.Written, http.RequestAborted, out var flush)) break;
                            var flushed = await flush;
                            if (flushed.IsCompleted || flushed.IsCanceled) return;
                            request.Stats.AddPatches(sent);
                        }
                    }
                    catch (OperationCanceledException) when (stop.IsCancellationRequested)
                    {
                    }

                    if (lease.IsActive) return;
                }

                http.RequestAborted.ThrowIfCancellationRequested();
                buffer.Reset();
                await terminal.StageAsync(http, staged, terminalCursor);
                await http.Response.BodyWriter.WriteAsync(buffer.Written, http.RequestAborted);
            }
            catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
            {
                // The viewer disconnected.
            }
        }
    }

    private sealed class StagedPatchBuffer(int limit) : PipeWriter
    {
        private readonly byte[] bytes = new byte[limit + 4096];
        private int written;

        public ReadOnlyMemory<byte> Written => bytes.AsMemory(0, written);

        public void Reset() => written = 0;

        public override void Advance(int bytes)
        {
            if (bytes > limit - written) throw TooLarge();
            written += bytes;
        }

        public override Memory<byte> GetMemory(int sizeHint = 0)
        {
            if (sizeHint > bytes.Length - written) throw TooLarge();
            return bytes.AsMemory(written);
        }

        public override Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;
        public override void CancelPendingFlush() => throw new NotSupportedException();
        public override void Complete(Exception? exception = null) => throw new NotSupportedException();
        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        private static InvalidOperationException TooLarge() => new("Guarded stream patch exceeds the configured SSE byte limit.");
    }
}
