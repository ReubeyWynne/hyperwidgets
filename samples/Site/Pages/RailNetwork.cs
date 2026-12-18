using HyperRail;

namespace Site.Pages;

public sealed class RailNetwork
{
    public const int Rate = 8;
    private readonly Lock gate = new();
    private readonly Railway railway = new();
    private readonly TimeProvider time;
    private readonly long start;
    private Snapshot frame;
    private readonly Dictionary<Stop, Consequence[]> predictions = [];
    private long elapsed;

    public RailNetwork(TimeProvider time)
    {
        this.time = time;
        railway.Advance(3600);
        frame = railway.Read();
        start = time.GetTimestamp();
    }

    public Snapshot Read()
    {
        lock (gate)
        {
            Advance();
            return frame;
        }
    }

    public bool Dispatch(Stop stop, bool hold)
    {
        lock (gate)
        {
            Advance();
            if (!(hold ? railway.Hold(stop) : railway.Release(stop))) return false;
            predictions.Clear();
            frame = railway.Read();
            return true;
        }
    }

    public IReadOnlyList<Consequence> Forecast(Stop stop)
    {
        lock (gate)
        {
            if (predictions.TryGetValue(stop, out var cached)) return cached;
            if (!frame.Trains.Any(t => t.Stop == stop && t.CanHold)) return [];
            return predictions[stop] = railway.PreviewHold(stop).ToArray();
        }
    }

    private void Advance()
    {
        var now = (long)(time.GetElapsedTime(start).TotalSeconds * Rate);
        if (now <= elapsed) return;
        if (now / 30 != elapsed / 30) predictions.Clear();
        railway.Advance((int)Math.Min(3600, now - elapsed));
        elapsed = now;
        frame = railway.Read();
    }
}
