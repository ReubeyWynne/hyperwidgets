using System.Globalization;

namespace Hyper;

public enum Curve { Linear, EaseIn, EaseOut, EaseInOut }

public sealed class Motion
{
    internal string Transition { get; }

    private Motion(int milliseconds, Curve curve, params string[] properties)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        var easing = curve switch
        {
            Curve.Linear => "linear",
            Curve.EaseIn => "ease-in",
            Curve.EaseOut => "ease-out",
            Curve.EaseInOut => "ease-in-out",
            _ => throw new ArgumentOutOfRangeException(nameof(curve)),
        };
        var timing = $" {milliseconds.ToString(CultureInfo.InvariantCulture)}ms {easing}";
        Transition = string.Join(",", properties.Select(p => p + timing));
    }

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
