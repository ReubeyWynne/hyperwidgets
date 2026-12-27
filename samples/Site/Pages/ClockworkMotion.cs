using Hyper;
using static Hyper.Length;
using static Site.Pages.ClockworkPalette;

namespace Site.Pages;

/// <summary>Clockwork House's motion. Hyper writes the CSS and holds them still for reduced motion.</summary>
internal static class ClockworkMotion
{
    public static readonly Motion Spin = Motion.Frames(new Frame(Rotate: 0), new Frame(Rotate: 360));
    public static readonly Motion Rain = Motion.Frames(new Frame(X: Px(0), Y: Px(-16)), new Frame(X: Px(-10), Y: Px(16)));
    public static readonly Motion Steam = Motion.Frames(new Frame(Opacity: 0.2, Y: Px(10), Scale: 0.88),
        new Frame(Opacity: 0.88, Y: Px(-6), Scale: 1.04),
        new Frame(Opacity: 0.35, Y: Px(-18), Scale: 1.12));
    public static readonly Motion Twinkle = Motion.Frames(new Frame(Opacity: 0.35), new Frame(Opacity: 1), new Frame(Opacity: 0.35));
    public static readonly Motion Breathe = Motion.Frames(new Frame(Opacity: 0.8), new Frame(Opacity: 1, Scale: 1.05), new Frame(Opacity: 0.8));
    public static readonly Motion Drift = Motion.Frames(new Frame(X: Px(-26)), new Frame(X: Px(46)));
    public static readonly Motion Gas = Motion.Frames(new Frame(0, 0.9), new Frame(22, 1), new Frame(41, 0.8), new Frame(63, 0.97), new Frame(80, 0.86), new Frame(100, 0.9));
    public static readonly Motion Shoot = Motion.Frames(new Frame(0, 0, X: Px(0)), new Frame(95, 0, X: Px(0)), new Frame(96, 1),
        new Frame(100, 0, X: Px(-150), Y: Px(66)));
    public static readonly Motion Mote = Motion.Frames(new Frame(Opacity: 0.2), new Frame(Opacity: 0.75, X: Px(6), Y: Px(-8)), new Frame(Opacity: 0.2));

    // Held poses, not a tween: the flame jumps between shapes, as a frame-by-frame fire does.
    public static readonly Motion Flame = Motion.Frames(new Frame(0, ScaleY: 0.82), new Frame(17, ScaleX: 0.88, ScaleY: 1.18), new Frame(34, ScaleX: 1.06, ScaleY: 0.94),
        new Frame(51, ScaleX: 0.92, ScaleY: 1.26), new Frame(68, ScaleX: 1.1, ScaleY: 0.88),
        new Frame(84, ScaleX: 0.96, ScaleY: 1.08), new Frame(100, ScaleY: 0.82));
    public static readonly Motion CoalGlow = Motion.Frames(new Frame(Brightness: 1), new Frame(Brightness: 1.28), new Frame(Brightness: 1));
    public static readonly Motion Ember = Motion.Frames(new Frame(0, 0, Px(0), Px(0)), new Frame(20, 1), new Frame(100, 0, Px(8), Px(-44)));
    public static readonly Motion Wisp = Motion.Frames(new Frame(Opacity: 0.8, Scale: 0.6), new Frame(Opacity: 0, X: Px(6), Y: Px(-26), Scale: 1.6));
    public static readonly Motion Leak = Motion.Frames(new Frame(0, 0, Px(0), Px(-6)), new Frame(20, 0.8), new Frame(100, 0, Px(-5), Px(118)));
    public static readonly Motion Ripple = Motion.Frames(new Frame(Opacity: 0.8, Scale: 0.5), new Frame(Opacity: 0, Scale: 1.25));
    public static readonly Motion Drip = Motion.Frames(new Frame(0, 0, Y: Px(0)), new Frame(15, 1), new Frame(100, 0, Y: Px(46)));
    public static readonly Motion Spark = Motion.Frames(new Frame(0, 0), new Frame(30, 1), new Frame(60, 0.2), new Frame(100, 0));
    public static readonly Motion Bead = Motion.Frames(new Frame(0, 0, Y: Px(0)), new Frame(12, 1), new Frame(75, 0.9), new Frame(100, 0, Y: Px(46), ScaleY: 1.6));
    public static readonly Motion Emergency = Motion.Frames(new Frame(Opacity: 0.35), new Frame(Opacity: 1), new Frame(Opacity: 0.35));

    public static readonly Motion Sight = Motion.Frames(new Frame(DashOffset: 0), new Frame(DashOffset: -18));
    public static readonly Motion Rumble = Motion.Frames(new Frame(X: Px(0), Y: Px(0)), new Frame(X: Px(0.6), Y: Px(-0.5)), new Frame(X: Px(-0.5), Y: Px(0.4)),
        new Frame(X: Px(0.4), Y: Px(0.5)), new Frame(X: Px(-0.6), Y: Px(-0.3)), new Frame(X: Px(0), Y: Px(0)));
    // Each sheet of rain slides by exactly one tile, so the repeat doesn't show.
    public static readonly Motion RainNear = Motion.Frames(new Frame(X: Px(0), Y: Px(0)), new Frame(X: -(Length)RainNearX, Y: RainNearY));
    public static readonly Motion RainFar = Motion.Frames(new Frame(X: Px(0), Y: Px(0)), new Frame(X: -(Length)RainFarX, Y: RainFarY));

    /// <summary>Chimney smoke leans three ways, so neighbouring puffs don't move together.</summary>
    public static readonly Motion[] Puffs = [.. Enumerable.Range(0, 3).Select(i => Motion.Frames(new Frame(0, 0, Px(0), Px(0), Scale: 0.5), new Frame(14, 1),
        new Frame(100, 0, Px(18 + i * 14), Px(-140), Scale: 2.6)))];
}

/// <summary>The motion that several contraptions share, named where each one uses it.</summary>
internal static class ClockworkEasing
{
    /// <summary>A contraption dips and brightens under a finger.</summary>
    public static Widget Presses(this Widget child) => child
        .Eases(Eased.Scale, 90.Ms(), Curve.EaseOut)
        .Eases(Eased.Filter, 140.Ms(), Curve.EaseOut);

    /// <summary>A button of the top bar or the dock changes its colours and size gently.</summary>
    public static Widget Tints(this Widget child) => child
        .Eases(Eased.Background, 140.Ms())
        .Eases(Eased.BorderColor, 140.Ms())
        .Eases(Eased.Color, 140.Ms())
        .Eases(Eased.Scale, 140.Ms());
}
