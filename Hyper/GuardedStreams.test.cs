using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class GuardedStreamsTests
{
    private const string Terminal = "notes:ended";
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UnixEpoch;
        private ManualTimer? timer;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => now.Ticks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            timer = new ManualTimer(this, callback, state, dueTime);

        public void Advance(TimeSpan elapsed, bool runTimer = true)
        {
            now += elapsed;
            if (runTimer) timer?.Tick();
        }

        private sealed class ManualTimer(ManualClock clock, TimerCallback callback, object? state, TimeSpan due) : ITimer
        {
            private DateTimeOffset? deadline = due == Timeout.InfiniteTimeSpan ? null : clock.now + due;
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                deadline = clock.now + dueTime;
                return true;
            }
            public void Tick()
            {
                if (deadline is not { } next || clock.now < next) return;
                deadline = null;
                callback(state);
            }
            public void Dispose() => deadline = null;
            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class SessionAuthority
    {
        public ManualClock Clock { get; } = new();
        public StreamAuthorizationLease? Lease { get; private set; }
        public bool Available { get; set; } = true;
        public bool Allowed { get; set; } = true;
        public int Checks { get; private set; }

        public ValueTask<StreamAuthorizationLease?> Acquire(HttpContext http)
        {
            Checks++;
            return ValueTask.FromResult(Lease = Available && Allowed ? new StreamAuthorizationLease(Lifetime, Clock) : null);
        }

        public void Check()
        {
            if (!Available) return;
            if (Allowed) Lease?.TryRenew();
            else Lease?.Revoke();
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
    private static Patch Notice() => Patch.Widgets(Text("Public sign-in notice", key: "notice"));

    [Fact]
    public async Task RenewalExtendsTheLeaseButAnOutageEventuallyCancelsTheIdleProducer()
    {
        var authority = new SessionAuthority();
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

        var running = Patch.GuardedStream(authority.Acquire, r => Follow(r), Notice(), Terminal).ExecuteAsync(http);
        await entered.Task.WaitAsync(http.RequestAborted);
        authority.Clock.Advance(TimeSpan.FromSeconds(4));
        authority.Check();
        authority.Available = false;
        authority.Clock.Advance(TimeSpan.FromSeconds(4));
        authority.Check();
        Assert.False(cancelled.Task.IsCompleted);
        authority.Clock.Advance(TimeSpan.FromSeconds(1));
        await running.WaitAsync(http.RequestAborted);
        Assert.True(cancelled.Task.IsCompleted);
        Assert.False(authority.Lease!.TryRenew());
        Assert.Contains("Protected replay", Body(http));
        Assert.Contains("id: notes:41", Body(http));
        Assert.Contains("Public sign-in notice", Body(http));
        Assert.Contains("id: " + Terminal, Body(http));
    }

    [Fact]
    public async Task RevocationDuringStagingDiscardsProtectedBytesAndCursor()
    {
        var authority = new SessionAuthority();
        var http = Context();
        async IAsyncEnumerable<Patch> Follow(StreamRequest request)
        {
            await Task.CompletedTask;
            yield return Patch.Widgets(new ChangeAuthorityWhileRendering(() =>
            {
                authority.Allowed = false;
                authority.Check();
            })).WithId("notes:42");
        }

        await Patch.GuardedStream(authority.Acquire, Follow, Notice(), Terminal).ExecuteAsync(http);
        Assert.DoesNotContain("Protected", Body(http));
        Assert.DoesNotContain("notes:42", Body(http));
        Assert.Contains("Public sign-in notice", Body(http));
    }

    [Fact]
    public async Task ADeadlinePassedWhileStagingRejectsThePatchEvenBeforeTheTimerFires()
    {
        var authority = new SessionAuthority();
        var http = Context();
        async IAsyncEnumerable<Patch> Follow(StreamRequest request)
        {
            await Task.CompletedTask;
            yield return Patch.Widgets(new ChangeAuthorityWhileRendering(() =>
                authority.Clock.Advance(Lifetime, runTimer: false))).WithId("notes:42");
        }

        await Patch.GuardedStream(authority.Acquire, Follow, Notice(), Terminal).ExecuteAsync(http);
        Assert.DoesNotContain("Protected", Body(http));
        Assert.DoesNotContain("notes:42", Body(http));
        Assert.Contains("id: " + Terminal, Body(http));
    }

    [Fact]
    public async Task ExpiredReconnectNeverInvokesReplayAndTerminalReconnectStopsWith204()
    {
        var authority = new SessionAuthority { Allowed = false };
        var stream = Patch.GuardedStream(authority.Acquire, _ => throw new InvalidOperationException("Replay ran"), Notice(), Terminal);
        var expired = Context("notes:41");
        await stream.ExecuteAsync(expired);
        Assert.Contains("id: " + Terminal, Body(expired));
        var stopped = Context(Terminal);
        await stream.ExecuteAsync(stopped);
        Assert.Equal(StatusCodes.Status204NoContent, stopped.Response.StatusCode);
        Assert.Empty(Body(stopped));
        Assert.Equal(1, authority.Checks);
    }

    [Theory]
    [InlineData("page")]
    [InlineData("deferred")]
    [InlineData("oversize")]
    [InlineData("terminal cursor")]
    public async Task UnsupportedProtectedPatchesSendNothing(string shape)
    {
        var authority = new SessionAuthority();
        var http = Context();
        async IAsyncEnumerable<Patch> Follow(StreamRequest request)
        {
            await Task.CompletedTask;
            yield return shape switch
            {
                "page" => Patch.WholePage(new ProtectedPage()),
                "deferred" => Patch.Widgets(Deferred("section", _ => throw new Exception("Loader ran"), Text("Placeholder"))),
                "oversize" => Patch.Widgets(Text(new string('x', 512), key: "notes")),
                _ => Patch.Widgets(Text("Protected", key: "notes")).WithId(Terminal),
            };
        }

        var result = Patch.GuardedStream(authority.Acquire, Follow, Notice(), Terminal, maxPatchBytes: 256);
        await Assert.ThrowsAsync<InvalidOperationException>(() => result.ExecuteAsync(http));
        Assert.Empty(Body(http));
    }
}
