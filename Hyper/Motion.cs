using System.Globalization;
using System.Security.Cryptography;
using System.Text;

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

/// <summary>A property that <c>Eases</c> can move smoothly from its old value to its new one.</summary>
public enum Eased { All, Background, BorderColor, Color, Shadows, Opacity, Scale, Translate, Filter, Fill, Stroke, StopColor, Position, Transform }

/// <summary>The scrolling that moves a motion on, in place of a clock.</summary>
public enum ScrollTimeline
{
    /// <summary>Plays while the element comes into view.</summary>
    Entering,
    /// <summary>Plays while the element goes out of view.</summary>
    Leaving,
    /// <summary>Plays from the moment the element shows until it has gone.</summary>
    Crossing,
    /// <summary>Plays as the nearest scrolling box moves from its start to its end.</summary>
    Scroller,
}

/// <summary>Durations that read as they are written, such as <c>280.Ms()</c>.</summary>
public static class DurationExtensions
{
    public static TimeSpan Ms(this int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);
}

/// <summary>
/// One pose of a <see cref="Motion"/>. A frame sets only what it names. The moves use the CSS
/// <c>translate</c>, <c>scale</c> and <c>rotate</c> properties, so they add to an element's own transform.
/// </summary>
/// <param name="At">Where the pose falls, from 0 to 100. Frames without it are spaced evenly.</param>
public sealed record Frame(
    double? At = null,
    double? Opacity = null,
    Length? X = null,
    Length? Y = null,
    double? Scale = null,
    double? ScaleX = null,
    double? ScaleY = null,
    double? Rotate = null,
    double? Brightness = null,
    double? DashOffset = null)
{
    /// <summary>The properties that the pose names, as CSS.</summary>
    internal IEnumerable<(string Property, string Value)> Poses()
    {
        static string Num(double value) => Math.Round(value, 3).ToString(CultureInfo.InvariantCulture);
        if (Opacity is { } opacity) yield return ("opacity", Num(opacity));
        if (X is not null || Y is not null) yield return ("translate", $"{(X ?? Length.Zero).Css} {(Y ?? Length.Zero).Css}");
        if (Scale is not null || ScaleX is not null || ScaleY is not null)
            yield return ("scale", $"{Num(ScaleX ?? Scale ?? 1)} {Num(ScaleY ?? Scale ?? 1)}");
        if (Rotate is { } turn) yield return ("rotate", Num(turn) + "deg");
    }
}

/// <summary>
/// A repeating animation that C# declares and Hyper writes into the stylesheet. Keep it in a static field, which
/// <c>options.AddDeclaredStyles()</c> registers, and play it with <c>Plays</c>. It never runs for a viewer who asks
/// for reduced motion.
/// </summary>
public sealed class Motion
{
    // The name comes from the poses, so two motions with the same poses share one rule.
    internal string Name { get; }
    internal string Css { get; }

    private Motion(string name, string css) => (Name, Css) = (name, css);

    public static Motion Frames(params Frame[] frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Length == 0) throw new ArgumentException("Give at least one frame.", nameof(frames));

        bool Any(Func<Frame, bool> has) => frames.Any(has);
        var opacity = Any(f => f.Opacity is not null);
        var move = Any(f => f.X is not null || f.Y is not null);
        var scale = Any(f => f.Scale is not null || f.ScaleX is not null || f.ScaleY is not null);
        var rotate = Any(f => f.Rotate is not null);
        var brightness = Any(f => f.Brightness is not null);

        var dash = Any(f => f.DashOffset is not null);

        var css = new StringBuilder();
        for (var i = 0; i < frames.Length; i++)
        {
            var f = frames[i];
            var at = f.At ?? (frames.Length == 1 ? 100 : i * 100.0 / (frames.Length - 1));
            if (!(at >= 0 && at <= 100)) throw new ArgumentException("A frame's At runs from 0 to 100.", nameof(frames));
            css.Append(Num(at)).Append("%{");
            if (opacity) css.Append("opacity:").Append(Num(f.Opacity ?? 1)).Append(';');
            if (move) css.Append("translate:").Append((f.X ?? Length.Zero).Css).Append(' ').Append((f.Y ?? Length.Zero).Css).Append(';');
            if (scale) css.Append("scale:").Append(Num(f.ScaleX ?? f.Scale ?? 1)).Append(' ').Append(Num(f.ScaleY ?? f.Scale ?? 1)).Append(';');
            if (rotate) css.Append("rotate:").Append(Num(f.Rotate ?? 0)).Append("deg;");
            if (brightness) css.Append("filter:brightness(").Append(Num(f.Brightness ?? 1)).Append(");");
            if (dash) css.Append("stroke-dashoffset:").Append(Num(f.DashOffset ?? 0)).Append(';');
            css.Append('}');
        }
        var poses = css.ToString();
        var name = "hw-k-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(poses)))[..10];
        return new(name, $"@media (prefers-reduced-motion:no-preference){{@keyframes {name}{{{poses}}}}}");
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

