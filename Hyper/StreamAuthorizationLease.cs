using System.Buffers;
using System.IO.Pipelines;

namespace Hyper;

/// <summary>A per-stream authorization grant. Renew it only after a fresh affirmative host authorization.</summary>
internal sealed class StreamAuthorizationLease : IDisposable
{
    private readonly object gate = new();
    private readonly CancellationTokenSource loss = new();
    private readonly TimeProvider clock;
    private readonly TimeSpan lifetime;
    private readonly ITimer timer;
    private long grantedAt;
    private TimeSpan current;
    private bool revoked;

    /// <summary>Grants access for a fixed maximum interval, measured by the supplied clock.</summary>
    public StreamAuthorizationLease(TimeSpan lifetime, TimeProvider? clock = null, TimeSpan? initial = null)
    {
        if (lifetime <= TimeSpan.Zero || lifetime.TotalMilliseconds > uint.MaxValue - 1)
            throw new ArgumentOutOfRangeException(nameof(lifetime));
        this.lifetime = lifetime;
        this.clock = clock ?? TimeProvider.System;
        current = initial ?? lifetime;
        grantedAt = this.clock.GetTimestamp();
        timer = this.clock.CreateTimer(_ => Expire(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        timer.Change(current, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Cancelled when authorization ends. The host can use this to remove the lease from its registry.</summary>
    public CancellationToken Lost => loss.Token;

    /// <summary>Extends an active lease by its configured interval. An ended lease cannot be revived.</summary>
    public bool TryRenew(long? assessmentStarted = null)
    {
        lock (gate)
        {
            var now = clock.GetTimestamp();
            if (revoked || clock.GetElapsedTime(grantedAt, now) >= current) return false;
            var start = assessmentStarted ?? now;
            var age = clock.GetElapsedTime(start, now);
            if (age < TimeSpan.Zero || age >= lifetime) return false;
            grantedAt = start;
            current = lifetime;
            timer.Change(lifetime - age, Timeout.InfiniteTimeSpan);
            return true;
        }
    }

    /// <summary>Ends authorization and cancels the producer.</summary>
    public void Revoke()
    {
        lock (gate)
        {
            if (revoked) return;
            revoked = true;
        }
        loss.Cancel();
    }

    private void Expire()
    {
        lock (gate)
        {
            if (revoked) return;
            var remaining = current - clock.GetElapsedTime(grantedAt);
            if (remaining > TimeSpan.Zero)
            {
                timer.Change(remaining, Timeout.InfiniteTimeSpan);
                return;
            }
            revoked = true;
        }
        loss.Cancel();
    }

    internal bool IsActive
    {
        get
        {
            lock (gate) return !revoked && clock.GetElapsedTime(grantedAt) < current;
        }
    }

    internal bool TryCommit(PipeWriter writer, ReadOnlyMemory<byte> bytes, CancellationToken aborted, out ValueTask<FlushResult> flush)
    {
        lock (gate)
        {
            flush = default;
            if (revoked || clock.GetElapsedTime(grantedAt) >= current || aborted.IsCancellationRequested) return false;
            writer.Write(bytes.Span);
            flush = writer.FlushAsync(aborted);
            return true;
        }
    }

    /// <summary>Ends authorization and releases the deadline timer.</summary>
    public void Dispose()
    {
        try { Revoke(); }
        finally { timer.Dispose(); }
    }
}
