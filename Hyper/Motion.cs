using System.Globalization;

namespace Hyper;

/// <summary>How a value moves between two states. <c>Hold</c> keeps each pose and then jumps to the next.</summary>
public enum Curve { Linear, EaseIn, EaseOut, EaseInOut, Hold }

/// <summary>A transition timing that the nearest theme supplies.</summary>
public sealed class MotionRole
{
    private MotionRole(string name) => Timing = new KeywordToken("hw-motion-" + name);

    public KeywordToken Timing { get; }
    public static MotionRole Press { get; } = new("press");
    public static MotionRole Release { get; } = new("release");
    public static MotionRole Hover { get; } = new("hover");
    public static MotionRole Enter { get; } = new("enter");
    public static MotionRole Exit { get; } = new("exit");
    public static MotionRole Reposition { get; } = new("reposition");
}

public sealed class Motion
{
    internal string Transition { get; }

    private Motion(int milliseconds, Curve curve, params string[] properties)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        var easing = Easing(curve);
        var timing = $" {milliseconds.ToString(CultureInfo.InvariantCulture)}ms {easing}";
        Transition = string.Join(",", properties.Select(p => p + timing));
    }

    internal static string Easing(Curve curve) => curve switch
    {
        Curve.Linear => "linear",
        Curve.EaseIn => "ease-in",
        Curve.EaseOut => "ease-out",
        Curve.EaseInOut => "ease-in-out",
        Curve.Hold => "steps(1,end)",
        _ => throw new ArgumentOutOfRangeException(nameof(curve)),
    };

    private Motion(MotionRole role, params string[] properties)
    {
        ArgumentNullException.ThrowIfNull(role);
        Transition = string.Join(",", properties.Select(p => $"{p} var({role.Timing.Property},0ms)"));
    }

    public static Motion Position(MotionRole role) => new(role, "left", "top");
    public static Motion Color(MotionRole role) => new(role, "color", "background-color", "border-color");
    public static Motion Opacity(MotionRole role) => new(role, "opacity");
    public static Motion Transform(MotionRole role) => new(role, "transform");

    public static Motion Position(int milliseconds, Curve curve = Curve.Linear) =>
        new(milliseconds, curve, "left", "top");
    public static Motion Color(int milliseconds, Curve curve = Curve.EaseOut) =>
        new(milliseconds, curve, "color", "background-color", "border-color");
    public static Motion Opacity(int milliseconds, Curve curve = Curve.EaseOut) =>
        new(milliseconds, curve, "opacity");
    public static Motion Transform(int milliseconds, Curve curve = Curve.EaseOut) =>
        new(milliseconds, curve, "transform");
}

public static class MotionExtensions
{
    public static Widget Animate(this Widget child, params Motion[] motions)
    {
        ArgumentNullException.ThrowIfNull(motions);
        if (motions.Length == 0) return child;
        var transitions = string.Join(",", motions.Select(m => m.Transition));
        return new Nodes.CustomProperty("--hw-motion", transitions, child).Class("hw-motion");
    }

    public static Widget Transform(this Widget child, double rotation = 0, double scale = 1, double x = 0, double y = 0)
    {
        if (!double.IsFinite(rotation)) throw new ArgumentOutOfRangeException(nameof(rotation));
        if (!double.IsFinite(scale)) throw new ArgumentOutOfRangeException(nameof(scale));
        if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x));
        if (!double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(y));
        return new Nodes.CustomProperty("transform",
            FormattableString.Invariant($"translate({x}px,{y}px) rotate({rotation}deg) scale({scale})"), child);
    }

    public static Widget Opacity(this Widget child, double value)
    {
        if (!double.IsFinite(value) || value is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(value));
        return new Nodes.CustomProperty("opacity", value.ToString(CultureInfo.InvariantCulture), child);
    }
}
