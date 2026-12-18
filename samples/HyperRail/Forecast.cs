using System.Collections.Immutable;

namespace HyperRail;

public readonly record struct Consequence(Service Service, Platform Platform, int Normal, int Held);

public sealed partial class Railway
{
    private Railway(Railway source)
    {
        seconds = source.seconds;
        completed = source.completed;
        active = [.. source.active.Select(t => t.Copy())];
        pending = [.. source.pending.Select(t => t.Copy())];
        blocks = new(source.blocks);
        platforms = new(source.platforms);
        routes = new(source.routes);
    }

    public ImmutableArray<Consequence> PreviewHold(Stop stop)
    {
        var changed = new Railway(this);
        if (!changed.Hold(stop)) return [];
        var normal = new Railway(this);
        var baseline = normal.Departures(900);
        var alternative = changed.Departures(1200);
        return [.. baseline
            .Where(pair => alternative.TryGetValue(pair.Key, out var later) && later.Time != pair.Value.Time)
            .Select(pair => new Consequence(pair.Value.Service, pair.Value.Service.Calls[pair.Key.Index].Platform,
                pair.Value.Time, alternative[pair.Key].Time))
            .GroupBy(c => c.Service.Id)
            .Select(g => g.MaxBy(c => Math.Abs(c.Held - c.Normal)))
            .OrderByDescending(c => c.Service.Id == stop.Train)
            .ThenByDescending(c => Math.Abs(c.Held - c.Normal))];
    }

    private Dictionary<Stop, (Service Service, int Time)> Departures(int horizon)
    {
        Dictionary<Stop, (Service, int)> departures = [];
        for (int i = 0; i < horizon; i++)
        {
            Step();
            foreach (var train in active)
                if (train.Distance == 1)
                    departures.Add(new(train.Service.Id, train.Index), (train.Service, seconds - 1));
        }
        return departures;
    }
}