    private static string Num(double value) => Math.Round(value, 3).ToString(CultureInfo.InvariantCulture);

    // A scroll timeline ignores the time, but Firefox runs nothing without one.
    internal string Scrubbed => $"{Name} 1ms linear both";

    internal string Value(TimeSpan every, Curve curve, int steps, TimeSpan delay, bool alternate, int times)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(every, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        ArgumentOutOfRangeException.ThrowIfNegative(times);
        var easing = steps > 0 ? $"steps({steps.ToString(CultureInfo.InvariantCulture)},end)" : Motion.Easing(curve);
        return $"{Name} {Num(every.TotalMilliseconds)}ms {easing} {Num(delay.TotalMilliseconds)}ms {(times == 0 ? "infinite" : times.ToString(CultureInfo.InvariantCulture))}{(alternate ? " alternate" : "")}";
    }
}

/// <summary>The motion of an element, declared on the element itself.</summary>
public static class MotionExtensions
{
    /// <summary>
    /// Eases a property over a time when it changes, such as after a patch or on hover. Call it once for each
    /// property. It never runs for a viewer who asks for reduced motion.
    /// </summary>
    public static Widget Eases(this Widget child, Eased property, TimeSpan duration, Curve? curve = null) =>
        Ease(child, property, Timing(duration, curve));

    /// <summary>As <see cref="Eases(Widget, Eased, TimeSpan, Curve?)"/>, with the time that the nearest theme gives the role.</summary>
    public static Widget Eases(this Widget child, Eased property, MotionRole role) => Ease(child, property, Timing(role));

    /// <inheritdoc cref="Eases(Widget, Eased, TimeSpan, Curve?)"/>
    public static SvgNode Eases(this SvgNode node, Eased property, TimeSpan duration, Curve? curve = null)
    {
        var timing = Timing(duration, curve);
        SvgNode element = Element(node);
        foreach (var name in Properties(property))
            element = element.WithAttribute("style", $"--hw-ease-{name}:{timing}", ';');
        return element.WithAttribute("class", "hw-motion", ' ');
    }

    /// <summary>Repeats a motion for as long as the element shows.</summary>
    /// <param name="every">How long one play takes.</param>
    /// <param name="steps">Splits the time between frames into this many jumps, as a ticking clock hand moves.</param>
    /// <param name="times">How often it plays. 0 repeats without end.</param>
    /// <param name="when">False leaves the element still.</param>
    public static Widget Plays(this Widget child, Motion motion, TimeSpan every, Curve curve = Curve.Linear,
        int steps = 0, TimeSpan delay = default, bool alternate = false, int times = 0, bool when = true)
    {
        ArgumentNullException.ThrowIfNull(motion);
        return when ? child.Var("--hw-loop", motion.Value(every, curve, steps, delay, alternate, times)).Class("hw-loop") : child;
    }

    /// <inheritdoc cref="Plays(Widget, Motion, TimeSpan, Curve, int, TimeSpan, bool, int, bool)"/>
    public static SvgNode Plays(this SvgNode node, Motion motion, TimeSpan every, Curve curve = Curve.Linear,
        int steps = 0, TimeSpan delay = default, bool alternate = false, int times = 0, bool when = true)
    {
        ArgumentNullException.ThrowIfNull(motion);
        if (!when) return node;
        return Element(node).WithAttribute("class", "hw-loop", ' ')
            .WithAttribute("style", "--hw-loop:" + motion.Value(every, curve, steps, delay, alternate, times), ';');
    }

    /// <summary>
    /// Starts the element from a pose when it appears, such as a popover that opens or an element that a patch adds.
    /// It never runs for a viewer who asks for reduced motion.
    /// </summary>
    public static Widget Enters(this Widget child, Frame from, TimeSpan duration, Curve? curve = null) =>
        Pose(child, "enter", "from", from, Timing(duration, curve));

    /// <summary>As <see cref="Enters(Widget, Frame, TimeSpan, Curve?)"/>, with the time that the theme gives the role.</summary>
    public static Widget Enters(this Widget child, Frame from, MotionRole? role = null) =>
        Pose(child, "enter", "from", from, Timing(role ?? MotionRole.Enter));

    /// <summary>
    /// Ends the element in a pose when it hides: a popover or dialog that closes, or an element that <c>Show</c>
    /// hides. An element that a patch removes goes at once.
    /// </summary>
    public static Widget Leaves(this Widget child, Frame to, TimeSpan duration, Curve? curve = null) =>
        Pose(child, "exit", "to", to, Timing(duration, curve));

