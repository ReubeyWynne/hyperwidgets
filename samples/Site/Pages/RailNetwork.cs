namespace Site.Pages;

public enum RailAction { Hold, Auto, Normal, Fast }

public readonly record struct RailTrain(int Line, string Id, int Step, bool Westbound, int Wait = 0, int Dwell = 0)
{
    public const int Entry = 48;
    public const int Exit = 96;
    public const int End = 144;
    public bool Inside => Step is > Entry and < Exit;
    public bool Waiting => Step == Entry;
    public bool Inbound => Step <= Entry;
    public int Position => Westbound ? End - Step : Step;
    public string State => Dwell > 0 ? "Boarding" : Waiting ? "At signal" : Inside ? "Crossing" :
        Inbound ? "Approaching" : "Arriving";

    public RailTrain Advance(bool cleared)
    {
        if (Dwell > 0) return this with { Dwell = Dwell - 1 };
        if (Waiting && !cleared) return this with { Wait = Wait + 1 };
        if (Step == End - 1) return new(Line, Id, 0, !Westbound, Dwell: 12);
        return this with { Step = Step + 1 };
    }
}

public sealed record RailFrame(long Tick, int Speed, int HoldTicks, int Priority, RailTrain[] Trains, int Completed)
{
    public int HoldSeconds => (HoldTicks + 4) / 5;
    public int Occupant => Array.FindIndex(Trains, t => t.Inside);
    public int Next => RailNetwork.Choose(Trains, Priority);
    public TimeOnly Clock => At(Tick);
    public TimeOnly?[] Slots { get; } = Forecast(Tick, Trains, Priority, HoldTicks);
    private static TimeOnly At(long tick) => new TimeOnly(8, 15).AddMinutes(tick / 5);

    private static TimeOnly?[] Forecast(long tick, RailTrain[] trains, int priority, int holdTicks)
    {
        var slots = new TimeOnly?[trains.Length];
        var available = tick + holdTicks;
        var order = new List<(int Line, long Arrival)>();
        foreach (var train in trains)
        {
            if (train.Inside) available = Math.Max(available, tick + RailTrain.Exit - train.Step);
            if (train.Inbound) order.Add((train.Line, tick + train.Dwell + RailTrain.Entry - train.Step - train.Wait));
        }
        foreach (var candidate in order.OrderBy(t => t.Line != priority).ThenBy(t => t.Arrival))
        {
            available = Math.Max(available, candidate.Arrival);
            slots[candidate.Line] = At(available);
            available += RailTrain.Exit - RailTrain.Entry;
        }
        return slots;
    }
}

public sealed class RailNetwork(TimeProvider time)
{
    private readonly Lock gate = new();
    private readonly RailTrain[] trains = [
        new(0, "1P04", 67, false), new(1, "2K18", 16, true),
        new(2, "1F32", 48, true, 3), new(3, "2A09", 114, false),
    ];
    private long last = time.GetTimestamp();
    private long tick, releaseAt, normalAt;
    private int priority = -1, completed;

    public RailFrame Read()
    {
        lock (gate)
        {
            Advance();
            return new(tick, tick < normalAt ? 2 : 1, (int)Math.Max(0, releaseAt - tick),
                priority, [.. trains], completed);
        }
    }

    public void Change(RailAction action)
    {
        lock (gate)
        {
            Advance();
            switch (action)
            {
                case RailAction.Hold: priority = -1; releaseAt = tick + 150; break;
                case RailAction.Auto: priority = -1; releaseAt = tick; break;
                case RailAction.Fast: normalAt = tick + 300; break;
                case RailAction.Normal: normalAt = tick; break;
            }
        }
    }

    public void Prioritise(int line)
    {
        lock (gate)
        {
            Advance();
            if ((uint)line >= trains.Length || !trains[line].Inbound) return;
            priority = line;
            releaseAt = tick;
        }
    }

    internal static int Choose(RailTrain[] services, int requested)
    {
        if (requested >= 0) return requested;
        var next = -1;
        foreach (var train in services)
            if (train.Inbound && (next < 0 || train.Wait > services[next].Wait ||
                train.Wait == services[next].Wait && train.Step - train.Dwell > services[next].Step - services[next].Dwell))
                next = train.Line;
        return next;
    }

    private void Advance()
    {
        var now = time.GetTimestamp();
        var interval = Math.Max(1, time.TimestampFrequency / 5);
        var elapsed = (now - last) / interval;
        last += elapsed * interval;
        if (elapsed > 3000)
        {
            priority = -1;
            releaseAt = normalAt = tick;
            elapsed = 3000;
        }
        for (long i = 0; i < elapsed; i++)
        {
            var steps = tick < normalAt ? 2 : 1;
            for (var j = 0; j < steps; j++) Move();
        }
    }

    private void Move()
    {
        var clear = tick >= releaseAt && !Array.Exists(trains, t => t.Inside);
        var next = clear ? Choose(trains, priority) : -1;
        for (var i = 0; i < trains.Length; i++)
        {
            var train = trains[i];
            if (train.Waiting && next == i) priority = -1;
            if (train.Step == RailTrain.Exit - 1) completed++;
            trains[i] = train.Advance(next == i);
        }
        tick++;
    }
}
