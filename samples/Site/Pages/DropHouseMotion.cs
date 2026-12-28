using Hyper;
using static Hyper.Length;
using static Site.Pages.DropHousePalette;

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

    /// <summary>Stripes on a conveyor belt slide along it, one dash length for each turn of the loop.</summary>
    public static readonly Motion BeltRun = Motion.Frames(
        new Frame(DashOffset: 0),
        new Frame(DashOffset: -14));

    /// <summary>The comic burst for a hit. It plays each time a script gives the burst the class <c>dh-pop</c>.</summary>
    public static readonly Motion Pop = Motion.WhileClass("dh-pop",
        new Frame(At: 0, Opacity: 0, Scale: PopFrom, Rotate: PopTiltFrom),
        new Frame(At: 22, Opacity: 1, Scale: PopScale, Rotate: PopTilt),
        new Frame(At: 72, Opacity: 1, Scale: 1, Rotate: 0),
        new Frame(At: 100, Opacity: 0, Scale: 0.92, Rotate: 0, Y: PopRise));

    public static Widget Snaps(this Widget child) => child
        .Eases(Eased.Background, SnapTime, Curve.EaseOut)
        .Eases(Eased.Scale, SnapTime, Curve.EaseOut);
}