    /// <summary>As <see cref="Leaves(Widget, Frame, TimeSpan, Curve?)"/>, with the time that the theme gives the role.</summary>
    public static Widget Leaves(this Widget child, Frame to, MotionRole? role = null) =>
        Pose(child, "exit", "to", to, Timing(role ?? MotionRole.Exit));

    /// <summary>
    /// Gives the element a <c>view-transition-name</c>, so that a patch sent with <c>Patch.WithViewTransition</c>
    /// moves it from its old box to its new one. Each name must be unique on the page, so a widget's key is a good
    /// name. The name gets the prefix <c>hw-</c>, which keeps it a valid identifier.
    /// </summary>
    public static Widget MovesAs(this Widget child, string name) =>
        new Nodes.CustomProperty("view-transition-name", "hw-" + Css.Ident(name), child);

    private static Widget Pose(Widget child, string phase, string end, Frame pose, string timing)
    {
        ArgumentNullException.ThrowIfNull(pose);
        if (pose.At is not null || pose.Brightness is not null || pose.DashOffset is not null)
            throw new ArgumentException("A pose to enter or leave sets only opacity, place, scale and rotation.", nameof(pose));
        foreach (var (property, value) in pose.Poses())
            child = child.Var($"--hw-{end}-{property}", value);
        return child.Var("--hw-" + phase, timing).Class("hw-motion hw-" + phase);
    }

    /// <summary>
    /// Plays a motion as the reader scrolls, forwards and back. It never runs for a viewer who asks for reduced
    /// motion. A browser without scroll timelines shows the element as it is.
    /// </summary>
    /// <param name="when">False leaves the element still.</param>
    public static Widget Plays(this Widget child, Motion motion, ScrollTimeline over, bool when = true)
    {
        ArgumentNullException.ThrowIfNull(motion);
        if (!when) return child;
        var (timeline, range) = Scrolled(over);
        return child.Var("--hw-loop", motion.Scrubbed).Var("--hw-timeline", timeline).Var("--hw-range", range).Class("hw-scrolled");
    }

    /// <inheritdoc cref="Plays(Widget, Motion, ScrollTimeline, bool)"/>
    public static SvgNode Plays(this SvgNode node, Motion motion, ScrollTimeline over, bool when = true)
    {
        ArgumentNullException.ThrowIfNull(motion);
        if (!when) return node;
        var (timeline, range) = Scrolled(over);
        return Element(node).WithAttribute("class", "hw-scrolled", ' ')
            .WithAttribute("style", $"--hw-loop:{motion.Scrubbed};--hw-timeline:{timeline};--hw-range:{range}", ';');
    }

    private static (string Timeline, string Range) Scrolled(ScrollTimeline over) => over switch
    {
        ScrollTimeline.Entering => ("view()", "entry"),
        ScrollTimeline.Leaving => ("view()", "exit"),
        ScrollTimeline.Crossing => ("view()", "cover"),
        ScrollTimeline.Scroller => ("scroll()", "normal"),
        _ => throw new ArgumentOutOfRangeException(nameof(over)),
    };

    private static SvgElement Element(SvgNode node) =>
        node as SvgElement ?? throw new ArgumentException("A frozen drawing can't be animated.", nameof(node));

    private static Widget Ease(Widget child, Eased property, string timing)
    {
        foreach (var name in Properties(property))
            child = child.Var("--hw-ease-" + name, timing);
        return child.Class("hw-motion");
    }

    private static string Timing(TimeSpan duration, Curve? curve)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        var milliseconds = duration.TotalMilliseconds.ToString(CultureInfo.InvariantCulture);
        return $"{milliseconds}ms {(curve is { } c ? Motion.Easing(c) : "ease")}";
    }

    private static string Timing(MotionRole role)
    {
        ArgumentNullException.ThrowIfNull(role);
        return $"var({role.Timing.Property},0ms)";
    }

    // layout.css lists the same names.
    private static string[] Properties(Eased property) => property switch
    {
        Eased.All => ["all"],
        Eased.Background => ["background-color"],
        Eased.BorderColor => ["border-color"],
        Eased.Color => ["color"],
        Eased.Shadows => ["box-shadow"],
        Eased.Opacity => ["opacity"],
        Eased.Scale => ["scale"],
        Eased.Translate => ["translate"],
        Eased.Filter => ["filter"],
        Eased.Fill => ["fill"],
        Eased.Stroke => ["stroke"],
        Eased.StopColor => ["stop-color"],
        Eased.Position => ["left", "top"],
        Eased.Transform => ["transform"],
        _ => throw new ArgumentOutOfRangeException(nameof(property)),
    };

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
