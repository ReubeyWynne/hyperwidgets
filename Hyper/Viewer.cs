namespace Hyper;

public sealed class ViewerEvent : DomEvent
{
    public double Scale => throw Browser();
    public double X => throw Browser();
    public double Y => throw Browser();
    public double Width => throw Browser();
    public double Height => throw Browser();
}

public static class Viewer
{
    public static readonly EventName<ViewerEvent> Started = new("viewer-start");
    public static readonly EventName<ViewerEvent> Changed = new("viewer-change");
    public static readonly EventName<ViewerEvent> Ended = new("viewer-end");
    public static readonly EventName<ViewerEvent> Settled = new("viewer-settled");

    [DatastarAction("viewerFit")]
    public static void Fit(string id) => throw ClientCode.NotTranslated();

    [DatastarAction("viewerZoom")]
    public static void ZoomBy(string id, double factor) => throw ClientCode.NotTranslated();

    [DatastarAction("viewerFocus")]
    public static void Focus(string id, string targetId, double scale) => throw ClientCode.NotTranslated();

    [DatastarAction("viewerFollow")]
    public static void Follow(string id, string targetId, double scale) => throw ClientCode.NotTranslated();

    internal static class Module
    {
        internal static readonly AssetFile Asset = AssetFile.FromResource(typeof(Viewer).Assembly,
            "Hyper.Scripts.hyper-viewer.js", "text/javascript; charset=utf-8");
    }
}
