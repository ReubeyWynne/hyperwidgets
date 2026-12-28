using System.Buffers;
using System.IO.Pipelines;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hyper;

public sealed partial class Patch
{
    internal const int SessionPatchLimit = 65536;

    private sealed class SessionFeedResult(Func<StreamRequest, IAsyncEnumerable<Patch>> feed) : IResult
    {
        public async Task ExecuteAsync(HttpContext http)
        {
            if (!SessionStreams.IsEndpoint(http) || !http.Items.ContainsKey(SessionStreams.Authorized))
                throw new InvalidOperationException("Protected streams require [Authorize], [SessionStream] and the session stream authorization result handler.");

            var ticket = SessionStreams.Ticket(http);
            if (ticket?.Succeeded != true || ticket.Principal is not { } viewer)
            {
                await WriteSessionTerminalAsync(http, SessionStreamAccess.SignedOut);
                return;
            }

            var options = SessionStreams.Options(http);
            var clock = http.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System;
            var logger = http.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Hyper.Stream");
            var scopes = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
            var hasAuthority = http.RequestServices.GetService<IServiceProviderIsService>()?.IsService(typeof(ISessionStreamAuthority)) == true;
            var lifetime = hasAuthority
                ? TimeSpan.FromTicks(Math.Min(options.RevalidationInterval.Ticks * 2, options.MaximumLifetime.Ticks))
                : options.MaximumLifetime;
            var remaining = ticket.Properties?.ExpiresUtc - clock.GetUtcNow();
            if ((!hasAuthority && remaining is null) || (remaining is { } time && time <= TimeSpan.Zero))
            {
                await WriteSessionTerminalAsync(http, SessionStreamAccess.SignedOut);
                return;
            }

            var initial = remaining is { } left && left < lifetime ? left : lifetime;
            using var lease = new StreamAuthorizationLease(lifetime, clock, initial);
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, lease.Lost);
            using var endMonitor = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            var stream = new SessionStreamContext(viewer, ticket.Ticket!.AuthenticationScheme,
                http.Request.PathBase.Add(http.Request.Path), http.Request.QueryString);
            var reason = SessionStreamAccess.SignedOut;

            async Task<SessionStreamAccess> AssessAsync() =>
                await SessionStreams.AssessAsync(scopes, stream, logger, endMonitor.Token).WaitAsync(endMonitor.Token);

            async Task MonitorAsync()
            {
                try
                {
                    while (true)
                    {
                        await Task.Delay(TimeSpan.FromTicks(Math.Max(TimeSpan.TicksPerMillisecond, Math.Min(options.RevalidationInterval.Ticks, lifetime.Ticks / 2))), clock, endMonitor.Token);
                        reason = SessionStreamAccess.Unavailable;
                        var access = await AssessAsync();
                        if (access == SessionStreamAccess.Unavailable) continue;
                        if (access == SessionStreamAccess.Granted)
                        {
                            if (!lease.TryRenew()) return;
                            reason = SessionStreamAccess.SignedOut;
                            continue;
                        }
                        reason = access;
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
                if (hasAuthority)
                {
                    reason = SessionStreamAccess.Unavailable;
                    var access = await AssessAsync();
                    if (access != SessionStreamAccess.Granted)
                    {
                        await WriteSessionTerminalAsync(http, access);
                        return;
                    }
                    if (lease.TryRenew())
                    {
                        reason = SessionStreamAccess.SignedOut;
                        monitor = MonitorAsync();
                    }
                }

                if (await PumpSessionAsync(http, feed, lease, stop.Token))
                    await WriteSessionTerminalAsync(http, reason);
            }
            catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
            {
            }
            catch (OperationCanceledException) when (lease.Lost.IsCancellationRequested)
            {
                await WriteSessionTerminalAsync(http, reason);
            }
            catch (Exception ex) when (!http.RequestAborted.IsCancellationRequested)
            {
                var correlationId = ErrorCorrelation.IdFor(http);
                logger?.LogError(ex, "A patch stream failed (CorrelationId: {CorrelationId}).", correlationId);
                await WriteSessionTerminalAsync(http, SessionStreamAccess.Unavailable);
            }
            finally
            {
                await endMonitor.CancelAsync();
                await monitor;
            }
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
        try
        {
            await foreach (var patch in feed(request).WithCancellation(stop))
            {
                if (!lease.IsActive) break;
                if (patch.EventId == SessionStreams.TerminalCursor)
                    throw new InvalidOperationException("A protected patch cannot use the terminal cursor.");
                if (patch.IsEmpty && patch.EventId is null) continue;
                buffer.Reset();
                var sent = await patch.StageAsync(http, staged, patch.EventId, request.Stats);
                if (!lease.TryCommit(writer, buffer.Written, http.RequestAborted, out var flush)) break;
                FlushResult flushed;
                try
                {
                    flushed = flush.IsCompletedSuccessfully ? flush.Result : await flush.AsTask().WaitAsync(stop);
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested)
                {
                    // A blocked transport cannot accept a terminal event. Abort it and authorize any reconnect afresh.
                    http.Abort();
                    return false;
                }
                if (flushed.IsCompleted || flushed.IsCanceled) return false;
                request.Stats.AddPatches(sent);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        return !lease.IsActive && !http.RequestAborted.IsCancellationRequested;
    }

    internal static async Task WriteSessionTerminalAsync(HttpContext http, SessionStreamAccess access)
    {
        if (http.RequestAborted.IsCancellationRequested) return;
        var terminal = SessionStreams.Notice(http, access);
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
