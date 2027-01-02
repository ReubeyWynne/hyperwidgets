using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Hyper;

public sealed partial class Patch
{
    private static async Task ExecuteSessionStreamAsync(HttpContext http, Func<StreamRequest, IAsyncEnumerable<Patch>> feed)
    {
        if (!SessionStreams.IsProtectedEndpoint(http))
            throw new InvalidOperationException("Protected streams require [Authorize] and cannot allow anonymous access.");
        if (!http.IsDatastarRequest())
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
        StreamAuthorizationLease lease, CancellationToken stop)
    {
        if (!lease.IsActive) return true;
        NoteHttp1(http);
        var sse = StartSessionResponse(http);
        var cursor = StreamCursor.Read(http);
        var request = new StreamRequest(string.IsNullOrEmpty(cursor) ? null : cursor, http.RequestServices, stop, new PatchStreamStats());
        var sink = new SessionStreamSink(http, lease, stop, sse, request.Stats);
        try
        {
            if (await RunFeedAsync(request, feed, sink)) return false;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        return !sink.TransportAborted && !lease.IsActive && !http.RequestAborted.IsCancellationRequested;
    }

    private sealed class SessionStreamSink(HttpContext http, StreamAuthorizationLease lease, CancellationToken stop,
        SseWriter sse, PatchStreamStats stats) : IStreamSink
    {
        public bool TransportAborted { get; private set; }

        public async ValueTask<bool> WriteAsync(Patch patch)
        {
            if (!lease.IsActive) return false;
            try
            {
                return await patch.WriteAsync(http, sse, stats, canWrite: () => lease.IsActive, flushCancel: stop);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                // A blocked transport cannot accept a terminal event. Abort it and authorise any reconnect afresh.
                TransportAborted = true;
                http.Abort();
                return false;
            }
        }
    }

    internal static async Task WriteSessionTerminalAsync(HttpContext http, SessionStreamAccess access, SessionStreamCoordinator coordinator)
    {
        if (http.RequestAborted.IsCancellationRequested) return;
        var terminal = SessionStreams.Notice(http, access, coordinator);
        if (terminal.IsEmpty || terminal.EventId is not null)
            throw new InvalidOperationException("A stream notice must be a non-empty standalone patch without a cursor.");
        var sse = StartSessionResponse(http);
        var write = End(terminal).WriteAsync(http, sse);
        if (write.IsCompletedSuccessfully) return;
        try { await write.WaitAsync(TimeSpan.FromSeconds(5), http.RequestAborted); }
        catch (TimeoutException) { http.Abort(); }
    }

    private static SseWriter StartSessionResponse(HttpContext http)
    {
        if (!http.Response.HasStarted)
        {
            var sse = SseWriter.Start(http);
            http.Response.Headers.CacheControl = "no-store";
            return sse;
        }
        return new SseWriter(http.Response.BodyWriter);
    }
}
