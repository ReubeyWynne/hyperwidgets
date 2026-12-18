using System.Collections.Immutable;

namespace HyperRail;

public readonly record struct Block(Section Section, int Index);
public readonly record struct Stop(int Train, int Index);
public sealed record Train(Service Service, int Index, int Metres, int Speed, int Delay,
    int? BlockedBy, int HoldUntil, bool UsedHold, ImmutableArray<int> Arrivals)
{
    public bool Moving => Metres > 0;
    public int Next => Moving ? Index + 1 : Index;
    public Stop Stop => new(Service.Id, Next);
    public Call Call => Service.Calls[Next];
    public bool CanHold => !UsedHold && Next < Service.Calls.Length - 1;
    public Section Track => Timetable.Track(Service.Calls[Index].Platform.Station, Service.Calls[Index + 1].Platform.Station);
}

public sealed record Snapshot(int Seconds, int Completed, ImmutableArray<Train> Trains,
    ImmutableDictionary<Block, int> Blocks, ImmutableDictionary<Platform, int> Platforms);

public sealed partial class Railway
{
    internal const int Cruise = 20;
    private const int Approach = 420;
    private const int Braking = Cruise * (Cruise + 1) / 2;

    private sealed class Working(Service service, int ready)
    {
        public Service Service { get; } = service;
        public int Ready = ready;
        public int Index, Distance, Speed, Delay, Until;
        public bool Held;
        public int? Blocker;
        public ImmutableArray<int> Arrivals = [];
        public Working Copy() => (Working)MemberwiseClone();
        public Train Read() => new(Service, Index, Distance, Speed, Delay, Blocker, Until, Held, Arrivals);
    }

    private readonly List<Working> pending = [];
    private readonly List<Working> active = [];
    private readonly Dictionary<Block, int> blocks = [];
    private readonly Dictionary<Platform, int> platforms = [];
    private int seconds, completed;

    public Railway() { }

    public Snapshot Read() => new(seconds, completed, [.. active.Select(t => t.Read())],
        blocks.ToImmutableDictionary(), platforms.ToImmutableDictionary());

    public void Advance(int duration)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(duration);
        for (int i = 0; i < duration; i++) Step();
    }

    private void Step()
    {
        foreach (var (service, late) in Timetable.StartingAt(seconds))
            pending.Add(new(service, seconds + late));

        for (int i = 0; i < pending.Count; i++)
        {
            var train = pending[i];
            if (train.Ready > seconds || !platforms.TryAdd(train.Service.Calls[0].Platform, train.Service.Id)) continue;
            pending.RemoveAt(i--);
            Arrive(train);
            active.Add(train);
        }

        for (int i = 0; i < active.Count; i++)
        {
            var train = active[i];
            if (train.Until <= seconds) train.Until = 0;
            if (train.Distance == 0 && (seconds < train.Ready || train.Until > 0)) continue;
            if (train.Index == train.Service.Calls.Length - 1)
            {
                platforms.Remove(train.Service.Calls[^1].Platform);
                active.RemoveAt(i--);
                completed++;
                continue;
            }
            Move(train);
        }
        seconds++;
    }

    private void Arrive(Working train)
    {
        var call = train.Service.Calls[train.Index];
        train.Arrivals = train.Arrivals.Add(seconds);
        train.Delay = seconds - call.Arrival;
        train.Ready = Math.Max(seconds + 30, call.Departure);
        if (train.Held && train.Until > 0) train.Until = train.Ready + 120;
    }

    private void Move(Working train)
    {
        var id = train.Service.Id;
        var from = train.Service.Calls[train.Index];
        var to = train.Service.Calls[train.Index + 1];
        var track = Timetable.Track(from.Platform.Station, to.Platform.Station);
        train.Blocker = null;
        if (train.Distance == 0)
        {
            var first = new Block(track, 0);
            if (!blocks.TryAdd(first, id))
            {
                train.Blocker = blocks[first];
                return;
            }
            platforms.Remove(from.Platform);
            train.Held = false;
            train.Delay = seconds - from.Departure;
        }

        int index = train.Distance / Section.BlockLength;
        int limit = track.Metres;
        int boundary = (index + 1) * Section.BlockLength;
        if (index + 1 < track.Blocks && boundary - train.Distance <= Braking + Cruise)
        {
            var next = new Block(track, index + 1);
            if (!blocks.TryAdd(next, id) && blocks[next] != id)
            {
                train.Blocker = blocks[next];
                limit = boundary - 1;
            }
        }
        if (track.Metres - train.Distance <= Approach + Braking + Cruise &&
            !platforms.TryAdd(to.Platform, id) && platforms[to.Platform] != id)
        {
            train.Blocker = platforms[to.Platform];
            limit = track.Metres - Approach;
        }

        int remaining = limit - train.Distance;
        int speed = Math.Min(Cruise, train.Speed + 1);
        while (speed * (speed + 1) / 2 > remaining) speed--;
        train.Speed = speed;
        train.Distance += speed;
        if (train.Distance >= boundary) blocks.Remove(new(track, index));
        if (train.Distance != track.Metres) return;

        train.Index++;
        train.Speed = train.Distance = 0;
        Arrive(train);
    }

    public bool Hold(Stop stop)
    {
        var train = Find(stop);
        if (train is null || train.Held || stop.Index >= train.Service.Calls.Length - 1) return false;
        train.Held = true;
        train.Until = train.Distance == 0 ? Math.Max(train.Ready, seconds) + 120 : int.MaxValue;
        train.Blocker = null;
        return true;
    }

    public bool Release(Stop stop)
    {
        var train = Find(stop);
        if (train is null || train.Until == 0 || train.Until <= seconds) return false;
        train.Until = 0;
        return true;
    }

    private Working? Find(Stop stop) =>
        active.Find(t => t.Service.Id == stop.Train && t.Index + (t.Distance == 0 ? 0 : 1) == stop.Index);
}
