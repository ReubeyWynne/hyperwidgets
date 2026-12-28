using System.Buffers;
using System.IO.Pipelines;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Hyper;

public sealed partial class Patch
{
    internal const int SessionPatchLimit = 65536;

    private static async Task ExecuteSessionStreamAsync(HttpContext http, Func<StreamRequest, IAsyncEnumerable<Patch>> feed)
    {
        if (!SessionStreams.IsProtectedEndpoint(http))
            throw new InvalidOperationException("Protected streams require [Authorize] and cannot allow anonymous access.");
        if (!PageRenderer.IsDatastarRequest(http))
        {
            http.Response.StatusCode = StatusCodes.Status406NotAcceptable;
            return;
        }
        var feature = http.Features.Get<SessionAuthorizationFeature>()
            ?? throw new InvalidOperationException("Protected streams require the session stream authorization result handler.");
        var coordinator = feature.Coordinator;
        var ticket = SessionStreams.Ticket(http);
        if (ticket?.Succeeded != true || ticket.Principal is not { } viewer)
        {
            await WriteSessionTerminalAsync(http, SessionStreamAccess.SignedOut, coordinator);
            return;
        }

        var options = coordinator.Options;
        var clock = coordinator.Clock;
        var logger = coordinator.Logger;
        var lifetime = options.MaximumGrantAge;
        var remaining = ticket.Properties?.ExpiresUtc - clock.GetUtcNow();
        if (remaining is { } time && time <= TimeSpan.Zero)
        {
            await WriteSessionTerminalAsync(http, SessionStreamAccess.SignedOut, coordinator);
            return;
        }

        var initial = remaining is { } left && left < lifetime ? left : lifetime;
        using var lease = new StreamAuthorizationLease(lifetime, clock, initial);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, lease.Lost);
        using var endMonitor = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        var stream = new SessionStreamContext(viewer, ticket.Ticket!.AuthenticationScheme,
            http.Request.PathBase.Add(http.Request.Path), http.Request.QueryString);
        var reason = remaining is { } expiry && expiry <= options.MaximumGrantAge
            ? SessionStreamAccess.SignedOut : SessionStreamAccess.RefreshRequired;

        async Task<SessionStreamAccess?> AssessAsync() =>
            await coordinator.AssessAsync(stream, endMonitor.Token).WaitAsync(endMonitor.Token);

        async Task MonitorAsync()
        {
            try
            {
                while (true)
                {
                    await Task.Delay(TimeSpan.FromTicks(Math.Max(TimeSpan.TicksPerMillisecond, Math.Min(options.RevalidationInterval.Ticks, lifetime.Ticks / 2))), clock, endMonitor.Token);
                    reason = SessionStreamAccess.Unavailable;
                    var started = clock.GetTimestamp();
                    var access = await AssessAsync();
                    if (access is null or SessionStreamAccess.Unavailable) continue;
                    if (access == SessionStreamAccess.Granted)
                    {
                        if (!lease.TryRenew(started)) return;
                        reason = SessionStreamAccess.RefreshRequired;
                        continue;
                    }
                    reason = access.Value;
                    lease.Revoke();
                    return;
                }
            }
            catch (OperationCanceledException) when (endMonitor.IsCancellationRequested)
            {
            }
        }

