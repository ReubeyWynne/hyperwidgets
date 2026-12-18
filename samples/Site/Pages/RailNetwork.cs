using HyperRail;

namespace Site.Pages;

public sealed class RailNetwork
{
    public const int DefaultSpeed = 8;
    public static readonly IReadOnlyList<int> Speeds = [0, 1, 4, 8, 16];
    private readonly Lock gate = new();
    private readonly Railway railway = new();
    private readonly TimeProvider time;
    private long stamp;
    private double carry;
    private int speed = DefaultSpeed;
    private Snapshot frame;
    private readonly Dictionary<Stop, Consequence[]> predictions = [];
    private long elapsed;

    public RailNetwork(TimeProvider time)
    {
        this.time = time;
        railway.Advance(3600);
        frame = railway.Read();
        stamp = time.GetTimestamp();
    }

    /// <summary>Simulated seconds per real second. Zero pauses the railway.</summary>
    public int Speed
    {
        get { lock (gate) return speed; }
    }

    /// <summary>Changes the speed for every viewer. Time up to now still runs at the old speed.</summary>
    public bool SetSpeed(int value)
    {
        if (!Speeds.Contains(value)) return false;
        lock (gate)
        {
            Advance();
            speed = value;
            return true;
        }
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
        var current = time.GetTimestamp();
        carry += time.GetElapsedTime(stamp, current).TotalSeconds * speed;
        stamp = current;
        var whole = (long)carry;
        if (whole <= 0) return;
        carry -= whole;
        var now = elapsed + whole;
        if (now / 30 != elapsed / 30) predictions.Clear();
        railway.Advance((int)Math.Min(3600, whole));
        elapsed = now;
        frame = railway.Read();
    }
}
