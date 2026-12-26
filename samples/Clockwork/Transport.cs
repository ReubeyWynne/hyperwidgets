namespace Clockwork;

/// <summary>
/// The sequencer's clock. The server keeps and sends these few facts, and each browser works out the current step
/// from them, so nothing is sent for each step.
/// </summary>
/// <param name="Step">How long one step lasts.</param>
/// <param name="Length">How many steps there are before the clock starts again.</param>
/// <param name="Anchor">When step 0 last began.</param>
/// <param name="PausedAt">The step that the clock rests on, or null while it runs.</param>
public sealed record Transport(TimeSpan Step, int Length, DateTimeOffset Anchor, int? PausedAt = null)
{
    public static Transport Start(TimeProvider time, TimeSpan step, int length) => new(step, length, time.GetUtcNow());

    public int StepAt(DateTimeOffset now)
    {
        if (PausedAt is { } paused) return paused;
        var steps = (long)Math.Floor((now - Anchor) / Step);
        return (int)(((steps % Length) + Length) % Length);
    }

    public Transport Pause(DateTimeOffset now) => PausedAt is null ? this with { PausedAt = StepAt(now) } : this;

    public Transport Resume(DateTimeOffset now) => PausedAt is { } paused ? this with { Anchor = now - Step * paused, PausedAt = null } : this;

    /// <summary>The form that Clockwork.js reads from the deck.</summary>
    public string Wire => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"{Step.TotalMilliseconds},{Length},{Anchor.ToUnixTimeMilliseconds()},{PausedAt}");
}
