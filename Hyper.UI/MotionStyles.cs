namespace Hyper.UI;

/// <summary>Apply a motion profile with ThemeData.With without changing the visual tokens.</summary>
public static class MotionStyles
{
    private const string Spring = "linear(0, .16 7%, .49 15%, .81 23%, 1.02 31%, 1.105 40%, 1.07 49%, 1 62%, .984 72%, 1 100%)";

    public static KeywordToken Profile { get; } = new("ui-motion-style");
    public static KeywordToken PressScale { get; } = new("ui-press-scale");
    public static KeywordToken PressOffset { get; } = new("ui-press-offset");
    public static KeywordToken EntryScale { get; } = new("ui-entry-scale");

    public static ThemeData Precise { get; } = Create(nameof(Precise),
        "70ms ease", "110ms ease", "110ms ease", "160ms ease-out", "120ms ease-in", "200ms ease",
        offset: "0 .5px");

    public static ThemeData Fluid { get; } = Create(nameof(Fluid),
        "90ms ease-out", "380ms " + Spring, "180ms ease", "340ms " + Spring, "180ms ease-in", "420ms " + Spring,
        scale: "1.015 .92", entry: ".94");

    public static ThemeData Instant { get; } = Create(nameof(Instant),
        "0ms", "0ms", "0ms", "0ms", "0ms", "0ms");

    public static ThemeData Gentle { get; } = Create(nameof(Gentle),
        "100ms ease", "220ms ease-out", "220ms ease", "280ms ease-out", "180ms ease-in", "320ms ease-in-out",
        scale: ".99", entry: ".985");

    public static ThemeData Relaxed { get; } = Create(nameof(Relaxed),
        "85ms ease", "210ms cubic-bezier(.2,.85,.32,1.18)", "150ms ease", "220ms ease-out", "140ms ease-in", "260ms ease",
        scale: ".975", entry: ".97");

    public static ThemeData Mechanical { get; } = Create(nameof(Mechanical),
        "45ms linear", "65ms linear", "75ms linear", "110ms linear", "90ms linear", "140ms linear",
        offset: "0 1px");

    private static ThemeData Create(string name, string press, string release, string hover, string enter,
        string exit, string reposition, string scale = "none", string offset = "none", string entry = "none") =>
        new ThemeData()
            .With(Profile, name)
            .With(MotionRole.Press.Timing, press)
            .With(MotionRole.Release.Timing, release)
            .With(MotionRole.Hover.Timing, hover)
            .With(MotionRole.Enter.Timing, enter)
            .With(MotionRole.Exit.Timing, exit)
            .With(MotionRole.Reposition.Timing, reposition)
            .With(PressScale, scale)
            .With(PressOffset, offset)
            .With(EntryScale, entry);
}
