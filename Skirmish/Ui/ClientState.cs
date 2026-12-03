using System.Text.Json.Serialization;

namespace Skirmish.Ui;

// The signals that live in the browser. Their names start with an underscore, so Datastar keeps them out of requests.

/// <summary>Where the map camera points. The pan-zoom plugin writes it, and the town click reads <see cref="Moved"/>.</summary>
[SignalName("_camera")]
public sealed class Camera : ClientSignals
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Zoom { get; set; } = 0.9;

    /// <summary>Whether the last press became a drag, so that letting go doesn't also select a town.</summary>
    public bool Moved { get; set; }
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
    /// Drag to pan and scroll to zoom. The plugin moves the element's first child and keeps the camera signals
    /// up to date. It centres the camera on (<paramref name="centreX"/>, <paramref name="centreY"/>) when it starts.
    /// </summary>
    [DatastarAttribute("pan-zoom")]
    public static partial Widget PanZoom(this Widget child, Camera camera, double centreX, double centreY, double minZoom = 0.3, double maxZoom = 2.2);
}
