using System.Globalization;
using DropHouse;
using static Site.Pages.DropHousePalette;

namespace Site.Pages;

public static partial class DropHouseScene
{
    private static Widget MiniPartIcon(PartKind kind)
    {
        SvgNode[] shapes = kind switch
        {
            PartKind.Ramp =>
            [
                SvgNode.Line(4, 9, 24, 17, new Stroke(Ink, 6, StrokeCap.Round)),
                SvgNode.Line(4, 9, 24, 17, new Stroke(Wood, 3.2, StrokeCap.Round)),
            ],
            PartKind.Bumper =>
            [
                SvgNode.Rect(10, 14, 8, 6, new Stroke(Ink, 2), PartBase, radius: 2),
                SvgNode.Path("M4 15 Q14 2 24 15 Z", new Stroke(Ink, 2.2, StrokeCap.Butt, StrokeJoin.Round), Yellow),
                SvgNode.Circle(10, 10, 1.5, ("fill", K(Red))),
                SvgNode.Circle(17, 11, 1.4, ("fill", K(Red))),
            ],
            PartKind.Fan =>
            [
                SvgNode.Circle(10, 11, 7, new Stroke(Ink, 2.2), Cyan),
                SvgNode.Line(10, 6, 10, 16, new Stroke(Ink, 2, StrokeCap.Round)),
                SvgNode.Line(5, 11, 15, 11, new Stroke(Ink, 2, StrokeCap.Round)),
                SvgNode.Path("M19 8 L26 8 M20 12 L27 12", ("stroke", K(Cyan)), ("stroke-width", "2"), ("stroke-linecap", "round")),
            ],
            PartKind.Peg =>
            [
                SvgNode.Circle(14, 11, 6, new Stroke(Ink, 2.4), PartBase),
                SvgNode.Circle(12.5, 9.5, 1.8, ("fill", K(Glint))),
            ],
            PartKind.Springboard =>
            [
                SvgNode.Path("M8 19 L11 15 L17 13 L11 11 L17 9", ("fill", "none"), ("stroke", K(InkSoft)), ("stroke-width", "2"), ("stroke-linecap", "round"), ("stroke-linejoin", "round")),
                SvgNode.Rect(4, 5, 20, 5, new Stroke(Ink, 2.2), Yellow, radius: 2),
            ],
            PartKind.Conveyor =>
            [
                SvgNode.Rect(3, 8, 22, 8, new Stroke(Ink, 2.2), InkSoft, radius: 4),
                SvgNode.Path("M9 12 L12 12 M14 12 L17 12", ("stroke", K(Yellow)), ("stroke-width", "2"), ("stroke-linecap", "round")),
                SvgNode.Path("M19 10 L22 12 L19 14", ("fill", "none"), ("stroke", K(Yellow)), ("stroke-width", "1.8"), ("stroke-linecap", "round"), ("stroke-linejoin", "round")),
            ],
            PartKind.Magnet =>
            [
                SvgNode.Path("M6 18 L6 10 A8 8 0 0 1 22 10 L22 18", ("fill", "none"), ("stroke", K(Ink)), ("stroke-width", "7"), ("stroke-linejoin", "round")),
                SvgNode.Path("M6 18 L6 10 A8 8 0 0 1 22 10 L22 18", ("fill", "none"), ("stroke", K(Red)), ("stroke-width", "3.4"), ("stroke-linejoin", "round")),
                SvgNode.Line(6, 18, 6, 21, new Stroke(Ink, 5)),
                SvgNode.Line(22, 18, 22, 21, new Stroke(Ink, 5)),
            ],
            _ =>
            [
                SvgNode.Path("M4 14 L24 9 Q26 11 24 14 L5 18 Z", new Stroke(Ink, 2.1, StrokeCap.Butt, StrokeJoin.Round), Red),
                SvgNode.Circle(7, 15.5, 2.2, new Stroke(Ink, 1.6), PartBase),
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
            PartKind.Peg => "dh-part-peg",
            PartKind.Springboard => "dh-part-springboard",
            PartKind.Conveyor => "dh-part-conveyor",
            PartKind.Magnet => "dh-part-magnet",
            _ => "dh-part-flipper",
        };
        var cls = kindClass;
        // The part's live state is one signal. Each shape that reacts reads it, so nothing reads an ancestor's class.
        var state = DropHouseState.Part(floorId, part.Id);

        var children = new List<SvgNode>();
        var half = part.Length * 0.5;
        double rotX = half + 16;
        double rotY = 0;

        switch (part.Kind)
        {
            case PartKind.Ramp:
                children.Add(SvgNode.Rect(-half - 5, -11, part.Length + 10, 22, ("rx", "8"),
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", K(FocusBlue)), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Rect(-half + 2, -3.5, part.Length, 12, ("rx", "5"), ("fill", K(Ink)), ("opacity", "0.22")));
                children.Add(SvgNode.Rect(-half, -6, part.Length, 12, new Stroke(Ink, 2.6), Wood, radius: 5));
                children.Add(SvgNode.Line(-half + 8, -2.5, half - 8, -2.5, new Stroke(WoodHighlight, 2, StrokeCap.Round)));
                children.Add(SvgNode.Line(-half + 14, 2.2, half - 18, 2.2, new Stroke(WoodDark, 1.4, StrokeCap.Round)));
                children.Add(SvgNode.Circle(-half + 7, 0, 2.5, new Stroke(Ink, 1.5), Yellow));
                children.Add(SvgNode.Circle(half - 7, 0, 2.5, new Stroke(Ink, 1.5), Yellow));
                break;

            case PartKind.Bumper:
                rotX = 28;
                rotY = -24;
                children.Add(SvgNode.Circle(0, 0, TowerConstants.BumperRadius + 5,
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", K(FocusBlue)), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Group([
                    SvgNode.Circle(2, 3, TowerConstants.BumperRadius, ("fill", K(Ink)), ("opacity", "0.18")),
                    SvgNode.Rect(-10, 4, 20, 14, new Stroke(Ink, 2.6), PartBase, radius: 5),
                    SvgNode.Path("M-22 6 C-22 -16 -10 -22 0 -22 C10 -22 22 -16 22 6 Q0 12 -22 6 Z",
                        ("class", "dh-bumper-cap"), ("fill", K(Yellow)), ("stroke", K(Ink)), ("stroke-width", "2.8"), ("stroke-linejoin", "round"))
                        .Styled(DropHouseLook.BumperCap)
                        .ClassWhen("dh-tired", () => (state.Value & 2) != 0),
                    SvgNode.Circle(-11, -9, 3.6, new Stroke(Ink, 1.6), Red),
                    SvgNode.Circle(10, -10, 4.0, new Stroke(Ink, 1.6), Red),
                    SvgNode.Circle(0, -15, 2.6, new Stroke(Ink, 1.4), Red),
                    SvgNode.Group([
                        SvgNode.Circle(-6, -1, 2.4, ("fill", K(Ink))),
                        SvgNode.Circle(6, -1, 2.4, ("fill", K(Ink))),
                    ], ("class", "dh-eye-open"))
                        .Styled(DropHouseLook.EyeOpen)
                        .ClassWhen("dh-on", () => (state.Value & 3) != 0),
                    SvgNode.Group([
                        SvgNode.Path("M-9 -1 L-3 -1 M3 -1 L9 -1", ("stroke", K(Ink)), ("stroke-width", "2.3"), ("stroke-linecap", "round")),
                    ], ("class", "dh-eye-shut"))
                        .Styled(DropHouseLook.EyeShut)
                        .ClassWhen("dh-on", () => (state.Value & 3) != 0),
                    SvgNode.Path("M-6 4 Q0 9 6 4", ("fill", "none"), ("stroke", K(Ink)), ("stroke-width", "2.1"), ("stroke-linecap", "round")),
                    SvgNode.Group([
                        SvgNode.Path("M18 -14 Q23 -6 18 -3 Q13 -6 18 -14 Z", new Stroke(Ink, 1.5), Cyan),
                        SvgNode.Path("M-18 -12 Q-22 -5 -18 -2 Q-14 -5 -18 -12 Z", new Stroke(Ink, 1.5), Cyan),
                    ], ("class", "dh-bumper-sweat"))
                        .Styled(DropHouseLook.BumperSweat)
                        .ClassWhen("dh-on", () => (state.Value & 2) != 0),
                ], ("class", "dh-bumper-body"))
                    .Styled(DropHouseLook.BumperBody).Eases(Eased.Scale, 90.Ms(), Curve.EaseOut)
                    .ClassWhen("dh-active", () => (state.Value & 1) != 0));
                break;

            case PartKind.Fan:
                rotX = 28;
                rotY = -22;
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius + 6,
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", K(FocusBlue)), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Group([
                    SvgNode.Path("M22 -12 Q42 -18 64 -10 Q78 -6 92 -12", ("fill", "none"), ("stroke", K(Cyan)), ("stroke-width", "2.5"), ("stroke-linecap", "round")),
                    SvgNode.Path("M22 0 Q48 -4 74 0 Q96 4 114 0", ("fill", "none"), ("stroke", K(Cyan)), ("stroke-width", "2.8"), ("stroke-linecap", "round")),
                    SvgNode.Path("M22 12 Q42 18 66 11 Q82 7 96 13", ("fill", "none"), ("stroke", K(Cyan)), ("stroke-width", "2.5"), ("stroke-linecap", "round")),
                ]).Plays(DropHouseMotion.FanWind, 700.Ms(), Curve.EaseInOut));
                children.Add(SvgNode.Circle(2, 3, TowerConstants.FanRadius, ("fill", K(Ink)), ("opacity", "0.2")));
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius, new Stroke(Ink, 2.6), Cyan));
                children.Add(SvgNode.Circle(0, 0, TowerConstants.FanRadius - 4, new Stroke(Ink, 1.6), FanInner));
                children.Add(SvgNode.Group([
                    SvgNode.Path("M0 0 C-5 -6 -3 -12 2 -11 C6 -10 5 -4 0 0 Z", new Stroke(Ink, 1.5), FanBlade),
                    SvgNode.Path("M0 0 C6 -5 12 -3 11 2 C10 6 4 5 0 0 Z", new Stroke(Ink, 1.5), FanBlade),
                    SvgNode.Path("M0 0 C5 6 3 12 -2 11 C-6 10 -5 4 0 0 Z", new Stroke(Ink, 1.5), FanBlade),
                    SvgNode.Path("M0 0 C-6 5 -12 3 -11 -2 C-10 -6 -4 -5 0 0 Z", new Stroke(Ink, 1.5), FanBlade),
                ]).Plays(DropHouseMotion.FanSpin, 950.Ms()));
                children.Add(SvgNode.Circle(0, 0, 5.5, new Stroke(Ink, 1.8), PartBase));
                children.Add(SvgNode.Circle(-1.8, -0.8, 1.3, ("fill", K(Ink))));
                children.Add(SvgNode.Circle(1.8, -0.8, 1.3, ("fill", K(Ink))));
                break;

            case PartKind.Peg:
                children.Add(SvgNode.Circle(0, 0, TowerConstants.PegRadius + 5,
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", K(FocusBlue)), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Circle(1.5, 2.5, TowerConstants.PegRadius, ("fill", K(Ink)), ("opacity", "0.22")));
                children.Add(SvgNode.Circle(0, 0, TowerConstants.PegRadius, new Stroke(Ink, 2.6), PartBase));
                children.Add(SvgNode.Circle(-2.2, -2.4, 2, ("fill", K(Glint))));
                break;

            case PartKind.Springboard:
                rotX = half + 16;
                children.Add(SvgNode.Rect(-half - 5, -14, part.Length + 10, 30, ("rx", "9"),
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", K(FocusBlue)), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Rect(-half + 6, 8, part.Length - 12, 5, new Stroke(Ink, 2.2), WoodDark, radius: 2));
                children.Add(SvgNode.Path($"M{N(-half + 12)} 8 L{N(-half + 20)} 2 L{N(-half + 28)} 8 L{N(half - 28)} 2 L{N(half - 20)} 8 L{N(half - 12)} 2",
                    ("fill", "none"), ("stroke", K(InkSoft)), ("stroke-width", "2.6"), ("stroke-linecap", "round"), ("stroke-linejoin", "round")));
                children.Add(SvgNode.Group([
                    SvgNode.Rect(-half, -8, part.Length, 9, new Stroke(Ink, 2.6), Yellow, radius: 4),
                    SvgNode.Line(-half + 8, -5, half - 8, -5, new Stroke(WoodHighlight, 1.8, StrokeCap.Round)),
                ]).Styled(DropHouseLook.SpringPad)
                    .ClassWhen("dh-active", () => (state.Value & 1) != 0));
                break;

            case PartKind.Conveyor:
                rotX = half + 16;
                children.Add(SvgNode.Rect(-half - 6, -13, part.Length + 12, 26, ("rx", "12"),
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", K(FocusBlue)), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Rect(-half + 1, -2, part.Length, 12, ("rx", "6"), ("fill", K(Ink)), ("opacity", "0.2")));
                children.Add(SvgNode.Rect(-half, -7, part.Length, 14, new Stroke(Ink, 2.6), InkSoft, radius: 7));
                children.Add(SvgNode.Line(-half + 10, -3.5, half - 10, -3.5, new Stroke(Yellow, 2, StrokeCap.Butt, StrokeJoin.Miter, 8, 6))
                    .Plays(DropHouseMotion.BeltRun, 500.Ms()));
                children.Add(SvgNode.Circle(-half + 7, 0, 3, new Stroke(Ink, 1.6), PartBase));
                children.Add(SvgNode.Circle(half - 7, 0, 3, new Stroke(Ink, 1.6), PartBase));
                children.Add(SvgNode.Path($"M{N(half - 22)} 1 L{N(half - 16)} 4 L{N(half - 22)} 7", ("fill", "none"), ("stroke", K(Yellow)), ("stroke-width", "2"), ("stroke-linecap", "round"), ("stroke-linejoin", "round")));
                break;

            case PartKind.Magnet:
                rotX = 30;
                rotY = -22;
                children.Add(SvgNode.Circle(0, 0, TowerConstants.MagnetBodyRadius + 6,
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", K(FocusBlue)), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Group([
                    SvgNode.Circle(0, 0, 44, ("fill", "none"), ("stroke", K(Cyan)), ("stroke-width", "2"), ("stroke-dasharray", "3 7"), ("stroke-linecap", "round")),
                    SvgNode.Circle(0, 0, 70, ("fill", "none"), ("stroke", K(Cyan)), ("stroke-width", "2"), ("stroke-dasharray", "3 9"), ("stroke-linecap", "round")),
                ]).Styled(DropHouseLook.MagnetField)
                    .ClassWhen("dh-active", () => (state.Value & 1) != 0));
                children.Add(SvgNode.Circle(2, 3, TowerConstants.MagnetBodyRadius, ("fill", K(Ink)), ("opacity", "0.2")));
                children.Add(SvgNode.Path("M-10 10 L-10 -2 A10 10 0 0 1 10 -2 L10 10", ("fill", "none"), ("stroke", K(Ink)), ("stroke-width", "10"), ("stroke-linejoin", "round")));
                children.Add(SvgNode.Path("M-10 10 L-10 -2 A10 10 0 0 1 10 -2 L10 10", ("fill", "none"), ("stroke", K(Red)), ("stroke-width", "5.4"), ("stroke-linejoin", "round")));
                children.Add(SvgNode.Rect(-12.7, 6, 5.4, 6, new Stroke(Ink, 1.6), PartBase, radius: 1));
                children.Add(SvgNode.Rect(7.3, 6, 5.4, 6, new Stroke(Ink, 1.6), PartBase, radius: 1));
                break;

            case PartKind.Flipper:
                rotX = half + 14;
                rotY = 0;
                children.Add(SvgNode.Rect(-half - 5, -12, part.Length + 10, 24, ("rx", "10"),
                    ("class", "dh-sel-ring"), ("fill", "none"), ("stroke", K(FocusBlue)), ("stroke-width", "2.4"), ("stroke-dasharray", "5 3"))
                    .Styled(DropHouseLook.SelRing)
                    .ClassWhen("dh-selected", () => SelectedPart.Value == part.Id));
                children.Add(SvgNode.Path("M-12 7 L-6 14 L0 8 L6 15 L12 8", ("fill", "none"), ("stroke", K(InkSoft)), ("stroke-width", "2.6"), ("stroke-linecap", "round"), ("stroke-linejoin", "round")));
                children.Add(SvgNode.Group([
                    SvgNode.Path($"M{-half} -7 L{half} -4 Q{half + 6} 0 {half} 4 L{-half} 7 Q{-half - 6} 0 {-half} -7 Z",
                        ("fill", K(Red)), ("stroke", K(Ink)), ("stroke-width", "2.6"), ("stroke-linejoin", "round")),
                    SvgNode.Line(-half + 12, -2, half - 8, -1, new Stroke(WoodHighlight, 2, StrokeCap.Round)),
                    SvgNode.Circle(-24, 0, 4.8, new Stroke(Ink, 2.2), PartBase),
                    SvgNode.Circle(-24, 0, 1.8, ("fill", K(Ink))),
                ], ("class", "dh-flipper-arm"))
                    .Styled(DropHouseLook.FlipperArm).Eases(Eased.Rotate, 85.Ms(), new CubicBezier(0.2, 0.9, 0.2, 1.3))
                    .ClassWhen("dh-active", () => (state.Value & 1) != 0));
                break;
        }

        if (isOwner && part.Kind != PartKind.Peg)
        {
            children.Add(SvgNode.Group([
                SvgNode.Line(rotX - 10, rotY, rotX, rotY, new Stroke(Ink, 1.6, StrokeCap.Butt, StrokeJoin.Miter, 3, 2)),
                SvgNode.Circle(rotX, rotY, 9.5, new Stroke(Ink, 2.2), Yellow),
                SvgNode.Path($"M{N(rotX - 3.5)} {N(rotY)} A3.5 3.5 0 1 1 {N(rotX + 1.5)} {N(rotY + 3)}",
                    ("fill", "none"), ("stroke", K(Ink)), ("stroke-width", "1.8"), ("stroke-linecap", "round")),
            ], ("class", "dh-rot-handle"), ("data-dh-rotate", "1")).Styled(DropHouseLook.RotHandle)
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
        if (isOwner)
        {
            attrs.Add(("tabindex", "0"));
            attrs.Add(("data-dh-owned", "1"));
            attrs.Add(("aria-label", $"{part.Kind} on your floor. Drag to move. Arrow keys move, R turns."));
        }
        var group = SvgNode.Group(children, attrs.ToArray());
        return isOwner ? group.Styled(DropHouseLook.PartOwned) : group;
    }
}