        Task monitor = Task.CompletedTask;
        try
        {
            reason = SessionStreamAccess.Unavailable;
            var started = clock.GetTimestamp();
            var access = await AssessAsync();
            if (access is null)
            {
                if (remaining is null)
                {
                    await WriteSessionTerminalAsync(http, SessionStreamAccess.SignedOut, coordinator);
                    return;
                }
                reason = remaining <= options.MaximumGrantAge
                    ? SessionStreamAccess.SignedOut : SessionStreamAccess.RefreshRequired;
            }
            else
            {
                if (access != SessionStreamAccess.Granted)
                {
                    await WriteSessionTerminalAsync(http, access.Value, coordinator);
                    return;
                }
                if (!lease.IsActive || clock.GetElapsedTime(started) >= lifetime)
                {
                    await WriteSessionTerminalAsync(http, SessionStreamAccess.Unavailable, coordinator);
                    return;
                }
                reason = remaining is { } initialExpiry && initialExpiry <= options.MaximumGrantAge
                    ? SessionStreamAccess.SignedOut : SessionStreamAccess.RefreshRequired;
                monitor = MonitorAsync();
            }

            if (await PumpSessionAsync(http, feed, lease, stop.Token))
                await WriteSessionTerminalAsync(http, reason, coordinator);
        }
        catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException) when (lease.Lost.IsCancellationRequested)
        {
            await WriteSessionTerminalAsync(http, reason, coordinator);
        }
        catch (Exception ex) when (!http.RequestAborted.IsCancellationRequested)
        {
            var correlationId = ErrorCorrelation.IdFor(http);
            logger?.LogError(ex, "A patch stream failed (CorrelationId: {CorrelationId}).", correlationId);
            await WriteSessionTerminalAsync(http, SessionStreamAccess.Unavailable, coordinator);
        }
        finally
        {
            await endMonitor.CancelAsync();
            await monitor;
        }
    }

    // True means the lease ended before another protected patch could be handed off.
    internal static async Task<bool> PumpSessionAsync(HttpContext http, Func<StreamRequest, IAsyncEnumerable<Patch>> feed,
        StreamAuthorizationLease lease, CancellationToken stop, int limit = SessionPatchLimit)
    {
        if (!lease.IsActive) return true;
        NoteHttp1(http);
        var writer = StartSessionResponse(http);
        using var buffer = new StagedPatchBuffer(limit);
        var staged = new SseWriter(buffer);
        var cursor = http.Request.Headers["Last-Event-ID"].ToString();
        var request = new StreamRequest(cursor.Length == 0 ? null : cursor, http.RequestServices, stop, new PatchStreamStats());
        var sink = new ProtectedStreamSink(http, lease, stop, writer, buffer, staged, request.Stats);
        try
        {
            await RunFeedAsync(request, feed, sink);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        return !sink.TransportAborted && !lease.IsActive && !http.RequestAborted.IsCancellationRequested;
    }

    private sealed class ProtectedStreamSink(HttpContext http, StreamAuthorizationLease lease, CancellationToken stop,
        PipeWriter writer, StagedPatchBuffer buffer, SseWriter staged, PatchStreamStats stats) : IStreamSink
    {
        public bool TransportAborted { get; private set; }

        public async ValueTask<bool> WriteAsync(Patch patch)
        {
            if (!lease.IsActive) return false;
            if (patch.EventId == SessionStreams.TerminalCursor)
                throw new InvalidOperationException("A protected patch cannot use the terminal cursor.");
            buffer.Reset();
            var sent = await patch.StageAsync(http, staged, patch.EventId, stats);
            if (!lease.TryCommit(writer, buffer.Written, http.RequestAborted, out var flush)) return false;
            FlushResult flushed;
            try
            {
                flushed = flush.IsCompletedSuccessfully ? flush.Result : await flush.AsTask().WaitAsync(stop);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                // A blocked transport cannot accept a terminal event. Abort it and authorize any reconnect afresh.
                TransportAborted = true;
                http.Abort();
                return false;
            }
            if (flushed.IsCompleted || flushed.IsCanceled) return false;
            stats.AddPatches(sent);
            return true;
        }
    }

    internal static async Task WriteSessionTerminalAsync(HttpContext http, SessionStreamAccess access, SessionStreamCoordinator coordinator)
    {
        if (http.RequestAborted.IsCancellationRequested) return;
        var terminal = SessionStreams.Notice(http, access, coordinator);
        if (terminal.IsEmpty || terminal.EventId is not null)
            throw new InvalidOperationException("A stream notice must be a non-empty standalone patch without a cursor.");
        using var buffer = new StagedPatchBuffer(SessionPatchLimit);
        await terminal.StageAsync(http, new SseWriter(buffer), SessionStreams.TerminalCursor);
        var writer = StartSessionResponse(http);
        writer.Write(buffer.Written.Span);
        var flush = writer.FlushAsync(http.RequestAborted);
        if (flush.IsCompletedSuccessfully) return;
        try { await flush.AsTask().WaitAsync(TimeSpan.FromSeconds(5), http.RequestAborted); }
        catch (TimeoutException) { http.Abort(); }
    }

    private static PipeWriter StartSessionResponse(HttpContext http)
    {
        if (!http.Response.HasStarted)
        {
            SseWriter.Start(http);
            http.Response.Headers.CacheControl = "no-store";
        }
        return http.Response.BodyWriter;
    }

    private sealed class StagedPatchBuffer(int limit) : PipeWriter, IDisposable
    {
        private byte[]? bytes;
        private int written;

        public ReadOnlyMemory<byte> Written => bytes.AsMemory(0, written);
        public void Reset() => written = 0;

        public override void Advance(int count)
        {
            if (count > limit - written) throw TooLarge();
            written += count;
        }

        public override Memory<byte> GetMemory(int sizeHint = 0)
        {
            var needed = written + Math.Max(1, sizeHint);
            if (needed > limit + 4096) throw TooLarge();
            if (bytes is null || needed > bytes.Length)
            {
                var grown = ArrayPool<byte>.Shared.Rent(Math.Max(needed, Math.Min((bytes?.Length ?? 256) * 2, limit + 4096)));
                Written.Span.CopyTo(grown);
                Dispose();
                bytes = grown;
            }
            return bytes.AsMemory(written);
        }

        public override Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;
        public override void CancelPendingFlush() => throw new NotSupportedException();
        public override void Complete(Exception? exception = null) => Dispose();
        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public void Dispose()
        {
            if (bytes is not null) ArrayPool<byte>.Shared.Return(bytes, clearArray: true);
            bytes = null;
        }

        private static InvalidOperationException TooLarge() => new("Guarded stream patch exceeds the configured SSE byte limit.");
    }
}
