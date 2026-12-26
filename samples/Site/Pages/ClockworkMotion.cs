using Hyper;
using static Hyper.Length;
using static Site.Pages.ClockworkPalette;

namespace Site.Pages;

/// <summary>Clockwork House's repeating animations. Hyper writes the CSS and holds them still for reduced motion.</summary>
internal static class ClockworkMotion
{
    public static readonly Keyframes Spin = Keyframes.Of("cw-spin", new Frame(Rotate: 0), new Frame(Rotate: 360));
    public static readonly Keyframes Rain = Keyframes.Of("cw-rain", new Frame(X: Px(0), Y: Px(-16)), new Frame(X: Px(-10), Y: Px(16)));
    public static readonly Keyframes Steam = Keyframes.Of("cw-steam",
        new Frame(Opacity: 0.2, Y: Px(10), Scale: 0.88),
        new Frame(Opacity: 0.88, Y: Px(-6), Scale: 1.04),
        new Frame(Opacity: 0.35, Y: Px(-18), Scale: 1.12));
    public static readonly Keyframes Twinkle = Keyframes.Of("cw-twinkle",
        new Frame(Opacity: 0.35), new Frame(Opacity: 1), new Frame(Opacity: 0.35));
    public static readonly Keyframes Breathe = Keyframes.Of("cw-breathe",
        new Frame(Opacity: 0.8), new Frame(Opacity: 1, Scale: 1.05), new Frame(Opacity: 0.8));
    public static readonly Keyframes Drift = Keyframes.Of("cw-drift", new Frame(X: Px(-26)), new Frame(X: Px(46)));
    public static readonly Keyframes Gas = Keyframes.Of("cw-gas",
        new Frame(0, 0.9), new Frame(22, 1), new Frame(41, 0.8), new Frame(63, 0.97), new Frame(80, 0.86), new Frame(100, 0.9));
    public static readonly Keyframes Shoot = Keyframes.Of("cw-shoot",
        new Frame(0, 0, X: Px(0)), new Frame(95, 0, X: Px(0)), new Frame(96, 1),
        new Frame(100, 0, X: Px(-150), Y: Px(66)));
    public static readonly Keyframes Mote = Keyframes.Of("cw-mote",
        new Frame(Opacity: 0.2), new Frame(Opacity: 0.75, X: Px(6), Y: Px(-8)), new Frame(Opacity: 0.2));

    // Held poses, not a tween: the flame jumps between shapes, as a frame-by-frame fire does.
    public static readonly Keyframes Flame = Keyframes.Of("cw-flame",
        new Frame(0, ScaleY: 0.82), new Frame(17, ScaleX: 0.88, ScaleY: 1.18), new Frame(34, ScaleX: 1.06, ScaleY: 0.94),
        new Frame(51, ScaleX: 0.92, ScaleY: 1.26), new Frame(68, ScaleX: 1.1, ScaleY: 0.88),
        new Frame(84, ScaleX: 0.96, ScaleY: 1.08), new Frame(100, ScaleY: 0.82));
    public static readonly Keyframes CoalGlow = Keyframes.Of("cw-coal-glow",
        new Frame(Brightness: 1), new Frame(Brightness: 1.28), new Frame(Brightness: 1));
    public static readonly Keyframes Ember = Keyframes.Of("cw-ember",
        new Frame(0, 0, Px(0), Px(0)), new Frame(20, 1), new Frame(100, 0, Px(8), Px(-44)));
    public static readonly Keyframes Wisp = Keyframes.Of("cw-wisp",
        new Frame(Opacity: 0.8, Scale: 0.6), new Frame(Opacity: 0, X: Px(6), Y: Px(-26), Scale: 1.6));
    public static readonly Keyframes Leak = Keyframes.Of("cw-leak",
        new Frame(0, 0, Px(0), Px(-6)), new Frame(20, 0.8), new Frame(100, 0, Px(-5), Px(118)));
    public static readonly Keyframes Ripple = Keyframes.Of("cw-ripple",
        new Frame(Opacity: 0.8, Scale: 0.5), new Frame(Opacity: 0, Scale: 1.25));
    public static readonly Keyframes Drip = Keyframes.Of("cw-drip",
        new Frame(0, 0, Y: Px(0)), new Frame(15, 1), new Frame(100, 0, Y: Px(46)));
    public static readonly Keyframes Spark = Keyframes.Of("cw-spark",
        new Frame(0, 0), new Frame(30, 1), new Frame(60, 0.2), new Frame(100, 0));
    public static readonly Keyframes Bead = Keyframes.Of("cw-bead",
        new Frame(0, 0, Y: Px(0)), new Frame(12, 1), new Frame(75, 0.9), new Frame(100, 0, Y: Px(46), ScaleY: 1.6));
    public static readonly Keyframes Emergency = Keyframes.Of("cw-emerg",
        new Frame(Opacity: 0.35), new Frame(Opacity: 1), new Frame(Opacity: 0.35));

    public static readonly Keyframes Sight = Keyframes.Of("cw-sight", new Frame(DashOffset: 0), new Frame(DashOffset: -18));
    public static readonly Keyframes Rumble = Keyframes.Of("cw-rumble",
        new Frame(X: Px(0), Y: Px(0)), new Frame(X: Px(0.6), Y: Px(-0.5)), new Frame(X: Px(-0.5), Y: Px(0.4)),
        new Frame(X: Px(0.4), Y: Px(0.5)), new Frame(X: Px(-0.6), Y: Px(-0.3)), new Frame(X: Px(0), Y: Px(0)));
    // Each sheet of rain slides by exactly one tile, so the repeat doesn't show.
    public static readonly Keyframes RainNear = Keyframes.Of("cw-sky-rain-near",
        new Frame(X: Px(0), Y: Px(0)), new Frame(X: -(Length)RainNearX, Y: RainNearY));
    public static readonly Keyframes RainFar = Keyframes.Of("cw-sky-rain-far",
        new Frame(X: Px(0), Y: Px(0)), new Frame(X: -(Length)RainFarX, Y: RainFarY));

    /// <summary>Chimney smoke leans three ways, so neighbouring puffs don't move together.</summary>
    public static readonly Keyframes[] Puffs = [.. Enumerable.Range(0, 3).Select(i => Keyframes.Of($"cw-puff-{i}",
        new Frame(0, 0, Px(0), Px(0), Scale: 0.5), new Frame(14, 1),
        new Frame(100, 0, Px(18 + i * 14), Px(-140), Scale: 2.6)))];

    public static Keyframes[] All =>
    [
        Spin, Rain, Steam, Twinkle, Breathe, Drift, Gas, Shoot, Mote, Flame, CoalGlow, Ember, Wisp, Leak, Ripple,
        Drip, Spark, Bead, Emergency, Sight, Rumble, RainNear, RainFar, .. Puffs,
    ];
}
