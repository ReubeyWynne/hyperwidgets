using System.Globalization;
using System.Text;

namespace Hyper;

/// <summary>
/// One pose of a <see cref="Keyframes"/> animation. A frame sets only what it names. The moves use the CSS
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
    double? Brightness = null);

/// <summary>
/// A repeating animation that C# declares and Hyper writes into the stylesheet. Register it with
/// <see cref="HyperOptions.AddKeyframes"/> and play it with <c>Loop</c>. It never runs for a viewer who asks for
/// reduced motion.
/// </summary>
public sealed class Keyframes
{
    public string Name { get; }
    internal string Css { get; }

    private Keyframes(string name, string css) => (Name, Css) = (name, css);

    public static Keyframes Of(string name, params Frame[] frames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Hyper.Css.Ident(name) != name) throw new ArgumentException($"'{name}' isn't a CSS identifier.", nameof(name));
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Length == 0) throw new ArgumentException("Give at least one frame.", nameof(frames));

        bool Any(Func<Frame, bool> has) => frames.Any(has);
        var opacity = Any(f => f.Opacity is not null);
        var move = Any(f => f.X is not null || f.Y is not null);
        var scale = Any(f => f.Scale is not null || f.ScaleX is not null || f.ScaleY is not null);
        var rotate = Any(f => f.Rotate is not null);
        var brightness = Any(f => f.Brightness is not null);

        var css = new StringBuilder("@media (prefers-reduced-motion:no-preference){@keyframes hw-k-").Append(name).Append('{');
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
            css.Append('}');
        }
        return new Keyframes(name, css.Append("}}").ToString());
    }

    private static string Num(double value) => Math.Round(value, 3).ToString(CultureInfo.InvariantCulture);

    internal string Value(TimeSpan every, Curve curve, int steps, TimeSpan delay, bool alternate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(every, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        var easing = steps > 0 ? $"steps({steps.ToString(CultureInfo.InvariantCulture)},end)" : Motion.Easing(curve);
        return $"hw-k-{Name} {Num(every.TotalMilliseconds)}ms {easing} {Num(delay.TotalMilliseconds)}ms infinite{(alternate ? " alternate" : "")}";
    }
}

/// <summary>Plays <see cref="Keyframes"/> on a widget or on a shape inside an SVG.</summary>
public static class LoopExtensions
{
    /// <summary>Repeats the animation while <paramref name="running"/> is true.</summary>
    /// <param name="steps">Splits the time between frames into this many jumps, as a ticking clock hand moves.</param>
    public static Widget Loop(this Widget child, Keyframes keyframes, TimeSpan every, Curve curve = Curve.Linear,
        int steps = 0, TimeSpan delay = default, bool alternate = false, bool running = true)
    {
        ArgumentNullException.ThrowIfNull(keyframes);
        return running ? child.Var("--hw-loop", keyframes.Value(every, curve, steps, delay, alternate)).Class("hw-loop") : child;
    }

    /// <inheritdoc cref="Loop(Widget, Keyframes, TimeSpan, Curve, int, TimeSpan, bool, bool)"/>
    public static SvgNode Loop(this SvgNode node, Keyframes keyframes, TimeSpan every, Curve curve = Curve.Linear,
        int steps = 0, TimeSpan delay = default, bool alternate = false, bool running = true)
    {
        ArgumentNullException.ThrowIfNull(keyframes);
        if (!running) return node;
        if (node is not SvgElement element) throw new ArgumentException("A frozen drawing can't be animated.", nameof(node));
        var attrs = element.Attrs.ToList();
        Append(attrs, "class", "hw-loop", ' ');
        Append(attrs, "style", "--hw-loop:" + keyframes.Value(every, curve, steps, delay, alternate), ';');
        return element with { Attrs = attrs };
    }

    private static void Append(List<(string Name, string Value)> attrs, string name, string value, char separator)
    {
        var at = attrs.FindIndex(a => a.Name == name);
        if (at < 0) attrs.Add((name, value));
        else attrs[at] = (name, attrs[at].Value.TrimEnd(separator) + separator + value);
    }
}
