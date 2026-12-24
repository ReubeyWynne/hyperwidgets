namespace Hyper.UI;

/// <summary>The icons that <see cref="Kit.Icon"/> draws.</summary>
public enum IconName
{
    ArrowDown, ArrowLeft, ArrowRight, ArrowUp, Bell, Book, Calendar, Check, ChevronDown, ChevronLeft, ChevronRight,
    ChevronUp, Clock, Close, Code, Copy, Download, Edit, Error, ExternalLink, Eye, File, Filter, Folder, Gauge, Heart,
    Help, Home, Info, Layout, Link, Lock, Mail, Menu, Minus, Monitor, Moon, More, Pause, Play, Plus, Refresh, Search, Settings,
    Star, Sun, Terminal, Trash, Upload, User, Warning, Zap,
}

internal static class IconShapes
{
    private static readonly SvgNode[][] Shapes = Build();

    public static IReadOnlyList<SvgNode> Of(IconName icon)
    {
        var index = (int)icon;
        if ((uint)index >= (uint)Shapes.Length) throw new ArgumentOutOfRangeException(nameof(icon), icon, "Unknown icon.");
        return Shapes[index];
    }

    private static SvgNode P(string d) => SvgNode.Path(d);
    private static SvgNode C(double cx, double cy, double r) => SvgNode.Circle(cx, cy, r);
    private static SvgNode R(double x, double y, double w, double h, double rx) =>
        SvgNode.Rect(x, y, w, h, ("rx", rx.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    private static SvgNode Dot(double x, double y) => SvgNode.Circle(x, y, 1.1, ("fill", "currentColor"), ("stroke", "none"));

    // Each icon is drawn on a 24-unit grid. The kit's CSS sets fill, stroke colour, width and caps on the svg element.
    private static SvgNode[][] Build()
    {
        var map = new Dictionary<IconName, SvgNode[]>
        {
            [IconName.ArrowDown] = [P("M12 5v14m-6-6 6 6 6-6")],
            [IconName.ArrowLeft] = [P("M19 12H5m6-6-6 6 6 6")],
            [IconName.ArrowRight] = [P("M5 12h14m-6-6 6 6-6 6")],
            [IconName.ArrowUp] = [P("M12 19V5m-6 6 6-6 6 6")],
            [IconName.Bell] = [P("M6 17v-6a6 6 0 0 1 12 0v6l1.5 2h-15z"), P("M10 21h4")],
            [IconName.Book] = [P("M4 5.5A1.5 1.5 0 0 1 5.5 4H11v16H5.5A1.5 1.5 0 0 0 4 21.5z"), P("M20 5.5A1.5 1.5 0 0 0 18.5 4H13v16h5.5a1.5 1.5 0 0 1 1.5 1.5z")],
            [IconName.Calendar] = [R(4, 5, 16, 15, 2), P("M4 10h16M8 3v4M16 3v4")],
            [IconName.Check] = [P("M5 12.5 9.5 17 19 7.5")],
            [IconName.ChevronDown] = [P("m6 9 6 6 6-6")],
            [IconName.ChevronLeft] = [P("m15 6-6 6 6 6")],
            [IconName.ChevronRight] = [P("m9 6 6 6-6 6")],
            [IconName.ChevronUp] = [P("m6 15 6-6 6 6")],
            [IconName.Clock] = [C(12, 12, 9), P("M12 7v5l3 2")],
            [IconName.Close] = [P("M6 6l12 12M18 6 6 18")],
            [IconName.Code] = [P("m8 7-5 5 5 5M16 7l5 5-5 5M14 4l-4 16")],
            [IconName.Copy] = [R(9, 9, 11, 11, 2), P("M15 9V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v7a2 2 0 0 0 2 2h3")],
            [IconName.Download] = [P("M12 4v11m-4-4 4 4 4-4M5 20h14")],
            [IconName.Edit] = [P("M4 20l1.2-4.2L16 5a2.1 2.1 0 0 1 3 3L8.2 18.8z"), P("m14.5 6.5 3 3")],
            [IconName.Error] = [C(12, 12, 9), P("M12 7v6"), Dot(12, 16.5)],
            [IconName.ExternalLink] = [P("M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5")],
            [IconName.Eye] = [P("M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z"), C(12, 12, 3)],
            [IconName.File] = [P("M6 3h8l5 5v12a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z"), P("M14 3v5h5")],
            [IconName.Filter] = [P("M4 5h16l-6 8v6l-4-2v-4z")],
            [IconName.Folder] = [P("M3 7a1 1 0 0 1 1-1h5l2 2h9a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1z")],
            [IconName.Gauge] = [P("M4 17a8 8 0 1 1 16 0"), P("m12 17 4-5"), Dot(12, 17)],
            [IconName.Heart] = [P("M12 20s-8-4.7-8-10.5A4.5 4.5 0 0 1 12 7a4.5 4.5 0 0 1 8 2.5C20 15.3 12 20 12 20z")],
            [IconName.Help] = [C(12, 12, 9), P("M9.5 9.5a2.5 2.5 0 1 1 3.5 2.3c-.7.4-1 .9-1 1.7"), Dot(12, 17)],
            [IconName.Home] = [P("M4 11.5 12 4l8 7.5V20H4z"), P("M10 20v-5h4v5")],
            [IconName.Info] = [C(12, 12, 9), P("M12 11v5"), Dot(12, 8)],
            [IconName.Layout] = [R(4, 4, 16, 16, 2), P("M4 10h16M10 10v10")],
            [IconName.Link] = [P("M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"), P("M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1")],
            [IconName.Lock] = [R(5, 11, 14, 9, 2), P("M8 11V8a4 4 0 0 1 8 0v3")],
            [IconName.Mail] = [R(3, 5, 18, 14, 2), P("m3.5 7 8.5 6 8.5-6")],
            [IconName.Menu] = [P("M4 6h16M4 12h16M4 18h16")],
            [IconName.Minus] = [P("M5 12h14")],
            [IconName.Monitor] = [R(3, 4, 18, 12, 2), P("M9 20h6M12 16v4")],
            [IconName.Moon] = [P("M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z")],
            [IconName.More] = [Dot(5, 12), Dot(12, 12), Dot(19, 12)],
            [IconName.Pause] = [P("M8 5v14M16 5v14")],
            [IconName.Play] = [P("M7 4.5v15l12-7.5z")],
            [IconName.Plus] = [P("M12 5v14M5 12h14")],
            [IconName.Refresh] = [P("M19.5 12a7.5 7.5 0 0 1-13 5M4.5 12a7.5 7.5 0 0 1 13-5M17.5 3v4h-4M6.5 21v-4h4")],
            [IconName.Search] = [C(11, 11, 6.5), P("m20 20-4.2-4.2")],
            [IconName.Settings] = [P("M4 7h10M18 7h2M4 17h2M10 17h10"), C(16, 7, 2), C(8, 17, 2)],
            [IconName.Star] = [P("m12 3.5 2.6 5.4 5.9.8-4.3 4.1 1 5.9-5.2-2.8-5.2 2.8 1-5.9-4.3-4.1 5.9-.8z")],
            [IconName.Sun] = [C(12, 12, 4), P("M12 3v2M12 19v2M3 12h2M19 12h2M5.6 5.6 7 7M17 17l1.4 1.4M5.6 18.4 7 17M17 7l1.4-1.4")],
            [IconName.Terminal] = [R(3, 4, 18, 16, 2), P("m7 9 3 3-3 3M13 15h4")],
            [IconName.Trash] = [P("M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3")],
            [IconName.Upload] = [P("M12 16V5m-4 4 4-4 4 4M5 20h14")],
            [IconName.User] = [C(12, 8, 4), P("M4 20c0-4 3.6-6 8-6s8 2 8 6")],
            [IconName.Warning] = [P("M12 4 3 20h18z"), P("M12 10v4"), Dot(12, 17.2)],
            [IconName.Zap] = [P("M13 3 5 13.5h6L10 21l8-10.5h-6z")],
        };
        var shapes = new SvgNode[Enum.GetValues<IconName>().Length][];
        foreach (var name in Enum.GetValues<IconName>()) shapes[(int)name] = map[name];
        return shapes;
    }
}
