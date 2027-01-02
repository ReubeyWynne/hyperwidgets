using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class GuardedStreamsTests
{
    private const string Terminal = StreamCursor.Terminal;
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);

    internal sealed class ManualClock : TimeProvider
    {
        private long ticks;
        private readonly System.Collections.Concurrent.ConcurrentBag<ManualTimer> timers = [];

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Read(ref ticks);
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(GetTimestamp());

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state);
            timer.Change(dueTime, period);
            timers.Add(timer);
            return timer;
        }

        public void Advance(TimeSpan elapsed, bool runTimer = true)
        {
            Interlocked.Add(ref ticks, elapsed.Ticks);
            if (runTimer) foreach (var timer in timers) timer.Tick();
        }

        private sealed class ManualTimer(ManualClock clock, TimerCallback callback, object? state) : ITimer
        {
            private long deadline = long.MaxValue;
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                Interlocked.Exchange(ref deadline, dueTime == Timeout.InfiniteTimeSpan ? long.MaxValue : clock.GetTimestamp() + dueTime.Ticks);
                return true;
            }

            public void Tick()
            {
                var next = Interlocked.Read(ref deadline);
                if (clock.GetTimestamp() >= next && Interlocked.CompareExchange(ref deadline, long.MaxValue, next) == next)
                    callback(state);
            }

            public void Dispose() => Interlocked.Exchange(ref deadline, long.MaxValue);
            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed record ChangeAuthorityWhileRendering(Action ChangeAuthority) : Component
    {
        public override Key? Key => "notes";
        protected override Widget Build()
        {
            ChangeAuthority();
            return Text("Protected staged text");
        }
    }

    private sealed record ProtectedPage : Page
    {
        public override string Title => "Notes";
        protected override Widget Scaffold() => Text("Protected page");
    }

    private static DefaultHttpContext Context(string? cursor = null)
    {
        var http = new DefaultHttpContext();
        http.Response.Body = new MemoryStream();
        http.RequestAborted = TestContext.Current.CancellationToken;
        if (cursor is not null) http.Request.Headers["Last-Event-ID"] = cursor;
        return http;
    }

    private static string Body(HttpContext http) => Encoding.UTF8.GetString(((MemoryStream)http.Response.Body).ToArray());
    private static async Task<bool> Pump(DefaultHttpContext http, StreamAuthorizationLease lease,
        Func<StreamRequest, IAsyncEnumerable<Patch>> feed)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, lease.Lost);
        return await Patch.PumpSessionAsync(http, feed, lease, stop.Token);
    }


    [Fact]
    public async Task RenewalExtendsTheLeaseButAnOutageEventuallyCancelsTheIdleProducer()
    {
        var clock = new ManualClock();
        using var lease = new StreamAuthorizationLease(Lifetime, clock);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var http = Context("notes:40");

        async IAsyncEnumerable<Patch> Follow(StreamRequest request, [EnumeratorCancellation] CancellationToken ct = default)
        {
            Assert.Equal("notes:40", request.LastEventId);
            yield return Patch.Widgets(Text("Protected replay", key: "notes")).WithId("notes:41");
            entered.SetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            }
            finally
            {
                cancelled.SetResult();
            }
        }

        var running = Pump(http, lease, r => Follow(r));
        await entered.Task.WaitAsync(http.RequestAborted);
        clock.Advance(TimeSpan.FromSeconds(4));
        Assert.True(lease.TryRenew());
        clock.Advance(TimeSpan.FromSeconds(4));
        Assert.False(cancelled.Task.IsCompleted);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(await running.WaitAsync(http.RequestAborted));
        Assert.True(cancelled.Task.IsCompleted);
        Assert.False(lease.TryRenew());
        Assert.Contains("Protected replay", Body(http));
        Assert.Contains("id: notes:41", Body(http));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RevocationDuringStagingDiscardsProtectedBytesAndCursor(bool terminal)
    {
        var clock = new ManualClock();
        using var lease = new StreamAuthorizationLease(Lifetime, clock);
        var http = Context();
        async IAsyncEnumerable<Patch> Follow(StreamRequest request)
        {
            await Task.CompletedTask;
            var final = Patch.Widgets(new ChangeAuthorityWhileRendering(lease.Revoke));
            yield return terminal ? Patch.End(final) : final.WithId("notes:42");
        }

        Assert.True(await Pump(http, lease, Follow));
        Assert.DoesNotContain("Protected", Body(http));
        Assert.DoesNotContain("notes:42", Body(http));
        Assert.DoesNotContain(Terminal, Body(http));
    }

    [Fact]
    public async Task ADeadlinePassedWhileStagingRejectsThePatchEvenBeforeTheTimerFires()
    {
        var clock = new ManualClock();
        using var lease = new StreamAuthorizationLease(Lifetime, clock);
        var http = Context();
        async IAsyncEnumerable<Patch> Follow(StreamRequest request)
        {
            await Task.CompletedTask;
            yield return Patch.Widgets(new ChangeAuthorityWhileRendering(() =>
                clock.Advance(Lifetime, runTimer: false))).WithId("notes:42");
        }

        Assert.True(await Pump(http, lease, Follow));
        Assert.DoesNotContain("Protected", Body(http));
        Assert.DoesNotContain("notes:42", Body(http));
    }

    private sealed class BlockingBody : MemoryStream
    {
        public TaskCompletionSource Blocked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Blocked.TrySetResult();
            await Release.Task; // Simulates a transport that does not observe cancellation promptly.
        }
    }

    private sealed class RequestLifetime : IHttpRequestLifetimeFeature
    {
        public CancellationToken RequestAborted { get; set; }
        public bool Aborted { get; private set; }
        public void Abort() => Aborted = true;
    }

    [Fact]
    public async Task ExpiryAbortsAConnectionWhoseProtectedFlushIsStillBlocked()
    {
        var clock = new ManualClock();
        using var lease = new StreamAuthorizationLease(Lifetime, clock);
        var http = Context();
        using var body = new BlockingBody();
        http.Response.Body = body;
        var lifetime = new RequestLifetime { RequestAborted = TestContext.Current.CancellationToken };
        http.Features.Set<IHttpRequestLifetimeFeature>(lifetime);
        var produced = 0;
        async IAsyncEnumerable<Patch> Follow(StreamRequest request)
        {
            await Task.CompletedTask;
            produced++;
            yield return Patch.Widgets(Text("First", key: "notes"));
            produced++;
            yield return Patch.Widgets(Text("Second", key: "notes"));
        }

        try
        {
            var pumping = Pump(http, lease, Follow);
            await body.Blocked.Task.WaitAsync(http.RequestAborted);
            clock.Advance(Lifetime);
            Assert.False(await pumping.WaitAsync(http.RequestAborted));
            Assert.True(lifetime.Aborted);
            Assert.Equal(1, produced);
        }
        finally
        {
            body.Release.TrySetResult();
        }
    }

    [Fact]
    public async Task ProtectedStreamSendsLargeAndWholePagePatches()
    {
        var clock = new ManualClock();
        using var lease = new StreamAuthorizationLease(Lifetime, clock);
        var http = Context();
        var large = new string('x', 100 * 1024);
        async IAsyncEnumerable<Patch> Follow(StreamRequest request)
        {
            await Task.CompletedTask;
            yield return Patch.Widgets(Text(large, key: "notes"));
            yield return Patch.WholePage(new ProtectedPage());
        }

        Assert.False(await Pump(http, lease, Follow));
        var body = Body(http);
        Assert.Contains(large, body);
        Assert.Contains("Protected page", body);
        Assert.Equal("no-store", http.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public void WithIdRejectsReservedTerminalCursorAndHeaderInjection()
    {
        var patch = Patch.Widgets(Text("Protected", key: "notes"));
        Assert.Throws<InvalidOperationException>(() => patch.WithId(Terminal));
        Assert.Throws<ArgumentException>(() => patch.WithId("bad\rline"));
        Assert.Throws<ArgumentException>(() => patch.WithId("bad\nline"));
        Assert.Throws<ArgumentException>(() => patch.WithId("bad\0null"));
    }
}
