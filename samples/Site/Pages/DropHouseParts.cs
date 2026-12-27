using System.Globalization;
using DropHouse;

namespace Site.Pages;

public static partial class DropHouseScene
{
    private static Widget MiniPartIcon(PartKind kind)
    {
        SvgNode[] shapes = kind switch
        {
            PartKind.Ramp =>
            [
                SvgNode.Line(4, 9, 24, 17, ("stroke", Ink), ("stroke-width", "6"), ("stroke-linecap", "round")),
                SvgNode.Line(4, 9, 24, 17, ("stroke", "var(--dh-wood)"), ("stroke-width", "3.2"), ("stroke-linecap", "round")),
            ],
            PartKind.Bumper =>
            [
                SvgNode.Rect(10, 14, 8, 6, ("rx", "2"), ("fill", "var(--dh-part-base)"), ("stroke", Ink), ("stroke-width", "2")),
                SvgNode.Path("M4 15 Q14 2 24 15 Z", ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "2.2"), ("stroke-linejoin", "round")),
                SvgNode.Circle(10, 10, 1.5, ("fill", "var(--dh-red)")),
                SvgNode.Circle(17, 11, 1.4, ("fill", "var(--dh-red)")),
            ],
            PartKind.Fan =>
            [
                SvgNode.Circle(10, 11, 7, ("fill", "var(--dh-cyan)"), ("stroke", Ink), ("stroke-width", "2.2")),
                SvgNode.Line(10, 6, 10, 16, ("stroke", Ink), ("stroke-width", "2"), ("stroke-linecap", "round")),
                SvgNode.Line(5, 11, 15, 11, ("stroke", Ink), ("stroke-width", "2"), ("stroke-linecap", "round")),
                SvgNode.Path("M19 8 L26 8 M20 12 L27 12", ("stroke", "var(--dh-cyan)"), ("stroke-width", "2"), ("stroke-linecap", "round")),
            ],
            _ =>
            [
                SvgNode.Path("M4 14 L24 9 Q26 11 24 14 L5 18 Z", ("fill", "var(--dh-red)"), ("stroke", Ink), ("stroke-width", "2.1"), ("stroke-linejoin", "round")),
                SvgNode.Circle(7, 15.5, 2.2, ("fill", "var(--dh-part-base)"), ("stroke", Ink), ("stroke-width", "1.6")),
            ],
        };
        return Svg(28, 22, shapes, viewBox: "0 0 28 22").AriaHidden();
    }

    private static SvgNode BuildPartNode(int floorId, TowerPart part, bool isOwner, long nowMs)
    {
        var kindClass = part.Kind switch
        {
            PartKind.Ramp => "dh-part-ramp",
            PartKind.Bumper => "dh-part-bumper",
            PartKind.Fan => "dh-part-fan",
            _ => "dh-part-flipper",
        };
        var cls = $"dh-part {kindClass}";
        if (isOwner) cls += " dh-part-owned";
        if (nowMs < part.ActiveUntilMs) cls += " dh-active";
        if (nowMs < part.TiredUntilMs) cls += " dh-tired";

        var children = new List<SvgNode>();
        var half = part.Length * 0.5;
        double rotX = half + 16;
        double rotY = 0;

        switch (part.Kind)
        {
            case PartKind.Ramp:
                children.Add(SvgNode.Rect(-half - 5, -11, part.Length + 10, 22, ("rx", "8"),
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", "var(--dh-focus-blue)"), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Rect(-half + 2, -3.5, part.Length, 12, ("rx", "5"), ("fill", Ink), ("opacity", "0.22")));
                children.Add(SvgNode.Rect(-half, -6, part.Length, 12, ("rx", "5"), ("fill", "var(--dh-wood)"), ("stroke", Ink), ("stroke-width", "2.6")));
                children.Add(SvgNode.Line(-half + 8, -2.5, half - 8, -2.5, ("stroke", "var(--dh-wood-highlight)"), ("stroke-width", "2"), ("stroke-linecap", "round")));
                children.Add(SvgNode.Line(-half + 14, 2.2, half - 18, 2.2, ("stroke", "var(--dh-wood-dark)"), ("stroke-width", "1.4"), ("stroke-linecap", "round")));
                children.Add(SvgNode.Circle(-half + 7, 0, 2.5, ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "1.5")));
                children.Add(SvgNode.Circle(half - 7, 0, 2.5, ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "1.5")));
                break;

            case PartKind.Bumper:
                rotX = 28;
                rotY = -24;
                children.Add(SvgNode.Circle(0, 0, TowerConstants.BumperRadius + 5,
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", "var(--dh-focus-blue)"), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Group([
                    SvgNode.Circle(2, 3, TowerConstants.BumperRadius, ("fill", Ink), ("opacity", "0.18")),
                    SvgNode.Rect(-10, 4, 20, 14, ("rx", "5"), ("fill", "var(--dh-part-base)"), ("stroke", Ink), ("stroke-width", "2.6")),
                    SvgNode.Path("M-22 6 C-22 -16 -10 -22 0 -22 C10 -22 22 -16 22 6 Q0 12 -22 6 Z",
                        ("class", "dh-bumper-cap"), ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "2.8"), ("stroke-linejoin", "round")),
                    SvgNode.Circle(-11, -9, 3.6, ("fill", "var(--dh-red)"), ("stroke", Ink), ("stroke-width", "1.6")),
                    SvgNode.Circle(10, -10, 4.0, ("fill", "var(--dh-red)"), ("stroke", Ink), ("stroke-width", "1.6")),
                    SvgNode.Circle(0, -15, 2.6, ("fill", "var(--dh-red)"), ("stroke", Ink), ("stroke-width", "1.4")),
                    SvgNode.Group([
                        SvgNode.Circle(-6, -1, 2.4, ("fill", Ink)),
                        SvgNode.Circle(6, -1, 2.4, ("fill", Ink)),
                    ], ("class", "dh-eye-open")).Styled(DropHouseLook.EyeOpen),
                    SvgNode.Group([
                        SvgNode.Path("M-9 -1 L-3 -1 M3 -1 L9 -1", ("stroke", Ink), ("stroke-width", "2.3"), ("stroke-linecap", "round")),
                    ], ("class", "dh-eye-shut")).Styled(DropHouseLook.EyeShut),
                    SvgNode.Path("M-6 4 Q0 9 6 4", ("fill", "none"), ("stroke", Ink), ("stroke-width", "2.1"), ("stroke-linecap", "round")),
                    SvgNode.Group([
                        SvgNode.Path("M18 -14 Q23 -6 18 -3 Q13 -6 18 -14 Z", ("fill", "var(--dh-cyan)"), ("stroke", Ink), ("stroke-width", "1.5")),
                        SvgNode.Path("M-18 -12 Q-22 -5 -18 -2 Q-14 -5 -18 -12 Z", ("fill", "var(--dh-cyan)"), ("stroke", Ink), ("stroke-width", "1.5")),
                    ], ("class", "dh-bumper-sweat")).Styled(DropHouseLook.BumperSweat),
                ], ("class", "dh-bumper-body")));
                break;

            case PartKind.Fan:
                rotX = 28;
                rotY = -22;
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius + 6,
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", "var(--dh-focus-blue)"), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Group([
                    SvgNode.Path("M22 -12 Q42 -18 64 -10 Q78 -6 92 -12", ("fill", "none"), ("stroke", "var(--dh-cyan)"), ("stroke-width", "2.5"), ("stroke-linecap", "round")),
                    SvgNode.Path("M22 0 Q48 -4 74 0 Q96 4 114 0", ("fill", "none"), ("stroke", "var(--dh-cyan)"), ("stroke-width", "2.8"), ("stroke-linecap", "round")),
                    SvgNode.Path("M22 12 Q42 18 66 11 Q82 7 96 13", ("fill", "none"), ("stroke", "var(--dh-cyan)"), ("stroke-width", "2.5"), ("stroke-linecap", "round")),
                ]).Plays(DropHouseMotion.FanWind, 700.Ms(), Curve.EaseInOut));
                children.Add(SvgNode.Circle(2, 3, TowerConstants.FanRadius, ("fill", Ink), ("opacity", "0.2")));
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius, ("fill", "var(--dh-cyan)"), ("stroke", Ink), ("stroke-width", "2.6")));
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius - 4, ("fill", "var(--dh-fan-inner)"), ("stroke", Ink), ("stroke-width", "1.6")));
                children.Add(SvgNode.Group([
                    SvgNode.Path("M0 0 C-5 -6 -3 -12 2 -11 C6 -10 5 -4 0 0 Z", ("fill", "var(--dh-fan-blade)"), ("stroke", Ink), ("stroke-width", "1.5")),
                    SvgNode.Path("M0 0 C6 -5 12 -3 11 2 C10 6 4 5 0 0 Z", ("fill", "var(--dh-fan-blade)"), ("stroke", Ink), ("stroke-width", "1.5")),
                    SvgNode.Path("M0 0 C5 6 3 12 -2 11 C-6 10 -5 4 0 0 Z", ("fill", "var(--dh-fan-blade)"), ("stroke", Ink), ("stroke-width", "1.5")),
                    SvgNode.Path("M0 0 C-6 5 -12 3 -11 -2 C-10 -6 -4 -5 0 0 Z", ("fill", "var(--dh-fan-blade)"), ("stroke", Ink), ("stroke-width", "1.5")),
                ]).Plays(DropHouseMotion.FanSpin, 950.Ms()));
                children.Add(SvgNode.Circle(0, 0, 5.5, ("fill", "var(--dh-part-base)"), ("stroke", Ink), ("stroke-width", "1.8")));
                children.Add(SvgNode.Circle(-1.8, -0.8, 1.3, ("fill", Ink)));
                children.Add(SvgNode.Circle(1.8, -0.8, 1.3, ("fill", Ink)));
                break;

            case PartKind.Flipper:
                rotX = half + 14;
                rotY = 0;
                children.Add(SvgNode.Rect(-half - 5, -12, part.Length + 10, 24, ("rx", "10"),
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", "var(--dh-focus-blue)"), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Path("M-12 7 L-6 14 L0 8 L6 15 L12 8", ("fill", "none"), ("stroke", "var(--dh-ink-soft)"), ("stroke-width", "2.6"), ("stroke-linecap", "round"), ("stroke-linejoin", "round")));
                children.Add(SvgNode.Group([
                    SvgNode.Path($"M{-half} -7 L{half} -4 Q{half + 6} 0 {half} 4 L{-half} 7 Q{-half - 6} 0 {-half} -7 Z",
                        ("fill", "var(--dh-red)"), ("stroke", Ink), ("stroke-width", "2.6"), ("stroke-linejoin", "round")),
                    SvgNode.Line(-half + 12, -2, half - 8, -1, ("stroke", "var(--dh-wood-highlight)"), ("stroke-width", "2"), ("stroke-linecap", "round")),
                    SvgNode.Circle(-24, 0, 4.8, ("fill", "var(--dh-part-base)"), ("stroke", Ink), ("stroke-width", "2.2")),
                    SvgNode.Circle(-24, 0, 1.8, ("fill", Ink)),
                ], ("class", "dh-flipper-arm")));
                break;
        }

        if (isOwner)
        {
            children.Add(SvgNode.Group([
                SvgNode.Line(rotX - 10, rotY, rotX, rotY, ("stroke", Ink), ("stroke-width", "1.6"), ("stroke-dasharray", "3 2")),
                SvgNode.Circle(rotX, rotY, 9.5, ("fill", "var(--dh-yellow)"), ("stroke", Ink), ("stroke-width", "2.2")),
                SvgNode.Path($"M{N(rotX - 3.5)} {N(rotY)} A3.5 3.5 0 1 1 {N(rotX + 1.5)} {N(rotY + 3)}",
                    ("fill", "none"), ("stroke", Ink), ("stroke-width", "1.8"), ("stroke-linecap", "round")),
            ], ("class", "dh-rot-handle")).Styled(DropHouseLook.RotHandle)
                .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
        }

        List<(string Name, string Value)> attrs =
        [
            ("class", cls),
            ("data-dh-floor", floorId.ToString(CultureInfo.InvariantCulture)),
            ("data-dh-part", part.Id.ToString(CultureInfo.InvariantCulture)),
            ("data-dh-kind", part.Kind.ToString()),
            ("transform", $"translate({N(part.X)} {N(part.Y)}) rotate({N(part.AngleDeg)})"),
        ];
        if (isOwner) attrs.Add(("tabindex", "0"));
        return SvgNode.Group(children, attrs.ToArray());
    }
}
