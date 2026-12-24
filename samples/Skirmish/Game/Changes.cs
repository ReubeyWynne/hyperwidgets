using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Skirmish.Game;

/// <summary>
/// What one commit changed, in the game's own words. The world works these out once per commit, from the snapshot
/// before and the snapshot after, and every page decides from them what it must patch.
/// </summary>
public abstract record GameEvent
{
    /// <summary>A town's view changed, or a town joined when <see cref="Before"/> is null.</summary>
    public sealed record TownChanged(TownView? Before, TownView After) : GameEvent;

    public sealed record MarchStarted(MarchView March) : GameEvent;

    /// <summary>A march reached its target and turned for home.</summary>
    public sealed record MarchTurned(MarchView Before, MarchView After) : GameEvent;

    public sealed record MarchEnded(MarchView March) : GameEvent;

    public sealed record ReportFiled(ReportView Report) : GameEvent;

    /// <summary>A plan opened when <see cref="Before"/> is null. Plans stay on the board when they close.</summary>
    public sealed record PlanChanged(PlanView? Before, PlanView After) : GameEvent;
}

/// <summary>
/// The changes between two snapshots. <see cref="Events"/> is null when the world no longer knows what happened in
/// between, and then <see cref="Before"/> is null too, so a page must show <see cref="After"/> in full.
/// </summary>
public sealed record WorldChange(Snapshot? Before, Snapshot After, IReadOnlyList<GameEvent>? Events);

public sealed partial class World
{
    /// <summary>How many revisions the world remembers, so that a page that fell behind or reconnected can catch up.</summary>
    public const int History = 256;

    private sealed record Step(Snapshot Snapshot, GameEvent[] Events);

    private readonly Step?[] history = new Step?[History];
    private TaskCompletionSource committed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The snapshot at a revision, with the events that led to it, while the world still remembers it.</summary>
    private Step? At(long revision) => revision < 0 ? null :
        Volatile.Read(ref history[revision % History]) is { } entry && entry.Snapshot.Revision == revision ? entry : null;

    /// <summary>
    /// The changes since <paramref name="since"/>, as they happen. A commit that comes while the reader is busy joins
    /// the next change, so a slow reader gets fewer, larger changes. Each change waits at least <paramref name="gap"/>
    /// after the one before, so a busy world doesn't patch a page more often than that.
    /// </summary>
    public async IAsyncEnumerable<WorldChange> Watch(long since, TimeSpan gap, [EnumeratorCancellation] CancellationToken ct)
    {
        long lastYield = 0;
        while (!ct.IsCancellationRequested)
        {
            var wait = Volatile.Read(ref committed).Task;
            var now = Snapshot;
            if (now.Revision != since)
            {
                if (lastYield != 0)
                {
                    var remaining = gap - Stopwatch.GetElapsedTime(lastYield);
                    if (remaining > TimeSpan.Zero)
                        await Task.Delay(remaining, ct);
                    now = Snapshot;
                }
                yield return Between(since, now);
                since = now.Revision;
                lastYield = Stopwatch.GetTimestamp();
                continue;
            }
            await wait.WaitAsync(ct);
        }
    }

    /// <summary>The change from one revision to a later snapshot, with every event in between if the world still has them.</summary>
    public WorldChange Between(long since, Snapshot now)
    {
        if (At(since) is not { } start) return new WorldChange(null, now, null);
        var events = new List<GameEvent>();
        for (var r = since + 1; r <= now.Revision; r++)
        {
            if (At(r) is not { } step) return new WorldChange(null, now, null);
            events.AddRange(step.Events);
        }
        return new WorldChange(start.Snapshot, now, events);
    }

    /// <summary>Records a new snapshot with what changed since the last one, and wakes every page that watches.</summary>
    private void Publish(Snapshot before, Snapshot next)
    {
        Volatile.Write(ref history[next.Revision % History], new Step(next, Diff(before, next)));
        Volatile.Write(ref snapshot, next);
        Interlocked.Exchange(ref committed, new(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();
    }

    private static GameEvent[] Diff(Snapshot before, Snapshot after)
    {
        var events = new List<GameEvent>();
        var towns = before.Towns.ToDictionary(t => t.Id);
        foreach (var t in after.Towns)
            if (!towns.TryGetValue(t.Id, out var old)) events.Add(new GameEvent.TownChanged(null, t));
            else if (old != t) events.Add(new GameEvent.TownChanged(old, t));

        var marches = before.Marches.ToDictionary(m => m.Id);
        foreach (var m in after.Marches)
            if (!marches.Remove(m.Id, out var old)) events.Add(new GameEvent.MarchStarted(m));
            else if (old != m) events.Add(new GameEvent.MarchTurned(old, m));
        foreach (var m in marches.Values) events.Add(new GameEvent.MarchEnded(m));

        var known = before.Reports.Select(r => r.Id).ToHashSet();
        foreach (var r in after.Reports.Reverse())
            if (!known.Contains(r.Id)) events.Add(new GameEvent.ReportFiled(r));

        var plans = before.Plans.ToDictionary(p => p.Id);
        foreach (var p in after.Plans)
            if (!plans.TryGetValue(p.Id, out var old)) events.Add(new GameEvent.PlanChanged(null, p));
            else if (!Same(old, p)) events.Add(new GameEvent.PlanChanged(old, p));
        return [.. events];
    }

    /// <summary>Record equality compares the pledges by reference, and every snapshot builds them again.</summary>
    private static bool Same(PlanView a, PlanView b) => a with { Pledges = b.Pledges } == b && a.Pledges.SequenceEqual(b.Pledges);
}
