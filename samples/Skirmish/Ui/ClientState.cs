using System.Text.Json.Serialization;

namespace Skirmish.Ui;

// The signals that live in the browser. Their names start with an underscore, so Datastar keeps them out of requests.

/// <summary>
/// The map's zoom. The map plugin applies it and keeps the point under the pointer, or the middle of the view, in
/// place. The map's scroll position is the browser's own, so it needs no signal.
/// </summary>
[SignalName("_camera")]
public sealed class Camera : ClientSignals
{
    public double Zoom { get; set; } = 0.9;
}

/// <summary>The browser's clock and its offset from the server's clock, for marches that move between patches.</summary>
[SignalName("_clock")]
public sealed class Clock : ClientSignals
{
    public double Now { get; set; }
    public double Skew { get; set; }
}

/// <summary>What the live stream has sent. The stream sets it after each render.</summary>
[SignalName("_meter")]
public sealed class Meter : ClientSignals
{
    public int Patches { get; set; }
    public double Kb { get; set; }
    public double Ms { get; set; }

    public static Meter Of(PatchStreamStats stats) => new()
    {
        Patches = stats.Patches,
        Kb = stats.Bytes / 1024.0,
        Ms = stats.LastRender.TotalMilliseconds,
    };
}

/// <summary>JSON metadata for the signals groups, so that Hyper can write them without reflection under Native AOT.</summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(Camera))]
[JsonSerializable(typeof(Clock))]
[JsonSerializable(typeof(Meter))]
public sealed partial class SkirmishJson : JsonSerializerContext;

/// <summary>The app's own Datastar plugins, from <c>wwwroot/map.js</c>.</summary>
public static partial class Plugins
{
    /// <summary>
    /// Zoom for a native scroll container. The plugin applies <see cref="Camera.Zoom"/> to the element's first child
    /// with CSS <c>zoom</c>, so the scroll area grows and shrinks with it. Ctrl and the wheel, a trackpad pinch and a
    /// two-finger pinch zoom around the pointer, and a mouse drags the view. A drag doesn't also click a town.
    /// The plugin scrolls (<paramref name="centreX"/>, <paramref name="centreY"/>) into the middle when it starts.
    /// </summary>
    [DatastarAttribute("map-scroll")]
    public static partial Widget MapScroll(this Widget child, Camera camera, double centreX, double centreY,
        double minZoom = MapView.MinZoom, double maxZoom = MapView.MaxZoom);

    /// <summary>Scrolls the map smoothly until the point (<paramref name="x"/>, <paramref name="y"/>) of the world is in the middle.</summary>
    [DatastarAction("focusOn")]
    public static partial void FocusOn(Camera camera, double x, double y);

    /// <summary>Opens the <c>&lt;dialog&gt;</c> with this ID as a modal, as an invoker command would.</summary>
    [DatastarAction("showDialog")]
    public static partial void ShowDialog(string id);
}
