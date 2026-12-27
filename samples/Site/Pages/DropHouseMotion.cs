using Hyper;
using static Hyper.Length;

namespace Site.Pages;

/// <summary>Drop House's looping SVG motion and shared button easings. Hyper emits the keyframes and honours reduced motion.</summary>
internal static class DropHouseMotion
{
    public static readonly Motion FanSpin = Motion.Frames(
        new Frame(Rotate: 0),
        new Frame(Rotate: 360));

    public static readonly Motion FanWind = Motion.Frames(
        new Frame(Opacity: 0.5, X: Px(0)),
        new Frame(Opacity: 0.95, X: Px(7)),
        new Frame(Opacity: 0.5, X: Px(0)));

    public static Widget Snaps(this Widget child) => child
        .Eases(Eased.Background, 90.Ms(), Curve.EaseOut)
        .Eases(Eased.Scale, 90.Ms(), Curve.EaseOut);
}
