using System.Globalization;

namespace Hyper;

/// <summary>
/// A repeating clock of numbered steps, such as a sequencer's. The server keeps and sends these few facts, and each
/// browser works out the current step from them, so nothing is sent for each step.
/// </summary>
/// <param name="Step">How long one step lasts.</param>
/// <param name="Length">How many steps there are before the clock starts again.</param>
/// <param name="Anchor">When step 0 last began.</param>
/// <param name="PausedAt">The step that the clock rests on, or null while it runs.</param>
public sealed record Transport(TimeSpan Step, int Length, DateTimeOffset Anchor, int? PausedAt = null)
{
    public static Transport Start(TimeProvider time, TimeSpan step, int length)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(step, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        return new(step, length, time.GetUtcNow());
    }

    public int StepAt(DateTimeOffset now)
    {
        if (PausedAt is { } paused) return paused;
        var steps = (long)Math.Floor((now - Anchor) / Step);
        return (int)(((steps % Length) + Length) % Length);
    }

    public Transport Pause(DateTimeOffset now) => PausedAt is null ? this with { PausedAt = StepAt(now) } : this;

    public Transport Resume(DateTimeOffset now) => PausedAt is { } paused ? this with { Anchor = now - Step * paused, PausedAt = null } : this;
}

public static class TransportExtensions
{
    /// <summary>
    /// Writes the clock onto the element, where <c>hyperTransport(id, onStep)</c> reads it. Needs
    /// <see cref="HyperOptions.UseTransport"/> and a key on the element.
    /// </summary>
    public static Widget Clocked(this Widget child, Transport transport)
    {
        ArgumentNullException.ThrowIfNull(transport);
        return child.Attr("data-hw-transport", string.Create(CultureInfo.InvariantCulture,
            $"{transport.Step.TotalMilliseconds},{transport.Length},{transport.Anchor.ToUnixTimeMilliseconds()},{transport.PausedAt}"));
    }
}
