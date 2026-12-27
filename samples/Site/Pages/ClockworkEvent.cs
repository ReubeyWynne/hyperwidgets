using Hyper;

namespace Site.Pages;

/// <summary>What Clockwork.js tells the page, so that each element can declare how it looks.</summary>
internal sealed class ClockworkEvent : DomEvent
{
    public static readonly EventName<ClockworkEvent> CameraMoved = new("cw-overview");
    public static readonly EventName<ClockworkEvent> CameraBusy = new("cw-moving");
    public static readonly EventName<ClockworkEvent> Sounded = new("cw-voices");

    public bool Overview => throw new NotSupportedException();
    public bool Moving => throw new NotSupportedException();
    public int Voices => throw new NotSupportedException();
}
